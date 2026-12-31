using System;
using System.Threading.Tasks;

using G4.Recorders.Common.Domain.Models;

using Microsoft.AspNetCore.SignalR;

using Swing.DriverServer.Domain;
using Swing.DriverServer.Models;

namespace G4.Recorders.Swing.Domain.Hubs;

/// <summary>
/// SignalR hub of the Swing recorder, served at <c>/hub/v4/g4/peek</c> like every G4 recorder.
/// </summary>
/// <remarks>
/// Clients, such as the G4 Hub, start and stop recordings, flush before the stop, peek, and receive
/// <c>ReceiveRecordingEvent</c>. The method names are those of the Chromium and Android recorders.
/// </remarks>
/// <param name="repository">Records the application.</param>
public sealed class SwingRecorderHub(ISwingRecorderRepository repository) : Hub
{
    #region *** Constants    ***
    // Longest wait for the last events, the same as on the UIA, SAP and Android recorders.
    private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(3);
    #endregion

    #region *** Fields       ***
    // Records the application.
    private readonly ISwingRecorderRepository _repository = repository;
    #endregion

    #region *** Methods      ***
    /// <summary>
    /// Waits until everything the user did before this call was sent.
    /// </summary>
    /// <returns><c>true</c> when all events were sent in time.</returns>
    [HubMethodName(name: nameof(FlushRecorder))]
    public Task<bool> FlushRecorder()
    {
        // Bound the wait by the connection of the caller, so a client that leaves releases it.
        return _repository.FlushAsync(FlushTimeout, Context.ConnectionAborted);
    }

    /// <summary>
    /// Answers the caller, so it can test its own connection.
    /// </summary>
    /// <returns>A task that completes after the answer is sent.</returns>
    [HubMethodName(name: nameof(SendHeartbeat))]
    public Task SendHeartbeat()
    {
        return Clients.Caller.SendAsync(
            method: "ReceiveHeartbeat",
            arg1: new { Value = "Heartbeat received - connection is alive" }
        );
    }

    /// <summary>
    /// Describes the control with the focus.
    /// </summary>
    /// <returns>A task that completes after the chain is sent to the caller as <c>ReceivePeek</c>.</returns>
    [HubMethodName(name: $"{nameof(SendPeek)}Focused")]
    public Task SendPeek()
    {
        return SendPeekAsync(
            instance: this,
            RecorderPeekRequestResolver.Resolve(x: null, y: null, focused: true)
        );
    }

    /// <summary>
    /// Describes the control at a place of the screen.
    /// </summary>
    /// <param name="point">The place, in the coordinates of Java.</param>
    /// <returns>A task that completes after the chain is sent to the caller as <c>ReceivePeek</c>.</returns>
    [HubMethodName(name: $"{nameof(SendPeek)}At")]
    public Task SendPeek(RecorderPointModel point)
    {
        // Require the place, because without it the call has another meaning.
        ArgumentNullException.ThrowIfNull(argument: point);

        return SendPeekAsync(
            instance: this,
            RecorderPeekRequestResolver.Resolve(point.XPos, point.YPos, focused: false)
        );
    }

    /// <summary>
    /// Describes the control under the mouse.
    /// </summary>
    /// <returns>A task that completes after the chain is sent to the caller as <c>ReceivePeek</c>.</returns>
    [HubMethodName(name: $"{nameof(SendPeek)}Current")]
    public Task SendPeekCurrent()
    {
        return SendPeekAsync(
            instance: this,
            RecorderPeekRequestResolver.Resolve(x: null, y: null, focused: false)
        );
    }

    /// <summary>
    /// Starts an application or attaches to a running one, and records it.
    /// </summary>
    /// <param name="driverParameters">The parameters of the Swing driver, with <c>swing:options</c>.</param>
    /// <returns>The process of the application, which <see cref="StopRecorder"/> takes.</returns>
    /// <exception cref="HubException">The options are wrong, or the application is not available.</exception>
    [HubMethodName(name: nameof(StartRecorder))]
    public async Task<int> StartRecorder(NewSessionModel driverParameters)
    {
        // Send the reason as a hub error, so the client can show it.
        try
        {
            return await _repository.StartAsync(
                driverParameters,
                Context.ConnectionId,
                Context.ConnectionAborted
            ).ConfigureAwait(false);
        }
        catch (Exception e) when (e is InvalidOperationException or SwingDriverException)
        {
            throw new HubException(e.Message);
        }
    }

    /// <summary>
    /// Ends the recording. An application that the recorder started ends too.
    /// </summary>
    /// <param name="processId">The process that <see cref="StartRecorder"/> returned.</param>
    /// <returns><c>true</c> when this process was recorded.</returns>
    [HubMethodName(name: nameof(StopRecorder))]
    public Task<bool> StopRecorder(int processId)
    {
        return _repository.StopAsync(processId);
    }

    /// <inheritdoc />
    public override async Task OnDisconnectedAsync(Exception exception)
    {
        // Let the next client record, also when this one never stopped its recording.
        _repository.RemoveOwner(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception).ConfigureAwait(false);
    }

    // Describes a control and sends the chain to the calling client only.
    private static async Task SendPeekAsync(
        SwingRecorderHub instance,
        RecorderPeekRequestModel request
    )
    {
        // Ask the application and answer only the caller, because other clients did not ask for this control.
        try
        {
            var cancellationToken = instance.Context.ConnectionAborted;
            var chain = await instance._repository.GetElementChainAsync(
                request,
                cancellationToken
            ).ConfigureAwait(false);
            await instance.Clients.Caller.SendAsync(
                method: "ReceivePeek",
                arg1: new { Value = chain },
                cancellationToken
            ).ConfigureAwait(false);
        }
        catch (Exception e) when (e is InvalidOperationException or SwingDriverException)
        {
            // Send the reason, because the client shows it to the user.
            throw new HubException(e.Message);
        }
    }
    #endregion
}
