using Microsoft.AspNetCore.SignalR;

using System;
using System.Threading.Tasks;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Overlays;

namespace G4.Recorders.Uia.Domain.Hubs
{
    /// <summary>
    /// SignalR hub for handling UI Automation (UIA) peek operations.
    /// Provides real-time communication for heartbeat checks and
    /// ancestor chain inspection at specific screen coordinates.
    /// </summary>
    public class UiaRecorderHub(
        IUiaRecorderRepository repository,
        IRecorderCursorPositionProvider cursorPositionProvider,
        RecorderOverlaySettingsProvider overlaySettingsProvider) : Hub
    {
        // Longest time a flush waits for the capture worker before reporting an incomplete drain.
        private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(3);

        // Shared process state gates hover sampling and separates consecutive recording sessions.
        private readonly RecorderConnectionState _connectionState = RecorderConnectionState.Instance;

        // Shared queue counters let a stopping client wait for events already captured but not yet sent.
        private readonly RecorderEventQueueState _queueState = RecorderEventQueueState.Instance;

        // Repository used for querying UIA elements at coordinates.
        private readonly IUiaRecorderRepository _repository = repository;

        // Provider used to sample the physical cursor for current-position hub requests.
        private readonly IRecorderCursorPositionProvider _cursorPositionProvider = cursorPositionProvider;

        // Owns the overlay settings; a client overrides them at runtime and the last disconnect drops the override.
        private readonly RecorderOverlaySettingsProvider _overlaySettingsProvider = overlaySettingsProvider;

        /// <inheritdoc />
        public override async Task OnConnectedAsync()
        {
            // Complete the SignalR connection before exposing it as an active recording consumer.
            await base.OnConnectedAsync().ConfigureAwait(false);

            // Start or join the current capture generation after the client can receive events.
            _connectionState.AddConnection();
        }

        /// <inheritdoc />
        public override async Task OnDisconnectedAsync(Exception exception)
        {
            // Remove the client before completing teardown so hover work stops with the final consumer.
            var remainingConnections = _connectionState.RemoveConnection();

            // Drop the runtime overlay options with the last client, so the next session starts from the file.
            if (remainingConnections == 0)
            {
                _overlaySettingsProvider.ResetOptions();
            }

            await base.OnDisconnectedAsync(exception).ConfigureAwait(false);
        }

        // Overrides the overlay options for every connected client: the target, the frame switch, the assertion switch,
        // the chip delay, the wait switch and the suggested wait timeout. A missing field keeps the recorder file value.
        // Returns the options in effect; an unknown target or a wait timeout of zero or less fails the call and changes
        // nothing.
        [HubMethodName(name: nameof(SetRecorderOptions))]
        public RecorderOptionsModel SetRecorderOptions(RecorderOptionsModel options)
        {
            try
            {
                return _overlaySettingsProvider.SetOptions(options);
            }
            catch (ArgumentException exception)
            {
                // Report the rejected value to the caller; detailed errors are not required to read it.
                throw new HubException(exception.Message);
            }
        }

        // Waits until every input event captured before this call has been broadcast, so a client that is
        // about to stop recording keeps the trailing keys and clicks still on the capture queue. Returns true
        // when the queue drained within the timeout; false means some trailing events may still be in flight.
        [HubMethodName(name: nameof(FlushRecorder))]
        public Task<bool> FlushRecorder()
        {
            // Bound the wait by the hub call's own lifetime so a disconnecting client releases it.
            return _queueState.WaitForDrainAsync(timeout: FlushTimeout, Context.ConnectionAborted);
        }

        // Sends a heartbeat message to the caller.
        // This can be used by clients to verify the connection is alive.
        [HubMethodName(name: nameof(SendHeartbeat))]
        public Task SendHeartbeat()
        {
            // Notify the calling client with a heartbeat message.
            return Clients.Caller.SendAsync(
                method: "ReceiveHeartbeat",
                arg1: new HubResponseModel("Heartbeat received - connection is alive"));
        }

        // Resolves the UIA element at the given screen coordinates and
        // returns its ancestor chain back to the caller.
        [HubMethodName(name: $"{nameof(SendPeek)}At")]
        public Task SendPeek(RecorderPointModel point)
        {
            // Query the repository to get the UIA ancestor chain at the given coordinates.
            var peekResponse = _repository.GetElementChain(x: point.XPos, y: point.YPos);

            // Send the result back to the calling client.
            return Clients.Caller.SendAsync(
                method: "ReceivePeek",
                arg1: new HubResponseModel(peekResponse));
        }

        // Resolves the UIA element at the given screen coordinates and
        // returns its ancestor chain back to the caller.
        [HubMethodName(name: $"{nameof(SendPeek)}Focused")]
        public Task SendPeek()
        {
            // Query the repository to get the UIA ancestor chain from the currently focused element.
            var peekResponse = _repository.GetElementChain();

            // Send the result back to the calling client.
            return Clients.Caller.SendAsync(
                method: "ReceivePeek",
                arg1: new HubResponseModel(peekResponse));
        }

        // Resolves the UIA element at the current physical cursor position and returns its ancestor chain.
        [HubMethodName(name: $"{nameof(SendPeek)}Current")]
        public Task SendPeekCurrent()
        {
            // Require a current physical point so failure cannot silently resolve the desktop origin.
            if (!_cursorPositionProvider.GetCurrent(out var point))
            {
                throw new HubException("The current physical cursor position is unavailable.");
            }

            // Reuse coordinate resolution so current-position and explicit-point chains remain identical.
            var peekResponse = _repository.GetElementChain(x: point.XPos, y: point.YPos);

            return Clients.Caller.SendAsync(
                method: "ReceivePeek",
                arg1: new HubResponseModel(peekResponse));
        }

        /// <summary>
        /// Lightweight envelope for hub-to-client messages that carry a single value.
        /// </summary>
        /// <param name="value">The payload to send to the client.</param>
        private sealed class HubResponseModel(object value)
        {
            /// <summary>
            /// The payload carried by this response. Using <see cref="object"/> allows
            /// any serializable value (string, number, DTO, etc.).
            /// </summary>
            public object Value { get; init; } = value;
        }
    }
}
