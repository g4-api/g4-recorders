using System;
using System.Drawing;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Computes where the overlay windows go around a targeted element.
    /// </summary>
    /// <remarks>
    /// Every rectangle is in physical screen pixels. The chip and the builder sit outside the element, so they never
    /// cover what the user is asserting: above the frame when the monitor work area has room, otherwise below it, and
    /// always shifted horizontally to stay on the monitor. The class is pure so the rules are testable without a
    /// screen.
    /// </remarks>
    internal static class OverlayPlacement
    {
        #region *** Methods      ***
        /// <summary>
        /// Finds the chip part under a horizontal position.
        /// </summary>
        /// <param name="partWidths">The widths of the chip parts, left to right.</param>
        /// <param name="x">The horizontal position inside the chip, measured from its left edge.</param>
        /// <returns>
        /// The index of the part under the position. A position left of the chip selects the first part and one right of
        /// it the last, so a click on the outline always lands on a part; -1 when the chip has no part.
        /// </returns>
        internal static int FindPartIndex(int[] partWidths, int x)
        {
            // Report no part for a chip without parts, because there is nothing to open.
            if (partWidths == null || partWidths.Length == 0)
            {
                return -1;
            }

            // Walk the parts left to right and return the first one whose right edge lies beyond the position.
            var right = 0;
            for (var index = 0; index < partWidths.Length; index++)
            {
                right += partWidths[index];
                if (x < right)
                {
                    return index;
                }
            }

            // Treat a position on or past the right edge as the last part.
            return partWidths.Length - 1;
        }

        /// <summary>
        /// Computes the bounds of a window placed against the frame, above it when there is room and below otherwise.
        /// </summary>
        /// <param name="frame">The outer bounds of the frame.</param>
        /// <param name="size">The size of the window to place.</param>
        /// <param name="workArea">The work area of the monitor that shows the element.</param>
        /// <returns>The window bounds, aligned with the left edge of the frame and kept inside the work area.</returns>
        internal static Rectangle NewAnchoredBounds(Rectangle frame, Size size, Rectangle workArea)
        {
            // Prefer the space above the frame and flip below it when the window does not fit there.
            var aboveTop = frame.Top - size.Height;
            var isRoomAbove = aboveTop >= workArea.Top;
            var top = isRoomAbove ? aboveTop : frame.Bottom;

            // Keep the window on the monitor when the frame touches its bottom edge as well.
            top = Math.Clamp(value: top, min: workArea.Top, max: Math.Max(workArea.Top, workArea.Bottom - size.Height));

            // Align with the left edge of the frame and shift left as needed to stay inside the work area.
            var left = Math.Clamp(
                value: frame.Left,
                min: workArea.Left,
                max: Math.Max(workArea.Left, workArea.Right - size.Width));

            return new Rectangle(left, top, size.Width, size.Height);
        }

        /// <summary>
        /// Computes the outer bounds of the frame drawn around an element.
        /// </summary>
        /// <param name="element">The element bounds.</param>
        /// <param name="thickness">The frame thickness in pixels.</param>
        /// <returns>The element bounds grown by the thickness on every side, so the frame never covers the element.</returns>
        internal static Rectangle NewFrameBounds(Rectangle element, int thickness)
        {
            // Grow outward so the frame surrounds the element instead of hiding its edge.
            var outer = element;
            outer.Inflate(width: thickness, height: thickness);
            return outer;
        }

        /// <summary>
        /// Tests whether a point lies inside a rectangle grown by a tolerance on every side.
        /// </summary>
        /// <param name="bounds">The rectangle.</param>
        /// <param name="point">The point in the same coordinates.</param>
        /// <param name="tolerance">The pixels added on every side.</param>
        /// <returns><see langword="true"/> when the point lies inside the grown rectangle, edges included.</returns>
        internal static bool TestInside(Rectangle bounds, Point point, int tolerance)
        {
            // Include the edges, because the pointer resting on the frame line still targets the element.
            var isInsideHorizontally = point.X >= bounds.Left - tolerance && point.X <= bounds.Right + tolerance;
            var isInsideVertically = point.Y >= bounds.Top - tolerance && point.Y <= bounds.Bottom + tolerance;
            return isInsideHorizontally && isInsideVertically;
        }
        #endregion
    }
}
