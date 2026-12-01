using G4.Recorders.Common.Domain.Models;

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Computes how a screenshot is split into images and converts a pixel picked on one image back to the capture.
    /// </summary>
    /// <remarks>
    /// Compute-only and platform-neutral: the layout depends on the capture size alone, so it holds no pixels and
    /// needs no imaging library. Every recorder family uses this one layout, which is why a pixel picked on any
    /// recorder's screenshot converts the same way. Encoding the images is a separate, platform-owned step behind
    /// <see cref="IRecorderScreenshotEncoder"/>.
    /// </remarks>
    public static class RecorderScreenshotLayout
    {
        #region *** Constants    ***
        /// <summary>
        /// Specifies the largest width or height, in pixels, of any image a screenshot is delivered as.
        /// </summary>
        /// <remarks>Keeps the overview and every detail tile below client and model image-resize thresholds.</remarks>
        public const int ImageMaximumDimension = 1_000;
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Converts a pixel picked on one screenshot image into source-capture and target-surface pixels.
        /// </summary>
        /// <remarks>
        /// Rebuilds the layout from the current metrics, so the caller supplies no dimensions, origin, scale, or DPI.
        /// </remarks>
        /// <param name="metrics">The current capture metrics: size, origin, and nothing else is read.</param>
        /// <param name="imageNumber">The one-based number of the image the pixel was picked on.</param>
        /// <param name="x">The horizontal pixel on that image.</param>
        /// <param name="y">The vertical pixel on that image.</param>
        /// <returns>The pixel on the source capture and on the recorder's target surface.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="metrics"/> is null.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the metrics describe an empty capture.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the image number is not part of the layout, or the pixel lies outside that image.
        /// </exception>
        public static RecorderScreenshotPointModel ConvertPoint(RecorderScreenshotModel metrics, int imageNumber, int x, int y)
        {
            // Require the metrics before reading the capture size the whole conversion depends on.
            ArgumentNullException.ThrowIfNull(argument: metrics);

            // Reject an empty capture so a broken metrics read fails here instead of producing a wrong pixel.
            if (metrics.Width < 1 || metrics.Height < 1)
            {
                throw new InvalidOperationException("The recorder returned invalid screenshot metrics.");
            }

            // Rebuild the same views the screenshot was delivered as and find the one the caller picked on.
            var view = NewViews(sourceWidth: metrics.Width, sourceHeight: metrics.Height)
                .SingleOrDefault(item => item.ImageNumber == imageNumber);

            if (view == null)
            {
                var message = $"Image number {imageNumber} is not valid for the current recorder metrics.";
                throw new ArgumentOutOfRangeException(nameof(imageNumber), message);
            }

            // Reject a pixel outside the image so an off-image pick cannot land on a neighboring tile.
            AssertPixel(value: x, size: view.ImageSize.Width, imageNumber, parameterName: nameof(x));
            AssertPixel(value: y, size: view.ImageSize.Height, imageNumber, parameterName: nameof(y));

            // Scale overview pixels up to the source; every other view is native resolution and only offset.
            var sourceX = view.SourceBounds.X + (view.IsOverview
                ? ConvertPixel(value: x, fromSize: view.ImageSize.Width, toSize: view.SourceBounds.Width)
                : x);
            var sourceY = view.SourceBounds.Y + (view.IsOverview
                ? ConvertPixel(value: y, fromSize: view.ImageSize.Height, toSize: view.SourceBounds.Height)
                : y);

            // Add the capture origin so the result is a pixel on the target surface, not on the image.
            return new RecorderScreenshotPointModel
            {
                CoordinateSpace = RecorderCoordinateSpaces.PhysicalDesktopDevicePixels,
                SourceX = sourceX,
                SourceY = sourceY,
                TargetX = checked(metrics.OriginX + sourceX),
                TargetY = checked(metrics.OriginY + sourceY)
            };

            // Rejects a pixel outside the image and names the valid range. Reads its arguments only and reports the
            // failure through an out-of-range exception for the named parameter.
            static void AssertPixel(int value, int size, int imageNumber, string parameterName)
            {
                // Accept every pixel inside the image; the upper bound is exclusive.
                if (value >= 0 && value < size)
                {
                    return;
                }

                var message = $"Point {parameterName} must be from 0 through {size - 1} for image {imageNumber}.";
                throw new ArgumentOutOfRangeException(parameterName, message);
            }
        }

        /// <summary>
        /// Lists the images a capture of the given size is delivered as, in delivery order.
        /// </summary>
        /// <remarks>
        /// A capture that fits the image limit is one native view. A larger one is an overview followed by
        /// native-resolution tiles, row by row. An empty capture has no views.
        /// </remarks>
        /// <param name="sourceWidth">The capture width in pixels.</param>
        /// <param name="sourceHeight">The capture height in pixels.</param>
        /// <returns>The views, numbered from one; empty when either dimension is below one.</returns>
        public static List<RecorderScreenshotViewModel> NewViews(int sourceWidth, int sourceHeight)
        {
            // An empty capture has nothing to deliver.
            if (sourceWidth < 1 || sourceHeight < 1)
            {
                return [];
            }

            // Deliver a small capture as one image at its own resolution.
            var sourceBounds = new Rectangle(x: 0, y: 0, width: sourceWidth, height: sourceHeight);
            if (Math.Max(sourceWidth, sourceHeight) <= ImageMaximumDimension)
            {
                return
                [
                    new RecorderScreenshotViewModel
                    {
                        ImageNumber = 1,
                        ImageSize = sourceBounds.Size,
                        Kind = RecorderScreenshotViewKinds.Native,
                        SourceBounds = sourceBounds
                    }
                ];
            }

            // Lead a large capture with a downscaled overview so the reader can orient before reading tiles.
            var views = new List<RecorderScreenshotViewModel>
            {
                new()
                {
                    ImageNumber = 1,
                    ImageSize = NewOverviewSize(sourceWidth, sourceHeight),
                    IsOverview = true,
                    Kind = RecorderScreenshotViewKinds.Overview,
                    SourceBounds = sourceBounds
                }
            };

            // Tile the capture at native resolution, row by row, so every source pixel appears unscaled once.
            var imageNumber = 2;
            var row = 0;
            for (var top = 0; top < sourceHeight; top += ImageMaximumDimension, row++)
            {
                var column = 0;
                for (var left = 0; left < sourceWidth; left += ImageMaximumDimension, column++)
                {
                    // Clip the last tile of each row and column to the capture edge.
                    var bounds = new Rectangle(
                        x: left,
                        y: top,
                        width: Math.Min(ImageMaximumDimension, sourceWidth - left),
                        height: Math.Min(ImageMaximumDimension, sourceHeight - top));

                    views.Add(new RecorderScreenshotViewModel
                    {
                        Column = column,
                        ImageNumber = imageNumber++,
                        ImageSize = bounds.Size,
                        Kind = RecorderScreenshotViewKinds.Detail,
                        Row = row,
                        SourceBounds = bounds
                    });
                }
            }

            return views;
        }

        // Maps a pixel index from one axis length to another, end to end, so the first and last pixels of the
        // overview land on the first and last pixels of the source. A one-pixel axis has only index zero.
        private static int ConvertPixel(int value, int fromSize, int toSize)
        {
            // A one-pixel axis has a single valid index on either side.
            if (fromSize == 1 || toSize == 1)
            {
                return 0;
            }

            return (int)Math.Round(value / (double)(fromSize - 1) * (toSize - 1), MidpointRounding.AwayFromZero);
        }

        // Scales a large capture down to the image limit, keeping its aspect ratio and at least one pixel per axis.
        private static Size NewOverviewSize(int sourceWidth, int sourceHeight)
        {
            // Scale by the longer axis so neither axis exceeds the limit.
            var scale = ImageMaximumDimension / (double)Math.Max(sourceWidth, sourceHeight);

            return new Size(
                width: Math.Max(1, (int)Math.Round(sourceWidth * scale, MidpointRounding.AwayFromZero)),
                height: Math.Max(1, (int)Math.Round(sourceHeight * scale, MidpointRounding.AwayFromZero)));
        }
        #endregion
    }
}
