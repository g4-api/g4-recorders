using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// A whole-number input painted with the overlay palette, with up and down step buttons on its right.
    /// </summary>
    /// <remarks>
    /// Replaces <see cref="NumericUpDown"/>, whose step buttons Windows always draws in the light system style. The
    /// value is at least <see cref="Minimum"/> and has no upper limit other than <see cref="int.MaxValue"/>, so a wait
    /// of several minutes needs no setting change. The user can type the value, step it with the buttons, the arrow keys
    /// or the mouse wheel; typed text keeps only digits, and leaving the field writes the value back in its normal
    /// form. An empty field keeps the last value.
    /// </remarks>
    internal sealed class OverlayNumberField : OverlayTextField
    {
        #region *** Constants    ***
        /// <summary>
        /// The smallest value the field holds.
        /// </summary>
        internal const int Minimum = 1;

        // Holds the alpha of the accent wash on a hovered step button, about 15% of full opacity.
        private const int AccentWashAlpha = 38;

        // Identifies the lower step button, which steps the value down.
        private const int DownButton = 1;

        // Identifies no step button, when the pointer is outside the step column.
        private const int NoButton = -1;

        // Identifies the upper step button, which steps the value up.
        private const int UpButton = 0;
        #endregion

        #region *** Fields       ***
        // Holds the step button under the pointer: NoButton, UpButton or DownButton.
        private int _hoveredButton = NoButton;

        // Holds the last committed value, which an empty or unreadable field falls back to.
        private int _value = Minimum;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayNumberField"/> class holding the minimum value.
        /// </summary>
        public OverlayNumberField()
            : base(reservedHeights: 1f)
        {
            // Keep the text to digits, and step the value with the arrow keys and the mouse wheel.
            TextBox.KeyPress += (_, eventArgs) => eventArgs.Handled = !TestAcceptedKey(eventArgs.KeyChar);
            TextBox.KeyDown += (_, eventArgs) => InvokeArrowKeyStep(eventArgs);
            TextBox.MouseWheel += (_, eventArgs) => Step(direction: Math.Sign(eventArgs.Delta));
            TextBox.Leave += (_, _) => Value = ConvertToValue(text: TextBox.Text, fallback: _value);
            TextBox.Text = _value.ToString(CultureInfo.InvariantCulture);
        }
        #endregion

        #region *** Properties   ***
        /// <summary>
        /// Gets the amount one step adds or removes.
        /// </summary>
        /// <remarks>
        /// Set in code only; the designer never serializes it.
        /// </remarks>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal int Increment { get; init; } = 1000;

        /// <summary>
        /// Gets or sets the value: the typed text read as a whole number, kept at <see cref="Minimum"/> or above.
        /// </summary>
        /// <remarks>
        /// Reading never changes the text. Setting writes the value back as plain digits and becomes the fallback for
        /// an empty field. Set in code only; the designer never serializes it.
        /// </remarks>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal int Value
        {
            get => ConvertToValue(text: TextBox.Text, fallback: _value);
            set
            {
                // Keep the value in range, remember it as the fallback, and show it as plain digits.
                _value = Math.Max(Minimum, value);
                TextBox.Text = _value.ToString(CultureInfo.InvariantCulture);
            }
        }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Adds a number of steps to a value and keeps the result between <see cref="Minimum"/> and
        /// <see cref="int.MaxValue"/>.
        /// </summary>
        /// <param name="value">The current value.</param>
        /// <param name="delta">The amount to add; negative to subtract.</param>
        /// <returns>The new value in range.</returns>
        internal static int AddStep(int value, long delta)
        {
            // Add in 64 bits, so a step past the top or the bottom lands on the limit instead of wrapping.
            var sum = value + delta;

            return (int)Math.Clamp(value: sum, min: Minimum, max: int.MaxValue);
        }

        /// <summary>
        /// Reads typed text as a value: only its digits count, a number past <see cref="int.MaxValue"/> becomes
        /// <see cref="int.MaxValue"/>, a number below <see cref="Minimum"/> becomes <see cref="Minimum"/>, and text
        /// without digits gives the fallback.
        /// </summary>
        /// <param name="text">The typed text.</param>
        /// <param name="fallback">The value for text without digits.</param>
        /// <returns>The value in range.</returns>
        internal static int ConvertToValue(string text, int fallback)
        {
            // Keep the digits only, so pasted text with spaces or separators still reads as the number it shows.
            var allDigits = new string([.. (text ?? string.Empty).Where(char.IsAsciiDigit)]);
            if (allDigits.Length == 0)
            {
                return Math.Max(Minimum, fallback);
            }

            // Treat a number too long for 32 bits as the largest value, and anything smaller as at least the minimum.
            var digits = allDigits.TrimStart('0');
            var isTooLong = digits.Length > 10 || (digits.Length == 10 && TestAboveInt32(digits));
            if (isTooLong)
            {
                return int.MaxValue;
            }

            var value = digits.Length == 0 ? 0 : int.Parse(digits, CultureInfo.InvariantCulture);

            return Math.Max(Minimum, value);

            // Tests whether ten digits hold a number above the largest 32-bit value.
            static bool TestAboveInt32(string tenDigits)
            {
                // Read the digits as a 64-bit number, which always holds ten digits.
                return long.Parse(tenDigits, CultureInfo.InvariantCulture) > int.MaxValue;
            }
        }

        /// <inheritdoc />
        protected override void OnMouseDown(MouseEventArgs e)
        {
            // Find the step button under the press; other buttons and presses outside the column do nothing.
            base.OnMouseDown(e);
            var button = FindButton(location: e.Location);
            var isStepPress = e.Button == MouseButtons.Left && button != NoButton;
            if (!isStepPress)
            {
                return;
            }

            // Keep the keyboard in the text box, then step the value in the pressed direction.
            TextBox.Focus();
            Step(direction: button == UpButton ? 1 : -1);
        }

        /// <inheritdoc />
        protected override void OnMouseLeave(EventArgs e)
        {
            // Clear the lit step button when the pointer leaves the field.
            base.OnMouseLeave(e);
            SetHoveredButton(button: NoButton);
        }

        /// <inheritdoc />
        protected override void OnMouseMove(MouseEventArgs e)
        {
            // Light the step button under the pointer.
            base.OnMouseMove(e);
            SetHoveredButton(button: FindButton(location: e.Location));
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            // Paint the field and its border first, then the step column inside the border.
            base.OnPaint(e);
            var column = GetButtonColumn();
            if (column.Width <= 0)
            {
                return;
            }

            // Separate the column from the text, light the hovered half, and draw an arrow in each half.
            using var pen = new Pen(Palette.Border);
            var top = new Point(x: column.Left, y: column.Top);
            var bottom = new Point(x: column.Left, y: column.Bottom - 1);
            e.Graphics.DrawLine(pen, top, bottom);
            foreach (var button in new[] { UpButton, DownButton })
            {
                // Fill the hovered half with a light accent wash, or the highlight color in High Contrast.
                var half = GetButtonBounds(column, button);
                var isHovered = button == _hoveredButton && Enabled;
                if (isHovered)
                {
                    var accent = Palette.Accent;
                    var accentWash = Color.FromArgb(alpha: AccentWashAlpha, baseColor: accent);
                    var wash = Palette.IsHighContrast ? Palette.HighlightBackground : accentWash;
                    using var brush = new SolidBrush(wash);
                    e.Graphics.FillRectangle(brush, half);
                }

                // Draw the arrow in the text color, the accent when hovered, and muted when disabled.
                var arrowColor = GetArrowColor(isHovered);
                var isUp = button == UpButton;
                var arrow = NewArrow(bounds: half, isUp, fontHeight: Font.Height);
                using var arrowBrush = new SolidBrush(arrowColor);
                e.Graphics.FillPolygon(arrowBrush, arrow);
            }
        }

        // Finds the step button at a point: UpButton, DownButton, or NoButton outside the step column.
        private int FindButton(Point location)
        {
            // Report no button for a point outside the step column.
            var column = GetButtonColumn();
            if (!column.Contains(location))
            {
                return NoButton;
            }

            // Split the column at its middle; the upper half steps up.
            var middle = column.Top + (column.Height / 2);

            return location.Y < middle ? UpButton : DownButton;
        }

        // Gets the arrow color of a step button for its state.
        private Color GetArrowColor(bool isHovered)
        {
            // Mute both arrows of a disabled field, and light the hovered one.
            if (!Enabled)
            {
                return Palette.MutedText;
            }

            if (isHovered)
            {
                return Palette.IsHighContrast ? Palette.HighlightText : Palette.Accent;
            }

            return Palette.Text;
        }

        // Gets the bounds of one step button inside the column: the upper half for up, the lower half for down.
        private static Rectangle GetButtonBounds(Rectangle column, int button)
        {
            // Give the upper half the rounding remainder, so the halves cover the column without a gap.
            var upperHeight = (column.Height + 1) / 2;
            var left = column.Left + 1;
            var width = column.Width - 1;
            var lowerTop = column.Top + upperHeight;
            var lowerHeight = column.Height - upperHeight;

            return button == UpButton
                ? new Rectangle(x: left, y: column.Top, width, height: upperHeight)
                : new Rectangle(x: left, y: lowerTop, width, height: lowerHeight);
        }

        // Gets the step column inside the border, as wide as the reserved width.
        private Rectangle GetButtonColumn()
        {
            // Keep the one-pixel border free on every side.
            var width = Math.Min(ReservedWidth, Math.Max(0, Width - 2));
            var height = Math.Max(0, Height - 2);

            return new Rectangle(x: Width - 1 - width, y: 1, width, height);
        }

        // Steps the value with the Up and Down keys, like NumericUpDown.
        private void InvokeArrowKeyStep(KeyEventArgs eventArgs)
        {
            // Ignore every other key, which the text box handles as typing.
            var direction = eventArgs.KeyCode switch
            {
                Keys.Up => 1,
                Keys.Down => -1,
                _ => 0
            };
            if (direction == 0)
            {
                return;
            }

            // Step and swallow the key, so the caret does not move.
            Step(direction);
            eventArgs.Handled = true;
            eventArgs.SuppressKeyPress = true;
        }

        // Creates a small triangle centered in a step button, pointing up or down.
        private static Point[] NewArrow(Rectangle bounds, bool isUp, int fontHeight)
        {
            // Size the arrow from the font height, so it scales with the DPI like the text.
            var half = Math.Max(2, fontHeight / 6);
            var centerX = bounds.Left + (bounds.Width / 2);
            var centerY = bounds.Top + (bounds.Height / 2);
            var tip = isUp ? centerY - half : centerY + half;
            var foot = isUp ? centerY + (half / 2) : centerY - (half / 2);

            return
            [
                new Point(x: centerX - half, y: foot),
                new Point(x: centerX + half, y: foot),
                new Point(x: centerX, y: tip)
            ];
        }

        // Sets the lit step button and repaints when it changed.
        private void SetHoveredButton(int button)
        {
            // Skip the repaint when the pointer stays on the same button.
            if (_hoveredButton == button)
            {
                return;
            }

            // Keep the new button and repaint the column.
            _hoveredButton = button;
            Invalidate();
        }

        // Adds one increment in a direction and shows the result, keeping the caret at the end.
        private void Step(int direction)
        {
            // Ignore a zero direction, which a mouse wheel can report.
            if (direction == 0)
            {
                return;
            }

            // Write the stepped value and move the caret after it, so typing continues at the end.
            Value = AddStep(value: Value, delta: (long)Increment * direction);
            TextBox.SelectionStart = TextBox.TextLength;
        }

        // Tests whether a typed character is accepted: a digit or a control character such as Backspace.
        private static bool TestAcceptedKey(char character)
        {
            return char.IsControl(character) || char.IsAsciiDigit(character);
        }
        #endregion
    }
}
