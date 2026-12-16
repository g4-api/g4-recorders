using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;

namespace G4.Recorders.Uia.Domain.Overlays.Controls
{
    /// <summary>
    /// Draws the icons of the two step types: the check list of an assertion and the stopwatch of a wait.
    /// </summary>
    /// <remarks>
    /// The chip parts and the mode switch of the builder show the same two icons, and the Chromium recorder draws the
    /// same shapes from the same path data. Each shape is kept as SVG path data on a 640 by 640 grid and is turned into
    /// a vector path for the requested area, so it stays sharp at every monitor scale. Only the absolute commands the
    /// two shapes use are understood: move, line, cubic curve and close. The class keeps no state besides the two
    /// constant shapes and is safe to call from any thread.
    /// </remarks>
    internal static partial class OverlayIcons
    {
        #region *** Constants    ***
        // Holds the assertion icon, a check list with two ticked rows, as SVG path data in view box units.
        private const string AssertionPath =
            "M197.8 100.3C208.7 107.9 211.3 122.9 203.7 133.7L147.7 213.7C143.6 219.5 137.2 223.2 130.1 223.8" +
            "C123 224.4 116 222 111 217L71 177C61.7 167.6 61.7 152.4 71 143C80.3 133.6 95.6 133.7 105 143" +
            "L124.8 162.8L164.4 106.2C172 95.3 187 92.7 197.8 100.3Z" +
            "M197.8 260.3C208.7 267.9 211.3 282.9 203.7 293.7L147.7 373.7C143.6 379.5 137.2 383.2 130.1 383.8" +
            "C123 384.4 116 382 111 377L71 337C61.6 327.6 61.6 312.4 71 303.1C80.4 293.8 95.6 293.7 104.9 303.1" +
            "L124.7 322.9L164.3 266.3C171.9 255.4 186.9 252.8 197.7 260.4Z" +
            "M288 160C288 142.3 302.3 128 320 128L544 128C561.7 128 576 142.3 576 160C576 177.7 561.7 192 544 192" +
            "L320 192C302.3 192 288 177.7 288 160Z" +
            "M288 320C288 302.3 302.3 288 320 288L544 288C561.7 288 576 302.3 576 320C576 337.7 561.7 352 544 352" +
            "L320 352C302.3 352 288 337.7 288 320Z" +
            "M224 480C224 462.3 238.3 448 256 448L544 448C561.7 448 576 462.3 576 480C576 497.7 561.7 512 544 512" +
            "L256 512C238.3 512 224 497.7 224 480Z" +
            "M128 440C150.1 440 168 457.9 168 480C168 502.1 150.1 520 128 520C105.9 520 88 502.1 88 480" +
            "C88 457.9 105.9 440 128 440Z";

        // Holds the side of the square view box both shapes are drawn in.
        private const float ViewBoxSize = 640f;

        // Holds the wait icon, a stopwatch, as SVG path data in view box units.
        private const string WaitPath =
            "M264.5 64C251.2 64 240.5 74.7 240.5 88C240.5 101.3 251.2 112 264.5 112L296.5 112L296.5 137.3" +
            "C188.5 149.2 104.5 240.8 104.5 352C104.5 471.3 201.2 568 320.5 568C439.8 568 536.5 471.3 536.5 352" +
            "C536.5 312.2 525.7 274.9 506.9 242.8L535.1 214.6C547.6 202.1 547.6 181.8 535.1 169.3" +
            "C522.6 156.8 502.3 156.8 489.8 169.3L466.4 192.7C433.5 162.5 391.2 142.4 344.4 137.2L344.4 111.9" +
            "L376.4 111.9C389.7 111.9 400.4 101.2 400.4 87.9C400.4 74.6 389.7 63.9 376.4 63.9L264.4 63.9Z" +
            "M344.5 248L344.5 352C344.5 365.3 333.8 376 320.5 376C307.2 376 296.5 365.3 296.5 352L296.5 248" +
            "C296.5 234.7 307.2 224 320.5 224C333.8 224 344.5 234.7 344.5 248Z";
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the side of an icon for a font height: nine tenths of the font height, at least eight pixels.
        /// </summary>
        /// <param name="fontHeight">The height of the caption font in pixels.</param>
        /// <returns>The icon side in pixels, so the icon sits level with its caption at every scale.</returns>
        internal static int GetIconSize(int fontHeight)
        {
            // Keep the icon a little lower than the text line, so it reads as part of the caption.
            return Math.Max(8, (int)Math.Round(fontHeight * 0.9f));
        }

