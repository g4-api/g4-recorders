using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Drawing;
using System.Windows.Forms;

using G4.Recorders.Uia.Domain.Overlays;
using G4.Recorders.Uia.Domain.Overlays.Controls;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays.Controls
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayTextArea))]
    [TestCategory("UnitTest")]
    public sealed class OverlayTextAreaTests
    {
        [TestMethod(DisplayName = "Verify that the field is four monospace lines high with a quarter line above and " +
            "below")]
        public void TextAreaHeightTest()
        {
            // Arrange: a field with the builder font.
            using var area = new OverlayTextArea();
            using var font = new Font(familyName: "Segoe UI", emSize: 9f);
            area.Font = font;

            // Act: lay the field out, which sizes it.
            area.PerformLayout();

            // Assert: the height fits the visible lines and the two gaps, whatever the value length.
            var gap = OverlayTextArea.GetTextTop(area.Font.Height);
            var expected = (area.TextBox.Font.Height * OverlayTextArea.VisibleLines) + (gap * 2);
            Assert.AreEqual(expected, area.Height);
        }

        [TestMethod(DisplayName = "Verify that every line break becomes a Windows line break and null becomes empty")]
        #region *** Data Set ***
        [DataRow("first\nsecond", "first\r\nsecond")]
        [DataRow("first\r\nsecond", "first\r\nsecond")]
        [DataRow("first\rsecond", "first\r\nsecond")]
        [DataRow("first\n\nthird", "first\r\n\r\nthird")]
        [DataRow("one line", "one line")]
        [DataRow("", "")]
        [DataRow(null, "")]
        #endregion
        public void TextAreaLineBreaksTest(string text, string expected)
        {
            // Act: convert the line breaks.
            var result = OverlayTextArea.ConvertToWindowsLineBreaks(text);

            // Assert: the edit control gets the line breaks it needs and never a null text.
            Assert.AreEqual(expected, result);
        }

        [TestMethod(DisplayName = "Verify that a scrollbar shows only in a direction the text overflows, counting the " +
            "room the other scrollbar takes")]
        #region *** Data Set ***
        [DataRow(100, 50, ScrollBars.None)]
        [DataRow(190, 90, ScrollBars.None)]
        [DataRow(300, 50, ScrollBars.Horizontal)]
        [DataRow(100, 150, ScrollBars.Vertical)]
        [DataRow(300, 150, ScrollBars.Both)]
        [DataRow(300, 90, ScrollBars.Both)]
        [DataRow(190, 150, ScrollBars.Both)]
        #endregion
        public void TextAreaScrollBarsTest(int textWidth, int textHeight, ScrollBars expected)
        {
            // Arrange: a 200 by 100 view and 17-pixel scrollbars.
            var textSize = new Size(textWidth, textHeight);
            var viewSize = new Size(width: 200, height: 100);
            var scrollBarSize = new Size(width: 17, height: 17);

            // Act: decide the scrollbars.
            var scrollBars = OverlayTextArea.GetScrollBars(textSize, viewSize, scrollBarSize);

            // Assert: text that fits gets none, and text that fits only without the other scrollbar gets both.
            Assert.AreEqual(expected, scrollBars);
        }

        [TestMethod(DisplayName = "Verify that the text box is read-only, does not wrap, stays out of the tab order and " +
            "uses a monospace font at the field font size")]
        #region *** Data Set ***
        [DataRow(9f)]
        [DataRow(12f)]
        #endregion
        public void TextAreaTextBoxTest(float points)
        {
            // Arrange: a field and a font of the given size; 9 points matches the default font, which raises no font
            // change.
            using var area = new OverlayTextArea();
            using var font = new Font(familyName: "Segoe UI", emSize: points);

            // Act: give the field the font.
            area.Font = font;

            // Assert: the text box keeps the mouse-only, read-only behavior and the monospace font of the same size.
            Assert.IsTrue(area.TextBox.Multiline);
            Assert.IsTrue(area.TextBox.ReadOnly);
            Assert.IsFalse(area.TextBox.WordWrap);
            Assert.IsFalse(area.TextBox.TabStop);
            Assert.AreEqual("Consolas", area.TextBox.Font.Name);
            Assert.AreEqual(points, area.TextBox.Font.SizeInPoints, delta: 0.01f);
        }

        [TestMethod(DisplayName = "Verify that a status message shows in the muted color, a value in the text color, " +
            "and the muted color survives a palette change")]
        public void TextAreaTextColorTest()
        {
            // Arrange: a field painted with the G4 palette.
            using var area = new OverlayTextArea();
            area.SetPalette(OverlayTheme.G4);

            // Act: show a status message.
            area.SetText(text: "No current value.", isMuted: true);

            // Act: paint the field again, which resets the text color before the field restores the muted one.
            area.SetPalette(OverlayTheme.G4);
            var statusColor = area.TextBox.ForeColor;

            // Act: show a multi-line value.
            area.SetText(text: "first\nsecond", isMuted: false);

            // Assert: the status stays muted, and the value takes the text color with Windows line breaks.
            Assert.AreEqual(OverlayTheme.G4.MutedText, statusColor);
            Assert.AreEqual(OverlayTheme.G4.Text, area.TextBox.ForeColor);
            Assert.AreEqual("first\r\nsecond", area.TextBox.Text);
        }

        [TestMethod(DisplayName = "Verify that the gap above the text is a quarter of the font height")]
        #region *** Data Set ***
        [DataRow(15, 3)]
        [DataRow(16, 4)]
        [DataRow(24, 6)]
        #endregion
        public void TextAreaTextTopTest(int fontHeight, int expected)
        {
            // Act: read the gap for the font height.
            var gap = OverlayTextArea.GetTextTop(fontHeight);

            // Assert: the gap matches the quarter line of a one-line input.
            Assert.AreEqual(expected, gap);
        }
    }
}
