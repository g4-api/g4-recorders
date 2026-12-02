using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Linq;

using G4.Recorders.Uia.Domain.Overlays;
using G4.Recorders.Uia.Domain.Overlays.Controls;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays.Controls
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayEditBox))]
    [TestCategory("UnitTest")]
    public sealed class OverlayEditBoxTests
    {
        [TestMethod(DisplayName = "Verify that a text field gives its edit box the white text of the G4 palette on the " +
            "surface color")]
        public void EditBoxFieldColorsTest()
        {
            // Arrange: a text field.
            using var field = new OverlayTextField();

            // Act: paint the field with the High Contrast palette, then the G4 palette.
            field.SetPalette(OverlayTheme.NewHighContrastPalette());
            field.SetPalette(OverlayTheme.G4);

            // Assert: the edit box takes the colors of the last palette.
            Assert.AreEqual(OverlayTheme.G4.Text, field.TextBox.ForeColor);
            Assert.AreEqual(OverlayTheme.G4.Surface, field.TextBox.BackColor);
        }

        [TestMethod(DisplayName = "Verify that an edit box rejects a missing palette")]
        public void EditBoxNullPaletteTest()
        {
            // Arrange: an edit box without a window.
            using var box = new OverlayEditBox();

            // Act and assert: a missing palette is a caller error.
            Assert.ThrowsExactly<ArgumentNullException>(() => box.SetPalette(palette: null));
        }

        [TestMethod(DisplayName = "Verify that the paint, keyboard, mouse, timer, scroll, focus and selection messages " +
            "repaint the selection, and other messages do not")]
        #region *** Data Set ***
        [DataRow(OverlayNativeMethods.WmPaint, true)]
        [DataRow(OverlayNativeMethods.WmKeyFirst, true)]
        [DataRow(OverlayNativeMethods.WmKeyLast, true)]
        [DataRow(OverlayNativeMethods.WmMouseFirst, true)]
        [DataRow(OverlayNativeMethods.WmMouseLast, true)]
        [DataRow(OverlayNativeMethods.WmTimer, true)]
        [DataRow(OverlayNativeMethods.WmHScroll, true)]
        [DataRow(OverlayNativeMethods.WmVScroll, true)]
        [DataRow(OverlayNativeMethods.WmSetFocus, true)]
        [DataRow(OverlayNativeMethods.WmKillFocus, true)]
        [DataRow(OverlayNativeMethods.EmSetSel, true)]
        [DataRow(OverlayNativeMethods.WmNcHitTest, false)]
        [DataRow(OverlayNativeMethods.EmSetMargins, false)]
        // WM_CLOSE (0x0010) is a message unrelated to the selection.
        [DataRow(0x0010, false)]
        #endregion
        public void EditBoxSelectionMessageTest(int message, bool expected)
        {
            // Act: test the message.
            var isSelectionMessage = OverlayEditBox.TestSelectionMessage(message);

            // Assert: only messages that can paint or change the selection repaint it.
            Assert.AreEqual(expected, isSelectionMessage);
        }

        [TestMethod(DisplayName = "Verify that a selection splits into one segment per line, without the line breaks")]
        #region *** Data Set ***
        [DataRow("Submit order", 0, 6, "0:6")]
        [DataRow("Submit order", 7, 5, "7:5")]
        [DataRow("Submit order", 3, 0, "")]
        [DataRow("first\r\nsecond", 0, 13, "0:5|7:6")]
        [DataRow("first\r\nsecond", 2, 7, "2:3|7:2")]
        [DataRow("first\r\n\r\nthird", 0, 14, "0:5|9:5")]
        [DataRow("first\nsecond", 3, 6, "3:2|6:3")]
        [DataRow("first\r\nsecond", 5, 2, "")]
        [DataRow("short", 2, 40, "2:3")]
        [DataRow("short", -3, 5, "0:2")]
        [DataRow(null, 0, 4, "")]
        #endregion
        public void EditBoxSelectionSegmentsTest(
            string text,
            int start,
            int length,
            string expected
        )
        {
            // Act: split the selection into segments.
            var segments = OverlayEditBox.GetSelectionSegments(text, start, length);

            // Assert: each line keeps its selected characters, breaks and positions past the text are left out.
            var pairs = segments.Select(segment => $"{segment.Start}:{segment.Length}");
            var actual = string.Join(separator: "|", values: pairs);
            Assert.AreEqual(expected, actual);
        }
    }
}
