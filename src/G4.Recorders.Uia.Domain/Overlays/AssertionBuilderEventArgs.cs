using System;

using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Carries an assertion the user added in the builder.
    /// </summary>
    /// <remarks>
    /// Raised by <see cref="AssertionBuilderForm"/> on the overlay UI thread; the overlay host adds the chain and the
    /// event name and hands the result to the capture service.
    /// </remarks>
    /// <param name="value">The assertion value, as it is broadcast.</param>
    internal sealed class AssertionBuilderEventArgs(RecorderAssertionValueModel value) : EventArgs
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets the assertion value, as it is broadcast.
        /// </summary>
        internal RecorderAssertionValueModel Value { get; } = value;
        #endregion
    }
}
