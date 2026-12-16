using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// The switch in the builder title bar that picks the step type: an assertion or a wait.
    /// </summary>
    /// <remarks>
    /// The switch draws two parts side by side, each with the icon of its step type and its caption. The selected part
    /// is filled in the accent; the part under the pointer, and the selected part while the switch has keyboard focus,
    /// take an accent border. A click selects a part, and so do the Left and Right keys. <see cref="ModeChanged"/> is
    /// raised only when the selection really changes. The overlay UI thread owns the instance.
    /// </remarks>
    internal sealed class OverlayModeSwitch : Control
    {
        #region *** Constants    ***
        // Identifies no part, when the pointer is not over the switch.
        private const int NoPart = -1;

        // Holds the modes of the two parts, left to right.
        private static readonly string[] Modes = [OverlayBuilderModes.Assertion, OverlayBuilderModes.Wait];
        #endregion

        #region *** Fields       ***
        // Holds the index of the part under the pointer, or NoPart.
        private int _hoveredIndex = NoPart;

        // Holds the selected mode, one of the OverlayBuilderModes values.
        private string _mode = OverlayBuilderModes.Assertion;

        // Holds the palette in effect; the G4 palette until the owner sets one.
        private OverlayPalette _palette = OverlayTheme.G4;

        /// <summary>
        /// Occurs when the user selects the other step type.
        /// </summary>
        internal event EventHandler ModeChanged;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayModeSwitch"/> class with the assertion part selected.
        /// </summary>
        public OverlayModeSwitch()
        {
            // Paint the switch with buffering and let it take the keyboard focus, so the arrow keys can change it.
            const ControlStyles styles = ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.UserPaint;
            SetStyle(flag: styles, value: true);
            AccessibleName = "Step type";
            AccessibleRole = AccessibleRole.Grouping;
            AutoSize = true;
            TabStop = true;
        }
        #endregion

        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the selected mode, one of the <see cref="OverlayBuilderModes"/> values.
        /// </summary>
        /// <remarks>
        /// Setting the mode from code repaints the switch and never raises <see cref="ModeChanged"/>, so the builder
        /// can open in a mode without handling its own change.
        /// </remarks>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal string Mode
        {
            get => _mode;
            set
            {
                _mode = value == OverlayBuilderModes.Wait ? OverlayBuilderModes.Wait : OverlayBuilderModes.Assertion;
                Invalidate();
            }
        }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the caption of a mode's part.
        /// </summary>
        /// <param name="mode">The mode, one of the <see cref="OverlayBuilderModes"/> values.</param>
        /// <returns>The caption: Wait for the wait mode and Assert for every other mode.</returns>
        internal static string GetCaption(string mode)
        {
            return mode == OverlayBuilderModes.Wait ? "Wait" : "Assert";
        }

        /// <summary>
        /// Gets the width of one part for a caption width: the icon, a gap, the caption, and a padding on both sides.
        /// </summary>
        /// <param name="captionWidth">The measured caption width in pixels.</param>
        /// <param name="fontHeight">The height of the caption font in pixels.</param>
        /// <returns>The part width in pixels.</returns>
        internal static int GetPartWidth(int captionWidth, int fontHeight)
        {
            // Scale the padding and the gap with the font, which grows with the monitor DPI.
            var padding = GetPadding(fontHeight);
            var gap = GetGap(fontHeight);

            return padding + OverlayIcons.GetIconSize(fontHeight) + gap + captionWidth + padding;
        }

        /// <summary>
        /// Applies a palette and repaints the switch.
        /// </summary>
        /// <param name="palette">The palette to paint with.</param>
        /// <exception cref="ArgumentNullException">The palette is missing.</exception>
        internal void SetPalette(OverlayPalette palette)
        {
            // Reject a missing palette, which is a caller error.
            ArgumentNullException.ThrowIfNull(argument: palette);

            // Keep the palette and repaint, so the next paint uses its colors.
            _palette = palette;
            Invalidate();
        }

        /// <inheritdoc />
        public override Size GetPreferredSize(Size proposedSize)
        {
            // Ask for both parts side by side, as high as one caption with a small padding above and below.
            var widths = GetPartWidths();
            var height = Font.Height + (GetPadding(fontHeight: Font.Height) / 2);

            return new Size(width: widths[0] + widths[1], height);
        }

        /// <inheritdoc />
        protected override bool IsInputKey(Keys keyData)
        {
            // Keep the Left and Right keys, which WinForms would otherwise use to move the focus.
            return keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);
        }

        /// <inheritdoc />
        protected override void OnFontChanged(EventArgs e)
        {
            // Resize with the font, which grows with the monitor DPI.
            base.OnFontChanged(e);
            Parent?.PerformLayout();
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnGotFocus(EventArgs e)
        {
            // Show the keyboard focus on the selected part.
            base.OnGotFocus(e);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnKeyDown(KeyEventArgs e)
        {
            // Select the first part with Left and the second with Right, as a pair of option buttons does.
            base.OnKeyDown(e);
            if (e.KeyCode is not (Keys.Left or Keys.Right))
            {
                return;
            }

            SetMode(mode: e.KeyCode == Keys.Left ? Modes[0] : Modes[1]);
            e.Handled = true;
        }

        /// <inheritdoc />
        protected override void OnLostFocus(EventArgs e)
        {
            // Remove the keyboard focus mark.
            base.OnLostFocus(e);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnMouseDown(MouseEventArgs e)
        {
            // Select the part under the left button and take the focus, as a button does.
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            Focus();
            SetMode(mode: Modes[FindPartIndex(x: e.X)]);
        }

        /// <inheritdoc />
        protected override void OnMouseLeave(EventArgs e)
        {
            // Unlight the parts when the pointer leaves the switch.
            base.OnMouseLeave(e);
            SetHoveredIndex(index: NoPart);
        }

        /// <inheritdoc />
        protected override void OnMouseMove(MouseEventArgs e)
        {
            // Light the part under the pointer, so the user sees what a click selects.
            base.OnMouseMove(e);
            SetHoveredIndex(index: FindPartIndex(x: e.X));
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            // Draw each part: the selected one filled in the accent, the other on the surface in muted text.
            base.OnPaint(e);
            var widths = GetPartWidths();
            var left = 0;
            for (var index = 0; index < Modes.Length; index++)
            {
                var part = new Rectangle(x: left, y: 0, width: widths[index], height: Height);
                WritePart(graphics: e.Graphics, part, index);
                left += widths[index];
            }
        }

        // Finds the part at a horizontal position: the first part left of the divider and the second from it on.
        private int FindPartIndex(int x)
        {
            return x < GetPartWidths()[0] ? 0 : 1;
        }

        // Measures both parts for the current font.
        private int[] GetPartWidths()
        {
            var fontHeight = Font.Height;
            var assertWidth = TextRenderer.MeasureText(text: GetCaption(Modes[0]), font: Font).Width;
            var waitWidth = TextRenderer.MeasureText(text: GetCaption(Modes[1]), font: Font).Width;

            return [GetPartWidth(assertWidth, fontHeight), GetPartWidth(waitWidth, fontHeight)];
        }

        // Lights a part and repaints when the lit part changed, because mouse moves repeat.
        private void SetHoveredIndex(int index)
        {
            if (_hoveredIndex == index)
            {
                return;
            }

            _hoveredIndex = index;
            Invalidate();
        }

        // Selects a mode on the user's request and reports it when it really changed.
        private void SetMode(string mode)
        {
            if (_mode == mode)
            {
                return;
            }

            _mode = mode;
            Invalidate();
            ModeChanged?.Invoke(this, EventArgs.Empty);
        }

        // Draws one part: its fill, its border, its icon and its caption, in the colors of its state.
        private void WritePart(Graphics graphics, Rectangle part, int index)
        {
            // Pick the colors: the selected part is filled in the accent; the other rests on the surface.
            var isSelected = Modes[index] == _mode;
            var isLit = index == _hoveredIndex || (isSelected && Focused);
            var fill = isSelected ? _palette.Accent : _palette.Surface;
            var text = isSelected ? _palette.AccentText : _palette.MutedText;
            var border = isSelected || isLit ? _palette.Accent : _palette.BorderSoft;

            // Fill the part and close its border; the parts share the line between them.
            using var fillBrush = new SolidBrush(fill);
            using var borderPen = new Pen(border);
            graphics.FillRectangle(fillBrush, part);
            var outlineSize = new Size(width: part.Width - 1, height: part.Height - 1);
            graphics.DrawRectangle(borderPen, new Rectangle(location: part.Location, size: outlineSize));

            // Mark the keyboard focus with a second inner line in the caption color, which shows on the accent fill.
            if (isSelected && Focused)
            {
                using var focusPen = new Pen(text);
                var inner = new Rectangle(x: part.X + 2, y: part.Y + 2, width: part.Width - 5, height: part.Height - 5);
                graphics.DrawRectangle(focusPen, inner);
            }

            // Draw the icon at the left padding, vertically centered, then the caption after a gap.
            var fontHeight = Font.Height;
            var iconSize = OverlayIcons.GetIconSize(fontHeight);
            var iconArea = new Rectangle(
                x: part.X + GetPadding(fontHeight),
                y: part.Y + ((part.Height - iconSize) / 2),
                width: iconSize,
                height: iconSize);
            OverlayIcons.WriteIcon(graphics, new OverlayIcons.WriteIconOptions
            {
                Area = iconArea,
                Color = text,
                Mode = Modes[index]
            });

            var captionLeft = iconArea.Right + GetGap(fontHeight);
            var captionBounds = Rectangle.FromLTRB(left: captionLeft, top: part.Top, right: part.Right, bottom: part.Bottom);
            TextRenderer.DrawText(
                dc: graphics,
                text: GetCaption(Modes[index]),
                font: Font,
                bounds: captionBounds,
                foreColor: text,
                flags: TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        // Gets the gap between an icon and its caption: a third of the font height.
        private static int GetGap(int fontHeight) => Math.Max(3, fontHeight / 3);

        // Gets the padding on each side of a part: two thirds of the font height.
        private static int GetPadding(int fontHeight) => Math.Max(6, fontHeight * 2 / 3);
        #endregion
    }
}
