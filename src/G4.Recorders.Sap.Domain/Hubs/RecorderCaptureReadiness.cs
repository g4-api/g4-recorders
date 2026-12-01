using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Sap.Domain.Hubs
{
    /// <summary>
    /// Lets a recorder client wait until the SAP capture has caught up with a change it just made, such as
    /// connecting or starting a recording with new values.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The capture service attaches to SAP sessions in passes. A client that connects between two passes is not
    /// recorded until the next one, so SAP actions performed right after the connection were lost. A waiter asks
    /// for a pass and completes when a pass that began after the request has finished, which is the first moment
    /// the capture reflects the client's change.
    /// </para>
    /// <para>
    /// The wait is a courtesy, never a gate: without a running capture service, or when the pass does not finish in
    /// time, the waiter completes with <c>false</c> and the caller continues.
    /// </para>
    /// </remarks>
    internal sealed class RecorderCaptureReadiness
    {
        #region *** Constants    ***
        /// <summary>
        /// The process-wide state shared by the capture service and the recorder hub.
        /// </summary>
        internal static readonly RecorderCaptureReadiness Instance = new();
        #endregion

        #region *** Fields       ***
        // Guards the waiter list and the served flag, so a request and a pass never interleave on them.
        private readonly object _syncRoot = new();

        // Wakes the capture service ahead of its interval when a client asks for a pass.
        private readonly SemaphoreSlim _wake = new(initialCount: 0);

        // Tells whether a capture service is running its passes; without one, nobody completes a waiter.
        private bool _isServed;

        // Holds the requests that arrived since the last pass began.
        private List<TaskCompletionSource<bool>> _waiters = [];
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Completes the given requests after the pass they waited for has finished.
        /// </summary>
        /// <param name="waiters">The requests <see cref="GetWaiters"/> returned before the pass began.</param>
        internal static void SetCompleted(IReadOnlyList<TaskCompletionSource<bool>> waiters)
        {
            foreach (var waiter in waiters)
            {
                waiter.TrySetResult(result: true);
            }
        }

        /// <summary>
        /// Takes the requests that arrived so far; the capture service calls it right before it begins a pass.
        /// </summary>
        /// <returns>The requests the coming pass completes; empty when no client is waiting.</returns>
        internal IReadOnlyList<TaskCompletionSource<bool>> GetWaiters()
        {
            // Swap the list, so a request that arrives while the pass runs waits for the next pass.
            lock (_syncRoot)
            {
                var waiters = _waiters;
                _waiters = [];

                return waiters;
            }
        }

        /// <summary>
        /// Marks whether a capture service is running its passes.
        /// </summary>
        /// <param name="isServed"><c>true</c> while the service runs; <c>false</c> once it stops.</param>
        internal void SetServed(bool isServed)
        {
            // Release every pending request when the service stops, so no client waits for a pass that never comes.
            List<TaskCompletionSource<bool>> abandoned = [];
            lock (_syncRoot)
            {
                _isServed = isServed;
                if (!isServed)
                {
                    abandoned = _waiters;
                    _waiters = [];
                }
            }

            foreach (var waiter in abandoned)
            {
                waiter.TrySetResult(result: false);
            }
        }

        /// <summary>
        /// Asks for a capture pass and waits until one that began after this call has finished.
        /// </summary>
        /// <param name="timeout">The longest time to wait.</param>
        /// <param name="cancellationToken">A token that releases the wait, such as the client's connection.</param>
        /// <returns><c>true</c> when the pass finished; <c>false</c> without a capture service, on timeout, or when released.</returns>
        internal async Task<bool> WaitForPassAsync(TimeSpan timeout, CancellationToken cancellationToken)
        {
            // Register the request, unless no service is running to complete it.
            var waiter = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_syncRoot)
            {
                if (!_isServed)
                {
                    return false;
                }

                _waiters.Add(item: waiter);
            }

            // Wake the service, then wait for the pass; a timeout or a released client continues without it.
            _wake.Release();
            try
            {
                return await waiter.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
            {
                return false;
            }
        }

        /// <summary>
        /// Waits for the next request, or for the interval to pass; the capture service calls it between passes.
        /// </summary>
        /// <param name="interval">The time between passes when no client asks for one.</param>
        /// <param name="cancellationToken">The token that stops the service.</param>
        /// <returns>A task that completes when the next pass is due.</returns>
        internal async Task WaitForRequestAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            // Wake on the first request, then drain the signals of the others, because one pass serves them all.
            await _wake.WaitAsync(timeout: interval, cancellationToken).ConfigureAwait(false);
            while (_wake.CurrentCount > 0 && await _wake.WaitAsync(millisecondsTimeout: 0, cancellationToken).ConfigureAwait(false))
            {
                // Each drained signal belongs to a request the coming pass already completes.
            }
        }
        #endregion
    }
}
