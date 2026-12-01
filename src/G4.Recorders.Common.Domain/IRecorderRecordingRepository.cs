using G4.Recorders.Common.Domain.Models;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Represents the recording side of the recorder contract: start a recording, read its status, stop it and take
    /// the raw events.
    /// </summary>
    /// <remarks>
    /// A recorder captures one target surface, so at most one recording is open at a time. A recorder-side recording
    /// returns the events as broadcast; building a flow from them stays with the Hub. An unknown identifier is an
    /// ordinary outcome, reported as null, never as an exception.
    /// </remarks>
    public interface IRecorderRecordingRepository
    {
        #region *** Methods      ***
        /// <summary>
        /// Reads the status of a recording.
        /// </summary>
        /// <param name="id">The identifier start returned.</param>
        /// <returns>
        /// The recording without its events while open and with them once stopped; null for an unknown identifier.
        /// </returns>
        RecorderRecordingModel GetStatus(string id);

        /// <summary>
        /// Starts a recording.
        /// </summary>
        /// <param name="settings">Optional values for this recording; null keeps the recorder's configuration.</param>
        /// <param name="cancellationToken">Stops the start and releases what it opened.</param>
        /// <returns>The open recording, with the identifier status and stop take.</returns>
        /// <exception cref="InvalidOperationException">Thrown when a recording is already open.</exception>
        Task<RecorderRecordingModel> StartAsync(RecorderRecordingSettingsModel settings, CancellationToken cancellationToken);

        /// <summary>
        /// Stops a recording and returns its events.
        /// </summary>
        /// <remarks>
        /// Waits for the recorder to deliver the events it captured before the stop. Stopping a stopped recording
        /// returns the same result again.
        /// </remarks>
        /// <param name="id">The identifier start returned.</param>
        /// <returns>The stopped recording with its events; null for an unknown identifier.</returns>
        Task<RecorderRecordingModel> StopAsync(string id);
        #endregion
    }
}
