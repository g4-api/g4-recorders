using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// A text box that paints its selected text in the selection colors of the overlay palette instead of the Windows
    /// highlight colors.
    /// </summary>
    /// <remarks>
    /// An edit control draws a selection in the system highlight colors, which follow the Windows settings rather than
    /// the text box colors, and offers no way to change them for one control. The box therefore paints the selected
    /// characters again, one segment per line: after the edit control paints, and after every key, pressed-button mouse,
    /// timer, scroll, focus and selection message, because the edit control draws a selection change at once, outside a
    /// paint. A segment starts where the edit control placed its first character and ends where it placed the next one,
    /// so the new colors cover the system ones exactly. The caret is hidden while the box paints. The box paints nothing
    /// with High Contrast, where the system colors stay; for a password box, whose text would show in plain characters;
    /// for a paint into a printing device context; and for a selection the edit control hides on a box without focus.
    /// Tab stops in a repainted segment count from the segment start, so a selection that starts after a tab on its
    /// line can draw the characters past the next tab slightly off; the overlay inputs hold no tabs in practice. The
    /// owner sets the palette through <see cref="SetPalette"/>.
    /// </remarks>
    internal sealed class OverlayEditBox : TextBox
    {
        #region *** Constants    ***
        // Holds the characters that end a line in a multi-line text box.
        private static readonly char[] LineBreaks = ['\r', '\n'];
        #endregion

        #region *** Fields       ***
        // Holds the palette in effect; the G4 palette until the owner sets one.
        private OverlayPalette _palette = OverlayTheme.G4;
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the segments of a selection, one per line: the start index and the length of the selected characters on
        /// each line, without the line breaks.
        /// </summary>
        /// <param name="text">The text of the box, or null.</param>
        /// <param name="start">The index of the first selected character.</param>
        /// <param name="length">The number of selected characters.</param>
        /// <returns>The segments in text order; empty when nothing is selected.</returns>
        /// <remarks>
        /// The selection is clamped to the text, because the edit control can report a selection past the end of a text
        /// that just got shorter.
        /// </remarks>
        internal static (int Start, int Length)[] GetSelectionSegments(
            string text,
            int start,
            int length
        )
        {
            // Clamp the selection to the text, so every segment indexes real characters.
            var value = text ?? string.Empty;
            var selectionStart = Math.Clamp(value: start, min: 0, max: value.Length);
            var requestedEnd = start + length;
            var selectionEnd = Math.Clamp(
                value: requestedEnd,
                min: selectionStart,
                max: value.Length
            );
            var segments = new List<(int Start, int Length)>();

            // Walk the selection line by line: each segment ends before a line break, and a Windows line break counts as
            // one break of two characters.
            var segmentStart = selectionStart;
            while (segmentStart < selectionEnd)
            {
                var remaining = selectionEnd - segmentStart;
                var lineBreak = value.IndexOfAny(
                    anyOf: LineBreaks,
                    startIndex: segmentStart,
                    count: remaining
                );
                var segmentEnd = lineBreak < 0 ? selectionEnd : lineBreak;
                if (segmentEnd > segmentStart)
                {
                    segments.Add((segmentStart, segmentEnd - segmentStart));
                }

                // Stop after the last line, or move past the break to the next line.
                if (lineBreak < 0)
                {
                    break;
                }

                var isCarriageReturn = value[lineBreak] == '\r';
                var isFollowedByLineFeed = lineBreak + 1 < value.Length && value[lineBreak + 1] == '\n';
                var isWindowsBreak = isCarriageReturn && isFollowedByLineFeed;
                segmentStart = lineBreak + (isWindowsBreak ? 2 : 1);
            }

            return [.. segments];
        }

        /// <summary>
        /// Sets the palette whose selection colors the box paints with, and repaints it.
        /// </summary>
        /// <param name="palette">The palette in effect.</param>
        internal void SetPalette(OverlayPalette palette)
        {
            // Reject a missing palette, which is a caller error.
            ArgumentNullException.ThrowIfNull(argument: palette);

            // Keep the palette and repaint, so the next paint uses its selection colors.
            _palette = palette;
            Invalidate();
        }

        /// <summary>
        /// Tests whether a window message can paint or change the selection of an edit control.
        /// </summary>
        /// <param name="message">The window message.</param>
        /// <returns><see langword="true"/> for a paint, keyboard, mouse, timer, scroll, focus or selection
        /// message.</returns>
        internal static bool TestSelectionMessage(int message)
        {
            // Keys and the mouse change a selection, and the timer scrolls a drag selection past the edges.
            var isKey = message >= OverlayNativeMethods.WmKeyFirst && message <= OverlayNativeMethods.WmKeyLast;
            var isMouse = message >= OverlayNativeMethods.WmMouseFirst && message <= OverlayNativeMethods.WmMouseLast;
            var isTimer = message == OverlayNativeMethods.WmTimer;

            // A paint, a scroll, a focus change and EM_SETSEL draw a selection.
            var isPaintOrSelection = message is OverlayNativeMethods.WmPaint or OverlayNativeMethods.WmSetFocus or
                OverlayNativeMethods.WmKillFocus or OverlayNativeMethods.WmHScroll or OverlayNativeMethods.WmVScroll or
                OverlayNativeMethods.EmSetSel;

            return isKey || isMouse || isTimer || isPaintOrSelection;
        }

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            // Let the edit control handle the message first, which can paint the selection in the system colors.
            base.WndProc(ref m);

            // Skip a pointer move without a held button, which never changes a selection, and a paint into a printing
            // device context, which an on-screen paint would miss.
            var isIdleMove = m.Msg == OverlayNativeMethods.WmMouseFirst && Control.MouseButtons == MouseButtons.None;
            var isPrintPaint = m.Msg == OverlayNativeMethods.WmPaint && m.WParam != IntPtr.Zero;
            if (isIdleMove || isPrintPaint || !TestSelectionMessage(m.Msg))
            {
                return;
            }

            // Paint the selection again in the palette colors.
            WriteSelection(box: this);
        }

        // Paints one selected segment of a box over the system colors: the selection background from the left edge of
        // its first character to the left edge of the character after it, and the characters in the selection text
        // color.
        private static void WriteSegment(
            OverlayEditBox box,
            Graphics graphics,
            (int Start, int Length) segment
        )
        {
            // Measure the segment as the edit control draws it, for its line height and a width to fall back on.
            const TextFormatFlags flags = TextFormatFlags.ExpandTabs | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            var text = box.Text;
            var segmentText = text.Substring(startIndex: segment.Start, length: segment.Length);
            var location = box.GetPositionFromCharIndex(index: segment.Start);
            var size = TextRenderer.MeasureText(
                dc: graphics,
                text: segmentText,
                font: box.Font,
                proposedSize: Size.Empty,
                flags
            );

            // End the segment where the edit control placed the next character on the same line, which matches its
            // highlight exactly; the last character of the text has none, so the measured width applies.
            var endIndex = segment.Start + segment.Length;
            var isLastCharacter = endIndex >= text.Length;
            var next = isLastCharacter ? Point.Empty : box.GetPositionFromCharIndex(index: endIndex);
            var isNextOnLine = !isLastCharacter && next.Y == location.Y && next.X > location.X;
            var width = isNextOnLine ? next.X - location.X : size.Width;
            var bounds = new Rectangle(location, size: new Size(width, height: size.Height));

            // Skip a segment scrolled out of view.
            if (!bounds.IntersectsWith(box.ClientRectangle))
            {
                return;
            }

            // Fill the segment, then draw its characters on the fill.
            using var background = new SolidBrush(color: box._palette.SelectionBackground);
            graphics.FillRectangle(brush: background, rect: bounds);
            TextRenderer.DrawText(
                dc: graphics,
                text: segmentText,
                font: box.Font,
                pt: location,
                foreColor: box._palette.SelectionText,
                backColor: box._palette.SelectionBackground,
                flags
            );
        }

        // Paints the selection of a box in the palette colors over the system colors the edit control used.
        private static void WriteSelection(OverlayEditBox box)
        {
            // Leave High Contrast to the system colors and a password box to the edit control, and skip a box without a
            // window, a hidden box, a selection the edit control hides without focus, and an empty selection.
            var isPassword = box.PasswordChar != '\0' || box.UseSystemPasswordChar;
            var isShown = box.IsHandleCreated && !box.IsDisposed && box.Visible && (box.Focused || !box.HideSelection);
            if (box._palette.IsHighContrast || isPassword || !isShown || box.SelectionLength == 0)
            {
                return;
            }

            // Split the selection into its lines.
            var segments = GetSelectionSegments(
                text: box.Text,
                start: box.SelectionStart,
                length: box.SelectionLength
            );

            // Hide the caret while painting, because it inverts the pixels it blinks over, then paint every segment and
            // show the caret again, even when painting fails.
            var isCaretHidden = box.Focused && OverlayNativeMethods.HideCaret(hWnd: box.Handle);
            try
            {
                using var graphics = Graphics.FromHwnd(hwnd: box.Handle);
                foreach (var segment in segments)
                {
                    WriteSegment(box, graphics, segment);
                }
            }
            finally
            {
                if (isCaretHidden)
                {
                    _ = OverlayNativeMethods.ShowCaret(hWnd: box.Handle);
                }
            }
        }
        #endregion
    }
}
