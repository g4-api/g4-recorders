using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Swing.Domain.Models;

using Swing.DriverServer.Domain;
using Swing.DriverServer.Models;

namespace G4.Recorders.Swing.Domain;

/// <summary>
/// Records one Swing application at a time, with all windows of its process.
/// </summary>
public interface ISwingRecorderRepository : IRecorderPrimitivesRepository, IAsyncDisposable
{
    #region *** Methods      ***
    /// <summary>
    /// Delivers everything the user did until now, also the text of a field that the user has not left yet.
    /// </summary>
    /// <param name="timeout">The longest wait.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns><c>true</c> when all events were sent in time, or when nothing is recorded.</returns>
    Task<bool> FlushAsync(TimeSpan timeout, CancellationToken cancellationToken);

    /// <summary>
    /// Lists the running Java applications with windows, so a person can choose the one to record.
    /// </summary>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>The applications.</returns>
    Task<IReadOnlyList<SwingApplicationModel>> GetApplicationsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Describes a control of the recorded application.
    /// </summary>
    /// <param name="request">The place, the focus, or the mouse.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The chain, which is empty beside all windows of the application.</returns>
    /// <exception cref="InvalidOperationException">No application is recorded.</exception>
    /// <exception cref="SwingDriverException">The application does not answer.</exception>
    Task<SwingChainModel> GetElementChainAsync(
        RecorderPeekRequestModel request,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Notes that a client is gone. The recording it started goes on, and the next start may replace it.
    /// </summary>
    /// <param name="connectionId">The connection of the client.</param>
    void RemoveOwner(string connectionId);

    /// <summary>
    /// Starts an application or attaches to a running one, and records it.
    /// </summary>
    /// <param name="driverParameters">The parameters of the Swing driver, with <c>swing:options</c>.</param>
    /// <param name="connectionId">The connection of the client, or null for a client without one.</param>
    /// <param name="cancellationToken">Stops the start.</param>
    /// <returns>The process of the application, which <see cref="StopAsync"/> takes.</returns>
    /// <exception cref="InvalidOperationException">Another recording is running.</exception>
    /// <exception cref="SwingDriverException">The options are wrong or the application is not available.</exception>
    Task<int> StartAsync(
        NewSessionModel driverParameters,
        string connectionId,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Ends the recording. An application that the recorder started ends too, and any other goes on.
    /// </summary>
    /// <param name="processId">The process that <see cref="StartAsync"/> returned.</param>
    /// <returns><c>true</c> when this process was recorded.</returns>
    Task<bool> StopAsync(int processId);
    #endregion
}
