using System;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Decides when the assertion chip may appear over the targeted element.
    /// </summary>
    /// <remarks>
    /// The chip appears only after the same element stays targeted for the configured wait, with no button held and no
    /// input since the element became the target. After the user dismisses the chip, cancels the builder, or adds an
    /// assertion, the chip stays away from that element until the pointer leaves it. The tracker is pure state: the
    /// overlay UI thread owns the only instance and passes every timestamp in, so the rules are testable without a
    /// clock or a screen. Timestamps are monotonic milliseconds.
    /// </remarks>
    internal sealed class AssertionChipTracker
    {
        #region *** Fields       ***
        // Holds the most recent input timestamp; any input restarts the wait so the chip never interrupts typing.
        private long _lastInputMilliseconds;

        // Names the element the chip is held away from until the target changes, or null when nothing is suppressed.
        private string _suppressedKey;

        // Holds the timestamp at which the current target became the target.
        private long _targetSinceMilliseconds;

        // Names the current target, or null when the pointer rests on nothing usable.
        private string _targetKey;
        #endregion

        #region *** Properties   ***
        /// <summary>
        /// Gets the key of the current target, or null when there is none.
        /// </summary>
        internal string TargetKey => _targetKey;
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Records user input, which restarts the wait for the current target.
        /// </summary>
        /// <param name="timestampMilliseconds">The monotonic time of the input.</param>
        internal void AddInput(long timestampMilliseconds)
        {
            // Keep only the newest input, because the wait counts from the last one.
            if (timestampMilliseconds > _lastInputMilliseconds)
            {
                _lastInputMilliseconds = timestampMilliseconds;
            }
        }

        /// <summary>
        /// Holds the chip away from the current target until the pointer leaves it.
        /// </summary>
        internal void Suppress()
        {
            // Remember the element itself, so returning to it after leaving shows the chip again.
            _suppressedKey = _targetKey;
        }

        /// <summary>
        /// Tests whether the chip may appear now.
        /// </summary>
        /// <param name="timestampMilliseconds">The current monotonic time.</param>
        /// <param name="waitMilliseconds">The configured wait.</param>
        /// <param name="isButtonDown">Whether a mouse button is held, which blocks the chip during drags and presses.</param>
        /// <returns><see langword="true"/> when the chip may appear over the current target.</returns>
        internal bool TestDue(long timestampMilliseconds, int waitMilliseconds, bool isButtonDown)
        {
            // Never offer the chip without a target, over a suppressed target, or while a button is held.
            var isBlocked = _targetKey == null || _targetKey == _suppressedKey || isButtonDown;
            if (isBlocked)
            {
                return false;
            }

            // Count the wait from the later of the target change and the last input.
            var restMilliseconds = timestampMilliseconds - Math.Max(_targetSinceMilliseconds, _lastInputMilliseconds);
            return restMilliseconds >= waitMilliseconds;
        }

        /// <summary>
        /// Records the element currently targeted.
        /// </summary>
        /// <param name="targetKey">The identity of the targeted element, or null when nothing usable is targeted.</param>
        /// <param name="timestampMilliseconds">The monotonic time of the observation.</param>
        internal void Update(string targetKey, long timestampMilliseconds)
        {
            // Keep the start time while the same element stays targeted, so the wait keeps counting.
            if (targetKey == _targetKey)
            {
                return;
            }

            // Restart the wait for a new target, and release a suppression once the pointer left its element.
            _targetKey = targetKey;
            _targetSinceMilliseconds = timestampMilliseconds;

            if (targetKey != _suppressedKey)
            {
                _suppressedKey = null;
            }
        }
        #endregion
    }
}
