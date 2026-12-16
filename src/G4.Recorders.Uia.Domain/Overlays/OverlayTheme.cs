using System;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Supplies the overlay palette and squares the frame of the builder window.
    /// </summary>
    /// <remarks>
    /// The G4 palette copies the G4 designer theme of the Hub (<c>designer-blueprint-parameters-g4.css</c>), so the
    /// recorder overlay looks like the rest of G4. When Windows High Contrast is on, the system colors replace it. The
    /// class holds no state; every caller asks for the palette when it paints or opens.
    /// </remarks>
    internal static class OverlayTheme
    {
        #region *** Constants    ***
        // Tells DWM to draw no border around a window (Windows 11 and later).
        private const int DwmColorNone = unchecked((int)0xFFFFFFFE);

        // Tells DWM never to round the corners of a window (Windows 11 and later).
        private const int DwmCornerDoNotRound = 1;
        #endregion

        #region *** Properties   ***
        /// <summary>
        /// Gets the G4 palette, which mirrors the G4 designer theme.
        /// </summary>
        /// <remarks>
        /// Electric blue is the accent only. Text is the theme white <c>#FFFFFF</c>, the color of a focused theme input.
        /// Borders at rest use the theme gray <c>#607080</c>, which keeps a 3:1 contrast with the dark surfaces, and
        /// the highlighted list row uses the theme menu hover color <c>#1A1A2A</c> with the regular text. Muted text
        /// uses <c>#8796A6</c>, one step lighter than the theme gray, because the overlay draws disabled captions at 9
        /// points, where the theme gray stays below 4.5:1. Selected text is white on the theme dim electric blue
        /// <c>#0077B6</c>, about 4.9:1. Inputs, buttons and chip parts rest on a softer border, <c>#445264</c>, and
        /// light up in the accent; the live check reads green <c>#00E676</c> when it passes and red <c>#FF5C5C</c>
        /// when it fails. High Contrast draws all three in the window text color, so only the wording tells a pass
        /// from a fail there.
        /// </remarks>
        internal static OverlayPalette G4 { get; } = new()
        {
            Accent = ColorTranslator.FromHtml(htmlColor: "#00B4FF"),
            AccentText = ColorTranslator.FromHtml(htmlColor: "#050508"),
            Background = ColorTranslator.FromHtml(htmlColor: "#0A0A14"),
            Border = ColorTranslator.FromHtml(htmlColor: "#607080"),
            BorderSoft = ColorTranslator.FromHtml(htmlColor: "#445264"),
            Fails = ColorTranslator.FromHtml(htmlColor: "#FF5C5C"),
            Header = ColorTranslator.FromHtml(htmlColor: "#050508"),
            HighlightBackground = ColorTranslator.FromHtml(htmlColor: "#1A1A2A"),
            HighlightText = ColorTranslator.FromHtml(htmlColor: "#FFFFFF"),
            IsHighContrast = false,
            MutedText = ColorTranslator.FromHtml(htmlColor: "#8796A6"),
            Passes = ColorTranslator.FromHtml(htmlColor: "#00E676"),
            SelectionBackground = ColorTranslator.FromHtml(htmlColor: "#0077B6"),
            SelectionText = ColorTranslator.FromHtml(htmlColor: "#FFFFFF"),
            Surface = ColorTranslator.FromHtml(htmlColor: "#11111C"),
            Text = ColorTranslator.FromHtml(htmlColor: "#FFFFFF")
        };
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the palette for the current Windows setting: the High Contrast palette when High Contrast is on, and the
        /// G4 palette otherwise.
        /// </summary>
        /// <returns>The palette to paint with.</returns>
        internal static OverlayPalette GetPalette()
        {
            return GetPalette(isHighContrast: SystemInformation.HighContrast);
        }

        /// <summary>
        /// Gets the High Contrast palette or the G4 palette.
        /// </summary>
        /// <param name="isHighContrast">Whether Windows High Contrast is on.</param>
        /// <returns>The palette to paint with.</returns>
        internal static OverlayPalette GetPalette(bool isHighContrast)
        {
            return isHighContrast ? NewHighContrastPalette() : G4;
        }

        /// <summary>
        /// Creates a palette from the current Windows system colors, for High Contrast.
        /// </summary>
        /// <returns>A palette that maps every role to a system color.</returns>
        /// <remarks>
        /// The palette is created on every call, because the system colors change with the High Contrast theme. The
        /// title bar uses the window color, so the regular text stays readable on it.
        /// </remarks>
        internal static OverlayPalette NewHighContrastPalette()
        {
            return new OverlayPalette
            {
                Accent = SystemColors.Highlight,
                AccentText = SystemColors.HighlightText,
                Background = SystemColors.Window,
                Border = SystemColors.WindowText,
                BorderSoft = SystemColors.WindowText,
                Fails = SystemColors.WindowText,
                Header = SystemColors.Window,
                HighlightBackground = SystemColors.Highlight,
                HighlightText = SystemColors.HighlightText,
                IsHighContrast = true,
                MutedText = SystemColors.GrayText,
                Passes = SystemColors.WindowText,
                SelectionBackground = SystemColors.Highlight,
                SelectionText = SystemColors.HighlightText,
                Surface = SystemColors.Window,
                Text = SystemColors.WindowText
            };
        }

        /// <summary>
        /// Gives a borderless window square corners and no system border.
        /// </summary>
        /// <param name="handle">The window handle.</param>
        /// <remarks>
        /// Uses the DWM window attributes of Windows 11. Earlier versions neither round nor outline a borderless window
        /// and reject the attributes, so the results are not checked and the call never fails the builder.
        /// </remarks>
        internal static void SetSquareFrame(IntPtr handle)
        {
            // Turn off the rounded corners first, then the one-pixel system border that comes with them.
            SetAttribute(
                handle,
                attribute: OverlayNativeMethods.DwmaWindowCornerPreference,
                value: DwmCornerDoNotRound
            );
            SetAttribute(
                handle,
                attribute: OverlayNativeMethods.DwmaBorderColor,
                value: DwmColorNone
            );

            return;

            // Sets one 32-bit DWM window attribute and ignores the result, which older Windows versions reject.
            static void SetAttribute(IntPtr handle, int attribute, int value)
            {
                // Pass the value by reference with its size, as DwmSetWindowAttribute expects, and discard the HRESULT,
                // because Windows 10 rejects these attributes and its square, borderless window is the wanted outcome.
                _ = OverlayNativeMethods.DwmSetWindowAttribute(
                    hwnd: handle,
                    dwAttribute: attribute,
                    pvAttribute: ref value,
                    cbAttribute: sizeof(int)
                );
            }
        }
        #endregion
    }
}
