namespace G4.Recorders.Common.Domain.Models
{
    /// <summary>
    /// Names the element a recorder frames and offers assertions for.
    /// </summary>
    /// <remarks>
    /// The values are the exact strings accepted in the recorder configuration file and in the runtime options a
    /// client sends. Comparison is case-insensitive; an unknown value falls back to <see cref="Hover"/>.
    /// </remarks>
    public static class RecorderTargetModes
    {
        #region *** Constants    ***
        /// <summary>
        /// Targets the element under the pointer.
        /// </summary>
        public const string Hover = "Hover";

        /// <summary>
        /// Targets the element that has keyboard focus.
        /// </summary>
        public const string Focused = "Focused";

        /// <summary>
        /// Targets whichever element changed last: the element under the pointer while the pointer moves, and the
        /// focused element after a focus change.
        /// </summary>
        public const string Both = "Both";
        #endregion
    }

    /// <summary>
    /// The recorder overlay configuration: which element is targeted, how its frame looks, which assertions the
    /// builder offers, and whether the builder also records waits.
    /// </summary>
    /// <remarks>
    /// The recorder reads this model from the <c>G4</c> section of its configuration tree, which includes the
    /// dedicated <c>assertions.json</c> file. A connected client may override part of it at runtime; the override lasts
    /// until the last client disconnects. The model is neutral: the recorder never reads assertion vocabulary from a
    /// client, so any client can consume the events it produces.
    /// </remarks>
    public class RecorderOverlaySettingsModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the assertion builder settings.
        /// </summary>
        public RecorderAssertionSettingsModel Assertions { get; set; } = new();

        /// <summary>
        /// Gets or sets the frame drawn around the targeted element.
        /// </summary>
        public RecorderFrameSettingsModel Frame { get; set; } = new();

        /// <summary>
        /// Gets or sets the targeted element, one of the <see cref="RecorderTargetModes"/> values.
        /// </summary>
        public string Target { get; set; } = RecorderTargetModes.Hover;

