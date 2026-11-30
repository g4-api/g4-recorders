using Microsoft.VisualStudio.TestTools.UnitTesting;

using G4.Recorders.Uia.Domain.Overlays;

namespace G4.Recorders.Uia.Domain.UnitTests.Overlays
{
    [TestClass]
    [OSCondition(OperatingSystems.Windows)]
    [TestCategory(nameof(AssertionChipTracker))]
    [TestCategory("UnitTest")]
    public sealed class AssertionChipTrackerTests
    {
        // Provides the dwell wait used by every test, matching the shipped default.
        private const int WaitMilliseconds = 1500;

        [TestMethod(DisplayName = "Verify that the chip is due only after the same element stays targeted for the wait")]
        #region *** Data Set ***
        [DataRow(1499, false)]
        [DataRow(1500, true)]
        [DataRow(4000, true)]
        #endregion
        public void TrackerWaitTest(int elapsedMilliseconds, bool expected)
        {
            // Arrange: target one element at time 1000.
            var tracker = new AssertionChipTracker();
            tracker.Update(targetKey: "save", timestampMilliseconds: 1000);

            // Act: ask after the elapsed time.
            var isDue = tracker.TestDue(1000 + elapsedMilliseconds, WaitMilliseconds, isButtonDown: false);

            // Assert: the chip waits for the full dwell.
            Assert.AreEqual(expected, isDue);
        }

        [TestMethod(DisplayName = "Verify that input restarts the wait for the current element")]
        public void TrackerInputRestartTest()
        {
            // Arrange: target an element and type after one second.
            var tracker = new AssertionChipTracker();
            tracker.Update(targetKey: "name", timestampMilliseconds: 0);
            tracker.AddInput(timestampMilliseconds: 1000);

            // Act: ask just before and at the end of a full wait counted from the input.
            var isDueEarly = tracker.TestDue(2400, WaitMilliseconds, isButtonDown: false);
            var isDueLate = tracker.TestDue(2500, WaitMilliseconds, isButtonDown: false);

            // Assert: the chip never interrupts typing.
            Assert.IsFalse(isDueEarly);
            Assert.IsTrue(isDueLate);
        }

        [TestMethod(DisplayName = "Verify that a held mouse button blocks the chip")]
        public void TrackerButtonDownTest()
        {
            // Arrange: target an element long enough for the chip.
            var tracker = new AssertionChipTracker();
            tracker.Update(targetKey: "list", timestampMilliseconds: 0);

            // Act: ask while a button is held, as during a drag.
            var isDue = tracker.TestDue(5000, WaitMilliseconds, isButtonDown: true);

            // Assert: no chip appears under a pressed button.
            Assert.IsFalse(isDue);
        }

        [TestMethod(DisplayName = "Verify that a dismissed chip stays away from its element until the pointer leaves it")]
        public void TrackerSuppressUntilLeaveTest()
        {
            // Arrange: target an element and dismiss its chip.
            var tracker = new AssertionChipTracker();
            tracker.Update(targetKey: "status", timestampMilliseconds: 0);
            tracker.Suppress();

            // Act: stay on the element, then leave it and come back.
            var isDueWhileStaying = tracker.TestDue(9000, WaitMilliseconds, isButtonDown: false);
            tracker.Update(targetKey: null, timestampMilliseconds: 9100);
            tracker.Update(targetKey: "status", timestampMilliseconds: 9200);
            var isDueAfterReturn = tracker.TestDue(10700, WaitMilliseconds, isButtonDown: false);

            // Assert: the chip returns only after the pointer left the element and rested on it again.
            Assert.IsFalse(isDueWhileStaying);
            Assert.IsTrue(isDueAfterReturn);
        }

        [TestMethod(DisplayName = "Verify that a new target restarts the wait and nothing is due without a target")]
        public void TrackerTargetChangeTest()
        {
            // Arrange: rest on one element, then move to another at time 2000.
            var tracker = new AssertionChipTracker();
            tracker.Update(targetKey: "first", timestampMilliseconds: 0);
            tracker.Update(targetKey: "second", timestampMilliseconds: 2000);

            // Act: ask just after the move, and again after clearing the target.
            var isDueAfterMove = tracker.TestDue(2100, WaitMilliseconds, isButtonDown: false);
            tracker.Update(targetKey: null, timestampMilliseconds: 2200);
            var isDueWithoutTarget = tracker.TestDue(9000, WaitMilliseconds, isButtonDown: false);

            // Assert: neither case offers the chip.
            Assert.IsFalse(isDueAfterMove);
            Assert.IsFalse(isDueWithoutTarget);
            Assert.IsNull(tracker.TargetKey);
        }
    }
}
