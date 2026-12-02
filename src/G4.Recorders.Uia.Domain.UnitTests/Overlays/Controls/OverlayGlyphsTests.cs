using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Drawing;
using System.Drawing.Drawing2D;

using G4.Recorders.Uia.Domain.Overlays.Controls;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays.Controls
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayGlyphs))]
    [TestCategory("UnitTest")]
    public sealed class OverlayGlyphsTests
    {
        [TestMethod(DisplayName = "Verify that the button column and the text inset follow the font height")]
        #region *** Data Set ***
        [DataRow(15, 20, 5)]
        [DataRow(16, 21, 5)]
        [DataRow(24, 32, 8)]
        #endregion
        public void GlyphsMetricsTest(int fontHeight, int expectedButtonWidth, int expectedInset)
        {
            // Act: read both sizes for the font height.
            var buttonWidth = OverlayGlyphs.GetButtonWidth(fontHeight);
            var inset = OverlayGlyphs.GetTextInset(fontHeight);

            // Assert: the column is the font height plus a third, and the inset is a third.
            Assert.AreEqual(expectedButtonWidth, buttonWidth);
            Assert.AreEqual(expectedInset, inset);
        }

        [TestMethod(DisplayName = "Verify that a caret is three fifths of the font height wide and centered in its " +
            "area")]
        #region *** Data Set ***
        [DataRow(false)]
        [DataRow(true)]
        #endregion
        public void GlyphsCaretPlacementTest(bool isUp)
        {
            // Arrange: an area with its center at (30, 20) and a 20-pixel font.
            var area = new Rectangle(x: 10, y: 5, width: 40, height: 30);

            // Act: create the caret.
            using var caret = OverlayGlyphs.NewCaret(area, isUp, fontHeight: 20);
            var bounds = caret.GetBounds();

            // Assert: the caret is 12 pixels wide, keeps the flat proportions of the icon, and is centered in the area.
            Assert.AreEqual(12f, bounds.Width, delta: 0.01f);
            Assert.IsLessThan(upperBound: bounds.Width, value: bounds.Height);
            Assert.AreEqual(30f, bounds.Left + (bounds.Width / 2f), delta: 0.01f);
            Assert.AreEqual(20f, bounds.Top + (bounds.Height / 2f), delta: 0.01f);
        }

        [TestMethod(DisplayName = "Verify that a down caret has its flat edge on top and an up caret has it at the " +
            "bottom")]
        #region *** Data Set ***
        [DataRow(false, 50, 35, 25, 65)]
        [DataRow(true, 50, 65, 25, 35)]
        #endregion
        public void GlyphsCaretDirectionTest(
            bool isUp,
            int insideX,
            int insideY,
            int outsideX,
            int outsideY
        )
        {
            // Arrange: a 100-pixel square and a 100-pixel font, which gives a caret 60 pixels wide around the center.
            var area = new Rectangle(x: 0, y: 0, width: 100, height: 100);

            // Act: create the caret.
            using var caret = OverlayGlyphs.NewCaret(area, isUp, fontHeight: 100);

            // Assert: the middle next to the flat edge is filled, and the corner next to the tip is empty.
            var isInsideFilled = caret.IsVisible(insideX, insideY);
            var isOutsideFilled = caret.IsVisible(outsideX, outsideY);
            Assert.IsTrue(isInsideFilled, $"({insideX}, {insideY}) is outside the caret");
            Assert.IsFalse(isOutsideFilled, $"({outsideX}, {outsideY}) is inside the caret");
        }

        [TestMethod(DisplayName = "Verify that painting a caret restores the smoothing mode of the surface")]
        public void GlyphsWriteCaretTest()
        {
            // Arrange: a small bitmap with smoothing off.
            using var bitmap = new Bitmap(width: 20, height: 20);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.SmoothingMode = SmoothingMode.None;
            var options = new OverlayGlyphs.WriteCaretOptions
            {
                Area = new Rectangle(x: 0, y: 0, width: 20, height: 20),
                Color = Color.Red,
                FontHeight = 20,
                IsUp = false
            };

            // Act: paint the caret.
            OverlayGlyphs.WriteCaret(graphics, options);

            // Assert: the center pixel is painted, and the surface keeps its smoothing mode.
            Assert.AreEqual(Color.Red.ToArgb(), bitmap.GetPixel(x: 10, y: 10).ToArgb());
            Assert.AreEqual(SmoothingMode.None, graphics.SmoothingMode);
        }

        [TestMethod(DisplayName = "Verify that painting a caret rejects a missing surface")]
        public void GlyphsWriteCaretNullTest()
        {
            // Arrange: valid options without a surface.
            var options = new OverlayGlyphs.WriteCaretOptions { FontHeight = 20 };

            // Act: paint without a surface.
            var exception = Assert.ThrowsExactly<ArgumentNullException>(
                () => OverlayGlyphs.WriteCaret(graphics: null, options)
            );

            // Assert: the failure names the missing argument.
            Assert.AreEqual("graphics", exception.ParamName);
        }
    }
}
