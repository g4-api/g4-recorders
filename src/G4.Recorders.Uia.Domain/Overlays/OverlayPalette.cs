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
    /// next chip or builder without a restart.
    /// </remarks>
    internal sealed class OverlayPalette
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets the accent color: borders on hover and focus, chip captions and the primary button fill.
        /// </summary>
        internal Color Accent { get; init; }

        /// <summary>
        /// Gets the text color drawn on an accent fill, such as the primary button caption and a hovered chip part.
        /// </summary>
        internal Color AccentText { get; init; }

        /// <summary>
        /// Gets the window background.
        /// </summary>
        internal Color Background { get; init; }

        /// <summary>
        /// Gets the border color of inputs, buttons and dividers at rest.
        /// </summary>
        internal Color Border { get; init; }

        /// <summary>
        /// Gets the text color of an input that has keyboard focus.
        /// </summary>
        internal Color FocusedText { get; init; }

        /// <summary>
        /// Gets the title bar color.
        /// </summary>
        internal Color Header { get; init; }

        /// <summary>
        /// Gets the background of the list row under the pointer or the keyboard selection.
        /// </summary>
        internal Color HighlightBackground { get; init; }

        /// <summary>
        /// Gets the text color of the list row under the pointer or the keyboard selection.
        /// </summary>
        internal Color HighlightText { get; init; }

        /// <summary>
        /// Gets a value indicating whether the palette follows the Windows High Contrast colors.
        /// </summary>
        /// <remarks>
        /// A High Contrast palette leaves the title bar and the frame color to Windows and the configuration.
        /// </remarks>
        internal bool IsHighContrast { get; init; }

        /// <summary>
        /// Gets the color of secondary text, such as the current value and disabled captions.
        /// </summary>
        internal Color MutedText { get; init; }

        /// <summary>
        /// Gets the background of inputs, buttons and the chip.
        /// </summary>
        internal Color Surface { get; init; }

        /// <summary>
        /// Gets the color of regular text.
        /// </summary>
        internal Color Text { get; init; }

        /// <summary>
        /// Gets the color of the element name at the top of the builder.
        /// </summary>
        internal Color TitleText { get; init; }
        #endregion
    }
}