        /// <summary>
        /// Creates the icon of a builder mode as a vector path fitted into an area.
        /// </summary>
        /// <param name="mode">The mode, one of the <see cref="OverlayBuilderModes"/> values.</param>
        /// <param name="area">The square area the icon is fitted into; a wider or higher area centers it.</param>
        /// <returns>The icon path, filled with the winding rule SVG uses; the caller disposes it.</returns>
        internal static GraphicsPath NewIcon(string mode, Rectangle area)
        {
            // Pick the shape of the mode; every mode that is not a wait is an assertion.
            var data = mode == OverlayBuilderModes.Wait ? WaitPath : AssertionPath;

            // Fit the view box into the area with one scale for both axes, centered, so the shape is never stretched.
            var scale = Math.Min(area.Width, area.Height) / ViewBoxSize;
            var offsetX = area.Left + ((area.Width - (ViewBoxSize * scale)) / 2f);
            var offsetY = area.Top + ((area.Height - (ViewBoxSize * scale)) / 2f);

            // Walk the commands; each one continues from the point the previous one ended on.
            var path = new GraphicsPath(FillMode.Winding);
            var current = PointF.Empty;
            foreach (var (command, numbers) in ReadCommands(data))
            {
                switch (command)
                {
                    case 'M':
                        // Start a new figure at the given point.
                        path.StartFigure();
                        current = NewPoint(numbers, index: 0);
                        break;
                    case 'L':
                        // Draw a straight edge to the given point.
                        var lineEnd = NewPoint(numbers, index: 0);
                        path.AddLine(current, lineEnd);
                        current = lineEnd;
                        break;
                    case 'C':
                        // Draw a cubic curve through two control points to the given end point.
                        var curveEnd = NewPoint(numbers, index: 4);
                        path.AddBezier(current, NewPoint(numbers, index: 0), NewPoint(numbers, index: 2), curveEnd);
                        current = curveEnd;
                        break;
                    default:
                        // Close the figure; the two shapes use no other command.
                        path.CloseFigure();
                        break;
                }
            }

            return path;

            // Maps the pair of view box numbers at an index to a point in the area.
            PointF NewPoint(float[] numbers, int index)
            {
                return new PointF(x: offsetX + (numbers[index] * scale), y: offsetY + (numbers[index + 1] * scale));
            }
        }

        /// <summary>
        /// Fills the icon of a builder mode on a drawing surface with smooth edges.
        /// </summary>
        /// <param name="graphics">The drawing surface.</param>
        /// <param name="options">The mode, the area and the color of the icon.</param>
        /// <exception cref="ArgumentNullException">The surface or the options are missing.</exception>
        internal static void WriteIcon(Graphics graphics, WriteIconOptions options)
        {
            // Reject a missing surface or options, which are caller errors.
            ArgumentNullException.ThrowIfNull(argument: graphics);
            ArgumentNullException.ThrowIfNull(argument: options);

            // Smooth the curved edges for this fill only.
            var previousMode = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                // Fill the icon outline in the requested color.
                using var icon = NewIcon(options.Mode, options.Area);
                using var brush = new SolidBrush(options.Color);
                graphics.FillPath(brush, icon);
            }
            finally
            {
                // Give the surface its previous mode back, so the caller's later drawing is unchanged.
                graphics.SmoothingMode = previousMode;
            }
        }

        // Matches one path command with the numbers that follow it. Linear: one letter, then a run of characters that
        // are never a command letter, so no position is scanned twice.
        [GeneratedRegex(pattern: "([MLCZ])([^MLCZ]*)")]
        private static partial Regex CommandPattern();

        // Matches one number of a command: an optional sign, digits, and an optional fraction. Linear: each part is
        // anchored to the one before it.
        [GeneratedRegex(pattern: @"-?\d+(?:\.\d+)?")]
        private static partial Regex NumberPattern();

        // Reads path data into its commands in order, each with its numbers parsed in the invariant culture, so the
        // shape reads the same on every machine.
        private static IEnumerable<(char Command, float[] Numbers)> ReadCommands(string data)
        {
            foreach (Match command in CommandPattern().Matches(input: data))
            {
                // Parse the numbers of this command; a close command has none.
                var numbers = new List<float>();
                foreach (Match number in NumberPattern().Matches(input: command.Groups[2].Value))
                {
                    numbers.Add(float.Parse(s: number.Value, provider: CultureInfo.InvariantCulture));
                }

                yield return (command.Groups[1].Value[0], numbers.ToArray());
            }
        }
        #endregion

        #region *** Nested Types ***
        /// <summary>
        /// The inputs of one icon fill: which icon, where it goes and its color.
        /// </summary>
        internal sealed class WriteIconOptions
        {
            /// <summary>
            /// Gets the area the icon is fitted into, in pixels of the drawing surface.
            /// </summary>
            internal Rectangle Area { get; init; }

            /// <summary>
            /// Gets the fill color of the icon.
            /// </summary>
            internal Color Color { get; init; }

            /// <summary>
            /// Gets the builder mode whose icon is drawn, one of the <see cref="OverlayBuilderModes"/> values.
            /// </summary>
            internal string Mode { get; init; }
        }
        #endregion
    }
}
