using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace G4.Recorders.Common.Domain.Models
{
    /// <summary>
    /// Describes one recording a recorder runs on its own: its state, how much it captured, and, once stopped, the
    /// raw events.
    /// </summary>
    /// <remarks>
    /// A recorder-side recording returns events exactly as the recorder broadcasts them. Turning events into a flow
    /// is the Hub's work, so this model never carries a flow. Events are present only on a stopped recording.
    /// </remarks>
    public class RecorderRecordingModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the number of events captured so far, or in total once the recording stopped.
        /// </summary>
        public int EventCount { get; set; }

        /// <summary>
        /// Gets or sets the captured events in arrival order, as the recorder broadcast them.
        /// </summary>
        /// <remarks>Null while the recording is open, so a status poll stays small.</remarks>
        public IReadOnlyList<JsonObject> Events { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the recorder confirmed that its capture queue drained before stop.
        /// </summary>
        /// <remarks>
        /// Null while the recording is open. <c>false</c> on a stopped recording means the last events may be missing.
        /// </remarks>
        public bool? Flushed { get; set; }

        /// <summary>
        /// Gets or sets the recording identifier, returned by start and passed to status and stop.
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// Gets or sets the UTC time the recording started.
        /// </summary>
        public DateTime StartedAt { get; set; }

        /// <summary>
        /// Gets or sets the recording state, one of the <see cref="RecorderRecordingStates"/> values.
        /// </summary>
        public string State { get; set; }

        /// <summary>
        /// Gets or sets the UTC time the recording stopped.
        /// </summary>
        /// <remarks>Null while the recording is open.</remarks>
        public DateTime? StoppedAt { get; set; }
        #endregion
    }

    /// <summary>
    /// Carries what a client may send when it starts a recording on a recorder.
    /// </summary>
    /// <remarks>
    /// Every member is optional. The same body is accepted by the Hub's recorder leg, which reads the members a
    /// recorder ignores, so a client sends one shape to either.
    /// </remarks>
    public class RecorderRecordingSettingsModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the recorder options to apply for this recording, in the recorder's own options shape.
        /// </summary>
        /// <remarks>
        /// Null keeps the recorder's configured options. A recorder without runtime options ignores the value.
        /// </remarks>
        public JsonElement? Options { get; set; }
        #endregion
    }

    /// <summary>
    /// Names the states of a recorder-side recording.
    /// </summary>
    public static class RecorderRecordingStates
    {
        #region *** Constants    ***
        /// <summary>
        /// The recording is open and capturing events.
        /// </summary>
        public const string Recording = "recording";

        /// <summary>
        /// The recording is closed; its events are final.
        /// </summary>
        public const string Stopped = "stopped";
        #endregion
    }
}
