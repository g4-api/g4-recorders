using G4.Recorders.Common.Domain.Models.Mcp;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Loads the tool catalog a recorder serves: the tools every recorder shares plus the recorder's own.
    /// </summary>
    /// <remarks>
    /// Tool definitions are embedded JSON resources under <c>Resources.SystemTools</c>. The shared definitions live
    /// in this assembly, so their wording is written once. A recorder assembly adds the tools whose contract is
    /// family-specific (grounding returns the family's own chain) and may replace a shared definition by embedding
    /// a tool with the same name. Each recorder's catalog is loaded once and never changes at runtime.
    /// </remarks>
    public static class RecorderToolCatalog
    {
        #region *** Constants    ***
        // Marks the embedded resources that hold tool definitions, in any assembly.
        private const string ResourceMarker = ".Resources.SystemTools.";

        // Keeps one loaded catalog per recorder assembly, so the embedded JSON is parsed once per process.
        private static readonly ConcurrentDictionary<Assembly, IReadOnlyDictionary<string, McpToolDefinitionModel>> Catalogs = new();
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the catalog of the recorder that owns the given assembly.
        /// </summary>
        /// <param name="recorderAssembly">The recorder's domain assembly, which holds its family-specific tools.</param>
        /// <returns>The tools by name: the shared ones, then the recorder's own, which win on a name collision.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="recorderAssembly"/> is null.</exception>
        public static IReadOnlyDictionary<string, McpToolDefinitionModel> GetTools(Assembly recorderAssembly)
        {
            // Require the assembly before using it as the cache key.
            ArgumentNullException.ThrowIfNull(argument: recorderAssembly);

            return Catalogs.GetOrAdd(key: recorderAssembly, valueFactory: NewCatalog);
        }

        // Builds one recorder's catalog. Shared tools are read first so a recorder definition with the same name
        // replaces the shared one; the result is never mutated after this call.
        private static IReadOnlyDictionary<string, McpToolDefinitionModel> NewCatalog(Assembly recorderAssembly)
        {
            var tools = new Dictionary<string, McpToolDefinitionModel>(StringComparer.Ordinal);

            // Read the shared definitions, then the recorder's own, so the recorder's wording wins.
            AddTools(tools, assembly: typeof(RecorderToolCatalog).Assembly);
            AddTools(tools, assembly: recorderAssembly);

            return tools;
        }

        // Adds every tool definition embedded in one assembly to the catalog, replacing same-named entries.
        // Each schema element is cloned, because its source document is disposed before this method returns and
        // an element that outlives its document is invalid.
        private static void AddTools(Dictionary<string, McpToolDefinitionModel> tools, Assembly assembly)
        {
            foreach (var resourceName in assembly.GetManifestResourceNames())
            {
                // Skip every embedded resource that is not a tool definition.
                var isToolResource = resourceName.Contains(ResourceMarker, StringComparison.Ordinal)
                    && resourceName.EndsWith(".json", StringComparison.Ordinal);

                if (!isToolResource)
                {
                    continue;
                }

                // Parse the definition and detach everything the catalog keeps from the parsed document.
                using var resourceStream = assembly.GetManifestResourceStream(resourceName);
                using var resourceDocument = JsonDocument.Parse(resourceStream);
                var root = resourceDocument.RootElement;

                var tool = new McpToolDefinitionModel
                {
                    Name = root.GetProperty("name").GetString(),
                    Title = root.GetProperty("title").GetString(),
                    Description = root.GetProperty("description").GetString(),
                    InputSchema = root.GetProperty("inputSchema").Clone(),
                    OutputSchema = root.TryGetProperty("outputSchema", out var outputSchema)
                        ? outputSchema.Clone()
                        : null
                };

                tools[tool.Name] = tool;
            }
        }
        #endregion
    }

    /// <summary>
    /// Names the tools of the shared recorder contract, as clients send them in an MCP <c>tools/call</c>.
    /// </summary>
    /// <remarks>The names are wire contract: skills and promoted capabilities call the tools by these names.</remarks>
    public static class RecorderToolNames
    {
        #region *** Constants    ***
        /// <summary>
        /// Lists the tools that perform input; a recorder whose input tools are switched off serves none of them.
        /// </summary>
        public static readonly IReadOnlySet<string> Input = new HashSet<string>(StringComparer.Ordinal)
        {
            InvokePointerClick,
            InvokePointerDrag,
            InvokePointerScroll,
            SendKeyboardKeys,
            SendKeyboardText
        };

        /// <summary>
        /// Lists the tools that control a recording; a recorder that cannot record on its own serves none of them.
        /// </summary>
        /// <summary>
        /// Lists the tools that capture, measure, point at, and focus the target surface.
        /// </summary>
        /// <remarks>
        /// A recorder that has not solved its target surface yet names these, together with the input tools, as not
        /// implemented.
        /// </remarks>
        public static readonly IReadOnlySet<string> Screen = new HashSet<string>(StringComparer.Ordinal)
        {
            ConvertScreenshotPoint,
            GetScreenshot,
            MovePointer,
            SetWindowFocus
        };

        public static readonly IReadOnlySet<string> Recording = new HashSet<string>(StringComparer.Ordinal)
        {
            GetRecordingStatus,
            StartRecording,
            StopRecording
        };

        /// <summary>
        /// Converts a pixel picked on a screenshot image into target-surface coordinates.
        /// </summary>
        public const string ConvertScreenshotPoint = "g4.ConvertScreenshotPoint";

        /// <summary>
        /// Reads the status of a recording.
        /// </summary>
        public const string GetRecordingStatus = "g4.GetRecordingStatus";

        /// <summary>
        /// Captures the recorder's target surface.
        /// </summary>
        public const string GetScreenshot = "g4.GetScreenshot";

        /// <summary>
        /// Clicks a pointer button at a point.
        /// </summary>
        public const string InvokePointerClick = "g4.InvokePointerClick";

        /// <summary>
        /// Drags with the primary button from one point to another.
        /// </summary>
        public const string InvokePointerDrag = "g4.InvokePointerDrag";

        /// <summary>
        /// Turns the wheel at a point.
        /// </summary>
        public const string InvokePointerScroll = "g4.InvokePointerScroll";

        /// <summary>
        /// Moves the pointer on the recorder's target surface.
        /// </summary>
        public const string MovePointer = "g4.MovePointer";

        /// <summary>
        /// Moves the pointer and resolves the element under it.
        /// </summary>
        public const string ResolveGroundedElement = "g4.ResolveGroundedElement";

        /// <summary>
        /// Presses one keyboard chord.
        /// </summary>
        public const string SendKeyboardKeys = "g4.SendKeyboardKeys";

        /// <summary>
        /// Types text as key presses.
        /// </summary>
        public const string SendKeyboardText = "g4.SendKeyboardText";

        /// <summary>
        /// Brings a window of the target surface to the foreground.
        /// </summary>
        public const string SetWindowFocus = "g4.SetWindowFocus";

        /// <summary>
        /// Starts a recording.
        /// </summary>
        public const string StartRecording = "g4.StartRecording";

        /// <summary>
        /// Stops a recording and returns what it captured.
        /// </summary>
        public const string StopRecording = "g4.StopRecording";
        #endregion
    }
}
