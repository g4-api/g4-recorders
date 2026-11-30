using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// The small chip that appears over a targeted element after the pointer rests on it, with one part per enabled
    /// builder mode: "+ Assert" and "+ Wait".
    /// </summary>
    /// <remarks>
    /// The chip never takes focus: it is created without activation and refuses activation on click, so the
    /// application keeps keyboard focus while the chip is shown. A left click raises <see cref="Pressed"/> with the mode
    /// of the clicked part, which opens the builder in that mode. The overlay UI thread owns the instance, sets its
    /// parts and size for the DPI of the monitor it appears on through <see cref="SetModes"/>, and positions it in
    /// physical pixels.
    /// </remarks>
    internal sealed class OverlayChipForm : Form
    {
        #region *** Constants    ***
        // Holds the chip font size in points at 100% scaling.
        private const float FontPoints = 9f;

        // Holds the horizontal padding around each caption in pixels at 100% scaling.
        private const int PaddingX = 8;

        // Holds the vertical padding around the captions in pixels at 100% scaling.
        private const int PaddingY = 3;
        #endregion

        #region *** Fields       ***
        // Holds the caption font for the current monitor scale; replaced when the scale changes.
        private Font _font;

        // Holds the modes of the shown parts, left to right, as the overlay set them.
        private string[] _modes = [];

        // Holds the width of each shown part in physical pixels, in the order of the modes.
        private int[] _partWidths = [];

        // Holds the monitor scale the font and size were computed for.
        private float _scale;

        /// <summary>
        /// Occurs when the user clicks a chip part with the left button.
        /// </summary>
        internal event EventHandler<OverlayChipPressedEventArgs> Pressed;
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
        /// Sets the parts the chip shows and computes its size for the monitor that shows a point.
        /// </summary>
        /// <param name="point">A point on the target monitor, in physical pixels.</param>
        /// <param name="modes">The modes to offer, left to right, from the <see cref="OverlayBuilderModes"/> values.</param>
        /// <returns>The chip size in physical pixels: the parts side by side, each sized to its caption.</returns>
        internal Size SetModes(Point point, string[] modes)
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

            // Keep the modes and measure each caption with the scaled padding on its sides, so a click maps to a part.
            _modes = modes ?? [];
            var padding = (int)Math.Ceiling(PaddingX * 2 * scale);
            var captions = _modes.Select(GetCaption).ToArray();
            _partWidths = [.. captions.Select(caption => TextRenderer.MeasureText(text: caption, font: _font).Width + padding)];

            // Size the chip to the parts side by side, as high as one caption with its padding.
            var textHeight = TextRenderer.MeasureText(text: "+", font: _font).Height;
            var height = textHeight + (int)Math.Ceiling(PaddingY * 2 * scale);
            return new Size(width: _partWidths.Sum(), height);
        }

        /// <summary>
        /// Shows the chip at the given bounds without activating it.
        /// </summary>
        /// <param name="bounds">The chip bounds in physical pixels, sized by <see cref="SetModes"/>.</param>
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

            // Place the window in physical pixels without activating it, then repaint the captions.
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
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            // Map the click to the part under it and report that part's mode.
            var index = OverlayPlacement.FindPartIndex(partWidths: _partWidths, x: e.X);
            if (index >= 0 && index < _modes.Length)
            {
                Pressed?.Invoke(this, new OverlayChipPressedEventArgs(mode: _modes[index]));
            }
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            // Draw each caption centered in its part, left to right.
            base.OnPaint(e);
            var font = _font ?? Font;
            var bounds = ClientRectangle;
            using var pen = new Pen(color: ControlPaint.Dark(BackColor));
            var left = 0;
            for (var index = 0; index < _modes.Length && index < _partWidths.Length; index++)
            {
                // Paint the caption, then a darker divider before every part but the first, so the parts read apart.
                var part = new Rectangle(x: left, y: 0, width: _partWidths[index], height: bounds.Height);
                TextRenderer.DrawText(
                    dc: e.Graphics,
                    text: GetCaption(_modes[index]),
                    font: font,
                    bounds: part,
                    foreColor: ForeColor,
                    flags: TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                if (index > 0)
                {
                    e.Graphics.DrawLine(pen, x1: left, y1: 0, x2: left, y2: bounds.Height);
                }

                left += _partWidths[index];
            }

            // Outline the whole chip, which separates it from light backgrounds.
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

        // Returns the caption of a mode's part, which names the action the part starts.
        private static string GetCaption(string mode)
        {
            return mode == OverlayBuilderModes.Wait ? "+ Wait" : "+ Assert";
        }
        #endregion
    }
}
