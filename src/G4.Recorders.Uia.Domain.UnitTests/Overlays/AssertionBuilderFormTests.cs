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
        [TestMethod(DisplayName = "Verify that the current value box shows the value as it is, or why there is none")]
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
    }
}
