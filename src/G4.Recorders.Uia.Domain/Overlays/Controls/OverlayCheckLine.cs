using System;
using System.Drawing;
using System.Windows.Forms;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// The live check line of the builder: a verdict in its color, then the current value of the element.
    /// </summary>
    /// <remarks>
    /// The line replaces the current value box. The verdict, such as "Passes now" or "Fails now", is told apart by its
    /// wording and its color only; no mark is drawn. A pending verdict, a wait that does not hold yet, is drawn in the
    /// muted color, because that is the usual state before a wait is over. The value follows in muted monospace text on the same line and is cut with
    /// an ellipsis when it is long, so the line never grows. A line without a verdict shows the value text alone, which
    /// is also how a status message such as a missing value is shown. The overlay UI thread owns the instance.
    /// </remarks>
    internal sealed class OverlayCheckLine : Control
    {
        #region *** Fields       ***
        // Indicates whether the verdict is a pass, which picks its color.
        private bool _isPassed;

        // Indicates whether the verdict is pending, which draws it in the muted color instead of the failure color.
        private bool _isPending;

        // Holds the palette in effect; the G4 palette until the owner sets one.
        private OverlayPalette _palette = OverlayTheme.G4;

        // Holds the value text shown after the verdict, or the status message shown alone.
        private string _valueText = string.Empty;

        // Holds the verdict text, or an empty text when the step cannot be judged.
        private string _verdictText = string.Empty;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="OverlayCheckLine"/> class as an empty line.
        /// </summary>
        public OverlayCheckLine()
        {
            // Paint the line with buffering and keep it out of the tab order, because it only reports.
            const ControlStyles styles = ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.UserPaint;
            SetStyle(flag: styles, value: true);
            AccessibleRole = AccessibleRole.StatusBar;
            TabStop = false;
        }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the height of the line for a font height: the font height with a third of it above and below.
        /// </summary>
        /// <param name="fontHeight">The height of the line font in pixels.</param>
        /// <returns>The line height in pixels.</returns>
        internal static int GetLineHeight(int fontHeight)
        {
            return fontHeight + (Math.Max(3, fontHeight / 3) * 2);
        }

        /// <summary>
        /// Shows a verdict and the value it was judged on, or the value text alone.
        /// </summary>
        /// <param name="options">The verdict text, whether it is a pass, and the value text.</param>
        /// <exception cref="ArgumentNullException">The options are missing.</exception>
        internal void SetCheck(CheckLineOptions options)
        {
            // Reject missing options, which are a caller error.
            ArgumentNullException.ThrowIfNull(argument: options);

            // Keep the texts and repaint; the accessible name carries both, so a screen reader hears the verdict.
            _verdictText = options.VerdictText ?? string.Empty;
            _valueText = options.ValueText ?? string.Empty;
            _isPassed = options.IsPassed;
            _isPending = options.IsPending;
            AccessibleName = _verdictText.Length == 0 ? _valueText : $"{_verdictText}, {_valueText}";
            Invalidate();
        }

        /// <summary>
        /// Applies a palette and repaints the line.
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
        protected override void OnFontChanged(EventArgs e)
        {
            // Resize with the font, which grows with the monitor DPI.
            base.OnFontChanged(e);
            Height = GetLineHeight(fontHeight: Font.Height);
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            // Fill the line with the highlight surface, which sets it apart from the inputs above it; High Contrast
            // keeps the window color and outlines the line instead.
            base.OnPaint(e);
            e.Graphics.Clear(_palette.IsHighContrast ? _palette.Background : _palette.HighlightBackground);
            if (_palette.IsHighContrast)
            {
                using var pen = new Pen(_palette.Border);
                e.Graphics.DrawRectangle(pen, new Rectangle(x: 0, y: 0, width: Width - 1, height: Height - 1));
            }

            // Draw the verdict in bold in its color, at the left padding.
            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding |
                TextFormatFlags.NoPrefix;
            var padding = Math.Max(6, Font.Height / 2);
            var left = padding;
            if (_verdictText.Length > 0)
            {
                // Pick the verdict color: a pass, a pending wait, or a failure.
                var failureColor = _isPending ? _palette.MutedText : _palette.Fails;
                using var verdictFont = new Font(prototype: Font, newStyle: FontStyle.Bold);
                var verdictWidth = TextRenderer.MeasureText(text: _verdictText, font: verdictFont).Width;
                var verdictBounds = new Rectangle(x: left, y: 0, width: verdictWidth, height: Height);
                TextRenderer.DrawText(
                    dc: e.Graphics,
                    text: _verdictText,
                    font: verdictFont,
                    bounds: verdictBounds,
                    foreColor: _isPassed ? _palette.Passes : failureColor,
                    flags);
                left = verdictBounds.Right + padding;
            }

            // Draw the value in muted monospace text up to the right padding, cut with an ellipsis when it is long.
            using var valueFont = new Font(familyName: "Consolas", emSize: Font.Size, style: FontStyle.Regular, unit: Font.Unit);
            var valueBounds = Rectangle.FromLTRB(left, top: 0, right: Math.Max(left, Width - padding), bottom: Height);
            TextRenderer.DrawText(
                dc: e.Graphics,
                text: _valueText,
                font: valueFont,
                bounds: valueBounds,
                foreColor: _palette.MutedText,
                flags);
        }
        #endregion

        #region *** Nested Types ***
        /// <summary>
        /// The content of the check line: the verdict and the value text.
        /// </summary>
        internal sealed class CheckLineOptions
        {
            /// <summary>
            /// Gets a value indicating whether the verdict is a pass, which draws it in the pass color.
            /// </summary>
            internal bool IsPassed { get; init; }

            /// <summary>
            /// Gets a value indicating whether the verdict is pending rather than failed, which draws it in the muted
            /// color; used for a wait that does not hold yet.
            /// </summary>
            internal bool IsPending { get; init; }

            /// <summary>
            /// Gets the value text shown after the verdict, or the status message shown alone.
            /// </summary>
            internal string ValueText { get; init; }

            /// <summary>
            /// Gets the verdict text, or null or empty when the step cannot be judged.
            /// </summary>
            internal string VerdictText { get; init; }
        }
        #endregion
    }
}
