using Microsoft.VisualStudio.TestTools.UnitTesting;

using G4.Recorders.Uia.Domain.Overlays;
using G4.Recorders.Uia.Domain.Overlays.Controls;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays.Controls
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayModeSwitch))]
    [TestCategory("UnitTest")]
    public sealed class OverlayModeSwitchTests
    {
        [TestMethod(DisplayName = "Verify that a part is captioned without a plus sign")]
        #region *** Data Set ***
        [DataRow(OverlayBuilderModes.Assertion, "Assert")]
        [DataRow(OverlayBuilderModes.Wait, "Wait")]
        [DataRow("Unknown", "Assert")]
        #endregion
        public void ModeSwitchCaptionTest(string mode, string expected)
        {
            // Act: read the caption of the mode.
            var caption = OverlayModeSwitch.GetCaption(mode);

            // Assert: the caption names the step type alone.
            Assert.AreEqual(expected, caption);
        }

        [TestMethod(DisplayName = "Verify that a part is as wide as its icon, a gap, its caption and two paddings")]
        public void ModeSwitchPartWidthTest()
        {
            // Act: measure a part with a 40-pixel caption at a 15-pixel font.
            var width = OverlayModeSwitch.GetPartWidth(captionWidth: 40, fontHeight: 15);

            // Assert: padding 10, icon 14, gap 5, caption 40, padding 10.
            Assert.AreEqual(79, width);
        }

        [TestMethod(DisplayName = "Verify that setting the mode from code selects it without reporting a change")]
        public void ModeSwitchSetModeTest()
        {
            // Arrange: a switch that counts the changes it reports.
            using var modeSwitch = new OverlayModeSwitch();
            var changes = 0;
            modeSwitch.ModeChanged += (_, _) => changes++;

            // Act: select the wait mode, then an unknown mode.
            modeSwitch.Mode = OverlayBuilderModes.Wait;
            var selected = modeSwitch.Mode;
            modeSwitch.Mode = "Unknown";

            // Assert: the wait mode was selected, an unknown mode falls back to the assertion, and nothing was reported.
            Assert.AreEqual(OverlayBuilderModes.Wait, selected);
            Assert.AreEqual(OverlayBuilderModes.Assertion, modeSwitch.Mode);
            Assert.AreEqual(0, changes);
        }
    }
}
