using Microsoft.VisualStudio.TestTools.UnitTesting;

using G4.Recorders.Uia.Domain.Overlays;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(AssertionBuilderForm))]
    [TestCategory("UnitTest")]
    public sealed class AssertionBuilderFormTests
    {
        [TestMethod(DisplayName = "Verify that the check line shows the value as it is, or why there is none")]
        #region *** Data Set ***
        [DataRow("Submit order", false, "Submit order")]
        [DataRow("first\nsecond", false, "first\nsecond")]
        [DataRow("", false, "The current value is empty.")]
        [DataRow(null, false, "No current value.")]
        [DataRow(null, true, "Password field: never read.")]
        [DataRow("secret", true, "Password field: never read.")]
        #endregion
        public void BuilderActualTextTest(string actual, bool isPassword, string expected)
        {
            // Act: describe the live value.
            var text = AssertionBuilderForm.NewActualText(actual, isPassword);

            // Assert: a value has no prefix, and a password field never shows its value.
            Assert.AreEqual(expected, text);
        }

        [TestMethod(DisplayName = "Verify that a verdict is worded for the builder mode, and a wait that does not " +
            "hold yet reads as pending")]
        #region *** Data Set ***
        [DataRow(OverlayStepCheck.Passes, OverlayBuilderModes.Assertion, "Passes now")]
        [DataRow(OverlayStepCheck.Fails, OverlayBuilderModes.Assertion, "Fails now")]
        [DataRow(OverlayStepCheck.Passes, OverlayBuilderModes.Wait, "Met now")]
        [DataRow(OverlayStepCheck.Fails, OverlayBuilderModes.Wait, "Not met yet")]
        [DataRow(OverlayStepCheck.Invalid, OverlayBuilderModes.Assertion, "Invalid pattern")]
        [DataRow(OverlayStepCheck.Invalid, OverlayBuilderModes.Wait, "Invalid pattern")]
        [DataRow(OverlayStepCheck.None, OverlayBuilderModes.Wait, "")]
        #endregion
        public void BuilderVerdictTextTest(string verdict, string mode, string expected)
        {
            // Act: word the verdict for the mode.
            var text = AssertionBuilderForm.NewVerdictText(verdict, mode);

            // Assert: only the pass and the fail are worded by mode; a step that cannot be judged has no wording.
            Assert.AreEqual(expected, text);
        }
    }
}
