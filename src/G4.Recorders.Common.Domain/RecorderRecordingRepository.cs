using G4.Recorders.Common.Domain.Models;

using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Runs recorder-side recordings by listening to the recorder's own event stream, for every recorder family.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A recorder captures while at least one client is connected to its event hub and broadcasts every event to all
    /// of them. This repository is such a client, connected to the hub of the process it runs in. Starting a
    /// recording therefore starts capture exactly as a Hub connection does, the buffered events are byte-identical
    /// to what the Hub receives, and the capture code of a recorder needs no change to support it.
    /// </para>
    /// <para>
    /// One instance per process owns at most one open recording and remembers the last stopped one, so a repeated
    /// stop or a late status read still answers. The instance owns its hub connection and releases it on stop and
    /// on disposal.
    /// </para>
    /// </remarks>
    public sealed class RecorderRecordingRepository : IRecorderRecordingRepository, IAsyncDisposable
    {
        #region *** Constants    ***
        // Bounds the recorder-side flush, so a stalled capture worker cannot block a stop.
        private const int FlushTimeoutSeconds = 5;

        // Names the hub route every recorder family serves its event stream on.
        private const string HubPath = "/hub/v4/g4/peek";

        // Caps one recording's buffer, so a recording left open cannot grow without limit; later events are dropped.
        private const int MaximumEvents = 100_000;

        // Bounds the wait for broadcasts still in flight once the recorder reported a drained queue.
        private const int QuietCeilingMilliseconds = 1_500;

        // Treats this long a silence on the stream as "no more events in flight".
        private const int QuietMilliseconds = 300;

        // Bounds opening the hub connection, so an unreachable hub fails the start instead of hanging it.
        private const int StartTimeoutSeconds = 15;
        #endregion

        #region *** Fields       ***
        // Resolves the base address of this process's own server; read at start, because addresses exist only
        // once the server is listening.
        private readonly Func<string> _baseUrlResolver;

        // Serializes start and stop, so two callers cannot open or close the same recording at once.
        private readonly SemaphoreSlim _transition = new(initialCount: 1, maxCount: 1);

        // Guards the buffer and the recording snapshot against the hub's receive callbacks.
        private readonly object _syncRoot = new();

        // Holds the hub connection of the open recording; null when no recording is open.
        private HubConnection _connection;

        // Holds the events of the current or last recording, in arrival order.
        private List<JsonObject> _events = [];

        // Monotonic timestamp of the most recent buffered event; zero until the first event arrives.
        private long _lastEventTimestamp;

        // Describes the current or last recording without its events; null before the first start.
        private RecorderRecordingModel _recording;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance that listens to the event hub of the given server, the process's own.
        /// </summary>
        /// <param name="server">The running server; its first listening address locates the hub on this machine.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="server"/> is null.</exception>
        public RecorderRecordingRepository(IServer server)
        {
            // Require the server before capturing it; its addresses are read later, at start.
            ArgumentNullException.ThrowIfNull(argument: server);

            _baseUrlResolver = () => ResolveLocalBaseUrl(server);
        }

        /// <summary>
        /// Initializes a new instance that listens to the event hub at a fixed base address.
        /// </summary>
        /// <param name="baseUrl">The recorder's base address, for example <c>http://localhost:9955</c>.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="baseUrl"/> is null or blank.</exception>
        public RecorderRecordingRepository(string baseUrl)
        {
            // Reject a blank address here, so a misconfiguration fails at construction and not at the first start.
            ArgumentException.ThrowIfNullOrWhiteSpace(argument: baseUrl);

            _baseUrlResolver = () => baseUrl.TrimEnd('/');
        }
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            // Take the connection under the lock, so a stop racing disposal releases it only once.
            HubConnection connection;
            lock (_syncRoot)
            {
                connection = _connection;
                _connection = null;
            }

            // Close the stream, which also ends capture when this was the recorder's last client.
            if (connection != null)
            {
                await connection.DisposeAsync().ConfigureAwait(false);
            }

            _transition.Dispose();
        }

        /// <inheritdoc />
        public RecorderRecordingModel GetStatus(string id)
        {
            // Answer from one consistent snapshot; an open recording is reported without its events.
            lock (_syncRoot)
            {
                return TestRecording(instance: this, id)
                    ? NewSnapshot(instance: this)
                    : null;
            }
        }

        /// <inheritdoc />
        public async Task<RecorderRecordingModel> StartAsync(RecorderRecordingSettingsModel settings, CancellationToken cancellationToken)
        {
            // Serialize with stop, so the "already open" check and the open itself are one step.
            await _transition.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // Refuse a second recording; the recorder captures one surface and has one event stream.
                lock (_syncRoot)
                {
                    var isOpen = _recording?.State == RecorderRecordingStates.Recording;
                    if (isOpen)
                    {
                        var message = $"Recording '{_recording.Id}' is already open. Stop it before starting another.";
                        throw new InvalidOperationException(message);
                    }
                }

                // Register the receive handler before connecting, so the first event after start is kept.
                var events = new List<JsonObject>();
                var connection = new HubConnectionBuilder()
                    .WithUrl(url: _baseUrlResolver() + HubPath)
                    .WithAutomaticReconnect()
                    .Build();

                connection.On<JsonObject>(methodName: "ReceiveRecordingEvent", handler: message => AddEvent(instance: this, events, message));

                // Open the stream, bounded, then apply the client's options; any failure releases the connection.
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token: cancellationToken);
                timeout.CancelAfter(delay: TimeSpan.FromSeconds(seconds: StartTimeoutSeconds));
                try
                {
                    await connection.StartAsync(cancellationToken: timeout.Token).ConfigureAwait(false);
                    await SetOptionsAsync(connection, settings, cancellationToken: timeout.Token).ConfigureAwait(false);
                    await WaitForCaptureAsync(connection, cancellationToken: timeout.Token).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    await connection.DisposeAsync().ConfigureAwait(false);
                    throw;
                }

                // Publish the open recording in one step, so status and the receive handler agree on it.
                lock (_syncRoot)
                {
                    _connection = connection;
                    _events = events;
                    _lastEventTimestamp = 0;
                    _recording = new RecorderRecordingModel
                    {
                        Id = Guid.NewGuid().ToString(),
                        StartedAt = DateTime.UtcNow,
                        State = RecorderRecordingStates.Recording
                    };

                    return NewSnapshot(instance: this);
                }
            }
            finally
            {
                _transition.Release();
            }
        }

        /// <inheritdoc />
        public async Task<RecorderRecordingModel> StopAsync(string id)
        {
            // Serialize with start; a stop always runs to completion, so it takes no cancellation.
            await _transition.WaitAsync().ConfigureAwait(false);
            try
            {
                // Answer an unknown identifier and a repeated stop without touching the stream.
                HubConnection connection;
                lock (_syncRoot)
                {
                    if (!TestRecording(instance: this, id))
                    {
                        return null;
                    }

                    if (_recording.State == RecorderRecordingStates.Stopped)
                    {
                        return NewSnapshot(instance: this);
                    }

                    connection = _connection;
                }

                // Let the recorder deliver what it captured before the stop, then close the stream.
                var isFlushed = await FlushAsync(instance: this, connection).ConfigureAwait(false);
                await connection.DisposeAsync().ConfigureAwait(false);

                // Close the recording in one step; the receive handler stops buffering once the state changes.
                lock (_syncRoot)
                {
                    _connection = null;
                    _recording.Flushed = isFlushed;
                    _recording.State = RecorderRecordingStates.Stopped;
                    _recording.StoppedAt = DateTime.UtcNow;

                    return NewSnapshot(instance: this);
                }
            }
            finally
            {
                _transition.Release();
            }
        }

        // Buffers one broadcast event of the open recording. Runs on the hub's receive loop: it keeps a detached
        // copy, ignores events of a stream whose recording was replaced or stopped, and drops events past the cap.
        private static void AddEvent(RecorderRecordingRepository instance, List<JsonObject> events, JsonObject message)
        {
            lock (instance._syncRoot)
            {
                // Keep events only for the stream that belongs to the open recording.
                var isCurrent = ReferenceEquals(instance._events, events)
                    && instance._recording?.State == RecorderRecordingStates.Recording;
                var isKept = isCurrent && events.Count < MaximumEvents && message?["value"] is JsonObject;

                if (!isKept)
                {
                    return;
                }

                events.Add(item: (JsonObject)message["value"].DeepClone());
                instance._lastEventTimestamp = Stopwatch.GetTimestamp();
            }
        }

        // Asks the recorder to drain its capture queue, then waits for the stream to fall silent, so the events
        // captured just before a stop are delivered. Never throws: a recorder without the flush method, a timeout,
        // or a closing connection only shortens the wait. Returns whether the recorder confirmed the drain.
        private static async Task<bool> FlushAsync(RecorderRecordingRepository instance, HubConnection connection)
        {
            var isFlushed = false;
            try
            {
                // Bound the request, so a stalled capture worker cannot hold the stop.
                using var timeout = new CancellationTokenSource(delay: TimeSpan.FromSeconds(seconds: FlushTimeoutSeconds));
                if (connection.State == HubConnectionState.Connected)
                {
                    isFlushed = await connection
                        .InvokeAsync<bool>(methodName: "FlushRecorder", cancellationToken: timeout.Token)
                        .ConfigureAwait(false);
                }
            }
            catch (Exception exception) when (exception is HubException or OperationCanceledException or InvalidOperationException)
            {
                // Fall through to the quiet wait; the buffered events are returned either way.
            }

            // Wait until neither the acknowledgement nor any event is recent; the client dispatches handlers on its
            // own loop and can complete the flush before handling events sent ahead of it.
            var flushedTimestamp = Stopwatch.GetTimestamp();
            var ceiling = Stopwatch.StartNew();
            while (ceiling.ElapsedMilliseconds < QuietCeilingMilliseconds)
            {
                long lastEventTimestamp;
                lock (instance._syncRoot)
                {
                    lastEventTimestamp = instance._lastEventTimestamp;
                }

                var quietStart = Math.Max(lastEventTimestamp, flushedTimestamp);
                if (Stopwatch.GetElapsedTime(startingTimestamp: quietStart).TotalMilliseconds >= QuietMilliseconds)
                {
                    break;
                }

                await Task.Delay(millisecondsDelay: 25).ConfigureAwait(false);
            }

            return isFlushed;
        }

        // Copies the current recording for a caller. The caller holds the lock. Events are attached only once the
        // recording stopped, as detached copies, so a status poll of an open recording stays small.
        private static RecorderRecordingModel NewSnapshot(RecorderRecordingRepository instance)
        {
            var recording = instance._recording;
            var isStopped = recording.State == RecorderRecordingStates.Stopped;

            return new RecorderRecordingModel
            {
                EventCount = instance._events.Count,
                Events = isStopped
                    ? instance._events.Select(model => (JsonObject)model.DeepClone()).ToArray()
                    : null,
                Flushed = recording.Flushed,
                Id = recording.Id,
                StartedAt = recording.StartedAt,
                State = recording.State,
                StoppedAt = recording.StoppedAt
            };
        }

        // Turns the server's first listening address into an address this process can call itself on. A wildcard
        // or any-address host is replaced by localhost; a concrete host is kept, because a server bound to one
        // address answers on that address only. The scheme and port are kept.
        private static string ResolveLocalBaseUrl(IServer server)
        {
            // Read the addresses the server is listening on; none means it has not started.
            var address = server.Features.Get<IServerAddressesFeature>()?.Addresses.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(address))
            {
                throw new InvalidOperationException("The recorder server reports no listening address yet.");
            }

            // Replace the wildcard hosts a URI cannot parse, then read the scheme, host, and port.
            var parsable = address.Replace("://+", "://localhost").Replace("://*", "://localhost");
            var uri = new Uri(parsable);

            // An any-address binding listens on every interface, so the loopback name reaches it.
            var isAnyAddress = uri.Host is "0.0.0.0" or "[::]";
            var host = isAnyAddress
                ? "localhost"
                : uri.Host;

            return $"{uri.Scheme}://{host}:{uri.Port}";
        }

        // Sends the client's options to the recorder when the start carries them. A recorder without runtime options
        // has no such hub method, which is not an error; a value the recorder rejects fails the start with its
        // message, reported against the settings argument.
        private static async Task SetOptionsAsync(HubConnection connection, RecorderRecordingSettingsModel settings, CancellationToken cancellationToken)
        {
            // Send nothing when the client asked for no override, so the recorder's configuration decides.
            if (settings?.Options is null)
            {
                return;
            }

            try
            {
                await connection
                    .InvokeAsync(methodName: "SetRecorderOptions", arg1: settings.Options.Value, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (HubException exception)
            {
                // Tolerate a recorder that has no options channel, in the wording of current and older servers.
                const StringComparison Comparison = StringComparison.OrdinalIgnoreCase;
                var message = exception.Message ?? string.Empty;
                var isMissingMethod = message.Contains("Unknown hub method", Comparison)
                    || message.Contains("Method does not exist", Comparison);

                if (!isMissingMethod)
                {
                    throw new ArgumentException(message, nameof(settings));
                }
            }
        }

        // Waits until the recorder has admitted this client, so the recording is live when start returns. A hub
        // runs a client's calls only after it finished admitting the client, which is when a recorder switches its
        // capture on; one answered call therefore marks that moment. The heartbeat is used because every recorder
        // hub serves it and it changes nothing. A recorder without it is not an error, and neither is a failed call:
        // the recording is open either way.
        private static async Task WaitForCaptureAsync(HubConnection connection, CancellationToken cancellationToken)
        {
            try
            {
                await connection.InvokeAsync(methodName: "SendHeartbeat", cancellationToken).ConfigureAwait(false);
            }
            catch (HubException)
            {
                // The recorder has no heartbeat or refused it; continue with the open recording.
            }
        }

        // Tests whether the identifier names the current or last recording. The caller holds the lock.
        private static bool TestRecording(RecorderRecordingRepository instance, string id)
        {
            return instance._recording != null
                && string.Equals(instance._recording.Id, id, StringComparison.OrdinalIgnoreCase);
        }
        #endregion
    }
}
