using Microsoft.VisualStudio.TestTools.UnitTesting;

using G4.Recorders.Uia.Domain.Overlays;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(OverlayInputFilter))]
    [TestCategory("UnitTest")]
    public sealed class OverlayInputFilterTests
    {
        // Provides the Enter virtual-key code, which closes the builder on its press.
        private const uint EnterKey = 0x0D;

        [TestMethod(DisplayName = "Verify that a key pressed in the builder is dropped together with its release " +
            "in the application")]
        public void FilterKeyReleaseAfterCloseTest()
        {
            // Arrange: a fresh filter.
            var filter = new OverlayInputFilter();

            // Act: press Enter in the builder, which closes it, then release Enter in the application.
            var isPressDropped = filter.TestKey(EnterKey, isDown: true, isOwn: true);
            var isReleaseDropped = filter.TestKey(EnterKey, isDown: false, isOwn: false);
            var isNextPressDropped = filter.TestKey(EnterKey, isDown: true, isOwn: false);

            // Assert: the pair is dropped, and the next press in the application is recorded.
            Assert.IsTrue(isPressDropped);
            Assert.IsTrue(isReleaseDropped);
            Assert.IsFalse(isNextPressDropped);
        }

        [TestMethod(DisplayName = "Verify that keys typed in the application are recorded")]
        public void FilterApplicationKeyTest()
        {
            // Arrange: a fresh filter.
            var filter = new OverlayInputFilter();

            // Act: press and release a key in the application.
            var isPressDropped = filter.TestKey(virtualKey: 0x41, isDown: true, isOwn: false);
            var isReleaseDropped = filter.TestKey(virtualKey: 0x41, isDown: false, isOwn: false);

            // Assert: both transitions are recorded.
            Assert.IsFalse(isPressDropped);
            Assert.IsFalse(isReleaseDropped);
        }

        [TestMethod(DisplayName = "Verify that a click on the chip is dropped even when the release lands elsewhere")]
        public void FilterButtonReleaseElsewhereTest()
        {
            // Arrange: a fresh filter.
            var filter = new OverlayInputFilter();

            // Act: press the left button on the chip, release it outside, then click in the application.
            var isPressDropped = filter.TestButton(button: 0, isDown: true, isOwn: true);
            var isReleaseDropped = filter.TestButton(button: 0, isDown: false, isOwn: false);
            var isNextPressDropped = filter.TestButton(button: 0, isDown: true, isOwn: false);
            var isNextReleaseDropped = filter.TestButton(button: 0, isDown: false, isOwn: false);

            // Assert: the own click is dropped and the next click is recorded.
            Assert.IsTrue(isPressDropped);
            Assert.IsTrue(isReleaseDropped);
            Assert.IsFalse(isNextPressDropped);
            Assert.IsFalse(isNextReleaseDropped);
        }

        [TestMethod(DisplayName = "Verify that buttons are tracked independently and a clear forgets dropped presses")]
        public void FilterButtonsIndependentTest()
        {
            // Arrange: press the right button on the builder.
            var filter = new OverlayInputFilter();
            filter.TestButton(button: 1, isDown: true, isOwn: true);

            // Act: release the left button in the application, then clear and release the right button there.
            var isLeftReleaseDropped = filter.TestButton(button: 0, isDown: false, isOwn: false);
            filter.Clear();
            var isRightReleaseDropped = filter.TestButton(button: 1, isDown: false, isOwn: false);

            // Assert: the left button is unaffected, and the cleared right press no longer drops its release.
            Assert.IsFalse(isLeftReleaseDropped);
            Assert.IsFalse(isRightReleaseDropped);
        }
    }
}
