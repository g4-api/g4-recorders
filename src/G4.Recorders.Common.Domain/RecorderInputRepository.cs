using G4.Recorders.Common.Domain.Models;

using Microsoft.Extensions.Configuration;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Runs the recorder's input tools over a platform input device, for every recorder family.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The device injects; this repository owns everything around it. It honors the off switch, runs one action at
    /// a time so two callers cannot interleave presses, and waits for the recorder's capture queue after each
    /// action, so the action's events are handled before the caller takes a screenshot or stops a recording.
    /// </para>
    /// <para>
    /// The input tools are served unless the <c>G4:Recorder:Input:Disabled</c> setting is <c>true</c>. The setting
    /// is read on every call, so a change in the settings file applies without a restart.
    /// </para>
    /// </remarks>
    /// <param name="device">The platform device that injects pointer and keyboard input.</param>
    /// <param name="queue">The recorder's capture queue, waited on after each action.</param>
    /// <param name="configuration">The application configuration that holds the off switch.</param>
    public sealed class RecorderInputRepository(
        IRecorderInputDevice device,
        IRecorderCaptureQueue queue,
        IConfiguration configuration) : IRecorderInputRepository, IDisposable
    {
        #region *** Constants    ***
        /// <summary>
        /// Specifies the setting that switches the input tools off when it is <c>true</c>.
        /// </summary>
        /// <remarks>Absent or <c>false</c> leaves the input tools on, which is the default.</remarks>
        public const string DisabledSetting = "G4:Recorder:Input:Disabled";

        // Bounds the wait for the recorder's capture after an action, so a stalled worker cannot hold a caller.
        private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(3);

        // Gives the operating system time to deliver injected input to the capture hooks before the drain wait
        // fixes its target; without it the wait can finish before the action's events were even queued.
        private const int DeliveryMilliseconds = 60;
        #endregion

        #region *** Fields       ***
        // Holds the configuration the off switch is read from on every call.
        private readonly IConfiguration _configuration = configuration;

        // Injects the input; shared by every action of this process.
        private readonly IRecorderInputDevice _device = device;

        // Serializes actions, so the presses of two callers never interleave on the one physical desktop.
        private readonly SemaphoreSlim _gate = new(initialCount: 1, maxCount: 1);

        // Reports when the recorder handled the events an action caused.
        private readonly IRecorderCaptureQueue _queue = queue;
        #endregion

        #region *** Properties   ***
        /// <inheritdoc />
        public bool Enabled => !_configuration.GetValue<bool>(key: DisabledSetting);
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public void Dispose()
        {
            _gate.Dispose();
        }

        /// <inheritdoc />
        public async Task<RecorderInputResultModel> InvokePointerClickAsync(RecorderPointerClickModel click, CancellationToken cancellationToken)
        {
            // Require the request before reading the point and the defaults it may omit.
            ArgumentNullException.ThrowIfNull(argument: click);

            // Apply the defaults of omitted arguments: the primary button and a single press.
            var point = new RecorderPointModel { XPos = click.X, YPos = click.Y };
            var button = string.IsNullOrWhiteSpace(click.Button)
                ? RecorderPointerButtons.Left
                : click.Button.Trim().ToLowerInvariant();
            var count = click.Count == 0
                ? 1
                : click.Count;

            return await InvokeAsync(
                instance: this,
                action: RecorderInputActions.PointerClick,
                invoke: () => _device.InvokeClick(point, button, count),
                cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<RecorderInputResultModel> InvokePointerDragAsync(RecorderPointModel from, RecorderPointModel to, CancellationToken cancellationToken)
        {
            // Require both ends before the device presses the button.
            ArgumentNullException.ThrowIfNull(argument: from);
            ArgumentNullException.ThrowIfNull(argument: to);

            return await InvokeAsync(
                instance: this,
                action: RecorderInputActions.PointerDrag,
                invoke: () => _device.InvokeDrag(from, to),
                cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<RecorderInputResultModel> InvokePointerScrollAsync(RecorderPointModel point, int notches, CancellationToken cancellationToken)
        {
            // Require the point before the device moves the pointer.
            ArgumentNullException.ThrowIfNull(argument: point);

            return await InvokeAsync(
                instance: this,
                action: RecorderInputActions.PointerScroll,
                invoke: () => _device.InvokeScroll(point, notches),
                cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<RecorderInputResultModel> SendKeyboardKeysAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
        {
            // Treat an absent chord as empty, so the device reports it with its own message.
            var chord = keys ?? [];

            return await InvokeAsync(
                instance: this,
                action: RecorderInputActions.KeyboardKeys,
                invoke: () =>
                {
                    _device.SendKeys(chord);
                    return null;
                },
                cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<RecorderInputResultModel> SendKeyboardTextAsync(string text, CancellationToken cancellationToken)
        {
            return await InvokeAsync(
                instance: this,
                action: RecorderInputActions.KeyboardText,
                invoke: () =>
                {
                    _device.SendText(text);
                    return null;
                },
                cancellationToken).ConfigureAwait(false);
        }

        // Runs one input action: checks the off switch, takes the gate, injects, then waits for the recorder's
        // capture. The injection runs on a worker thread because a device paces its presses with short sleeps.
        // A device failure (a bad argument) leaves the gate released and surfaces unchanged. Cancellation applies
        // to waiting, never to an injection in progress, so a key or button is never left held down.
        private static async Task<RecorderInputResultModel> InvokeAsync(
            RecorderInputRepository instance,
            string action,
            Func<RecorderPointModel> invoke,
            CancellationToken cancellationToken)
        {
            // Refuse before waiting for the gate, so a switched-off recorder answers at once.
            if (!instance.Enabled)
            {
                var message = $"The recorder's input tools are switched off ({DisabledSetting} is true).";
                throw new InvalidOperationException(message);
            }

            // Take the gate; the wait is the only part a caller can abandon before anything was injected.
            await instance._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // Inject off the request thread and let it run to completion whatever the caller does.
                var point = await Task.Run(invoke, CancellationToken.None).ConfigureAwait(false);

                // Let the injected input reach the capture hooks, then wait until the recorder handled it.
                await Task.Delay(millisecondsDelay: DeliveryMilliseconds, CancellationToken.None).ConfigureAwait(false);
                var isFlushed = await instance._queue
                    .WaitForDrainAsync(timeout: DrainTimeout, cancellationToken)
                    .ConfigureAwait(false);

                return new RecorderInputResultModel
                {
                    Action = action,
                    Flushed = isFlushed,
                    Point = point
                };
            }
            finally
            {
                instance._gate.Release();
            }
        }
        #endregion
    }
}
