using System;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// A read-only, multi-line text field painted with the overlay palette: monospace text that never wraps, in a field
    /// of a fixed number of lines that shows a scrollbar only in a direction the text overflows.
    /// </summary>
    /// <remarks>
    /// The builder shows the live value of the element here, so a long or multi-line value scrolls instead of growing
    /// the window. The field keeps the border, the hover and focus accent and the text inset of
    /// <see cref="OverlayTextField"/>, and its height is <see cref="VisibleLines"/> lines of the monospace font with a
    /// quarter line of the field font above and below. The text box stays out of the tab order, so the keyboard flow of
    /// the owner is unchanged, while the mouse can still select, copy and scroll the text. A status message, such as a
    /// missing value, shows in the muted text color through <see cref="SetText"/>. With the G4 palette the scrollbars
    /// take the Windows dark look; with High Contrast they keep the system look. Windows recreates the text box each
    /// time a scrollbar is added or removed, and the field applies its margins and scrollbar look again each time.
    /// </remarks>
    internal sealed class OverlayTextArea : OverlayTextField
    {
        #region *** Constants    ***
        /// <summary>
        /// The number of text lines the field shows without scrolling.
        /// </summary>
        internal const int VisibleLines = 4;

        // Names the visual style class that gives the scrollbars the Windows dark look, which suits the G4 palette.
        private const string DarkThemeClass = "DarkMode_Explorer";

        // Names the monospace font of the text; Consolas ships with every supported Windows version.
        private const string MonospaceFamily = "Consolas";
        #endregion

        #region *** Fields       ***
        // Indicates whether the text is a status message, such as a missing value, drawn in the muted text color.
        private bool _isMuted;

        // Holds the monospace font of the text box; replaced when the field font changes with the monitor DPI.
        private Font _monospaceFont;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayTextArea"/> class with an empty, read-only text box.
        /// </summary>
        public OverlayTextArea()
            : base(hasButtonColumn: false)
        {
            // Show many lines without wrapping, read only, and keep the box out of the tab order, so the keyboard flow
            // of the owner stays unchanged while the mouse can still select, copy and scroll the text.
            TextBox.Multiline = true;
            TextBox.ReadOnly = true;
            TextBox.TabStop = false;
            TextBox.WordWrap = false;

            // Give the text box the monospace font now, because a field that keeps the default font never sees a font
            // change.
            SetMonospaceFont();

            // Give the scrollbars the look of the palette each time Windows creates the text box, which also happens
            // when a scrollbar is added or removed.
            TextBox.HandleCreated += (_, _) => SetScrollBarTheme();

            // Show the scrollbars the text needs whenever the text, its font or the room for it changes.
            TextBox.FontChanged += (_, _) => UpdateScrollBars();
            TextBox.SizeChanged += (_, _) => UpdateScrollBars();
            TextBox.TextChanged += (_, _) => UpdateScrollBars();
        }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Converts every line break of a text to the Windows line break, which a multi-line edit control needs to start
        /// a new line.
        /// </summary>
        /// <param name="text">The text to convert, or null.</param>
        /// <returns>The text with Windows line breaks, or an empty string for null.</returns>
        internal static string ConvertToWindowsLineBreaks(string text)
        {
            return text == null ? string.Empty : text.ReplaceLineEndings(replacementText: "\r\n");
        }

        /// <summary>
        /// Gets the scrollbars a text needs in a view: one for each direction the text overflows.
        /// </summary>
        /// <param name="textSize">The size of the text, in pixels.</param>
        /// <param name="viewSize">The size of the view without scrollbars, in pixels.</param>
        /// <param name="scrollBarSize">The width of a vertical scrollbar and the height of a horizontal one, in
        /// pixels.</param>
        /// <returns>The scrollbars to show.</returns>
        /// <remarks>
        /// A scrollbar takes room from the view, so the text can overflow the other direction only because of it: a
        /// horizontal scrollbar shortens the view, and a vertical one narrows it.
        /// </remarks>
        internal static ScrollBars GetScrollBars(Size textSize, Size viewSize, Size scrollBarSize)
        {
            // Start with the directions the text overflows in the whole view.
            var isWide = textSize.Width > viewSize.Width;
            var isTall = textSize.Height > viewSize.Height;

            // Add the direction a scrollbar of the other direction makes the text overflow; a vertical scrollbar added
            // here can still make the text too wide, so the height is checked once more after the width.
            isTall |= isWide && textSize.Height > viewSize.Height - scrollBarSize.Height;
            isWide |= isTall && textSize.Width > viewSize.Width - scrollBarSize.Width;
            isTall |= isWide && textSize.Height > viewSize.Height - scrollBarSize.Height;

            // Name the scrollbars for the two directions.
            return (isWide, isTall) switch
            {
                (true, true) => ScrollBars.Both,
                (true, false) => ScrollBars.Horizontal,
                (false, true) => ScrollBars.Vertical,
                _ => ScrollBars.None
            };
        }

        /// <summary>
        /// Gets the gap above and below the text, in pixels: a quarter line of the field font, the gap of a one-line
        /// input.
        /// </summary>
        /// <param name="fontHeight">The height of the field font, in pixels.</param>
        /// <returns>The gap in pixels.</returns>
        internal static int GetTextTop(int fontHeight)
        {
            return fontHeight / 4;
        }

        /// <summary>
        /// Shows a text in the field from its first line and column, in the muted color for a status message.
        /// </summary>
        /// <param name="text">The text to show, or null for none.</param>
        /// <param name="isMuted">Whether the text is a status message rather than a value.</param>
        internal void SetText(string text, bool isMuted)
        {
            // Keep the muted state and apply its color, so a status message never reads as a value.
            _isMuted = isMuted;
            TextBox.ForeColor = GetTextColor();

            // Show the text with Windows line breaks, which the edit control needs to break lines, and return to its
            // start, so the first line and column show first.
            TextBox.Text = ConvertToWindowsLineBreaks(text);
            TextBox.Select(start: 0, length: 0);
            TextBox.ScrollToCaret();
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            // Release the controls first, so the text box no longer uses the monospace font, then release the font.
            base.Dispose(disposing);
            if (disposing)
            {
                _monospaceFont?.Dispose();
                _monospaceFont = null;
            }
        }

        /// <inheritdoc />
        protected override int GetNaturalHeight()
        {
            // Fit the visible lines of the monospace font with the gap of a one-line input above and below them.
            var gap = GetTextTop(Font.Height);

            return (TextBox.Font.Height * VisibleLines) + (gap * 2);
        }

        /// <inheritdoc />
        protected override Rectangle GetTextBoxBounds()
        {
            // Leave the text inset on both sides and the gap above and below, so the text starts where the text of a
            // one-line input starts and the scrollbars keep the same distance from the border.
            var inset = OverlayGlyphs.GetTextInset(Font.Height);
            var gap = GetTextTop(Font.Height);
            var width = Math.Max(0, Width - (inset * 2));
            var height = Math.Max(0, Height - (gap * 2));
            var size = new Size(width, height);

            return new Rectangle(location: new Point(x: inset, y: gap), size);
        }

        /// <inheritdoc />
        protected override void OnFontChanged(EventArgs e)
        {
            // Follow the field font, which follows the monitor DPI, then lay the field out again for the new line height.
            base.OnFontChanged(e);
            SetMonospaceFont();
            PerformLayout();
        }

        /// <inheritdoc />
        protected override void OnPaletteChanged()
        {
            // Restore the muted color of a status message, which the base field replaced with the text color, and give
            // the scrollbars the look of the new palette.
            TextBox.ForeColor = GetTextColor();
            SetScrollBarTheme();
        }

        // Gets the color of the text: the muted text color for a status message, the text color for a value.
        private Color GetTextColor()
        {
            return _isMuted ? Palette.MutedText : Palette.Text;
        }

        // Gives the text box the monospace font at the size of the field font and releases the font it replaces.
        private void SetMonospaceFont()
        {
            // Create the font before the swap, so the text box never holds a released font.
            var previousFont = _monospaceFont;
            _monospaceFont = new Font(familyName: MonospaceFamily, emSize: Font.SizeInPoints);
            TextBox.Font = _monospaceFont;
            previousFont?.Dispose();
        }

        // Gives the scrollbars the Windows dark look with the G4 palette and the default look with High Contrast.
        private void SetScrollBarTheme()
        {
            // Wait for the window of the text box, because a theme needs a handle and HandleCreated applies it later.
            if (!TextBox.IsHandleCreated)
            {
                return;
            }

            // Apply the class, or restore the default with null names; the result is ignored, because a Windows
            // version without the dark class keeps the default look.
            var themeClass = Palette.IsHighContrast ? null : DarkThemeClass;
            _ = OverlayNativeMethods.SetWindowTheme(
                hwnd: TextBox.Handle,
                pszSubAppName: themeClass,
                pszSubIdList: null
            );
        }

        // Shows the scrollbars the text needs in the text box, and none when it fits.
        private void UpdateScrollBars()
        {
            // Measure the text as the edit control lays it out: the line breaks kept, the tabs expanded and no padding.
            // A text that ends with a line break gets a space on its last line, because the edit control shows that
            // empty line and the measurement would drop it.
            const TextFormatFlags flags = TextFormatFlags.ExpandTabs | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
            var text = TextBox.Text.EndsWith('\n') ? TextBox.Text + " " : TextBox.Text;
            var proposedSize = new Size(width: int.MaxValue, height: int.MaxValue);
            var textSize = TextRenderer.MeasureText(
                text,
                font: TextBox.Font,
                proposedSize,
                flags
            );

            // Decide from the size of the text box, which is the view without scrollbars, and the scrollbar sizes at
            // the DPI of the field.
            var scrollBarSize = new Size(
                width: SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi),
                height: SystemInformation.GetHorizontalScrollBarHeightForDpi(DeviceDpi)
            );
            var scrollBars = GetScrollBars(textSize, viewSize: TextBox.Size, scrollBarSize);

            // Apply a change only, because Windows recreates the text box for each change.
            if (TextBox.ScrollBars != scrollBars)
            {
                TextBox.ScrollBars = scrollBars;
            }
        }
        #endregion
    }
}
