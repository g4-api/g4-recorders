using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Linq;

namespace G4.Recorders.Uia.Domain.UnitTests
{
    [TestClass]
    [TestCategory(nameof(RecorderScreenshotLayout))]
    [TestCategory("UnitTest")]
    [OSCondition(OperatingSystems.Windows)]
    public sealed class RecorderScreenshotLayoutTests
    {
        [TestMethod(DisplayName = "Verify that a pixel on a detail tile converts by the tile offset and the capture origin")]
        public void ConvertPointDetailTileTest()
        {
            // Arrange: describe a two-monitor desktop whose left monitor sits at a negative origin.
            var metrics = new RecorderScreenshotModel { Height = 1080, OriginX = -1920, OriginY = 0, Width = 3840 };

            // Act: convert a pixel on the second tile of the first row; image 1 is the overview, so that is image 3.
            var point = RecorderScreenshotLayout.ConvertPoint(metrics, imageNumber: 3, x: 10, y: 20);

            // Assert: a tile is native resolution, so the source pixel is the tile offset plus the picked pixel.
            Assert.AreEqual(1010, point.SourceX);
            Assert.AreEqual(20, point.SourceY);

            // Assert: the target pixel adds the capture origin, and the space is named for the caller.
            Assert.AreEqual(-910, point.TargetX);
            Assert.AreEqual(20, point.TargetY);
            Assert.AreEqual(RecorderCoordinateSpaces.PhysicalDesktopDevicePixels, point.CoordinateSpace);
        }

        [TestMethod(DisplayName = "Verify that the last overview pixel converts to the last source pixel")]
        public void ConvertPointOverviewEdgeTest()
        {
            // Arrange: describe a capture twice the image limit, so the overview is scaled by one half.
            var metrics = new RecorderScreenshotModel { Height = 1000, Width = 2000 };

            // Act: convert the bottom-right pixel of the overview.
            var point = RecorderScreenshotLayout.ConvertPoint(metrics, imageNumber: 1, x: 999, y: 499);

            // Assert: the overview maps end to end, so its last pixel is the capture's last pixel.
            Assert.AreEqual(1999, point.SourceX);
            Assert.AreEqual(999, point.SourceY);
        }

        [TestMethod(DisplayName = "Verify that a pixel outside the image or an unknown image number is rejected")]
        public void ConvertPointOutOfRangeTest()
        {
            // Arrange: describe a capture that is delivered as one native image.
            var metrics = new RecorderScreenshotModel { Height = 600, Width = 800 };

            // Act and Assert: the first pixel past the right edge names the x argument and its valid range.
            var pixelException = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => RecorderScreenshotLayout.ConvertPoint(metrics, imageNumber: 1, x: 800, y: 0));
            Assert.AreEqual("x", pixelException.ParamName);
            Assert.Contains("0 through 799", pixelException.Message);

            // Act and Assert: an image the layout does not contain names the image number argument.
            var imageException = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => RecorderScreenshotLayout.ConvertPoint(metrics, imageNumber: 2, x: 0, y: 0));
            Assert.AreEqual("imageNumber", imageException.ParamName);
        }

        [TestMethod(DisplayName = "Verify that empty metrics fail the conversion instead of returning a pixel")]
        public void ConvertPointEmptyMetricsTest()
        {
            // Arrange: describe a capture whose metrics read failed and report no size.
            var metrics = new RecorderScreenshotModel();

            // Act and Assert: the conversion refuses to compute a pixel from an empty capture.
            Assert.ThrowsExactly<InvalidOperationException>(
                () => RecorderScreenshotLayout.ConvertPoint(metrics, imageNumber: 1, x: 0, y: 0));
        }

        [TestMethod(DisplayName = "Verify that a large capture is an overview followed by tiles that cover it once")]
        public void NewViewsLargeCaptureTest()
        {
            // Act: lay out a capture that needs three columns and two rows of tiles.
            var views = RecorderScreenshotLayout.NewViews(sourceWidth: 2500, sourceHeight: 1200);

            // Assert: the overview leads, is scaled to the image limit, and keeps the aspect ratio.
            Assert.AreEqual(RecorderScreenshotViewKinds.Overview, views[0].Kind);
            Assert.IsTrue(views[0].IsOverview);
            Assert.AreEqual(1000, views[0].ImageSize.Width);
            Assert.AreEqual(480, views[0].ImageSize.Height);

            // Assert: six tiles follow, numbered in order, and their areas add up to the capture exactly.
            var tiles = views.Skip(1).ToArray();
            Assert.HasCount(6, tiles);
            Assert.IsTrue(tiles.All(tile => tile.Kind == RecorderScreenshotViewKinds.Detail));
            int[] expectedImageNumbers = [2, 3, 4, 5, 6, 7];
            Assert.AreSequenceEqual(expectedImageNumbers, tiles.Select(tile => tile.ImageNumber).ToArray());
            Assert.AreEqual(2500 * 1200, tiles.Sum(tile => tile.SourceBounds.Width * tile.SourceBounds.Height));

            // Assert: the last tile is clipped to the capture edge and placed on the grid.
            Assert.AreEqual(500, tiles[^1].ImageSize.Width);
            Assert.AreEqual(200, tiles[^1].ImageSize.Height);
            Assert.AreEqual(2, tiles[^1].Column);
            Assert.AreEqual(1, tiles[^1].Row);
        }

        [TestMethod(DisplayName = "Verify that a small capture is one native image and an empty capture has no images")]
        public void NewViewsSmallAndEmptyCaptureTest()
        {
            // Act: lay out a capture at the image limit and one without a size.
            var smallViews = RecorderScreenshotLayout.NewViews(sourceWidth: 1000, sourceHeight: 700);
            var emptyViews = RecorderScreenshotLayout.NewViews(sourceWidth: 0, sourceHeight: 700);

            // Assert: the capture at the limit is delivered once, unscaled.
            Assert.HasCount(1, smallViews);
            Assert.AreEqual(RecorderScreenshotViewKinds.Native, smallViews[0].Kind);
            Assert.AreEqual(1000, smallViews[0].ImageSize.Width);

            // Assert: an empty capture has nothing to deliver.
            Assert.IsEmpty(emptyViews);
        }
    }
}