        /// <summary>
        /// Gets or sets the wait settings.
        /// </summary>
        /// <remarks>
        /// Waits use the condition and operator vocabulary of <see cref="Assertions"/> and the same chip delay.
        /// </remarks>
        public RecorderWaitSettingsModel Waits { get; set; } = new();
        #endregion
    }

    /// <summary>
    /// The frame the recorder draws around the targeted element while a client is connected.
    /// </summary>
    public class RecorderFrameSettingsModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the frame color as an HTML color, for example <c>#00B4FF</c>.
        /// </summary>
        /// <remarks>
        /// An unreadable color falls back to the default color, so a typo never hides the frame. The default is the G4
        /// theme accent (electric blue); the chip outlines and labels its parts in the same color.
        /// </remarks>
        public string Color { get; set; } = "#00B4FF";

        /// <summary>
        /// Gets or sets a value indicating whether the frame is drawn.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the overlay windows are hidden from screen capture.
        /// </summary>
        /// <remarks>
        /// When true, screenshots and screen recordings never show the frame, the chip or the builder. Turn it off
        /// to show the overlays in a video.
        /// </remarks>
        public bool ExcludeFromCapture { get; set; } = true;

        /// <summary>
        /// Gets or sets the frame thickness in physical pixels.
        /// </summary>
        public int Thickness { get; set; } = 2;
        #endregion
    }

    /// <summary>
    /// The assertion builder settings: whether it is offered, how long the pointer rests before the chip appears,
    /// and the conditions and operators the user can pick.
    /// </summary>
    public class RecorderAssertionSettingsModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the conditions the builder offers, in display order.
        /// </summary>
        /// <remarks>
        /// An empty list turns the assertion builder off, because there is nothing to assert.
        /// </remarks>
        public RecorderAssertionConditionModel[] Conditions { get; set; } = [];

        /// <summary>
        /// Gets or sets a value indicating whether the assertion chip is offered.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Gets or sets the event name an assertion is broadcast with.
        /// </summary>
        public string EventName { get; set; } = "Assert";

        /// <summary>
        /// Gets or sets the operators the builder offers, in display order.
        /// </summary>
        public RecorderAssertionOperatorModel[] Operators { get; set; } = [];

        /// <summary>
        /// Gets or sets how long, in milliseconds, the same element stays targeted with no input before the chip
        /// appears.
        /// </summary>
        public int WaitMilliseconds { get; set; } = 1500;
        #endregion
    }

    /// <summary>
    /// One assertion operator the builder offers.
    /// </summary>
    public class RecorderAssertionOperatorModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the text the builder shows for the operator.
        /// </summary>
        public string Label { get; set; }

        /// <summary>
        /// Gets or sets the operator sent on the wire, unchanged.
        /// </summary>
        public string Value { get; set; }
        #endregion
    }

    /// <summary>
    /// One assertion condition the builder offers.
    /// </summary>
    public class RecorderAssertionConditionModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the text the builder shows for the condition.
        /// </summary>
        public string Label { get; set; }

        /// <summary>
        /// Gets or sets the operator values this condition accepts.
        /// </summary>
        /// <remarks>
        /// Null means every configured operator. An empty list means the condition takes no operator, as an
        /// existence check does.
        /// </remarks>
        public string[] Operators { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the user names an element attribute for this condition.
        /// </summary>
        public bool RequiresAttribute { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the condition takes an expected value.
        /// </summary>
        public bool RequiresExpected { get; set; } = true;

        /// <summary>
        /// Gets or sets the element property that supplies the live value and the Expected prefill.
        /// </summary>
        /// <remarks>
        /// Null or empty means no live value is read. A condition that requires an attribute reads the attribute the
        /// user names instead.
        /// </remarks>
        public string Source { get; set; }

        /// <summary>
        /// Gets or sets the condition sent on the wire, unchanged.
        /// </summary>
        public string Value { get; set; }
        #endregion
    }

    /// <summary>
    /// The wait settings: whether the builder records waits, the event name a wait is broadcast with, and the timeout
    /// the builder suggests.
    /// </summary>
    /// <remarks>
    /// A wait holds replay until its condition is met or its timeout ends. It uses the assertion vocabulary, so a
    /// recorder without assertion conditions offers no waits either. The timeout has no upper limit, because some
    /// applications take many minutes to finish a step.
    /// </remarks>
    public class RecorderWaitSettingsModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets a value indicating whether the wait chip is offered.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Gets or sets the event name a wait is broadcast with.
        /// </summary>
        public string EventName { get; set; } = "WaitFlow";

        /// <summary>
        /// Gets or sets the timeout, in milliseconds, the builder suggests for a new wait.
        /// </summary>
        /// <remarks>
        /// The user can change the timeout of each wait in the builder. The value is always greater than zero.
        /// </remarks>
        public int TimeoutMilliseconds { get; set; } = 10000;
        #endregion
    }

    /// <summary>
    /// The overlay options a connected client may override at runtime, and the options in effect when read back.
    /// </summary>
    /// <remarks>
    /// Every field is optional: a missing field keeps the value from the recorder configuration file. Each request
    /// replaces the previous override as a whole. The override is process-wide and is dropped when the last client
    /// disconnects, so the next session starts from the file again.
    /// </remarks>
    public class RecorderOptionsModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the assertion options, or null to keep the file values.
        /// </summary>
        public RecorderAssertionOptionsModel Assertions { get; set; }

        /// <summary>
        /// Gets or sets the frame options, or null to keep the file values.
        /// </summary>
        public RecorderFrameOptionsModel Frame { get; set; }

        /// <summary>
        /// Gets or sets the targeted element, one of the <see cref="RecorderTargetModes"/> values, or null to keep the
        /// file value.
        /// </summary>
        public string Target { get; set; }

        /// <summary>
        /// Gets or sets the wait options, or null to keep the file values.
        /// </summary>
        public RecorderWaitOptionsModel Waits { get; set; }
        #endregion
    }

    /// <summary>
    /// The frame options a client may override at runtime.
    /// </summary>
    public class RecorderFrameOptionsModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets a value indicating whether the frame is drawn, or null to keep the file value.
        /// </summary>
        public bool? Enabled { get; set; }
        #endregion
    }

    /// <summary>
    /// The assertion options a client may override at runtime.
    /// </summary>
    /// <remarks>
    /// The conditions and operators are not part of the override: the recorder configuration owns the vocabulary.
    /// </remarks>
    public class RecorderAssertionOptionsModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets a value indicating whether the assertion chip is offered, or null to keep the file value.
        /// </summary>
        /// <remarks>
        /// Turning assertions on has no effect when the configuration file lists no condition.
        /// </remarks>
        public bool? Enabled { get; set; }

        /// <summary>
        /// Gets or sets the dwell wait in milliseconds, or null to keep the file value.
        /// </summary>
        /// <remarks>
        /// The value is clamped to the same range as the file value.
        /// </remarks>
        public int? WaitMilliseconds { get; set; }
        #endregion
    }

    /// <summary>
    /// The wait options a client may override at runtime.
    /// </summary>
    /// <remarks>
    /// The event name is not part of the override: the recorder configuration owns it, as it owns the vocabulary.
    /// </remarks>
    public class RecorderWaitOptionsModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets a value indicating whether the wait chip is offered, or null to keep the file value.
        /// </summary>
        /// <remarks>
        /// Turning waits on has no effect when the configuration file lists no condition.
        /// </remarks>
        public bool? Enabled { get; set; }

        /// <summary>
        /// Gets or sets the timeout, in milliseconds, the builder suggests for a new wait, or null to keep the file
        /// value.
        /// </summary>
        /// <remarks>
        /// The value has no upper limit; a value of zero or less is rejected and changes nothing.
        /// </remarks>
        public int? TimeoutMilliseconds { get; set; }
        #endregion
    }

    /// <summary>
    /// The value of an assertion or wait event, as the recorder broadcasts it.
    /// </summary>
    /// <remarks>
    /// Every field is sent verbatim from the configuration and the user's input. A client maps the fields to its own
    /// vocabulary. Null fields are omitted on the wire, so an assertion carries no timeout.
    /// </remarks>
    public class RecorderAssertionValueModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the live value read when the builder opened.
        /// </summary>
        /// <remarks>
        /// Null for a password element, which never exposes its value, and when the condition has no source.
        /// </remarks>
        public string Actual { get; set; }

        /// <summary>
        /// Gets or sets the element attribute the condition reads, or null when the condition names none.
        /// </summary>
        public string Attribute { get; set; }

        /// <summary>
        /// Gets or sets the configured condition value.
        /// </summary>
        public string Condition { get; set; }

        /// <summary>
        /// Gets or sets the expected value, or null when the condition takes none.
        /// </summary>
        public string Expected { get; set; }

        /// <summary>
        /// Gets or sets the configured operator value, or null when the condition takes none.
        /// </summary>
        public string Operator { get; set; }

        /// <summary>
        /// Gets or sets how long, in milliseconds, a wait holds replay for its condition, or null for an assertion.
        /// </summary>
        public int? TimeoutMilliseconds { get; set; }
        #endregion
    }
}
