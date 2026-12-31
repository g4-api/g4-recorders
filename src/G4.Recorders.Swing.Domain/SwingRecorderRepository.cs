using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Swing.Domain.Middlewares;
using G4.Recorders.Swing.Domain.Models;

using Microsoft.Extensions.Logging;

using Swing.DriverServer.Domain;
using Swing.DriverServer.Models;

namespace G4.Recorders.Swing.Domain;

/// <summary>
/// Default <see cref="ISwingRecorderRepository"/>, on top of the sessions of the Swing driver.
/// </summary>
/// <remarks>
/// The recorder finds, starts and ends applications exactly as the driver does, so a flow replays with the same
/// options it was recorded with.
/// </remarks>
/// <param name="host">Finds the running applications.</param>
/// <param name="sessions">Starts applications, attaches to them and ends them.</param>
/// <param name="broadcaster">Sends the events to the clients.</param>
/// <param name="logger">Reports an application that did not end in the regular way.</param>
public sealed class SwingRecorderRepository(
    ISwingApplicationHost host,
    SessionsRepository sessions,
    ISwingEventBroadcaster broadcaster,
    ILogger<SwingRecorderRepository> logger
) : ISwingRecorderRepository
{
    #region *** Constants    ***
    // Limits a call into the application, so a busy one cannot hold a client.
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(5);
    #endregion

    #region *** Fields       ***
    // Sends the events to the clients.
    private readonly ISwingEventBroadcaster _broadcaster = broadcaster;

    // Lets one start or stop run at a time, so two clients cannot record two applications.
    private readonly SemaphoreSlim _gate = new(initialCount: 1, maxCount: 1);

    // Finds the running applications.
    private readonly ISwingApplicationHost _host = host;

    // Reports an application that did not end in the regular way.
    private readonly ILogger<SwingRecorderRepository> _logger = logger;

    // Starts applications, attaches to them and ends them.
    private readonly SessionsRepository _sessions = sessions;

    // The running recording, or null.
    private volatile Recording _recording;
    #endregion

    #region *** Methods      ***
    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // End an application of the recorder together with the host.
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            await CloseAsync(instance: this).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> FlushAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        // An application that ended has sent everything it had, so only the queue is left.
        var isDelivered = true;

        // Ask a running one for the step that still waits, such as the text of an open field.
        if (_recording is { IsActive: true } recording)
        {
            var options = new SetRecordingOptions
            {
                Agent = recording.Agent,
                CancellationToken = cancellationToken,
                IsEnabled = true,
                Timeout = timeout
            };
            isDelivered = await SetRecordingAsync(instance: this, options).ConfigureAwait(false);
        }

        // The queue also holds the step from above, so wait for it last.
        var isSent = await _broadcaster.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);

        return isDelivered && isSent;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<SwingApplicationModel>> GetApplicationsAsync(CancellationToken cancellationToken)
    {
        return _host.GetApplicationsAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<SwingChainModel> GetElementChainAsync(
        RecorderPeekRequestModel request,
        CancellationToken cancellationToken
    )
    {
        // Require the normalized request, because it decides which control is meant.
        ArgumentNullException.ThrowIfNull(argument: request);

        // Only the recorded application has an agent that can answer.
        if (_recording is not { IsActive: true } recording)
        {
            const string message = "No Swing application is recorded. Start a recording first.";
            throw new InvalidOperationException(message);
        }

        // Without a place and without the focus, the agent takes the control under the mouse.
        object parameters = request.Mode switch
        {
            RecorderPeekMode.Focused => new { focused = true },
            RecorderPeekMode.Coordinates => new
            {
                x = request.X,
                y = request.Y
            },
            _ => null
        };
        var step = await recording.Agent.InvokeAsync<SwingStepModel>(
            SwingAgentMethods.Describe,
            parameters,
            CommandTimeout,
            cancellationToken
        ).ConfigureAwait(false);

        return SwingEventFactory.NewChain(step, recording.Agent.ProcessId);
    }

    /// <inheritdoc />
    public RecorderScreenshotModel GetScreenshot(bool metricsOnly)
    {
        throw NewNotImplementedException(nameof(GetScreenshot));
    }

    /// <inheritdoc />
    public RecorderPointModel MovePointer(int x, int y)
    {
        throw NewNotImplementedException(nameof(MovePointer));
    }

    /// <inheritdoc />
    public void RemoveOwner(string connectionId)
    {
        // The client can come back after a short break, so the recording goes on until somebody needs the recorder.
        if (_recording is { } recording && recording.ConnectionId == connectionId)
        {
            recording.IsAbandoned = true;
        }
    }

    /// <inheritdoc />
    public RecorderWindowFocusModel SetWindowFocus(string windowTitle, string processName)
    {
        throw NewNotImplementedException(nameof(SetWindowFocus));
    }

    /// <inheritdoc />
    public async Task<int> StartAsync(
        NewSessionModel driverParameters,
        string connectionId,
        CancellationToken cancellationToken
    )
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            // Never take a recording away from a client that still uses it.
            if (_recording is { IsActive: true, IsAbandoned: false } current)
            {
                var message = $"Process {current.Agent.ProcessId} is already recorded. Stop that recording first.";
                throw new InvalidOperationException(message);
            }

            // Leave an application whose client is gone, or that ended by itself.
            await CloseAsync(instance: this).ConfigureAwait(false);

            // The session waits for the first window, so the user can start as soon as this call returns.
            var session = await _sessions.NewSessionAsync(
                driverParameters,
                cancellationToken
            ).ConfigureAwait(false);
            var recording = new Recording(session, connectionId);

            // Listen before the agent starts, so the first step is not lost.
            recording.Agent.StepRecorded += OnStepRecorded;
            _recording = recording;

            // Leave nothing behind when the agent refuses.
            try
            {
                await recording.Agent.InvokeAsync<object>(
                    SwingAgentMethods.Record,
                    new { enabled = true },
                    CommandTimeout,
                    cancellationToken
                ).ConfigureAwait(false);
            }
            catch
            {
                await CloseAsync(instance: this).ConfigureAwait(false);
                throw;
            }

            return recording.Agent.ProcessId;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> StopAsync(int processId)
    {
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            // Ignore another process, so a late stop cannot end the recording of the next client.
            if (_recording?.Agent.ProcessId != processId)
            {
                return false;
            }

            await CloseAsync(instance: this).ConfigureAwait(false);

            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    // Ends the recording if there is one. The caller holds the gate.
    private static async Task CloseAsync(SwingRecorderRepository instance)
    {
        if (instance._recording is not { } recording)
        {
            return;
        }

        // Get the last step, such as the text of a field that the user has not left.
        if (recording.IsActive)
        {
            var options = new SetRecordingOptions
            {
                Agent = recording.Agent,
                CancellationToken = CancellationToken.None,
                IsEnabled = false,
                Timeout = CommandTimeout
            };
            await SetRecordingAsync(instance, options).ConfigureAwait(false);
        }

        // Send it before the caller hears that the recording ended.
        await instance._broadcaster.WaitAsync(
            CommandTimeout,
            CancellationToken.None
        ).ConfigureAwait(false);

        // Forget the recording before its application ends, so a late step cannot reach the next client.
        recording.Agent.StepRecorded -= instance.OnStepRecorded;
        instance._recording = null;

        // End an application of the recorder, and only leave any other.
        try
        {
            await instance._sessions.RemoveSessionAsync(recording.Session.Id).ConfigureAwait(false);
        }
        catch (SwingDriverException e)
        {
            instance._logger.LogWarning(
                e,
                "The recorded Swing application did not end in the regular way."
            );
        }
    }

    // Names what is missing in the words of the other recorders.
    private static NotImplementedException NewNotImplementedException(string name)
    {
        return new NotImplementedException($"{name} is not implemented for the Swing recorder surface yet.");
    }

    // Starts or ends the recording inside the application. Both deliver the step that still waits.
    private static async Task<bool> SetRecordingAsync(
        SwingRecorderRepository instance,
        SetRecordingOptions options
    )
    {
        // The agent answers only after it sent the waiting step, so a good answer means nothing is missing.
        try
        {
            await options.Agent.InvokeAsync<object>(
                SwingAgentMethods.Record,
                new { enabled = options.IsEnabled },
                options.Timeout,
                options.CancellationToken
            ).ConfigureAwait(false);

            return true;
        }
        catch (SwingDriverException e)
        {
            // The user can close the application at any time, and what it sent before is still good.
            instance._logger.LogWarning(
                e,
                "The recorded Swing application did not deliver its last step."
            );

            return false;
        }
    }

    // Passes a step on. Runs on the thread that reads from the application, so it only queues.
    private void OnStepRecorded(object sender, SwingStepEventArgs eventArguments)
    {
        var processId = ((ISwingAgent)sender).ProcessId;
        _broadcaster.Add(SwingEventFactory.NewEvent(eventArguments.Step, processId));
    }
    #endregion

    #region *** Nested Types ***
    // The recorded application and the client that asked for it.
    private sealed class Recording(SwingSession session, string connectionId)
    {
        // The agent inside the application.
        internal ISwingAgent Agent => Session.Application.Agent;

        // The connection of the client, or null for a client without one.
        internal string ConnectionId { get; } = connectionId;

        // Tells whether the client went away without a stop.
        internal bool IsAbandoned { get; set; }

        // Tells whether the application still runs.
        internal bool IsActive => Agent.IsConnected;

        // The session that holds the application.
        internal SwingSession Session { get; } = session;
    }

    // Holds what the call that starts or ends the recording inside the application needs.
    private sealed class SetRecordingOptions
    {
        // The agent inside the application.
        internal ISwingAgent Agent { get; init; }

        // Stops the wait.
        internal CancellationToken CancellationToken { get; init; }

        // Tells whether the agent goes on recording after the call.
        internal bool IsEnabled { get; init; }

        // The longest wait for the answer.
        internal TimeSpan Timeout { get; init; }
    }
    #endregion
}
