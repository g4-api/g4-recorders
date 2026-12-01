using System;

using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Carries an assertion or a wait the user added in the builder.
    /// </summary>
    /// <remarks>
    /// Raised by <see cref="AssertionBuilderForm"/> on the overlay UI thread; the overlay host adds the chain, the event
    /// type and the event name for the mode and hands the result to the capture service.
    /// </remarks>
    /// <param name="mode">The builder mode, one of the <see cref="OverlayBuilderModes"/> values.</param>
    /// <param name="value">The step value, as it is broadcast.</param>
    internal sealed class AssertionBuilderEventArgs(string mode, RecorderAssertionValueModel value) : EventArgs
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets the builder mode the step was added in, one of the <see cref="OverlayBuilderModes"/> values.
        /// </summary>
        internal string Mode { get; } = mode;

        /// <summary>
        /// Gets the step value, as it is broadcast; a wait carries its timeout and an assertion none.
        /// </summary>
        internal RecorderAssertionValueModel Value { get; } = value;
        #endregion
    }
}
