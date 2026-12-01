using G4.Recorders.Common.Domain.Models;

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace G4.Recorders.Windows.Domain
{
    /// <summary>
    /// Implements the recorder primitives against a Windows desktop: capture it, move its pointer, focus a window.
    /// </summary>
    /// <remarks>
    /// The one Windows implementation behind every recorder that observes a Windows desktop, so the UIA and SAP
    /// recorders capture, point, and focus identically. All coordinates are physical device pixels of the virtual
    /// desktop; the recorder executable declares per-monitor DPI awareness in its manifest, which is what keeps
    /// <see cref="SystemInformation.VirtualScreen"/> out of a virtualized coordinate space. The class is stateless
    /// and owns no handles beyond each call.
    /// </remarks>
    public static class WindowsDesktop
    {
        #region *** Constants    ***
        // Restores a minimized window before a foreground-focus attempt; the Win32 SW_RESTORE value.
        private const int ShowWindowRestore = 9;
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Captures the whole virtual desktop, or only its bounds.
        /// </summary>
        /// <param name="metricsOnly">When <c>true</c>, skips the pixel capture and returns only the bounds.</param>
        /// <returns>
        /// The desktop bounds and, unless only metrics were asked for, a lossless PNG inline as base64, because a
        /// remote caller cannot read a file on the recorder host.
        /// </returns>
        public static RecorderScreenshotModel GetScreenshot(bool metricsOnly)
        {
            // Describe the virtual desktop first; DPI awareness is fixed by the process manifest before any UI
            // exists, so these bounds are physical pixels.
            var virtualScreen = SystemInformation.VirtualScreen;
            var screenshot = new RecorderScreenshotModel
            {
                Height = virtualScreen.Height,
                MimeType = "image/png",
                OriginX = virtualScreen.X,
                OriginY = virtualScreen.Y,
                Width = virtualScreen.Width
            };

            // Skip the pixel capture when the caller only needs the coordinate space.
            if (metricsOnly)
            {
                return screenshot;
            }

            // Copy the whole virtual desktop into a bitmap of its exact size; the graphics context is released as
            // soon as the pixels are copied.
            using var bitmap = new Bitmap(virtualScreen.Width, virtualScreen.Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(
                    sourceX: virtualScreen.X,
                    sourceY: virtualScreen.Y,
                    destinationX: 0,
                    destinationY: 0,
                    blockRegionSize: virtualScreen.Size);
            }

            // Encode losslessly and inline, so the capture travels with the response.
            using var pngStream = new MemoryStream();
            bitmap.Save(pngStream, ImageFormat.Png);
            screenshot.ImageBase64 = Convert.ToBase64String(pngStream.ToArray());

            return screenshot;
        }

        /// <summary>
        /// Moves the physical cursor to the given physical desktop coordinates.
        /// </summary>
        /// <remarks>
        /// Does not read the position back: Windows can clamp the move, so a caller that needs the settled point
        /// reads it through its own cursor provider.
        /// </remarks>
        /// <param name="x">The horizontal physical desktop coordinate.</param>
        /// <param name="y">The vertical physical desktop coordinate.</param>
        /// <returns><c>true</c> when Windows accepted the move; otherwise <c>false</c>.</returns>
        public static bool SetCursorPosition(int x, int y)
        {
            return SetPhysicalCursorPos(x, y);
        }

        /// <summary>
        /// Brings the top-level window of one running process to the foreground, on a best-effort basis.
        /// </summary>
        /// <param name="windowTitle">
        /// A case-insensitive substring of the window title, or <c>null</c> or blank to skip title matching.
        /// </param>
        /// <param name="processName">
        /// An exact process name, or <c>null</c> or blank to skip process-name matching. Both identifiers must match
        /// when both are given.
        /// </param>
        /// <returns>
        /// The match and focus outcome. No match and several matches both report "not found", because guessing
        /// between windows focuses the wrong one; a found window that Windows refused to focus reports that too.
        /// </returns>
        /// <exception cref="ArgumentException">Thrown when neither identifier is given.</exception>
        public static RecorderWindowFocusModel SetWindowFocus(string windowTitle, string processName)
        {
            // Require at least one identifier before touching any process or window handle.
            var hasWindowTitle = !string.IsNullOrWhiteSpace(windowTitle);
            var hasProcessName = !string.IsNullOrWhiteSpace(processName);

            if (!hasWindowTitle && !hasProcessName)
            {
                var message = "SetWindowFocus requires windowTitle and/or processName.";
                throw new ArgumentException(message, nameof(windowTitle));
            }

            // Match processes that own a top-level window; an identifier that was not given never narrows the set.
            var matchedProcesses = Process
                .GetProcesses()
                .Where(process => process.MainWindowHandle != IntPtr.Zero)
                .Where(process => !hasWindowTitle || process.MainWindowTitle.Contains(windowTitle, StringComparison.OrdinalIgnoreCase))
                .Where(process => !hasProcessName || string.Equals(process.ProcessName, processName, StringComparison.Ordinal))
                .ToArray();

            // Report no match and several matches alike; packaged apps expose two same-titled processes, and
            // picking one of them focuses the wrong window half the time.
            if (matchedProcesses.Length != 1)
            {
                return new RecorderWindowFocusModel();
            }

            var targetProcess = matchedProcesses[0];

            return new RecorderWindowFocusModel
            {
                Focused = SetForeground(windowHandle: targetProcess.MainWindowHandle),
                Found = true,
                ProcessId = targetProcess.Id,
                ProcessName = targetProcess.ProcessName,
                WindowTitle = targetProcess.MainWindowTitle
            };
        }

        // Restores and focuses a window, then verifies the outcome independently, because Windows can refuse a
        // foreground request silently depending on which process owns the foreground lock. A process that exits
        // between matching and focusing is reported as not focused instead of failing the call.
        private static bool SetForeground(IntPtr windowHandle)
        {
            try
            {
                // Restore a minimized window first; a minimized window cannot hold the foreground.
                if (IsIconic(windowHandle))
                {
                    ShowWindow(windowHandle, commandShow: ShowWindowRestore);
                }

                SetForegroundWindow(windowHandle);

                // Trust the foreground query, not the request's own return value.
                return GetForegroundWindow() == windowHandle;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // Imports the Windows foreground-window query used to verify a focus attempt.
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        // Imports the Windows minimized-state query consulted before a focus attempt restores the window.
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr windowHandle);

        // Imports the Windows foreground-focus request; its return value is not trusted, see SetForeground.
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr windowHandle);

        // Imports the Windows physical-cursor placement API; physical, not DPI-virtualized, coordinates.
        [DllImport("user32.dll")]
        private static extern bool SetPhysicalCursorPos(int x, int y);

        // Imports the Windows window-state command used to restore a minimized window.
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr windowHandle, int commandShow);
        #endregion
    }
}
