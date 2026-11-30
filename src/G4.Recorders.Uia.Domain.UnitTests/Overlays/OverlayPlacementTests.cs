using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Drawing;

using G4.Recorders.Uia.Domain.Overlays;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayPlacement))]
    [TestCategory("UnitTest")]
    public sealed class OverlayPlacementTests
    {
        // Provides a 1920 x 1040 work area on a monitor to the right of a portrait monitor, in physical pixels.
        private static readonly Rectangle WorkArea = new(x: 0, y: 0, width: 1920, height: 1040);

        // Provides the chip size used by the placement tests.
        private static readonly Size ChipSize = new(width: 70, height: 20);

        [TestMethod(DisplayName = "Verify that the frame surrounds the element without covering it")]
        public void PlacementFrameBoundsTest()
        {
            // Act: frame a 100 x 30 element at (200, 300) with a two-pixel line.
            var frame = OverlayPlacement.NewFrameBounds(element: new Rectangle(200, 300, 100, 30), thickness: 2);

            // Assert: the frame grows outward on every side.
            Assert.AreEqual(new Rectangle(198, 298, 104, 34), frame);
        }

        [TestMethod(DisplayName = "Verify that the chip sits above the frame at its left corner when there is room")]
        public void PlacementAboveTest()
        {
            // Act: place the chip against a frame in the middle of the screen.
            var bounds = OverlayPlacement.NewAnchoredBounds(new Rectangle(198, 298, 104, 34), ChipSize, WorkArea);

            // Assert: the chip touches the top of the frame and shares its left edge.
            Assert.AreEqual(new Rectangle(198, 278, 70, 20), bounds);
        }

        [TestMethod(DisplayName = "Verify that the chip flips below the frame when there is no room above")]
        public void PlacementBelowTest()
        {
            // Act: place the chip against a frame at the top edge of the work area.
            var bounds = OverlayPlacement.NewAnchoredBounds(new Rectangle(198, 5, 104, 34), ChipSize, WorkArea);

            // Assert: the chip touches the bottom of the frame.
            Assert.AreEqual(new Rectangle(198, 39, 70, 20), bounds);
        }

        [TestMethod(DisplayName = "Verify that the chip shifts left to stay on the monitor and works on negative " +
            "coordinates")]
        public void PlacementClampTest()
        {
            // Arrange: a frame at the right edge, and a portrait monitor to the left of the primary one.
            var portrait = new Rectangle(x: -1080, y: 0, width: 1080, height: 1880);

            // Act: place the chip against both frames.
            var rightEdge = OverlayPlacement.NewAnchoredBounds(new Rectangle(1890, 500, 30, 30), ChipSize, WorkArea);
            var leftMonitor = OverlayPlacement.NewAnchoredBounds(new Rectangle(-1100, 500, 60, 30), ChipSize, portrait);

            // Assert: both chips stay inside their work areas.
            Assert.AreEqual(1850, rightEdge.Left);
            Assert.AreEqual(-1080, leftMonitor.Left);
            Assert.AreEqual(480, leftMonitor.Top);
        }

        [TestMethod(DisplayName = "Verify that the pointer test includes the edges and the tolerance")]
        #region *** Data Set ***
        [DataRow(100, 100, 0, true)]
        [DataRow(200, 150, 0, true)]
        [DataRow(203, 150, 0, false)]
        [DataRow(203, 150, 4, true)]
        [DataRow(95, 150, 4, false)]
        #endregion
        public void PlacementInsideTest(int x, int y, int tolerance, bool expected)
        {
            // Act: test a point against a 100 x 50 rectangle at (100, 100).
            var isInside = OverlayPlacement.TestInside(new Rectangle(100, 100, 100, 50), new Point(x, y), tolerance);

            // Assert: the edges count as inside, and the tolerance widens every side.
            Assert.AreEqual(expected, isInside);
        }
    }
}
