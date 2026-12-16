using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Drawing;

using G4.Recorders.Uia.Domain.Overlays;
using G4.Recorders.Uia.Domain.Overlays.Controls;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays.Controls
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayIcons))]
    [TestCategory("UnitTest")]
    public sealed class OverlayIconsTests
    {
        [TestMethod(DisplayName = "Verify that an icon is nine tenths of the font height and never below eight pixels")]
        #region *** Data Set ***
        [DataRow(5, 8)]
        [DataRow(15, 14)]
        [DataRow(20, 18)]
        #endregion
        public void IconsSizeTest(int fontHeight, int expectedSize)
        {
            // Act: read the icon side for the font height.
            var size = OverlayIcons.GetIconSize(fontHeight);

            // Assert: the side follows the font and keeps its minimum.
            Assert.AreEqual(expectedSize, size);
        }

        [TestMethod(DisplayName = "Verify that each step icon is a closed shape fitted inside its area")]
        #region *** Data Set ***
        [DataRow(OverlayBuilderModes.Assertion)]
        [DataRow(OverlayBuilderModes.Wait)]
        #endregion
        public void IconsPlacementTest(string mode)
        {
            // Arrange: a square area away from the origin.
            var area = new Rectangle(x: 10, y: 20, width: 64, height: 64);

            // Act: create the icon.
            using var icon = OverlayIcons.NewIcon(mode, area);
            var bounds = icon.GetBounds();

            // Assert: the shape has points and stays inside the area it was fitted into.
            Assert.IsGreaterThan(lowerBound: 0, value: icon.PointCount);
            Assert.IsGreaterThanOrEqualTo(lowerBound: area.Left, value: bounds.Left);
            Assert.IsGreaterThanOrEqualTo(lowerBound: area.Top, value: bounds.Top);
            Assert.IsLessThanOrEqualTo(upperBound: area.Right, value: bounds.Right);
            Assert.IsLessThanOrEqualTo(upperBound: area.Bottom, value: bounds.Bottom);

            // Assert: the shape uses most of the area, so the icon is not a dot in a corner.
            Assert.IsGreaterThan(lowerBound: area.Width / 2f, value: bounds.Width);
            Assert.IsGreaterThan(lowerBound: area.Height / 2f, value: bounds.Height);
        }

        [TestMethod(DisplayName = "Verify that the two step icons are different shapes")]
        public void IconsDistinctTest()
        {
            // Arrange: one area for both icons.
            var area = new Rectangle(x: 0, y: 0, width: 64, height: 64);

            // Act: create both icons.
            using var assertion = OverlayIcons.NewIcon(mode: OverlayBuilderModes.Assertion, area);
            using var wait = OverlayIcons.NewIcon(mode: OverlayBuilderModes.Wait, area);

            // Assert: the shapes differ in their point counts.
            Assert.AreNotEqual(assertion.PointCount, wait.PointCount);
        }
    }
}
