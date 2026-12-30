using System;
using System.Threading;
using System.Threading.Tasks;

using G4.Recorders.Swing.Domain.Models;

namespace G4.Recorders.Swing.Domain.Middlewares;

/// <summary>
/// Sends the recorded events to every connected client, in the order the user caused them.
/// </summary>
public interface ISwingEventBroadcaster : IAsyncDisposable
{
    #region *** Methods      ***
    /// <summary>
    /// Queues an event and returns at once, so the thread that reads from the application never waits for a client.
    /// </summary>
    /// <param name="recordingEvent">The event.</param>
    void Add(SwingEventModel recordingEvent);

    /// <summary>
    /// Waits until every event that was queued before this call is sent.
    /// </summary>
    /// <param name="timeout">The longest wait.</param>
    /// <param name="cancellationToken">Stops the wait. The events are still sent.</param>
    /// <returns><c>true</c> when all of them were sent in time.</returns>
    Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken);
    #endregion
}
