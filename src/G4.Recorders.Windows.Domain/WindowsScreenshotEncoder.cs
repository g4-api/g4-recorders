using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace G4.Recorders.Windows.Domain
{
    /// <summary>
    /// Encodes the views of a captured screenshot with GDI+, the imaging library of Windows recorders.
    /// </summary>
    /// <remarks>
    /// Stateless: the source image is decoded once per call and released before the call returns. A native view
    /// reuses the capture's own bytes, a detail tile is cropped without scaling, and an overview is downscaled with
    /// high-quality resampling so small text stays readable.
    /// </remarks>
    public sealed class WindowsScreenshotEncoder : IRecorderScreenshotEncoder
    {
        #region *** Methods      ***
        /// <inheritdoc />
        public IReadOnlyList<string> ConvertViews(RecorderScreenshotModel screenshot, IReadOnlyList<RecorderScreenshotViewModel> views)
        {
            // Require both inputs before decoding the capture.
            ArgumentNullException.ThrowIfNull(argument: screenshot);
            ArgumentNullException.ThrowIfNull(argument: views);

            // Decode the capture once and share it across every view; both are released when the call returns.
            using var sourceStream = new MemoryStream(Convert.FromBase64String(screenshot.ImageBase64));
            using var sourceImage = new Bitmap(sourceStream);

            // Encode the views in order, so the result lines up with the caller's list.
            var images = new List<string>(capacity: views.Count);
            foreach (var view in views)
            {
                // A native view is the capture itself; re-encoding it only costs time.
                var image = view.Kind == RecorderScreenshotViewKinds.Native
                    ? screenshot.ImageBase64
                    : ConvertView(sourceImage, view);

                images.Add(image);
            }

            return images;
        }

        // Encodes one non-native view as a PNG: a native-resolution crop for a tile, a downscale for the overview.
        // Every bitmap, graphics context, and stream it creates is released before it returns.
        private static string ConvertView(Bitmap sourceImage, RecorderScreenshotViewModel view)
        {
            // Crop a tile without scaling, so one image pixel stays one source pixel.
            if (!view.IsOverview)
            {
                using var detail = sourceImage.Clone(view.SourceBounds, PixelFormat.Format32bppArgb);
                using var detailStream = new MemoryStream();
                detail.Save(detailStream, ImageFormat.Png);

                return Convert.ToBase64String(detailStream.ToArray());
            }

            // Draw the whole capture onto a smaller canvas with the highest-quality resampling GDI+ offers.
            using var canvas = new Bitmap(view.ImageSize.Width, view.ImageSize.Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(canvas))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.DrawImage(
                    image: sourceImage,
                    destRect: new Rectangle(Point.Empty, view.ImageSize),
                    srcRect: view.SourceBounds,
                    srcUnit: GraphicsUnit.Pixel);
            }

            using var canvasStream = new MemoryStream();
            canvas.Save(canvasStream, ImageFormat.Png);

            return Convert.ToBase64String(canvasStream.ToArray());
        }
        #endregion
    }
}
