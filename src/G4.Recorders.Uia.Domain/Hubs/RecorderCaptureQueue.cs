using G4.Recorders.Common.Domain;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Uia.Domain.Hubs
{
    /// <summary>
    /// Exposes the UIA recorder's capture queue through the shared recorder contract.
    /// </summary>
    /// <remarks>
    /// The queue counters are process-wide state owned by the capture service. This adapter adds no state: it
    /// lets the shared input tools wait for that queue without knowing the recorder family.
    /// </remarks>
    public sealed class RecorderCaptureQueue : IRecorderCaptureQueue
    {
        #region *** Methods      ***
        /// <inheritdoc />
        public Task<bool> WaitForDrainAsync(TimeSpan timeout, CancellationToken cancellationToken)
        {
            return RecorderEventQueueState.Instance.WaitForDrainAsync(timeout, cancellationToken);
        }
        #endregion
    }
}
