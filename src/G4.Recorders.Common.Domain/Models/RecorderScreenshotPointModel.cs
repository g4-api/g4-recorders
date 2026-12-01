namespace G4.Recorders.Common.Domain.Models
{
    /// <summary>
    /// Carries a pixel picked on one screenshot image, converted into the recorder's own coordinates.
    /// </summary>
    /// <remarks>
    /// The recorder owns the conversion, so a caller never handles image scaling, tile offsets, the capture origin,
    /// or DPI. The target pixel is the value the pointer and grounding tools accept.
    /// </remarks>
    public class RecorderScreenshotPointModel
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets or sets the coordinate space of the target pixel, one of the <see cref="RecorderCoordinateSpaces"/> values.
        /// </summary>
        public string CoordinateSpace { get; set; }

        /// <summary>
        /// Gets or sets the horizontal position of the pixel on the source capture.
        /// </summary>
        public int SourceX { get; set; }

        /// <summary>
        /// Gets or sets the vertical position of the pixel on the source capture.
        /// </summary>
        public int SourceY { get; set; }

        /// <summary>
        /// Gets or sets the horizontal position of the pixel on the recorder's target surface.
        /// </summary>
        public int TargetX { get; set; }

        /// <summary>
        /// Gets or sets the vertical position of the pixel on the recorder's target surface.
        /// </summary>
        public int TargetY { get; set; }
        #endregion
    }
}
