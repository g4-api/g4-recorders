using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// A text input painted with the overlay palette: a borderless <see cref="System.Windows.Forms.TextBox"/> inside a
    /// surface panel that draws the border.
    /// </summary>
    /// <remarks>
    /// Windows offers no color for a text box border, so the panel draws it: the resting border color, and the accent
    /// while the text box has focus or the pointer is over the field. The panel places the text box itself and sizes
    /// its own height from the font on every layout, so the field keeps its proportions at any DPI and is never scaled
    /// twice. The text box has no inner margins, so its text starts exactly at the inset from
    /// <see cref="OverlayGlyphs"/>, like the value of a drop-down list. Callers read and write the text and wire
    /// events through <see cref="TextBox"/>. The owner sets the palette through <see cref="SetPalette"/> each time the
    /// window opens.
    /// </remarks>
    internal class OverlayTextField : Panel
    {
        #region *** Fields       ***
        // Holds the height the owner asked for, or zero to size the field from the font.
        private int _fieldHeight;

        // Indicates whether the field keeps a button column free on its right, as the number field does.
        private readonly bool _hasButtonColumn;

        // Indicates whether the pointer is over the field or its text box, which lights the border.
        private bool _isHovered;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayTextField"/> class with an empty text box.
        /// </summary>
        public OverlayTextField()
            : this(hasButtonColumn: false)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayTextField"/> class with an empty text box and, when
        /// asked, a button column on the right.
        /// </summary>
        /// <param name="hasButtonColumn">Whether to keep a button column free on the right, as wide as the drop-down
        /// button of a list.</param>
        protected OverlayTextField(bool hasButtonColumn)
        {
            // Paint the panel with buffering and repaint the border whenever the size changes.
            const ControlStyles styles = ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.UserPaint;
            SetStyle(flag: styles, value: true);
            _hasButtonColumn = hasButtonColumn;

            // Add a borderless text box; the layout places it inside the border.
            TextBox = new TextBox { BorderStyle = BorderStyle.None };
            Controls.Add(TextBox);

            // Clear the inner margins of the text box each time Windows creates it or its font changes, which happens
            // when the window moves to a monitor with another DPI and resets the margins, so the text starts at the
            // inset.
            TextBox.HandleCreated += (_, _) => ClearTextMargins(TextBox);
            TextBox.FontChanged += (_, _) => ClearTextMargins(TextBox);

            // Repaint the border when focus or the pointer moves in or out.
            TextBox.Enter += (_, _) => Invalidate();
            TextBox.Leave += (_, _) => Invalidate();
            TextBox.MouseEnter += (_, _) => SetHovered(isHovered: true);
            TextBox.MouseLeave += (_, _) => SetHovered(isHovered: false);
        }
        #endregion

        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the height the field takes, in pixels, or zero to size it to one text line with a quarter line
        /// above and below.
        /// </summary>
        /// <remarks>
        /// The builder sets it to the height of its drop-down lists, so every input in a column has the same height at
        /// any DPI. Set in code only; the designer never serializes it.
        /// </remarks>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal int FieldHeight
        {
            get => _fieldHeight;
            set
            {
                // Keep a non-negative height and lay the field out again, which applies it.
                _fieldHeight = Math.Max(0, value);
                PerformLayout();
            }
        }

        /// <summary>
        /// Gets the palette in effect; the G4 palette until the owner sets one.
        /// </summary>
        protected OverlayPalette Palette { get; private set; } = OverlayTheme.G4;

        /// <summary>
        /// Gets the width kept free on the right of the text box for the button column, in pixels; zero without one.
        /// </summary>
        protected int ReservedWidth => _hasButtonColumn ? OverlayGlyphs.GetButtonWidth(Font.Height) : 0;

        /// <summary>
        /// Gets the text box inside the field, which holds the text and raises the input events.
        /// </summary>
        internal TextBox TextBox { get; }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Sets the palette the field paints with and repaints it.
        /// </summary>
        /// <param name="palette">The palette in effect.</param>
        internal void SetPalette(OverlayPalette palette)
        {
            // Reject a missing palette, which is a caller error.
            ArgumentNullException.ThrowIfNull(argument: palette);

            // Keep the palette and give the text box the surface and the text color, so the panel and the text read as
            // one input, then repaint the border.
            Palette = palette;
            BackColor = palette.Surface;
            TextBox.BackColor = palette.Surface;
            TextBox.ForeColor = palette.Text;
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnLayout(LayoutEventArgs levent)
        {
            // Work out the height the owner asked for, or one text line with a quarter line above and below.
            base.OnLayout(levent);
            var line = Font.Height;
            var inset = OverlayGlyphs.GetTextInset(line);
            var height = _fieldHeight > 0 ? _fieldHeight : TextBox.PreferredHeight + ((line / 4) * 2);

            // Apply a different height and stop; this also undoes any scaling of the stored height, and the layout
            // pass the change starts finds the height correct and only places the text box.
            if (Height != height)
            {
                Height = height;

                return;
            }

            // Place the text box inside the border, vertically centered, leaving the reserved width free.
            var width = Math.Max(0, Width - (inset * 2) - ReservedWidth);
            var top = (Height - TextBox.Height) / 2;
            TextBox.SetBounds(x: inset, y: top, width, height: TextBox.Height);
        }

        /// <inheritdoc />
        protected override void OnMouseEnter(EventArgs e)
        {
            // Light the border while the pointer is over the field.
            base.OnMouseEnter(e);
            SetHovered(isHovered: true);
        }

        /// <inheritdoc />
        protected override void OnMouseLeave(EventArgs e)
        {
            // Return the border to rest when the pointer leaves, unless it moved onto the text box.
            base.OnMouseLeave(e);
            var isOverTextBox = TextBox.ClientRectangle.Contains(TextBox.PointToClient(Cursor.Position));
            SetHovered(isHovered: isOverTextBox);
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            // Fill the surface, then draw the border: the accent while focused or hovered, the resting color otherwise.
            base.OnPaint(e);
            e.Graphics.Clear(Palette.Surface);
            var isLit = Enabled && (TextBox.Focused || _isHovered);
            var outline = new Rectangle(x: 0, y: 0, width: Width - 1, height: Height - 1);
            using var pen = new Pen(isLit ? Palette.Accent : Palette.Border);
            e.Graphics.DrawRectangle(pen, outline);
        }

        // Sets the hover state and repaints the field when it changed.
        private void SetHovered(bool isHovered)
        {
            // Skip the repaint when nothing changed, because mouse events repeat.
            if (_isHovered == isHovered)
            {
                return;
            }

            // Keep the new hover state and repaint the border.
            _isHovered = isHovered;
            Invalidate();
        }

        // Removes the left and right inner margins of a text box, which Windows sets from the font.
        private static void ClearTextMargins(TextBox textBox)
        {
            // Wait for the window of the text box, because a font change before it exists has no margins to clear and
            // HandleCreated clears them later.
            if (!textBox.IsHandleCreated)
            {
                return;
            }

            // Ask the edit control for zero margins on both sides; the low and high words of the last argument hold
            // the left and right margins.
            _ = OverlayNativeMethods.SendMessage(
                hWnd: textBox.Handle,
                msg: OverlayNativeMethods.EmSetMargins,
                wParam: new IntPtr(OverlayNativeMethods.EcLeftAndRightMargin),
                lParam: IntPtr.Zero
            );
        }
        #endregion
    }
}
