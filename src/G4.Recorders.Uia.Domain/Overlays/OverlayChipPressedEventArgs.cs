using System;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Carries the chip part the user clicked.
    /// </summary>
    /// <remarks>
    /// The chip raises it on the overlay UI thread; the overlay opens the builder in the clicked mode.
    /// </remarks>
    /// <param name="mode">The mode of the clicked part, one of the <see cref="OverlayBuilderModes"/> values.</param>
    internal sealed class OverlayChipPressedEventArgs(string mode) : EventArgs
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets the mode of the clicked part, one of the <see cref="OverlayBuilderModes"/> values.
        /// </summary>
        internal string Mode { get; } = mode;
        #endregion
    }
}
