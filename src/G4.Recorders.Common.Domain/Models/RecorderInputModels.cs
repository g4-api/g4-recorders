using System.Collections.Generic;

namespace G4.Recorders.Common.Domain.Models
{
    /// <summary>
    /// Reports the outcome of one input action the recorder performed on its target surface.
    /// </summary>
    /// <remarks>
    /// The recorder injects real pointer and keyboard input, so its own capture sees the action like any user
    /// input. The outcome says whether that capture caught up before the call returned, which is what lets a
    /// caller take the next screenshot or stop a recording without losing the action.
    /// </remarks>
    public class RecorderInputResultModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the name of the action that was performed, one of the <see cref="RecorderInputActions"/> values.
        /// </summary>
        public string Action { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the recorder's capture queue drained after the action.
        /// </summary>
        /// <remarks>
        /// <c>false</c> means the action was performed but its events may still be on their way to listeners.
        /// </remarks>
        public bool Flushed { get; set; }

        /// <summary>
        /// Gets or sets where the pointer was left, in target-surface coordinates.
        /// </summary>
        /// <remarks>Null for keyboard actions, which do not move the pointer.</remarks>
        public RecorderPointModel Point { get; set; }
        #endregion
    }

    /// <summary>
    /// Carries one keyboard chord for the REST route: the keys to hold together.
    /// </summary>
    public class RecorderKeyboardKeysModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the key names of the chord, in press order, for example <c>Ctrl</c> then <c>A</c>.
        /// </summary>
        /// <remarks>The keys are pressed in this order and released in reverse.</remarks>
        public IReadOnlyList<string> Keys { get; set; } = [];
        #endregion
    }

    /// <summary>
    /// Carries the text to type for the REST route.
    /// </summary>
    public class RecorderKeyboardTextModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the text to type as key presses on the active keyboard layout.
        /// </summary>
        public string Text { get; set; }
        #endregion
    }

    /// <summary>
    /// Carries one pointer click: where, with which button, and how many presses.
    /// </summary>
    public class RecorderPointerClickModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the button, one of the <see cref="RecorderPointerButtons"/> values.
        /// </summary>
        /// <remarks>Null or blank selects the primary button.</remarks>
        public string Button { get; set; }

        /// <summary>
        /// Gets or sets the number of presses: 1 for a click, 2 for a double click.
        /// </summary>
        /// <remarks>Zero, the value of an omitted argument, selects 1.</remarks>
        public int Count { get; set; }

        /// <summary>
        /// Gets or sets the horizontal target-surface coordinate to click.
        /// </summary>
        public int X { get; set; }

        /// <summary>
        /// Gets or sets the vertical target-surface coordinate to click.
        /// </summary>
        public int Y { get; set; }
        #endregion
    }

    /// <summary>
    /// Names the input actions a recorder can perform, as reported in <see cref="RecorderInputResultModel.Action"/>.
    /// </summary>
    public static class RecorderInputActions
    {
        #region *** Constants    ***
        /// <summary>
        /// A pointer click: one or two presses of one button at a point.
        /// </summary>
        public const string PointerClick = "pointerClick";

        /// <summary>
        /// A pointer drag: a left-button press at one point, released at another.
        /// </summary>
        public const string PointerDrag = "pointerDrag";

        /// <summary>
        /// A wheel scroll at a point.
        /// </summary>
        public const string PointerScroll = "pointerScroll";

        /// <summary>
        /// One keyboard chord.
        /// </summary>
        public const string KeyboardKeys = "keyboardKeys";

        /// <summary>
        /// Text typed as key presses.
        /// </summary>
        public const string KeyboardText = "keyboardText";
        #endregion
    }

    /// <summary>
    /// Names the pointer buttons a click accepts.
    /// </summary>
    public static class RecorderPointerButtons
    {
        #region *** Constants    ***
        /// <summary>
        /// The primary button; the default when a click names none.
        /// </summary>
        public const string Left = "left";

        /// <summary>
        /// The wheel button.
        /// </summary>
        public const string Middle = "middle";

        /// <summary>
        /// The secondary button, which opens context menus.
        /// </summary>
        public const string Right = "right";
        #endregion
    }
}
