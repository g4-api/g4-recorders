using Microsoft.VisualStudio.TestTools.UnitTesting;

using G4.Recorders.Uia.Domain.Overlays.Controls;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays.Controls
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayNumberField))]
    [TestCategory("UnitTest")]
    public sealed class OverlayNumberFieldTests
    {
        [TestMethod(DisplayName = "Verify that typed text reads as a whole number of at least one, with no upper limit " +
            "below the largest 32-bit value")]
        #region *** Data Set ***
        [DataRow("10000", 500, 10000)]
        [DataRow("900000", 500, 900000)]
        [DataRow("00250", 500, 250)]
        [DataRow("1 500", 500, 1500)]
        [DataRow("0", 500, 1)]
        [DataRow("000", 500, 1)]
        [DataRow("2147483647", 500, 2147483647)]
        [DataRow("2147483648", 500, 2147483647)]
        [DataRow("99999999999999", 500, 2147483647)]
        [DataRow("", 500, 500)]
        [DataRow("abc", 500, 500)]
        [DataRow(null, 500, 500)]
        [DataRow("", 0, 1)]
        #endregion
        public void NumberFieldConvertTest(string text, int fallback, int expected)
        {
            // Act: read the text with the given fallback.
            var value = OverlayNumberField.ConvertToValue(text, fallback);

            // Assert: digits count, a huge number caps at the largest value, zero rises to one, and no digits fall back.
            Assert.AreEqual(expected, value);
        }

        [TestMethod(DisplayName = "Verify that a step stays between one and the largest 32-bit value")]
        #region *** Data Set ***
        [DataRow(10000, 1000L, 11000)]
        [DataRow(10000, -1000L, 9000)]
        [DataRow(500, -1000L, 1)]
        [DataRow(1, -1000L, 1)]
        [DataRow(2147483000, 1000L, 2147483647)]
        [DataRow(2147483647, 1000L, 2147483647)]
        #endregion
        public void NumberFieldStepTest(int value, long delta, int expected)
        {
            // Act: add the step.
            var result = OverlayNumberField.AddStep(value, delta);

            // Assert: the result lands on a limit instead of passing it or wrapping around.
            Assert.AreEqual(expected, result);
        }
    }
}
