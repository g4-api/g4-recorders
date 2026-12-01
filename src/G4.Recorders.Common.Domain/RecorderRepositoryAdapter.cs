using G4.Recorders.Common.Domain.Models;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Serves the shared recorder contract for a recorder whose own repository resolves elements asynchronously,
    /// such as one that asks a browser extension or a device app.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The screen primitives are passed to the recorder's own repository unchanged, so an operation the recorder
    /// has not solved yet keeps throwing its <see cref="NotImplementedException"/>, which the contract routes and
    /// the tool endpoint report as "not implemented". Element resolution waits for the recorder's asynchronous
    /// answer, bounded by the recorder's own timeout.
    /// </para>
    /// <para>
    /// The adapter holds no state of its own; its lifetime follows the repository it wraps.
    /// </para>
    /// </remarks>
    /// <param name="primitives">The recorder's own repository, which serves or refuses the screen primitives.</param>
    /// <param name="options">The recorder's identity and its element resolution.</param>
    public sealed class RecorderRepositoryAdapter(
        IRecorderPrimitivesRepository primitives,
        RecorderRepositoryAdapter.Options options) : IRecorderRepository<object>
    {
        #region *** Fields       ***
        // Describes the recorder and resolves its elements.
        private readonly Options _options = options;

        // Serves, or refuses, the screen primitives.
        private readonly IRecorderPrimitivesRepository _primitives = primitives;
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public RecorderCapabilitiesModel GetCapabilities()
        {
            // Report every tool of the shared catalog, and name the ones this recorder has not solved yet, so a
            // client can tell them apart without calling each one.
            var tools = RecorderToolCatalog
                .GetTools(recorderAssembly: typeof(RecorderRepositoryAdapter).Assembly)
                .Keys
                .OrderBy(toolName => toolName, StringComparer.Ordinal)
                .ToArray();

            return new RecorderCapabilitiesModel
            {
                CoordinateSpace = _options.CoordinateSpace,
                Kind = _options.Kind,
                NotImplementedTools = [.. _options.NotImplementedTools.OrderBy(toolName => toolName, StringComparer.Ordinal)],
                OperatingSystem = RuntimeInformation.OSDescription,
                Recording = true,
                Surface = _options.Surface,
                Tools = tools
            };
        }

        /// <inheritdoc />
        public object GetElementChain()
        {
            // Ask for the focused element, the same request the recorder's own element route sends.
            var request = RecorderPeekRequestResolver.Resolve(x: null, y: null, focused: true);

            return WaitFor(task: _options.GetElementChainAsync(request, CancellationToken.None));
        }

        /// <inheritdoc />
        public object GetElementChain(int x, int y)
        {
            var request = RecorderPeekRequestResolver.Resolve(x, y, focused: false);

            return WaitFor(task: _options.GetElementChainAsync(request, CancellationToken.None));
        }

        /// <inheritdoc />
        public RecorderScreenshotModel GetScreenshot(bool metricsOnly)
        {
            return _primitives.GetScreenshot(metricsOnly);
        }

        /// <inheritdoc />
        public RecorderPointModel MovePointer(int x, int y)
        {
            return _primitives.MovePointer(x, y);
        }

        /// <inheritdoc />
        public object ResolveGroundedElement(int x, int y, bool skipOffset)
        {
            return WaitFor(task: _options.ResolveGroundedElementAsync(x, y, skipOffset, CancellationToken.None));
        }

        /// <inheritdoc />
        public RecorderWindowFocusModel SetWindowFocus(string windowTitle, string processName)
        {
            return _primitives.SetWindowFocus(windowTitle, processName);
        }

        // Waits for the recorder's asynchronous answer and returns it. The contract is synchronous, and the
        // recorder bounds its own wait, so this blocks no longer than the recorder's timeout. The original failure
        // is rethrown as it is, not wrapped, so callers map a timeout or a missing client the same way the
        // recorder's own routes do.
        private static object WaitFor(Task<object> task)
        {
            return task.ConfigureAwait(false).GetAwaiter().GetResult();
        }
        #endregion

        #region *** Nested Types ***
        /// <summary>
        /// Holds a recorder's identity and element resolution for the adapter.
        /// </summary>
        public sealed class Options
        {
            #region *** Properties   ***
            /// <summary>
            /// Gets or sets the coordinate space of the recorder's target surface.
            /// </summary>
            public string CoordinateSpace { get; set; }

            /// <summary>
            /// Gets or sets the operation that resolves the element a peek request names.
            /// </summary>
            public Func<RecorderPeekRequestModel, CancellationToken, Task<object>> GetElementChainAsync { get; set; }

            /// <summary>
            /// Gets or sets the recorder family, such as <c>chromium</c>.
            /// </summary>
            public string Kind { get; set; }

            /// <summary>
            /// Gets or sets the tools the recorder lists but has not solved yet.
            /// </summary>
            public IReadOnlyCollection<string> NotImplementedTools { get; set; } = [];

            /// <summary>
            /// Gets or sets the operation that resolves the element at a point of the target surface.
            /// </summary>
            public Func<int, int, bool, CancellationToken, Task<object>> ResolveGroundedElementAsync { get; set; }

            /// <summary>
            /// Gets or sets the recorder's target surface.
            /// </summary>
            public string Surface { get; set; }
            #endregion
        }
        #endregion
    }
}
