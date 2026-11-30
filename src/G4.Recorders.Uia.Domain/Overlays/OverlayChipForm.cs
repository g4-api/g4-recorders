using System;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// The small "+ Assert" chip that appears over a targeted element after the pointer rests on it.
    /// </summary>
    /// <remarks>
    /// The chip never takes focus: it is created without activation and refuses activation on click, so the
    /// application keeps keyboard focus while the chip is shown. A left click raises <see cref="Pressed"/>, which opens
    /// the assertion builder. The overlay UI thread owns the instance, sizes it for the DPI of the monitor it appears
    /// on, and positions it in physical pixels.
    /// </remarks>
    internal sealed class OverlayChipForm : Form
    {
        #region *** Constants    ***
        // Holds the chip caption, which names the action the chip starts.
        private const string Caption = "+ Assert";

        // Holds the chip font size in points at 100% scaling.
        private const float FontPoints = 9f;

        // Holds the horizontal padding around the caption in pixels at 100% scaling.
        private const int PaddingX = 8;

        // Holds the vertical padding around the caption in pixels at 100% scaling.
        private const int PaddingY = 3;
        #endregion

        #region *** Fields       ***
        // Holds the caption font for the current monitor scale; replaced when the scale changes.
        private Font _font;

        // Holds the monitor scale the font and size were computed for.
        private float _scale;

        /// <summary>
        /// Occurs when the user clicks the chip with the left button.
        /// </summary>
        internal event EventHandler Pressed;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayChipForm"/> class as a hidden, borderless window.
        /// </summary>
        public OverlayChipForm()
        {
            // Configure a bare window the overlay positions itself, outside the taskbar and DPI scaling.
            AutoScaleMode = AutoScaleMode.None;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.None;
            ForeColor = Color.White;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
        }
        #endregion

        #region *** Properties   ***
        /// <inheritdoc />
        protected override CreateParams CreateParams
        {
            get
            {
                // Never activate the chip and keep it out of Alt+Tab, so the application keeps focus.
                var parameters = base.CreateParams;
                parameters.ExStyle |= OverlayNativeMethods.WsExNoActivate |
                    OverlayNativeMethods.WsExToolWindow |
                    OverlayNativeMethods.WsExTopmost;
                return parameters;
            }
        }

        /// <inheritdoc />
        protected override bool ShowWithoutActivation => true;
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Computes the chip size for the monitor that shows a point.
        /// </summary>
        /// <param name="point">A point on the target monitor, in physical pixels.</param>
        /// <returns>The chip size in physical pixels.</returns>
        internal Size GetChipSize(Point point)
        {
            // Rebuild the font only when the monitor scale changed.
            var scale = OverlayNativeMethods.GetScale(point);
            if (_font == null || Math.Abs(scale - _scale) > 0.01f)
            {
                var pixels = FontPoints * scale * 96f / 72f;
                _font?.Dispose();
                _font = new Font(familyName: "Segoe UI", emSize: pixels, style: FontStyle.Bold, unit: GraphicsUnit.Pixel);
                _scale = scale;
            }

            // Measure the caption and add the scaled padding on every side.
            var text = TextRenderer.MeasureText(text: Caption, font: _font);
            var width = text.Width + (int)Math.Ceiling(PaddingX * 2 * scale);
            var height = text.Height + (int)Math.Ceiling(PaddingY * 2 * scale);
            return new Size(width, height);
        }

        /// <summary>
        /// Shows the chip at the given bounds without activating it.
        /// </summary>
        /// <param name="bounds">The chip bounds in physical pixels.</param>
        /// <param name="color">The chip background, which matches the frame.</param>
        internal void ShowChip(Rectangle bounds, Color color)
        {
            // Paint with the frame color so the chip reads as part of the frame.
            BackColor = color;

            // Show at the bounds first, because the first WinForms show applies the stored bounds.
            if (!Visible)
            {
                Bounds = bounds;
                Show();
            }

            // Place the window in physical pixels without activating it, then repaint the caption.
            OverlayNativeMethods.SetWindowPos(
                hWnd: Handle,
                hWndInsertAfter: OverlayNativeMethods.HwndTopmost,
                x: bounds.X,
                y: bounds.Y,
                cx: bounds.Width,
                cy: bounds.Height,
                uFlags: OverlayNativeMethods.SwpNoActivate | OverlayNativeMethods.SwpShowWindow);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            // Release the caption font together with the window.
            if (disposing)
            {
                _font?.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <inheritdoc />
        protected override void OnMouseUp(MouseEventArgs e)
        {
            // Open the builder on a left click; other buttons do nothing.
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
            {
                Pressed?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            // Draw the caption centered, with a darker outline that separates the chip from light backgrounds.
            base.OnPaint(e);
            var font = _font ?? Font;
            var bounds = ClientRectangle;
            TextRenderer.DrawText(
                dc: e.Graphics,
                text: Caption,
                font: font,
                bounds: bounds,
                foreColor: ForeColor,
                flags: TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            using var pen = new Pen(color: ControlPaint.Dark(BackColor));
            e.Graphics.DrawRectangle(pen, x: 0, y: 0, width: bounds.Width - 1, height: bounds.Height - 1);
        }

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            // Never activate on a click and never let WinForms rescale the chip when it moves to another monitor.
            if (m.Msg == OverlayNativeMethods.WmMouseActivate)
            {
                m.Result = OverlayNativeMethods.MaNoActivate;
                return;
            }

            if (m.Msg == OverlayNativeMethods.WmDpiChanged)
            {
                m.Result = IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);
        }
        #endregion
    }
}
