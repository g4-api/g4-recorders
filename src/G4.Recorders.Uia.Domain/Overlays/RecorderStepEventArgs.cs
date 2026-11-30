using System;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Uia.Domain.Models;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Carries an assertion or a wait the user added, as the complete event the recorder broadcasts.
    /// </summary>
    /// <remarks>
    /// The overlay raises it on its UI thread through <see cref="IRecorderOverlay.StepAdded"/>; the capture service
    /// queues the event behind the input already captured and broadcasts it unchanged.
    /// </remarks>
    /// <param name="stepEvent">
    /// The step event: type <c>Assertion</c> or <c>Wait</c>, the configured event name of that type, the chain of the
    /// element, the time the user pressed Add, and a <see cref="RecorderAssertionValueModel"/> value.
    /// </param>
    public sealed class RecorderStepEventArgs(UiaEventModel stepEvent) : EventArgs
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets the step event, ready to broadcast.
        /// </summary>
        public UiaEventModel Event { get; } = stepEvent;
        #endregion
    }
}
