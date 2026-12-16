using System;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// A drop-down list painted with the overlay palette: a surface box with a caret and a border that turns to the
    /// accent on hover and focus, and list rows that light up under the pointer.
    /// </summary>
    /// <remarks>
    /// The control stays a <see cref="ComboBox"/> in <see cref="ComboBoxStyle.DropDownList"/> style, so keyboard
    /// selection, type-ahead and accessibility work as in any Windows list. The rows are owner-drawn, and the border and
    /// the drop-down button are painted over the native frame after each paint, because Windows offers no color for
    /// them. The value, the caret and the button column share their sizes with the text fields through
    /// <see cref="OverlayGlyphs"/>, so the text of every input starts at the same inset. The owner sets the palette
    /// through <see cref="SetPalette"/> each time the window opens.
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
            // selected value on the surface.
            var isEditPart = (e.State & DrawItemState.ComboBoxEdit) != 0;
            var isSelected = (e.State & DrawItemState.Selected) != 0;
            var isHighlighted = isSelected && !isEditPart;
            var fill = isHighlighted ? _palette.HighlightBackground : _palette.Surface;
            var text = GetRowTextColor(isHighlighted);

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

            // Draw the caption on one line, shortened with an ellipsis when it is too wide. The closed box measures the
            // inset from its own border, because Windows places the value area a few pixels inside it, so the value
            // lines up with the text of the text fields; a list row measures it from the row edge.
            var inset = OverlayGlyphs.GetTextInset(Font.Height);
            var left = isEditPart ? inset : e.Bounds.X + inset;
            var bounds = new Rectangle(
                x: left,
                y: e.Bounds.Y,
                width: Math.Max(0, e.Bounds.Right - left),
                height: e.Bounds.Height
            );
            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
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
            // Repaint so the border takes the accent.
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
            // Repaint so the border returns to its resting color.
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

        // Gets the caption color of a row: the highlight text for a lit row, the muted text when disabled, and the
        // regular text otherwise.
        private Color GetRowTextColor(bool isHighlighted)
        {
            // Mute every caption of a disabled list.
            if (!Enabled)
            {
                return _palette.MutedText;
            }

            return isHighlighted ? _palette.HighlightText : _palette.Text;
        }

        // Redraws the border and the drop-down button over the native frame.
        private void UpdateChrome()
        {
            // Size the drop-down button like the step column of the number field, and never narrower than the native
            // button, which it has to cover.
            using var graphics = CreateGraphics();
            var bounds = ClientRectangle;
            var columnWidth = OverlayGlyphs.GetButtonWidth(Font.Height);
            var buttonWidth = Math.Max(SystemInformation.VerticalScrollBarWidth, columnWidth);
            var button = new Rectangle(
                x: bounds.Right - buttonWidth - 1,
                y: 1,
                width: buttonWidth,
                height: Math.Max(0, bounds.Height - 2)
            );

            // Cover the native button with the surface, so only the themed caret shows there.
            using (var brush = new SolidBrush(_palette.Surface))
            {
                graphics.FillRectangle(brush, button);
            }

            // Draw the down caret centered in the button, in the text color and muted when disabled.
            var caretOptions = new OverlayGlyphs.WriteCaretOptions
            {
                Area = button,
                Color = Enabled ? _palette.Text : _palette.MutedText,
                FontHeight = Font.Height,
                IsUp = false
            };
            OverlayGlyphs.WriteCaret(graphics, caretOptions);

            // Frame the box: the accent while focused or hovered, the resting border otherwise.
            var isLit = Enabled && (Focused || DroppedDown || _isHovered);
            var outlineSize = new Size(width: bounds.Width - 1, height: bounds.Height - 1);
            var outline = new Rectangle(location: Point.Empty, size: outlineSize);
            using var pen = new Pen(isLit ? _palette.Accent : _palette.BorderSoft);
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
