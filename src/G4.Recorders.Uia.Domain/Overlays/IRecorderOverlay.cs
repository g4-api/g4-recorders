using System;

using G4.Recorders.Uia.Domain.Models;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// The on-screen overlay of the UIA recorder: the frame around the targeted element, the chip with its assert and
    /// wait parts, and the builder.
    /// </summary>
    /// <remarks>
    /// The capture service feeds the overlay from its existing hover and focus snapshots and its input hooks, and
    /// broadcasts the assertions and waits the overlay raises through the same path as input events. The hook-facing
    /// members (<see cref="AddInput"/>, <see cref="TestOwnForeground"/>, <see cref="TestOwnPoint"/>) read only
    /// in-memory state and return immediately, because they run inside low-level hook callbacks. Nothing here performs
    /// UI Automation work on the caller's thread.
    /// </remarks>
    public interface IRecorderOverlay : IDisposable
    {
        #region *** Methods      ***
        /// <summary>
        /// Occurs when the user adds an assertion or a wait in the builder.
        /// </summary>
        /// <remarks>
        /// Raised on the overlay UI thread; handlers return quickly and never block it.
        /// </remarks>
        event EventHandler<RecorderStepEventArgs> StepAdded;

        /// <summary>
        /// Records user input that the recorder captured, which hides the chip and restarts the dwell wait.
        /// </summary>
        void AddInput();

        /// <summary>
        /// Hides every overlay window because no client is connected.
        /// </summary>
        void Reset();

        /// <summary>
        /// Publishes the element that has keyboard focus, resolved from a focus snapshot.
        /// </summary>
        /// <param name="chain">The focus chain, with trigger bounds in physical pixels.</param>
        /// <remarks>
        /// Focus inside the recorder's own windows is ignored, so the builder never becomes a target.
        /// </remarks>
        void SetFocusTarget(UiaChainModel chain);

        /// <summary>
        /// Publishes the element under the pointer, resolved from a hover snapshot.
        /// </summary>
        /// <param name="chain">The hover chain, with trigger bounds in physical pixels.</param>
        void SetHoverTarget(UiaChainModel chain);

        /// <summary>
        /// Tests whether the recorder's own builder has keyboard focus, so key presses typed into it are not recorded.
        /// </summary>
        /// <returns><see langword="true"/> when the builder is the foreground window.</returns>
        bool TestOwnForeground();

        /// <summary>
        /// Tests whether a screen point lies on one of the recorder's own clickable windows, so clicks there are not
        /// recorded and hover resolution ignores them.
        /// </summary>
        /// <param name="x">The horizontal physical screen coordinate.</param>
        /// <param name="y">The vertical physical screen coordinate.</param>
        /// <returns><see langword="true"/> when the point lies on the chip or the builder.</returns>
        bool TestOwnPoint(int x, int y);
        #endregion
    }
}
