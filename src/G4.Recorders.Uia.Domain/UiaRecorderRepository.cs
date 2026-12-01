using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;

using G4.Recorders.Uia.Domain.Extensions;
using G4.Recorders.Uia.Domain.Middlewares;
using G4.Recorders.Uia.Domain.Models;
using G4.Recorders.Windows.Domain;

using UIAutomationClient;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace G4.Recorders.Uia.Domain
{
    /// <summary>
    /// Represents a repository for accessing UI Automation elements and their ancestor chains, and the OS-level
    /// screenshot, pointer, and window-focus primitives that support grounding a coordinate against them.
    /// </summary>
    /// <param name="cursorPositionProvider">
    /// Reads back the physical cursor position after <see cref="MovePointer"/> settles it, reusing the same
    /// physical-cursor P/Invoke this repository's own current-pointer peek path already depends on instead of
    /// duplicating it.
    /// </param>
    /// <param name="identityAttributes">
    /// The ordered identity attributes (primary first) used for locator generation, typically bound from the
    /// <c>G4:Uia:IdentityAttributes</c> configuration. A null or empty value applies the extension defaults.
    /// </param>
    public class UiaRecorderRepository(
        IRecorderCursorPositionProvider cursorPositionProvider,
        IReadOnlyList<string> identityAttributes) : IUiaRecorderRepository
    {
        #region *** Constants    ***
        // Names this recorder family in its capabilities report; matches the family segment of its routes.
        private const string RecorderKind = "uia";

        // Bound each cross-process UIA provider request. The platform default is long enough for an MCP caller to
        // time out first, leaving the server request apparently frozen when an application provider is unresponsive.
        internal const uint UiaConnectionTimeoutMilliseconds = 2_000;
        internal const uint UiaTransactionTimeoutMilliseconds = 2_000;
        #endregion

        #region *** Fields       ***
        // Reads the settled physical cursor position after MovePointer, shared with the current-pointer peek path.
        private readonly IRecorderCursorPositionProvider _cursorPositionProvider = cursorPositionProvider;

        // The ordered identity attributes used to build UIA locators; null lets the extension apply its defaults.
        private readonly IReadOnlyList<string> _identityAttributes = identityAttributes;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance that builds UIA locators with the default identity attributes.
        /// </summary>
        /// <param name="cursorPositionProvider">
        /// Reads back the physical cursor position after <see cref="MovePointer"/> settles it, reusing the same
        /// physical-cursor P/Invoke this repository's own current-pointer peek path already depends on instead of
        /// duplicating it.
        /// </param>
        public UiaRecorderRepository(IRecorderCursorPositionProvider cursorPositionProvider)
            : this(cursorPositionProvider, identityAttributes: null)
        { }
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public RecorderCapabilitiesModel GetCapabilities()
        {
            // Report the tools from the same catalog the MCP endpoint serves, so the two never disagree.
            var tools = RecorderToolCatalog
                .GetTools(recorderAssembly: typeof(UiaRecorderRepository).Assembly)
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
        public RecorderScreenshotModel GetScreenshot(bool metricsOnly)
        {
            // Capture through the shared Windows implementation, so every Windows recorder returns the same space.
            return WindowsDesktop.GetScreenshot(metricsOnly);
        }

        /// <inheritdoc />
        public RecorderPointModel MovePointer(int x, int y)
        {
            // Move the physical cursor so downstream hover-based UIA state reflects the requested screen position.
            WindowsDesktop.SetCursorPosition(x, y);

            // Read the settled position back through the existing cursor provider rather than duplicating its
            // physical-cursor P/Invoke declaration; fall back to the requested point if the read-back fails.
            return _cursorPositionProvider.GetCurrent(out var settledPoint)
                ? settledPoint
                : new RecorderPointModel { XPos = x, YPos = y };
        }

        /// <inheritdoc />
        public UiaChainModel GetElementChain()
        {
            // Create a new instance of the UI Automation engine.
            var automation = CreateAutomationClient();

            // Get the element that currently has keyboard focus.
            var element = automation.GetFocusedElement();

            // Build the ancestor chain for the focused element,
            // or return a new empty model if no element was found.
            var chain = automation.NewAncestorChain(element, _identityAttributes) ?? new UiaChainModel();

            // Keep the canonical absolute path as the executable locator because removing ancestors can
            // reintroduce ambiguity when identical branches exist elsewhere below the same window.
            chain.FallbackLocator = chain.ResolveLocator(_identityAttributes);
            chain.Locator = chain.FallbackLocator;

            // Indicate that this chain was triggered by a focus action.
            chain.Trigger = "Focus";

            // Return the ancestor chain model.
            return chain;
        }

        /// <inheritdoc />
        public UiaChainModel GetElementChain(int x, int y)
        {
            return GetElementChain(x, y, includeTriggerDiagnostics: true);
        }

        // Builds a coordinate chain with either the recorder's full trigger diagnostics or the lean grounding shape.
        private UiaChainModel GetElementChain(int x, int y, bool includeTriggerDiagnostics)
        {
            // Initialize the UI Automation engine.
            var automation = CreateAutomationClient();

            // Get the element directly under the given screen coordinates.
            var element = automation.ElementFromPoint(pt: new tagPOINT { x = x, y = y });

            // If an element was found, build and return its ancestor chain; otherwise return null.
            var chain = automation.NewAncestorChain(
                element,
                _identityAttributes,
                includeTriggerDiagnostics) ?? new UiaChainModel();

            // Set the point information in the chain model if it exists.
            chain.Point = new RecorderPointModel { XPos = x, YPos = y };

            // Keep the canonical absolute path as the executable locator because removing ancestors can
            // reintroduce ambiguity when identical branches exist elsewhere below the same window.
            chain.FallbackLocator = chain.ResolveLocator(_identityAttributes);
            chain.Locator = chain.FallbackLocator;

            // Indicate that this chain was triggered by a hover action.
            chain.Trigger = "Hover";

            // Return the constructed ancestor chain.
            return chain;
        }

        /// <inheritdoc />
        public UiaChainModel ResolveGroundedElement(int x, int y, bool skipOffset)
        {
            // Physically settle the cursor first so hover-based UIA state matches the chain this call returns.
            var settledPoint = MovePointer(x, y);

            // Resolve the element at the confirmed physical cursor position, not the requested point, so pointer
            // clamping or another operating-system adjustment cannot separate the hover state from the locator.
            var chain = GetElementChain(
                settledPoint.XPos,
                settledPoint.YPos,
                includeTriggerDiagnostics: false);

            // Skip the offset computation entirely when the caller only needs the chain itself.
            if (skipOffset)
            {
                return chain;
            }

            // Resolve the pointer's pixel offset from the trigger element's top-left corner using the exact math
            // already used for live mouse-event recording, so grounding and recorded clicks agree on offset semantics.
            chain.MouseOffset = MouseTargetResolver.ResolveOffset(chain, settledPoint.XPos, settledPoint.YPos);

            return chain;
        }

        // Creates a UIA client whose provider calls cannot outlive the recorder's normal request budget. These are
        // native IUIAutomation2 controls exposed by CUIAutomation8, not application-level cancellation wrappers.
        internal static CUIAutomation8 CreateAutomationClient()
        {
            var automation = new CUIAutomation8();
            var automationSettings = (IUIAutomation2)automation;

            automationSettings.ConnectionTimeout = UiaConnectionTimeoutMilliseconds;
            automationSettings.TransactionTimeout = UiaTransactionTimeoutMilliseconds;

            return automation;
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
