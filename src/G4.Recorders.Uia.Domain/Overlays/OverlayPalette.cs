using System.Drawing;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// The colors the recorder overlay paints its chip and builder with.
    /// </summary>
    /// <remarks>
    /// <see cref="OverlayTheme"/> creates the palettes: the G4 palette mirrors the G4 designer theme, and the High
    /// Contrast palette maps every role to a Windows system color, so a user who needs High Contrast keeps it in the
    /// overlay. The windows read a palette each time they open, which lets a High Contrast switch take effect on the
    /// next chip or builder without a restart. Every caption uses <see cref="Text"/>, so the overlay shows one text
    /// color; only a disabled caption and a caption on an accent fill differ.
    /// </remarks>
    internal sealed class OverlayPalette
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets the accent color: borders on hover and focus, and the primary button fill.
        /// </summary>
        internal Color Accent { get; init; }

        /// <summary>
        /// Gets the text color drawn on an accent fill, such as the primary button caption.
        /// </summary>
        internal Color AccentText { get; init; }

        /// <summary>
        /// Gets the window background.
        /// </summary>
        internal Color Background { get; init; }

        /// <summary>
        /// Gets the border color of inputs, buttons, chip parts and dividers at rest.
        /// </summary>
        internal Color Border { get; init; }

        /// <summary>
        /// Gets the softer border color the inputs, buttons, chip parts and switch parts use at rest.
        /// </summary>
        /// <remarks>
        /// The accent replaces it on hover and focus. High Contrast uses the regular border color instead.
        /// </remarks>
        internal Color BorderSoft { get; init; }

        /// <summary>
        /// Gets the text color of a live check that fails.
        /// </summary>
        internal Color Fails { get; init; }

        /// <summary>
        /// Gets the background of the builder title bar.
        /// </summary>
        internal Color Header { get; init; }

        /// <summary>
        /// Gets the background of the list row or step button under the pointer, or of the keyboard selection.
        /// </summary>
        internal Color HighlightBackground { get; init; }

        /// <summary>
        /// Gets the text color of the list row or step button under the pointer, or of the keyboard selection.
        /// </summary>
        internal Color HighlightText { get; init; }

        /// <summary>
        /// Gets a value indicating whether the palette follows the Windows High Contrast colors.
        /// </summary>
        /// <remarks>
        /// A High Contrast palette leaves the frame color to the configuration and gives the builder a visible border.
        /// </remarks>
        internal bool IsHighContrast { get; init; }

        /// <summary>
        /// Gets the color of disabled captions and arrows.
        /// </summary>
        internal Color MutedText { get; init; }

        /// <summary>
        /// Gets the text color of a live check that passes.
        /// </summary>
        internal Color Passes { get; init; }

        /// <summary>
        /// Gets the background of selected text in a text box.
        /// </summary>
        /// <remarks>
        /// Windows draws a selection in the system highlight colors, whatever the text box colors are, so the overlay
        /// text boxes paint their selection again in this color and <see cref="SelectionText"/>.
        /// </remarks>
        internal Color SelectionBackground { get; init; }

        /// <summary>
        /// Gets the color of selected text in a text box, drawn on <see cref="SelectionBackground"/>.
        /// </summary>
        internal Color SelectionText { get; init; }

        /// <summary>
        /// Gets the background of inputs, buttons and the chip.
        /// </summary>
        internal Color Surface { get; init; }

        /// <summary>
        /// Gets the color of every caption, label, typed value and glyph.
        /// </summary>
        internal Color Text { get; init; }
        #endregion
    }
}
