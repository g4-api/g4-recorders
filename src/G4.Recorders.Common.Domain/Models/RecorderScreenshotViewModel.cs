using System.Drawing;

namespace G4.Recorders.Common.Domain.Models
{
    /// <summary>
    /// Describes one image a screenshot is delivered as: the whole capture, a downscaled overview, or a detail tile.
    /// </summary>
    /// <remarks>
    /// A capture larger than a model can read reliably is delivered as one overview plus native-resolution tiles.
    /// The layout is computed from the capture size alone, so the same views can be rebuilt later from metrics to
    /// convert a pixel picked on one of them, without the caller sending any geometry back.
    /// </remarks>
    public class RecorderScreenshotViewModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the zero-based tile column; meaningful for detail views only.
        /// </summary>
        public int Column { get; set; }

        /// <summary>
        /// Gets or sets the one-based number that identifies this image within its screenshot.
        /// </summary>
        public int ImageNumber { get; set; }

        /// <summary>
        /// Gets or sets the pixel size of the delivered image.
        /// </summary>
        public Size ImageSize { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the image is a downscaled overview of the whole capture.
        /// </summary>
        /// <remarks>Only an overview is scaled; every other view maps one image pixel to one source pixel.</remarks>
        public bool IsOverview { get; set; }

        /// <summary>
        /// Gets or sets the view kind, one of the <see cref="RecorderScreenshotViewKinds"/> values.
        /// </summary>
        public string Kind { get; set; }

        /// <summary>
        /// Gets or sets the zero-based tile row; meaningful for detail views only.
        /// </summary>
        public int Row { get; set; }

        /// <summary>
        /// Gets or sets the area of the source capture this image shows, in source pixels.
        /// </summary>
        public Rectangle SourceBounds { get; set; }
        #endregion
    }

    /// <summary>
    /// Names the kinds of image a screenshot is delivered as.
    /// </summary>
    public static class RecorderScreenshotViewKinds
    {
        #region *** Constants    ***
        /// <summary>
        /// A native-resolution tile of a capture that was too large to deliver as one image.
        /// </summary>
        public const string Detail = "detail";

        /// <summary>
        /// The whole capture at its own resolution, used when it is small enough to deliver as one image.
        /// </summary>
        public const string Native = "native";

        /// <summary>
        /// A downscaled image of the whole capture, delivered ahead of its detail tiles.
        /// </summary>
        public const string Overview = "overview";
        #endregion
    }
}
