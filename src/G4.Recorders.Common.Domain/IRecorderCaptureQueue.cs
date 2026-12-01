using System;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Represents a recorder's capture queue as the shared contract needs it: a way to wait until the input
    /// captured so far has been handled.
    /// </summary>
    /// <remarks>
    /// Each recorder family resolves captured input on its own worker and owns its own queue. This one operation
    /// is what the shared input tools need from it, so an action returns only after the recorder has processed the
    /// events the action caused.
    /// </remarks>
    public interface IRecorderCaptureQueue
    {
        #region *** Methods      ***
        /// <summary>
        /// Waits until every event captured before this call has been handled.
        /// </summary>
        /// <param name="timeout">The longest time to wait.</param>
        /// <param name="cancellationToken">Stops the wait when the caller no longer needs the answer.</param>
        /// <returns><c>true</c> when the queue drained in time; <c>false</c> when the wait timed out.</returns>
        Task<bool> WaitForDrainAsync(TimeSpan timeout, CancellationToken cancellationToken);
        #endregion
    }
}
