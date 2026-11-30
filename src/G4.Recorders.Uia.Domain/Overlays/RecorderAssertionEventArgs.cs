using System;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Uia.Domain.Models;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Carries an assertion the user added, as the complete event the recorder broadcasts.
    /// </summary>
    /// <remarks>
    /// The overlay raises it on its UI thread through <see cref="IRecorderOverlay.AssertionAdded"/>; the capture service
    /// queues the event behind the input already captured and broadcasts it unchanged.
    /// </remarks>
    /// <param name="assertionEvent">
    /// The assertion event: type <c>Assertion</c>, the configured event name, the chain of the asserted element, the
    /// time the user pressed Add, and a <see cref="RecorderAssertionValueModel"/> value.
    /// </param>
    public sealed class RecorderAssertionEventArgs(UiaEventModel assertionEvent) : EventArgs
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets the assertion event, ready to broadcast.
        /// </summary>
        public UiaEventModel Event { get; } = assertionEvent;
        #endregion
    }
}
