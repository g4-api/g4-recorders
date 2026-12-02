using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// The title bar of a borderless overlay window: the window title on the left and a square close button on the
    /// right, painted with the overlay palette.
    /// </summary>
    /// <remarks>
    /// The bar replaces the Windows title bar, whose close button and rounded frame cannot be styled. The close button
    /// is as wide as the button column of the inputs, and the bar is as high as that button plus the text inset above
    /// and below it, so the button keeps the same distance from the top, the bottom and the right edge at any DPI. The
    /// close button behaves like a secondary button: its border turns to the accent under the pointer and its fill
    /// darkens while pressed. Every other point of the bar passes its hit test to the window, which treats it as the
    /// caption, so the user moves the window by dragging the bar. The title is <see cref="Control.Text"/>, drawn from
    /// <see cref="Control.Padding"/> on the left. The owner sets the palette through <see cref="SetPalette"/> each time
    /// the window opens.
    /// </remarks>
    internal sealed class OverlayTitleBar : Control
    {
        #region *** Fields       ***
        // Indicates whether a left press started on the close button and is still held; a release over the button then
        // closes the window, and the fill darkens while the pointer stays over it.
        private bool _isCloseArmed;

        // Indicates whether the pointer is over the close button, which lights its border.
        private bool _isCloseHovered;

        // Holds the palette in effect; the G4 palette until the owner sets one.
        private OverlayPalette _palette = OverlayTheme.G4;

        /// <summary>
        /// Occurs when the user clicks the close button with the left button.
        /// </summary>
        internal event EventHandler CloseClicked;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayTitleBar"/> class as a self-painted bar.
        /// </summary>
        public OverlayTitleBar()
        {
            // Paint the bar with buffering, repaint it when its size changes, and keep it out of the tab order, because
            // Esc and the Cancel button close the window from the keyboard.
            const ControlStyles styles = ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.UserPaint;
            SetStyle(flag: styles, value: true);
            AccessibleRole = AccessibleRole.TitleBar;
            AutoSize = true;
            TabStop = false;
        }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Sets the palette the bar paints with and repaints it.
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
        public override Size GetPreferredSize(Size proposedSize)
        {
            // Ask for room for the title and the close button with its gap on both sides, as high as the button with
            // its gaps, so the window never cuts the title.
            var (closeSize, gap) = GetCloseMetrics(fontHeight: Font.Height);
            var titleWidth = TextRenderer.MeasureText(text: Text, font: Font).Width;
            var width = Padding.Left + titleWidth + gap + closeSize + gap;

            return new Size(width, height: closeSize + (gap * 2));
        }

        /// <inheritdoc />
        protected override void OnFontChanged(EventArgs e)
        {
            // Resize with the font, which grows with the monitor DPI.
            base.OnFontChanged(e);
            Parent?.PerformLayout();
        }

        /// <inheritdoc />
        protected override void OnMouseDown(MouseEventArgs e)
        {
            // Arm the close button when the left button goes down on it.
            base.OnMouseDown(e);
            var close = GetCloseBounds(barWidth: Width, fontHeight: Font.Height);
            var isOverClose = close.Contains(e.Location);
            var isArmed = isOverClose && e.Button == MouseButtons.Left;
            SetCloseState(isHovered: isOverClose, isArmed);
        }

        /// <inheritdoc />
        protected override void OnMouseLeave(EventArgs e)
        {
            // Unlight the close button when the pointer leaves it; a held press stays armed.
            base.OnMouseLeave(e);
            SetCloseState(isHovered: false, isArmed: _isCloseArmed);
        }

        /// <inheritdoc />
        protected override void OnMouseMove(MouseEventArgs e)
        {
            // Light the close button under the pointer; a held press stays armed while the pointer moves away and back.
            base.OnMouseMove(e);
            var close = GetCloseBounds(barWidth: Width, fontHeight: Font.Height);
            var isOverClose = close.Contains(e.Location);
            SetCloseState(isHovered: isOverClose, isArmed: _isCloseArmed);
        }

        /// <inheritdoc />
        protected override void OnMouseUp(MouseEventArgs e)
        {
            // Close only when the press started on the close button and the left button is released over it.
            base.OnMouseUp(e);
            var close = GetCloseBounds(barWidth: Width, fontHeight: Font.Height);
            var isOverClose = close.Contains(e.Location);
            var isClick = _isCloseArmed && e.Button == MouseButtons.Left && isOverClose;
            SetCloseState(isHovered: isOverClose, isArmed: false);
            if (isClick)
            {
                CloseClicked?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            // Fill the bar and draw the title, vertically centered, from the left padding up to the close button.
            base.OnPaint(e);
            e.Graphics.Clear(_palette.Header);
            var close = GetCloseBounds(barWidth: Width, fontHeight: Font.Height);
            var titleBounds = new Rectangle(
                x: Padding.Left,
                y: 0,
                width: Math.Max(0, close.Left - Padding.Left),
                height: Height
            );
            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(
                dc: e.Graphics,
                text: Text,
                font: Font,
                bounds: titleBounds,
                foreColor: _palette.Text,
                flags
            );

            // Darken the close button while a press on it is held under the pointer, as a secondary button does.
            var isPressedUnderPointer = _isCloseArmed && _isCloseHovered;
            if (isPressedUnderPointer)
            {
                using var fill = new SolidBrush(_palette.Background);
                e.Graphics.FillRectangle(fill, close);
            }

            // Outline the close button in the accent while the pointer is over it.
            if (_isCloseHovered)
            {
                using var border = new Pen(_palette.Accent);
                var outlineSize = new Size(width: close.Width - 1, height: close.Height - 1);
                var outline = new Rectangle(location: close.Location, size: outlineSize);
                e.Graphics.DrawRectangle(border, outline);
            }

            // Work out the cross: two diagonals a quarter of the font height from the button center, with a stroke of a
            // whole number of pixels, which keeps the lines sharp.
            var arm = Font.Height / 4f;
            var centerX = close.Left + (close.Width / 2f);
            var centerY = close.Top + (close.Height / 2f);
            var topLeft = new PointF(x: centerX - arm, y: centerY - arm);
            var topRight = new PointF(x: centerX + arm, y: centerY - arm);
            var bottomLeft = new PointF(x: centerX - arm, y: centerY + arm);
            var bottomRight = new PointF(x: centerX + arm, y: centerY + arm);
            var strokeWidth = Math.Max(1f, MathF.Round(Font.Height / 12f));

            // Draw the cross in the text color with smooth edges, then give the surface its previous smoothing mode
            // back, even when drawing fails.
            var previousMode = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using var cross = new Pen(_palette.Text, strokeWidth);
                e.Graphics.DrawLine(cross, topLeft, bottomRight);
                e.Graphics.DrawLine(cross, bottomLeft, topRight);
            }
            finally
            {
                e.Graphics.SmoothingMode = previousMode;
            }
        }

        /// <inheritdoc />
        protected override void OnTextChanged(EventArgs e)
        {
            // Repaint the new title and let the window grow or shrink to fit it.
            base.OnTextChanged(e);
            Invalidate();
            Parent?.PerformLayout();
        }

        /// <inheritdoc />
        protected override void OnVisibleChanged(EventArgs e)
        {
            // Return the close button to rest when the window hides, because the pointer that lit it is gone and the
            // next session starts unlit.
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                SetCloseState(isHovered: false, isArmed: false);
            }
        }

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            // Pass every hit test outside the close button to the window below in the same thread, the owning form,
            // which reports it as the caption, so dragging the bar moves the window.
            if (m.Msg == OverlayNativeMethods.WmNcHitTest)
            {
                var point = PointToClient(OverlayNativeMethods.GetScreenPoint(m.LParam));
                var close = GetCloseBounds(barWidth: Width, fontHeight: Font.Height);
                var isOverClose = close.Contains(point);
                if (!isOverClose)
                {
                    m.Result = new IntPtr(OverlayNativeMethods.HtTransparent);

                    return;
                }
            }

            base.WndProc(ref m);
        }

        // Sets the hover and armed states of the close button and repaints the bar when either changed.
        private void SetCloseState(bool isHovered, bool isArmed)
        {
            // Skip the repaint while nothing changes, because mouse moves repeat.
            if (_isCloseHovered == isHovered && _isCloseArmed == isArmed)
            {
                return;
            }

            // Keep the new states and repaint the button.
            _isCloseArmed = isArmed;
            _isCloseHovered = isHovered;
            Invalidate();
        }

        // Gets the close button bounds in a bar of a width: a square at the right, with the same gap above, below and
        // to its right.
        private static Rectangle GetCloseBounds(int barWidth, int fontHeight)
        {
            // Place the square one gap in from the right and the top edges.
            var (closeSize, gap) = GetCloseMetrics(fontHeight);
            var location = new Point(x: barWidth - gap - closeSize, y: gap);

            return new Rectangle(location, size: new Size(width: closeSize, height: closeSize));
        }

        // Gets the close button size, as wide as the button column of the inputs, and the gap around it, which is the
        // text inset of the inputs; both follow the font height.
        private static (int CloseSize, int Gap) GetCloseMetrics(int fontHeight)
        {
            return (OverlayGlyphs.GetButtonWidth(fontHeight), OverlayGlyphs.GetTextInset(fontHeight));
        }
        #endregion
    }
}
