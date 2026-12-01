using G4.Recorders.Common.Domain.Models;

using System.Collections.Generic;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Represents the platform-owned step that turns one captured screenshot into the images it is delivered as.
    /// </summary>
    /// <remarks>
    /// The layout of those images is platform-neutral (<see cref="RecorderScreenshotLayout"/>); cropping and scaling
    /// pixels is not, because it needs an imaging library. Each platform supplies its own encoder, so the shared
    /// recorder contract never depends on one operating system.
    /// </remarks>
    public interface IRecorderScreenshotEncoder
    {
        #region *** Methods      ***
        /// <summary>
        /// Encodes every view of a captured screenshot.
        /// </summary>
        /// <param name="screenshot">The capture, with its pixels inline as base64.</param>
        /// <param name="views">The views to encode, as <see cref="RecorderScreenshotLayout.NewViews"/> listed them.</param>
        /// <returns>
        /// One base64 image per view, in the order of <paramref name="views"/>, in the capture's own image format.
        /// </returns>
        IReadOnlyList<string> ConvertViews(RecorderScreenshotModel screenshot, IReadOnlyList<RecorderScreenshotViewModel> views);
        #endregion
    }
}
