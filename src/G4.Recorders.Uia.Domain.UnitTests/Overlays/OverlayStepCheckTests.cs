using Microsoft.VisualStudio.TestTools.UnitTesting;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Uia.Domain.Overlays;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayStepCheck))]
    [TestCategory("UnitTest")]
    public sealed class OverlayStepCheckTests
    {
        [TestMethod(DisplayName = "Verify that an operator judges the live value against the expected value")]
        #region *** Data Set ***
        [DataRow("Equal", "Loaded", "Loaded", OverlayStepCheck.Passes)]
        [DataRow("Equal", "Loaded", "loaded", OverlayStepCheck.Fails)]
        [DataRow("NotEqual", "Loaded", "Loading", OverlayStepCheck.Passes)]
        [DataRow("Match", "^Load", "Loaded", OverlayStepCheck.Passes)]
        [DataRow("NotMatch", "^Load", "Loaded", OverlayStepCheck.Fails)]
        [DataRow("Match", "(", "Loaded", OverlayStepCheck.Invalid)]
        [DataRow("Greater", "9", "14", OverlayStepCheck.Passes)]
        [DataRow("GreaterEqual", "14", "14", OverlayStepCheck.Passes)]
        [DataRow("Lower", "9", "14", OverlayStepCheck.Fails)]
        [DataRow("LowerEqual", "14.5", "14", OverlayStepCheck.Passes)]
        [DataRow("Greater", "nine", "14", OverlayStepCheck.None)]
        [DataRow("Unknown", "Loaded", "Loaded", OverlayStepCheck.None)]
        #endregion
        public void StepCheckOperatorTest(string stepOperator, string expected, string actual, string expectedVerdict)
        {
            // Arrange: a condition that reads the element text and takes an expected value.
            var condition = new RecorderAssertionConditionModel { Source = "Text", Value = "ElementText" };

            // Act: judge the step.
            var verdict = OverlayStepCheck.GetVerdict(new OverlayStepCheck.CheckOptions
            {
                Actual = actual,
                Condition = condition,
                Expected = expected,
                Operator = stepOperator
            });

            // Assert: the operator decided, or could not.
            Assert.AreEqual(expectedVerdict, verdict);
        }

        [TestMethod(DisplayName = "Verify that a condition without an expected value is judged by its source or by " +
            "the presence of the element")]
        #region *** Data Set ***
        [DataRow("ElementEnabled", "IsEnabled", "True", OverlayStepCheck.Passes)]
        [DataRow("ElementEnabled", "IsEnabled", "False", OverlayStepCheck.Fails)]
        [DataRow("ElementEnabled", "IsEnabled", null, OverlayStepCheck.None)]
        [DataRow("ElementExists", null, null, OverlayStepCheck.Passes)]
        [DataRow("ElementNotExists", null, null, OverlayStepCheck.Fails)]
        [DataRow("ElementCustom", null, null, OverlayStepCheck.None)]
        #endregion
        public void StepCheckStateTest(string conditionValue, string source, string actual, string expectedVerdict)
        {
            // Arrange: a condition that takes neither an operator nor an expected value.
            var condition = new RecorderAssertionConditionModel
            {
                RequiresExpected = false,
                Source = source,
                Value = conditionValue
            };

            // Act: judge the step.
            var verdict = OverlayStepCheck.GetVerdict(new OverlayStepCheck.CheckOptions
            {
                Actual = actual,
                Condition = condition
            });

            // Assert: a state follows its source, and only the two presence conditions are judged without one.
            Assert.AreEqual(expectedVerdict, verdict);
        }

        [TestMethod(DisplayName = "Verify that a step without a condition or without a live value gets no verdict")]
        public void StepCheckMissingInputTest()
        {
            // Arrange: a count, which has no source and takes an expected value.
            var count = new RecorderAssertionConditionModel { Value = "ElementCount" };

            // Act: judge a step without a condition and a count that was never read.
            var missingCondition = OverlayStepCheck.GetVerdict(new OverlayStepCheck.CheckOptions { Actual = "1" });
            var missingValue = OverlayStepCheck.GetVerdict(new OverlayStepCheck.CheckOptions
            {
                Condition = count,
                Expected = "1",
                Operator = "Equal"
            });

            // Assert: neither can be judged.
            Assert.AreEqual(OverlayStepCheck.None, missingCondition);
            Assert.AreEqual(OverlayStepCheck.None, missingValue);
        }
    }
}
