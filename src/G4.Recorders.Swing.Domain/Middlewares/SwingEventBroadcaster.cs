using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

using G4.Recorders.Swing.Domain.Hubs;
using G4.Recorders.Swing.Domain.Models;

using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace G4.Recorders.Swing.Domain.Middlewares;

/// <summary>
/// Default <see cref="ISwingEventBroadcaster"/>: one queue and one worker, which keeps the order of the events.
/// </summary>
public sealed class SwingEventBroadcaster : ISwingEventBroadcaster
{
    #region *** Constants    ***
    // The message every G4 recorder sends its events with.
    private const string ClientMethod = "ReceiveRecordingEvent";
    #endregion

    #region *** Fields       ***
    // Reaches the clients without a hub instance, which only lives during a call.
    private readonly IHubContext<SwingRecorderHub> _hubContext;

    // Reports an event that could not be sent.
    private readonly ILogger<SwingEventBroadcaster> _logger;

    // Holds the work in order: sending one event, or telling a waiting caller that everything before it is sent.
    private readonly Channel<Func<Task>> _queue = Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions
    {
        SingleReader = true
    });

    // Runs until the queue is closed.
    private readonly Task _worker;
    #endregion

    #region *** Constructors ***
    /// <summary>
    /// Creates the queue and starts its worker.
    /// </summary>
    /// <param name="hubContext">Reaches the connected clients.</param>
    /// <param name="logger">Reports an event that could not be sent.</param>
    public SwingEventBroadcaster(
        IHubContext<SwingRecorderHub> hubContext,
        ILogger<SwingEventBroadcaster> logger
    )
    {
        // The worker uses both from its first moment on, so set them before it starts.
        _hubContext = hubContext;
        _logger = logger;
        _worker = Task.Run(() => SendAsync(instance: this));
    }
    #endregion

    #region *** Methods      ***
    /// <inheritdoc />
    public void Add(SwingEventModel recordingEvent)
    {
        // Use the shared envelope, so clients treat every recorder the same way.
        _queue.Writer.TryWrite(() => _hubContext.Clients.All.SendAsync(
            method: ClientMethod,
            arg1: new { Value = recordingEvent }
        ));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Send what is still queued, and then end the worker.
        _queue.Writer.TryComplete();
        await _worker.ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        // The marker is reached when everything before it was sent.
        var marker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var isQueued = _queue.Writer.TryWrite(() =>
        {
            marker.TrySetResult();

            return Task.CompletedTask;
        });

        // A closed queue belongs to a host that is ending.
        if (!isQueued)
        {
            return false;
        }

        // Tell the caller about a slow client instead of holding the stop.
        try
        {
            await marker.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    // Does the queued work one by one. A failure costs one event and never the ones after it.
    private static async Task SendAsync(SwingEventBroadcaster instance)
    {
        await foreach (var work in instance._queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                await work().ConfigureAwait(false);
            }
            catch (Exception e)
            {
                instance._logger.LogError(e, "A recorded Swing event was not sent.");
            }
        }
    }
    #endregion
}
