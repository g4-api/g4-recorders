using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// Supplies the shared sizes and glyphs of the themed overlay controls.
    /// </summary>
    /// <remarks>
    /// The drop-down list and the number field use the same button column width, text inset and caret, so every input
    /// of the builder has the same inner spacing at any DPI. Every size derives from the font height, which grows with
    /// the monitor DPI. The caret is the outline of the G4 caret icon (an SVG path on a 640 by 640 view box), scaled to
    /// the font, so it keeps its rounded corners at every size instead of breaking into a few pixels.
    /// </remarks>
    internal static class OverlayGlyphs
    {
        #region *** Constants    ***
        // Holds the height of the view box the caret points are given in, which the up caret mirrors around.
        private const float ViewBoxHeight = 640f;
        #endregion

        #region *** Fields       ***
        // Holds the down caret of the G4 caret icon as one closed chain of cubic Bezier segments in view box units;
        // every straight edge repeats its end points as control points, so the chain has one start point and three
        // points per segment.
        private static readonly PointF[] CaretDownPoints =
        [
            new(300.3f, 440.8f),
            new(312.9f, 451f), new(331.4f, 450.3f), new(343.1f, 438.6f),
            new(343.1f, 438.6f), new(471.1f, 310.6f), new(471.1f, 310.6f),
            new(480.3f, 301.4f), new(483f, 287.7f), new(478f, 275.7f),
            new(473f, 263.7f), new(461.4f, 256f), new(448.5f, 256f),
            new(448.5f, 256f), new(192.5f, 256f), new(192.5f, 256f),
            new(179.6f, 256f), new(167.9f, 263.8f), new(162.9f, 275.8f),
            new(157.9f, 287.8f), new(160.7f, 301.5f), new(169.9f, 310.6f),
            new(169.9f, 310.6f), new(297.9f, 438.6f), new(297.9f, 438.6f),
            new(297.9f, 438.6f), new(300.3f, 440.8f), new(300.3f, 440.8f)
        ];
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the width of the button column of a drop-down list or a number field.
        /// </summary>
        /// <param name="fontHeight">The font height of the control, in pixels.</param>
        /// <returns>The column width in pixels: the font height plus a third.</returns>
        internal static int GetButtonWidth(int fontHeight)
        {
            return fontHeight + (fontHeight / 3);
        }

        /// <summary>
        /// Gets the distance between the left border of an input and its text.
        /// </summary>
        /// <param name="fontHeight">The font height of the control, in pixels.</param>
        /// <returns>The inset in pixels: a third of the font height.</returns>
        internal static int GetTextInset(int fontHeight)
        {
            return fontHeight / 3;
        }

        /// <summary>
        /// Creates the outline of a caret centered in an area, pointing up or down.
        /// </summary>
        /// <param name="area">The area to center the caret in.</param>
        /// <param name="isUp">Whether the caret points up; otherwise it points down.</param>
        /// <param name="fontHeight">The font height of the control, which sets the caret width.</param>
        /// <returns>The caret outline; the caller disposes it.</returns>
        /// <remarks>
        /// The caret is three fifths of the font height wide and keeps the proportions of the icon. The up caret is
        /// the down caret mirrored around the middle of the view box, as the two icons are. The outline is released
        /// when a transform fails, so a failed call never leaks it.
        /// </remarks>
        internal static GraphicsPath NewCaret(Rectangle area, bool isUp, int fontHeight)
        {
            // Build the down caret in view box units.
            var caret = new GraphicsPath();
            try
            {
                caret.AddBeziers(CaretDownPoints);
                caret.CloseFigure();

                // Turn the outline upside down for the up caret, around the middle of the view box.
                if (isUp)
                {
                    using var mirror = new Matrix(
                        m11: 1f,
                        m12: 0f,
                        m21: 0f,
                        m22: -1f,
                        dx: 0f,
                        dy: ViewBoxHeight
                    );
                    caret.Transform(mirror);
                }

                // Scale the outline to the caret width and move its center onto the center of the area.
                var outline = caret.GetBounds();
                var scale = fontHeight * 3f / 5f / outline.Width;
                var areaCenterX = area.Left + (area.Width / 2f);
                var areaCenterY = area.Top + (area.Height / 2f);
                var outlineCenterX = outline.Left + (outline.Width / 2f);
                var outlineCenterY = outline.Top + (outline.Height / 2f);
                using var placement = new Matrix();
                placement.Translate(offsetX: areaCenterX, offsetY: areaCenterY);
                placement.Scale(scaleX: scale, scaleY: scale);
                placement.Translate(offsetX: -outlineCenterX, offsetY: -outlineCenterY);
                caret.Transform(placement);

                return caret;
            }
            catch
            {
                // Release the half-built outline before the failure reaches the caller, which never receives it.
                caret.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Paints a caret centered in an area, pointing up or down, with smooth edges.
        /// </summary>
        /// <param name="graphics">The surface to paint on.</param>
        /// <param name="options">The area, the direction, the font height and the color.</param>
        /// <remarks>
        /// The surface gets its previous smoothing mode back even when the fill fails.
        /// </remarks>
        internal static void WriteCaret(Graphics graphics, WriteCaretOptions options)
        {
            // Reject a missing surface or options, which are caller errors.
            AssertArguments(graphics, options);

            // Smooth the curved edges for this fill only.
            var previousMode = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                // Fill the caret outline in the requested color.
                using var caret = NewCaret(options.Area, options.IsUp, options.FontHeight);
                using var brush = new SolidBrush(options.Color);
                graphics.FillPath(brush, caret);
            }
            finally
            {
                // Give the surface its previous mode back, so the caller's later drawing is unchanged.
                graphics.SmoothingMode = previousMode;
            }

            return;

            // Rejects a missing surface or a missing options object.
            static void AssertArguments(Graphics graphics, WriteCaretOptions options)
            {
                // Name the missing argument, so the caller sees which one it forgot.
                ArgumentNullException.ThrowIfNull(argument: graphics);
                ArgumentNullException.ThrowIfNull(argument: options);
            }
        }
        #endregion

        #region *** Nested Types ***
        /// <summary>
        /// The inputs of one caret fill: where it goes, which way it points, how large it is and its color.
        /// </summary>
        internal sealed class WriteCaretOptions
        {
            /// <summary>
            /// Gets the area to center the caret in.
            /// </summary>
            internal Rectangle Area { get; init; }

            /// <summary>
            /// Gets the fill color.
            /// </summary>
            internal Color Color { get; init; }

            /// <summary>
            /// Gets the font height of the control, which sets the caret width.
            /// </summary>
            internal int FontHeight { get; init; }

            /// <summary>
            /// Gets a value indicating whether the caret points up; otherwise it points down.
            /// </summary>
            internal bool IsUp { get; init; }
        }
        #endregion
    }
}
