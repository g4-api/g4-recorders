using System;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// A drop-down list painted with the overlay palette: a surface box with an accent chevron and border, and list rows
    /// that light up under the pointer.
    /// </summary>
    /// <remarks>
    /// The control stays a <see cref="ComboBox"/> in <see cref="ComboBoxStyle.DropDownList"/> style, so keyboard
    /// selection, type-ahead and accessibility work as in any Windows list. The rows are owner-drawn, and the border and
    /// the drop-down button are painted over the native frame after each paint, because Windows offers no color for
    /// them. The owner sets the palette through <see cref="SetPalette"/> each time the window opens.
    /// </remarks>
    internal sealed class OverlayComboBox : ComboBox
    {
        #region *** Constants    ***
        // Identifies the paint message, after which the border and the drop-down button are painted over.
        private const int WmPaint = 0x000F;
        #endregion

        #region *** Fields       ***
        // Indicates whether the pointer is over the box, which lights the border.
        private bool _isHovered;

        // Holds the palette in effect; the G4 palette until the owner sets one.
        private OverlayPalette _palette = OverlayTheme.G4;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayComboBox"/> class as an owner-drawn drop-down list.
        /// </summary>
        public OverlayComboBox()
        {
            // Draw the rows here and keep the native frame flat, so the painted border covers it cleanly.
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            UpdateItemHeight();
        }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Sets the palette the list paints with and repaints it.
        /// </summary>
        /// <param name="palette">The palette in effect.</param>
        internal void SetPalette(OverlayPalette palette)
        {
            // Reject a missing palette, which is a caller error.
            ArgumentNullException.ThrowIfNull(argument: palette);

            // Keep the palette and give the native parts the matching colors, so nothing light shows between paints.
            _palette = palette;
            BackColor = palette.Surface;
            ForeColor = palette.Text;
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            // Light the row under the pointer or the keyboard selection in the open list; the closed box shows the
            // selected value on the surface, in the focused text color while the list has focus.
            var isEditPart = (e.State & DrawItemState.ComboBoxEdit) != 0;
            var isSelected = (e.State & DrawItemState.Selected) != 0;
            var isHighlighted = isSelected && !isEditPart;
            var fill = isHighlighted ? _palette.HighlightBackground : _palette.Surface;
            var text = GetRowTextColor(isHighlighted, isEditPart);

            // Paint the row, then its caption with the same left inset as the text boxes. The base draw is skipped on
            // purpose: the list draws every row itself, and nothing subscribes to its DrawItem event.
            using (var brush = new SolidBrush(fill))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            // Stop after the fill when the row holds no item, which Windows asks for on an empty selection.
            var isOutOfRange = e.Index < 0 || e.Index >= Items.Count;
            if (isOutOfRange)
            {
                return;
            }

            // Draw the caption on one line, inset from the left and shortened with an ellipsis when it is too wide.
            var inset = Font.Height / 3;
            var bounds = new Rectangle(
                x: e.Bounds.X + inset,
                y: e.Bounds.Y,
                width: Math.Max(0, e.Bounds.Width - inset),
                height: e.Bounds.Height
            );
            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(
                dc: e.Graphics,
                text: GetItemText(Items[e.Index]),
                font: Font,
                bounds,
                foreColor: text,
                flags
            );
        }

        /// <inheritdoc />
        protected override void OnEnter(EventArgs e)
        {
            // Repaint so the border and the value take the focused colors.
            base.OnEnter(e);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnFontChanged(EventArgs e)
        {
            // Grow the rows with the font, which grows with the monitor DPI, so captions are never clipped.
            base.OnFontChanged(e);
            UpdateItemHeight();
        }

        /// <inheritdoc />
        protected override void OnLeave(EventArgs e)
        {
            // Repaint so the border and the value return to their resting colors.
            base.OnLeave(e);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnMouseEnter(EventArgs e)
        {
            // Light the border while the pointer is over the box.
            base.OnMouseEnter(e);
            _isHovered = true;
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnMouseLeave(EventArgs e)
        {
            // Return the border to its resting color when the pointer leaves.
            base.OnMouseLeave(e);
            _isHovered = false;
            Invalidate();
        }

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            // Let Windows paint first, then cover its frame and drop-down button with the themed ones.
            base.WndProc(ref m);
            if (m.Msg == WmPaint)
            {
                UpdateChrome();
            }
        }

        // Gets the caption color of a row: the highlight text for a lit row, the focused text for the closed box while
        // the list has focus, the muted text when disabled, and the regular text otherwise.
        private Color GetRowTextColor(bool isHighlighted, bool isEditPart)
        {
            // Mute every caption of a disabled list.
            if (!Enabled)
            {
                return _palette.MutedText;
            }

            // Use the highlight pair for a lit row, and the focused color for the value of a focused list.
            if (isHighlighted)
            {
                return _palette.HighlightText;
            }

            return isEditPart && Focused ? _palette.FocusedText : _palette.Text;
        }

        // Redraws the border and the drop-down button over the native frame.
        private void UpdateChrome()
        {
            // Measure the drop-down button as wide as a scroll bar, scaled like the font.
            using var graphics = CreateGraphics();
            var bounds = ClientRectangle;
            var buttonWidth = Math.Max(SystemInformation.VerticalScrollBarWidth, Font.Height);
            var button = new Rectangle(
                x: bounds.Right - buttonWidth - 1,
                y: 1,
                width: buttonWidth,
                height: Math.Max(0, bounds.Height - 2)
            );

            // Cover the native button with the surface, so only the themed chevron shows there.
            using (var brush = new SolidBrush(_palette.Surface))
            {
                graphics.FillRectangle(brush, button);
            }

            // Draw a small chevron centered in the button, in the accent and muted when disabled.
            var chevronColor = Enabled ? _palette.Accent : _palette.MutedText;
            var half = Math.Max(2, Font.Height / 5);
            var centerX = button.Left + (button.Width / 2);
            var centerY = button.Top + (button.Height / 2);
            var center = new Point(x: centerX, y: centerY);
            Point[] chevron =
            [
                new Point(x: center.X - half, y: center.Y - (half / 2)),
                new Point(x: center.X + half, y: center.Y - (half / 2)),
                new Point(x: center.X, y: center.Y + (half / 2) + 1)
            ];
            using (var brush = new SolidBrush(chevronColor))
            {
                graphics.FillPolygon(brush, chevron);
            }

            // Frame the box: the accent while focused or hovered, the resting border otherwise.
            var isLit = Enabled && (Focused || DroppedDown || _isHovered);
            var outlineSize = new Size(width: bounds.Width - 1, height: bounds.Height - 1);
            var outline = new Rectangle(location: Point.Empty, size: outlineSize);
            using var pen = new Pen(isLit ? _palette.Accent : _palette.Border);
            graphics.DrawRectangle(pen, outline);
        }

        // Sets the row height from the font height, so the box and the rows keep their proportions at every DPI.
        private void UpdateItemHeight()
        {
            ItemHeight = Font.Height + (Font.Height / 2);
        }
        #endregion
    }
}
