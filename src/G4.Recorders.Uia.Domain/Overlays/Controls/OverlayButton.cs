using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// A flat, square button painted with the overlay palette, in a secondary style or the primary style.
    /// </summary>
    /// <remarks>
    /// The button paints itself completely, so its look does not depend on the Windows visual style: a secondary button
    /// is a surface with a border that turns to the accent on hover and focus, and the primary button is filled with
    /// the accent. Keyboard behavior, the accept and cancel roles and the accessibility of <see cref="Button"/> stay
    /// unchanged. The owner sets the palette through <see cref="SetPalette"/> each time the window opens.
    /// </remarks>
    internal sealed class OverlayButton : Button
    {
        #region *** Constants    ***
        // Holds how far a hovered primary button lightens its accent fill, as a ControlPaint.Light fraction.
        private const float HoverLightening = 0.2f;

        // Holds how far a pressed primary button darkens its accent fill, as a ControlPaint.Dark fraction.
        private const float PressedDarkening = 0.1f;
        #endregion

        #region *** Fields       ***
        // Indicates whether the pointer is over the button, which lights the border or the fill.
        private bool _isHovered;

        // Indicates whether the left button is held on the button, which darkens the fill.
        private bool _isPressed;

        // Holds the palette in effect; the G4 palette until the owner sets one.
        private OverlayPalette _palette = OverlayTheme.G4;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayButton"/> class as a self-painted flat button.
        /// </summary>
        public OverlayButton()
        {
            // Take over the painting and buffer it, so hover and press changes never flicker.
            SetStyle(
                flag: ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint,
                value: true
            );
            AutoSize = true;
            FlatStyle = FlatStyle.Flat;
            UpdateSpacing();
        }
        #endregion

        #region *** Properties   ***
        /// <summary>
        /// Gets a value indicating whether the button uses the primary style, filled with the accent.
        /// </summary>
        /// <remarks>
        /// Set in code only; the designer never serializes it.
        /// </remarks>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal bool IsPrimary { get; init; }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Sets the palette the button paints with and repaints it.
        /// </summary>
        /// <param name="palette">The palette in effect.</param>
        internal void SetPalette(OverlayPalette palette)
        {
            // Reject a missing palette, which is a caller error.
            ArgumentNullException.ThrowIfNull(argument: palette);

            // Keep the palette and repaint, so the next paint uses its colors.
            _palette = palette;
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnEnabledChanged(EventArgs e)
        {
            // Repaint, because a disabled button uses muted colors.
            base.OnEnabledChanged(e);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnFontChanged(EventArgs e)
        {
            // Scale the padding and the minimum size with the font, which grows with the monitor DPI.
            base.OnFontChanged(e);
            UpdateSpacing();
        }

        /// <inheritdoc />
        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            // Show the pressed state while the left button is held.
            base.OnMouseDown(mevent);
            _isPressed = mevent.Button == MouseButtons.Left;
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnMouseEnter(EventArgs e)
        {
            // Light the button while the pointer is over it.
            base.OnMouseEnter(e);
            _isHovered = true;
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnMouseLeave(EventArgs e)
        {
            // Drop the hover and press states when the pointer leaves.
            base.OnMouseLeave(e);
            _isHovered = false;
            _isPressed = false;
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            // End the pressed state when the button is released.
            base.OnMouseUp(mevent);
            _isPressed = false;
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs pevent)
        {
            // Pick the fill, border and caption colors for the style and the current state. The base paint is skipped on
            // purpose: the button draws every pixel itself, and nothing subscribes to its Paint event.
            var (fill, border, text) = GetColors();

            // Paint the fill and a one-pixel border around the whole button.
            var bounds = ClientRectangle;
            var outlineSize = new Size(width: bounds.Width - 1, height: bounds.Height - 1);
            var outline = new Rectangle(location: Point.Empty, size: outlineSize);
            pevent.Graphics.Clear(fill);
            using var pen = new Pen(border);
            pevent.Graphics.DrawRectangle(pen, outline);

            // Add a second inner line when the button has keyboard focus or is the default secondary button, so the
            // keyboard target is visible without a dotted rectangle.
            var isKeyboardTarget = Enabled && (Focused || (IsDefault && !IsPrimary));
            if (isKeyboardTarget)
            {
                var inner = Rectangle.Inflate(outline, x: -1, y: -1);
                pevent.Graphics.DrawRectangle(pen, inner);
            }

            // Draw the caption centered on one line.
            TextRenderer.DrawText(
                dc: pevent.Graphics,
                text: Text,
                font: Font,
                bounds: bounds,
                foreColor: text,
                flags: TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            );
        }

        // Gets the fill, border and caption colors for the style and state: disabled, primary or secondary.
        private (Color Fill, Color Border, Color Text) GetColors()
        {
            // Mute a disabled button in either style, so it reads as unavailable.
            if (!Enabled)
            {
                return (_palette.Surface, _palette.Border, _palette.MutedText);
            }

            // Light a hovered button only with the G4 palette; High Contrast keeps the system pair readable as it is.
            var isHoverLit = _isHovered && !_palette.IsHighContrast;

            // Fill the primary button with the accent, lighter on hover and darker while pressed.
            if (IsPrimary)
            {
                var fill = _palette.Accent;
                if (_isPressed)
                {
                    fill = ControlPaint.Dark(baseColor: fill, percOfDarkDark: PressedDarkening);
                }
                else if (isHoverLit)
                {
                    fill = ControlPaint.Light(baseColor: fill, percOfLightLight: HoverLightening);
                }

                return (fill, _palette.Accent, _palette.AccentText);
            }

            // Draw the secondary button on the surface, with the accent border and caption on hover or focus.
            var isLit = _isHovered || Focused;
            var secondaryFill = _isPressed ? _palette.Background : _palette.Surface;
            var secondaryBorder = isLit ? _palette.Accent : _palette.Border;
            var secondaryText = isHoverLit ? _palette.Accent : _palette.Text;

            return (secondaryFill, secondaryBorder, secondaryText);
        }

        // Sets the padding and the minimum size from the font height, so the button keeps its proportions at every DPI.
        private void UpdateSpacing()
        {
            // Give the caption a comfortable side padding and make every button at least as wide as five font heights.
            var height = Font.Height;
            Padding = new Padding(left: height / 2, top: 0, right: height / 2, bottom: 0);
            MinimumSize = new Size(width: height * 5, height: height + (height * 2 / 3));
        }
        #endregion
    }
}
