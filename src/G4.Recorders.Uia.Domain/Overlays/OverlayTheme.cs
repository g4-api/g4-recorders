using System;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Supplies the overlay palette and applies it to the title bar of the builder window.
    /// </summary>
    /// <remarks>
    /// The G4 palette copies the G4 designer theme of the Hub (<c>designer-blueprint-parameters-g4.css</c>), so the
    /// recorder overlay looks like the rest of G4. When Windows High Contrast is on, the system colors replace it. The
    /// class holds no state; every caller asks for the palette when it paints or opens.
    /// </remarks>
    internal static class OverlayTheme
    {
        #region *** Constants    ***
        // Tells DWM to use its own color for a caption, border or title attribute.
        private const int DwmColorDefault = unchecked((int)0xFFFFFFFF);
        #endregion

        #region *** Properties   ***
        /// <summary>
        /// Gets the G4 palette, which mirrors the G4 designer theme.
        /// </summary>
        /// <remarks>
        /// Muted text uses <c>#8796A6</c>, one step lighter than the theme gray <c>#607080</c>, because the overlay
        /// draws it at 9 points on the dark window, where the theme gray stays below a 4.5:1 contrast ratio.
        /// </remarks>
        internal static OverlayPalette G4 { get; } = new()
        {
            Accent = ColorTranslator.FromHtml(htmlColor: "#00B4FF"),
            AccentText = ColorTranslator.FromHtml(htmlColor: "#050508"),
            Background = ColorTranslator.FromHtml(htmlColor: "#0A0A14"),
            Border = ColorTranslator.FromHtml(htmlColor: "#0077B6"),
            FocusedText = ColorTranslator.FromHtml(htmlColor: "#FFFFFF"),
            Header = ColorTranslator.FromHtml(htmlColor: "#050508"),
            HighlightBackground = ColorTranslator.FromHtml(htmlColor: "#0A0A14"),
            HighlightText = ColorTranslator.FromHtml(htmlColor: "#00B4FF"),
            IsHighContrast = false,
            MutedText = ColorTranslator.FromHtml(htmlColor: "#8796A6"),
            Surface = ColorTranslator.FromHtml(htmlColor: "#11111C"),
            Text = ColorTranslator.FromHtml(htmlColor: "#B8CCD8"),
            TitleText = ColorTranslator.FromHtml(htmlColor: "#00B4FF")
        };
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Converts a color to a Win32 <c>COLORREF</c> value, which stores red, green and blue from the low byte up.
        /// </summary>
        /// <param name="color">The color to convert; its alpha is ignored.</param>
        /// <returns>The <c>COLORREF</c> value.</returns>
        internal static int ConvertToColorReference(Color color)
        {
            return color.R | (color.G << 8) | (color.B << 16);
        }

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
        /// The palette is created on every call, because the system colors change with the High Contrast theme.
        /// </remarks>
        internal static OverlayPalette NewHighContrastPalette()
        {
            return new OverlayPalette
            {
                Accent = SystemColors.Highlight,
                AccentText = SystemColors.HighlightText,
                Background = SystemColors.Window,
                Border = SystemColors.WindowText,
                FocusedText = SystemColors.WindowText,
                Header = SystemColors.ActiveCaption,
                HighlightBackground = SystemColors.Highlight,
                HighlightText = SystemColors.HighlightText,
                IsHighContrast = true,
                MutedText = SystemColors.GrayText,
                Surface = SystemColors.Window,
                Text = SystemColors.WindowText,
                TitleText = SystemColors.WindowText
            };
        }

        /// <summary>
        /// Colors the title bar and the border of a window with a palette, or gives them back to Windows for a High
        /// Contrast palette.
        /// </summary>
        /// <param name="handle">The window handle.</param>
        /// <param name="palette">The palette in effect.</param>
        /// <remarks>
        /// Uses the DWM window attributes. Windows 11 applies all of them; Windows 10 applies only the dark mode switch
        /// and ignores the colors, so the call never fails the builder. The results are not checked for the same reason.
        /// </remarks>
        internal static void SetTitleBar(IntPtr handle, OverlayPalette palette)
        {
            // Require the palette, because every attribute below is read from it.
            ArgumentNullException.ThrowIfNull(argument: palette);

            // Ask for the dark caption only with the G4 palette; High Contrast keeps the system caption and colors.
            var isThemed = !palette.IsHighContrast;
            var darkMode = isThemed ? 1 : 0;
            var caption = isThemed ? ConvertToColorReference(palette.Header) : DwmColorDefault;
            var border = isThemed ? ConvertToColorReference(palette.Border) : DwmColorDefault;
            var text = isThemed ? ConvertToColorReference(palette.Text) : DwmColorDefault;

            // Apply the switch first, then the colors, which override the dark caption on Windows 11.
            SetAttribute(
                handle,
                attribute: OverlayNativeMethods.DwmaUseImmersiveDarkMode,
                value: darkMode
            );
            SetAttribute(handle, attribute: OverlayNativeMethods.DwmaCaptionColor, value: caption);
            SetAttribute(handle, attribute: OverlayNativeMethods.DwmaBorderColor, value: border);
            SetAttribute(handle, attribute: OverlayNativeMethods.DwmaTextColor, value: text);

            return;

            // Sets one 32-bit DWM window attribute and ignores the result, which older Windows versions reject.
            static void SetAttribute(IntPtr handle, int attribute, int value)
            {
                // Pass the value by reference with its size, as DwmSetWindowAttribute expects, and discard the HRESULT,
                // because Windows 10 rejects the color attributes and the default title bar is an acceptable outcome.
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
