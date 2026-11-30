using System.Collections.Generic;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Decides which captured input belongs to the recorder's own windows and is therefore never recorded.
    /// </summary>
    /// <remarks>
    /// A press on the chip or in the builder is the user's work on the recorder, not on the application. Its release
    /// often lands elsewhere: Enter in the builder closes it, so the key comes up in the application. The filter
    /// remembers every press it dropped and drops the matching release too, so the recording never gets an orphan
    /// release, which a client would replay as a key press or a click. The low-level hook thread owns the only instance,
    /// so the state needs no locking.
    /// </remarks>
    internal sealed class OverlayInputFilter
    {
        #region *** Fields       ***
        // Holds the mouse buttons whose press was dropped, as one bit per button, until their release.
        private int _droppedButtons;

        // Holds the virtual keys whose press was dropped, until their release.
        private readonly HashSet<uint> _droppedKeys = [];
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Forgets every dropped press, for example when a new recording session starts.
        /// </summary>
        internal void Clear()
        {
            // Forget both kinds of dropped presses, so no later release is dropped for an earlier session.
            _droppedButtons = 0;
            _droppedKeys.Clear();
        }

        /// <summary>
        /// Tests whether a mouse button transition is dropped.
        /// </summary>
        /// <param name="button">The button number, from 0 to 30.</param>
        /// <param name="isDown">Whether the transition is a press; otherwise it is a release.</param>
        /// <param name="isOwn">Whether the pointer is on one of the recorder's own windows.</param>
        /// <returns><see langword="true"/> when the transition is dropped.</returns>
        internal bool TestButton(int button, bool isDown, bool isOwn)
        {
            // Address the button by its own bit, so each button pairs its press and release independently.
            var mask = 1 << button;

            // Drop a press on an own window and remember it for its release.
            if (isDown)
            {
                if (isOwn)
                {
                    _droppedButtons |= mask;
                }
                else
                {
                    _droppedButtons &= ~mask;
                }

                return isOwn;
            }

            // Drop the release of a dropped press wherever it lands, and any release on an own window.
            var wasDropped = (_droppedButtons & mask) != 0;
            _droppedButtons &= ~mask;
            return wasDropped || isOwn;
        }

        /// <summary>
        /// Tests whether a key transition is dropped.
        /// </summary>
        /// <param name="virtualKey">The virtual-key code.</param>
        /// <param name="isDown">Whether the transition is a press, including an auto-repeat; otherwise a release.</param>
        /// <param name="isOwn">Whether one of the recorder's own windows has keyboard focus.</param>
        /// <returns><see langword="true"/> when the transition is dropped.</returns>
        internal bool TestKey(uint virtualKey, bool isDown, bool isOwn)
        {
            // Drop a press typed into an own window and remember it for its release.
            if (isDown)
            {
                if (isOwn)
                {
                    _droppedKeys.Add(virtualKey);
                }

                return isOwn;
            }

            // Drop the release of a dropped press wherever focus went, and any release in an own window.
            var wasDropped = _droppedKeys.Remove(virtualKey);
            return wasDropped || isOwn;
        }
        #endregion
    }
}
