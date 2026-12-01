using System;
using System.Linq;
using System.Runtime.InteropServices;

using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Sap.Domain.Models;
using G4.Recorders.Sap.Domain.Scripting;
using G4.Recorders.Windows.Domain;

namespace G4.Recorders.Sap.Domain
{
    /// <summary>
    /// Default <see cref="ISapRecorderRepository"/>: resolves SAP controls through the scripting host, and provides the
    /// desktop primitives (screenshot, pointer, window focus) the UIA recorder provides.
    /// </summary>
    /// <remarks>
    /// The desktop is read on the calling thread, then the SAP lookup runs on the scripting thread with the window
    /// handle it needs. Results are COM-free chains. The process is per-monitor DPI aware, so every coordinate is in
    /// physical desktop pixels, the same space SAP GUI Scripting uses.
    /// </remarks>
    /// <param name="scriptingHost">The host that owns the SAP GUI Scripting attachment.</param>
    /// <param name="cursorPositionProvider">Reads the cursor back after a pointer move settles it.</param>
    public sealed class SapRecorderRepository(
        ISapScriptingHost scriptingHost,
        IRecorderCursorPositionProvider cursorPositionProvider) : ISapRecorderRepository
    {
        #region *** Constants    ***
        // Names this recorder family in its capabilities report; matches the family segment of its routes.
        private const string RecorderKind = "sap";
        #endregion

        #region *** Fields       ***
        // Reads the settled cursor position after a pointer move.
        private readonly IRecorderCursorPositionProvider _cursorPositionProvider = cursorPositionProvider;

        // Runs every SAP lookup on the scripting thread.
        private readonly ISapScriptingHost _scriptingHost = scriptingHost;
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public RecorderCapabilitiesModel GetCapabilities()
        {
            // Report the tools from the same catalog the MCP endpoint serves, so the two never disagree.
            var tools = RecorderToolCatalog
                .GetTools(recorderAssembly: typeof(SapRecorderRepository).Assembly)
                .Keys
                .OrderBy(toolName => toolName, StringComparer.Ordinal)
                .ToArray();

            return new RecorderCapabilitiesModel
            {
                CoordinateSpace = RecorderCoordinateSpaces.PhysicalDesktopDevicePixels,
                Kind = RecorderKind,
                OperatingSystem = RuntimeInformation.OSDescription,
                Recording = true,
                Surface = RecorderSurfaces.Desktop,
                Tools = tools
            };
        }

        /// <inheritdoc />
        public SapChainModel GetElementChain()
        {
            // Read the foreground window here, then resolve its SAP focus on the scripting thread.
            var foregroundWindow = SapDesktop.GetForegroundRootWindow();

            return _scriptingHost.Invoke(application => SapChainFactory.NewChain(
                SapGuiNavigator.GetFocused(application, foregroundWindow)));
        }

        /// <inheritdoc />
        public SapChainModel GetElementChain(int x, int y)
        {
            // Read the window at the point here, then hit-test its session on the scripting thread.
            var rootWindow = SapDesktop.GetRootWindow(x, y);

            return _scriptingHost.Invoke(application => SapChainFactory.NewChain(
                SapGuiNavigator.FindByPosition(application, rootWindow, x, y)));
        }

        /// <inheritdoc />
        public RecorderScreenshotModel GetScreenshot(bool metricsOnly)
        {
            // Capture through the shared Windows implementation, so every Windows recorder returns the same space.
            return WindowsDesktop.GetScreenshot(metricsOnly);
        }

        /// <inheritdoc />
        public RecorderPointModel MovePointer(int x, int y)
        {
            // Move the physical cursor, then read back where it settled; fall back to the request when the read fails.
            WindowsDesktop.SetCursorPosition(x, y);

            return _cursorPositionProvider.GetCurrent(out var settledPoint)
                ? settledPoint
                : new RecorderPointModel { XPos = x, YPos = y };
        }

        /// <inheritdoc />
        public SapChainModel ResolveGroundedElement(int x, int y, bool skipOffset)
        {
            // Settle the cursor first, then resolve where it actually is, so clamping cannot separate pointer and chain.
            var settledPoint = MovePointer(x, y);
            var chain = GetElementChain(settledPoint.XPos, settledPoint.YPos);

            // Add the pointer's offset from the control, with the same math recorded clicks use, unless skipped.
            if (!skipOffset)
            {
                chain.MouseOffset = SapChainFactory.NewMouseOffset(chain, settledPoint.XPos, settledPoint.YPos);
            }

            return chain;
        }

        /// <inheritdoc />
        public RecorderWindowFocusModel SetWindowFocus(string windowTitle, string processName)
        {
            // Focus through the shared Windows implementation, so every Windows recorder matches and verifies alike.
            return WindowsDesktop.SetWindowFocus(windowTitle, processName);
        }
        #endregion
    }
}
