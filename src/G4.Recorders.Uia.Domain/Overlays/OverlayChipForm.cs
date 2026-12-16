using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

using G4.Recorders.Uia.Domain.Overlays.Controls;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// The small chip that appears over a targeted element after the pointer rests on it: a caption that names the
    /// element, then one part per enabled builder mode, "Assert" and "Wait", each with the icon of its step type.
    /// </summary>
    /// <remarks>
    /// The chip never takes focus: it is created without activation and refuses activation on click, so the
    /// application keeps keyboard focus while the chip is shown. A left click raises <see cref="Pressed"/> with the mode
    /// of the clicked part, which opens the builder in that mode. The overlay UI thread owns the instance, sets its
    /// parts and size for the DPI of the monitor it appears on through <see cref="SetParts"/>, and positions it in
    /// physical pixels. The caption is not a part: it only names the element and takes no click. The parts sit on the
    /// top edge of the frame and look and behave like the secondary builder
    /// buttons: the surface with a closed border and a regular caption in the text color, the whole border of the part
    /// under the pointer in the frame color, and a darker fill while pressed. As with a button, a click counts only
    /// when the press and the release fall on the same part. With Windows High Contrast on, the system colors replace
    /// the palette and the system highlight replaces the frame color.
    /// </remarks>
    internal sealed class OverlayChipForm : Form
    {
        #region *** Constants    ***
        // Holds the size of the element caption font as a fraction of the part font.
        private const float CaptionFontRatio = 0.92f;

        // Holds the chip font size in points at 100% scaling.
        private const float FontPoints = 9f;

        // Holds the longest element caption the chip shows; a longer one is cut with an ellipsis.
        private const int MaximumCaptionLength = 32;

        // Identifies no chip part, matching the value OverlayPlacement.FindPartIndex returns for a chip without parts.
        private const int NoPart = -1;

        // Holds the horizontal padding around each caption in pixels at 100% scaling.
        private const int PaddingX = 8;

        // Holds the vertical padding around the captions in pixels at 100% scaling.
        private const int PaddingY = 3;
        #endregion

        #region *** Fields       ***
        // Holds the border color of the hovered part: the frame color, or the system highlight in High Contrast.
        private Color _accent = OverlayTheme.G4.Accent;

        // Holds the element caption shown before the parts, or an empty text for none.
        private string _caption = string.Empty;

        // Holds the font of the element caption for the current monitor scale; replaced when the scale changes.
        private Font _captionFont;

        // Holds the width of the element caption block in physical pixels; zero without a caption.
        private int _captionWidth;

        // Holds the caption font for the current monitor scale; replaced when the scale changes.
        private Font _font;

        // Holds the index of the part under the pointer, or NoPart when the pointer is not over the chip.
        private int _hoveredIndex = NoPart;

        // Holds the modes of the shown parts, left to right, as the overlay set them.
        private string[] _modes = [];

        // Holds the palette of the current show; the G4 palette until the first show.
        private OverlayPalette _palette = OverlayTheme.G4;

        // Holds the width of each shown part in physical pixels, in the order of the modes.
        private int[] _partWidths = [];

        // Holds the index of the part the left button went down on, or NoPart; it darkens while the pointer is over it.
        private int _pressedIndex = NoPart;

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
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.None;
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
        /// <param name="caption">The element description shown before the parts, or null or empty for none.</param>
        /// <returns>
        /// The chip size in physical pixels: the caption and the parts side by side, each part sized to its icon and
        /// caption.
        /// </returns>
        internal Size SetParts(Point point, string[] modes, string caption)
        {
            // Rebuild the font only when the monitor scale changed.
            var scale = OverlayNativeMethods.GetScale(point);
            if (_font == null || Math.Abs(scale - _scale) > 0.01f)
            {
                var pixels = FontPoints * scale * 96f / 72f;
                _font?.Dispose();
                _captionFont?.Dispose();
                _font = new Font(
                    familyName: "Segoe UI",
                    emSize: pixels,
                    style: FontStyle.Regular,
                    unit: GraphicsUnit.Pixel
                );
                _captionFont = new Font(
                    familyName: "Consolas",
                    emSize: pixels * CaptionFontRatio,
                    style: FontStyle.Regular,
                    unit: GraphicsUnit.Pixel
                );
                _scale = scale;
            }

            // Keep the modes and measure each part: the scaled padding, the icon, a gap and the caption, so a click
            // maps to a part.
            _modes = modes ?? [];
            var padding = (int)Math.Ceiling(PaddingX * 2 * scale);
            var fontHeight = _font.Height;
            var iconWidth = OverlayIcons.GetIconSize(fontHeight) + GetIconGap(fontHeight);
            var captions = _modes.Select(OverlayModeSwitch.GetCaption).ToArray();
            _partWidths =
            [
                .. captions.Select(text => TextRenderer.MeasureText(text, font: _font).Width + padding + iconWidth)
            ];

            // Keep the element caption, cut to a length that keeps the chip compact, and measure its block.
            var trimmedCaption = (caption ?? string.Empty).Trim();
            _caption = trimmedCaption.Length > MaximumCaptionLength
                ? string.Concat(trimmedCaption.AsSpan(start: 0, length: MaximumCaptionLength), "...")
                : trimmedCaption;
            _captionWidth = _caption.Length == 0
                ? 0
                : TextRenderer.MeasureText(text: _caption, font: _captionFont).Width + padding;

            // Size the chip to the caption and the parts side by side, as high as one caption with its padding.
            var textHeight = TextRenderer.MeasureText(text: "A", font: _font).Height;
            var height = textHeight + (int)Math.Ceiling(PaddingY * 2 * scale);
            return new Size(width: _captionWidth + _partWidths.Sum(), height);
        }

        /// <summary>
        /// Shows the chip at the given bounds without activating it.
        /// </summary>
        /// <param name="bounds">The chip bounds in physical pixels, sized by <see cref="SetParts"/>.</param>
        /// <param name="color">The frame color, which lights the border of the part under the pointer.</param>
        internal void ShowChip(Rectangle bounds, Color color)
        {
            // Read the palette for this show, and use the frame color as the accent so the lit part reads as part of
            // the frame; High Contrast uses the system highlight instead, which the user's contrast theme keeps
            // visible.
            _palette = OverlayTheme.GetPalette();
            _accent = _palette.IsHighContrast ? _palette.Accent : color;
            BackColor = _palette.Surface;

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
            // Release the fonts together with the window.
            if (disposing)
            {
                _font?.Dispose();
                _captionFont?.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <inheritdoc />
        protected override void OnMouseDown(MouseEventArgs e)
        {
            // Press the part under the left button, which darkens it until the button is released, as a button does.
            base.OnMouseDown(e);
            var index = e.Button == MouseButtons.Left
                ? FindPart(x: e.X)
                : NoPart;
            SetPartState(hoveredIndex: _hoveredIndex, pressedIndex: index);
        }

        /// <inheritdoc />
        protected override void OnMouseLeave(EventArgs e)
        {
            // Unlight every part when the pointer leaves the chip, and drop a held press, as a button does.
            base.OnMouseLeave(e);
            SetPartState(hoveredIndex: NoPart, pressedIndex: NoPart);
        }

        /// <inheritdoc />
        protected override void OnMouseMove(MouseEventArgs e)
        {
            // Light the part under the pointer, so the user sees which builder a click opens.
            base.OnMouseMove(e);
            var index = FindPart(x: e.X);
            SetPartState(hoveredIndex: index, pressedIndex: _pressedIndex);
        }

        /// <inheritdoc />
        protected override void OnMouseUp(MouseEventArgs e)
        {
            // Remember the part the press started on, then release it.
            base.OnMouseUp(e);
            var pressedIndex = _pressedIndex;
            SetPartState(hoveredIndex: _hoveredIndex, pressedIndex: NoPart);

            // Open the builder only for a left click released on the part it was pressed on, as a button does; a
            // press dropped by leaving the chip, or released on another part, does nothing.
            var index = FindPart(x: e.X);
            var isClick = e.Button == MouseButtons.Left && index == pressedIndex;
            var isKnownPart = index >= 0 && index < _modes.Length;
            if (isClick && isKnownPart)
            {
                Pressed?.Invoke(this, new OverlayChipPressedEventArgs(mode: _modes[index]));
            }
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            // Draw the element caption first: a darker block in muted monospace text, which names the element and is
            // no button.
            base.OnPaint(e);
            var font = _font ?? Font;
            var height = ClientSize.Height;
            const TextFormatFlags centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            if (_captionWidth > 0)
            {
                var captionBounds = new Rectangle(x: 0, y: 0, width: _captionWidth, height);
                using var captionFill = new SolidBrush(_palette.Header);
                e.Graphics.FillRectangle(captionFill, captionBounds);
                TextRenderer.DrawText(
                    dc: e.Graphics,
                    text: _caption,
                    font: _captionFont ?? font,
                    bounds: captionBounds,
                    foreColor: _palette.MutedText,
                    flags: centered
                );
            }

            // Draw each part like a secondary button: the surface, darker while pressed under the pointer, with the
            // icon of its step type and its caption in the regular text color.
            var fontHeight = font.Height;
            var iconSize = OverlayIcons.GetIconSize(fontHeight);
            var partPadding = (int)Math.Ceiling(PaddingX * _scale);
            for (var index = 0; index < _modes.Length && index < _partWidths.Length; index++)
            {
                var part = GetPartBounds(index, height);
                var isPressedUnderPointer = index == _pressedIndex && index == _hoveredIndex;
                if (isPressedUnderPointer)
                {
                    using var fill = new SolidBrush(_palette.Background);
                    e.Graphics.FillRectangle(fill, part);
                }

                var iconArea = new Rectangle(
                    x: part.Left + partPadding,
                    y: part.Top + ((part.Height - iconSize) / 2),
                    width: iconSize,
                    height: iconSize);
                OverlayIcons.WriteIcon(graphics: e.Graphics, options: new OverlayIcons.WriteIconOptions
                {
                    Area = iconArea,
                    Color = _palette.Text,
                    Mode = _modes[index]
                });

                var textLeft = iconArea.Right + GetIconGap(fontHeight);
                TextRenderer.DrawText(
                    dc: e.Graphics,
                    text: OverlayModeSwitch.GetCaption(_modes[index]),
                    font: font,
                    bounds: Rectangle.FromLTRB(left: textLeft, top: part.Top, right: part.Right, bottom: part.Bottom),
                    foreColor: _palette.Text,
                    flags: TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding
                );
            }

            // Outline the whole chip and divide the caption and the parts in the soft border color, so every part
            // reads as a button with a closed border; DrawRectangle covers its width and height plus one pixel, so
            // both are one pixel short.
            var right = ClientSize.Width - 1;
            var bottom = ClientSize.Height - 1;
            using var borderPen = new Pen(_palette.BorderSoft);
            e.Graphics.DrawRectangle(borderPen, Rectangle.FromLTRB(left: 0, top: 0, right, bottom));
            for (var index = 0; index < _partWidths.Length; index++)
            {
                var divider = GetPartBounds(index, height).Left;
                if (divider > 0)
                {
                    e.Graphics.DrawLine(borderPen, x1: divider, y1: 0, x2: divider, y2: height);
                }
            }

            // Outline the hovered part in the accent, as a hovered button lights its border; the outline covers the
            // divider on its right, so no gray line shows beside it.
            var isHovered = _hoveredIndex >= 0 && _hoveredIndex < _partWidths.Length;
            if (!isHovered)
            {
                return;
            }

            var hovered = GetPartBounds(index: _hoveredIndex, height);
            using var accentPen = new Pen(_accent);
            var hoveredOutline = Rectangle.FromLTRB(
                left: hovered.Left,
                top: 0,
                right: Math.Min(hovered.Right, right),
                bottom
            );
            e.Graphics.DrawRectangle(accentPen, hoveredOutline);
        }

        /// <inheritdoc />
        protected override void OnVisibleChanged(EventArgs e)
        {
            // Forget the hovered and pressed parts when the chip hides, so the next chip starts at rest.
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                _hoveredIndex = NoPart;
                _pressedIndex = NoPart;
            }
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

        // Sets the hovered and pressed parts and repaints the chip when either changed.
        private void SetPartState(int hoveredIndex, int pressedIndex)
        {
            // Skip the repaint while nothing changes, because mouse moves repeat.
            if (_hoveredIndex == hoveredIndex && _pressedIndex == pressedIndex)
            {
                return;
            }

            // Keep the new parts and repaint the chip.
            _hoveredIndex = hoveredIndex;
            _pressedIndex = pressedIndex;
            Invalidate();
        }

        // Finds the part at a horizontal position of the chip. The element caption is no part, so a position on it
        // finds none; right of the caption the parts are found as OverlayPlacement finds them.
        private int FindPart(int x)
        {
            var partX = x - _captionWidth;

            return partX < 0 ? NoPart : OverlayPlacement.FindPartIndex(partWidths: _partWidths, x: partX);
        }

        // Gets the bounds of a part: after the element caption and the parts on its left, at the chip height.
        private Rectangle GetPartBounds(int index, int height)
        {
            // Add up the caption and the widths on the left of the part, which gives its left edge.
            var left = _captionWidth + _partWidths.Take(index).Sum();
            var size = new Size(width: _partWidths[index], height);

            return new Rectangle(location: new Point(x: left, y: 0), size);
        }

        // Gets the gap between an icon and its caption: a third of the font height.
        private static int GetIconGap(int fontHeight) => Math.Max(3, fontHeight / 3);
        #endregion
    }
}
