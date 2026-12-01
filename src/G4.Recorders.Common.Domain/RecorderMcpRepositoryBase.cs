using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Common.Domain.Models.Mcp;

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Serves the MCP JSON-RPC side of a recorder over the shared recorder contract, for every recorder family.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A recorder family derives from this class and supplies three things: its repository, its screenshot encoder,
    /// and its identity. Everything else is shared, so the tool names, arguments, screenshot layout, and result
    /// shapes are identical on every recorder, and the Hub's recorder leg can forward to any of them.
    /// </para>
    /// <para>
    /// Screenshots are returned as an overview plus native-resolution tiles, each preceded by its one-based image
    /// number; <c>g4.ConvertScreenshotPoint</c> maps a pixel on one of those images back to the target surface from
    /// current metrics, so callers never handle geometry, scaling, or DPI.
    /// </para>
    /// </remarks>
    /// <param name="repository">The recorder repository every tool runs against.</param>
    /// <param name="options">The recorder's identity, its screenshot encoder, and the assembly that holds its tools.</param>
    public abstract class RecorderMcpRepositoryBase(IRecorderRepository<object> repository, RecorderMcpRepositoryBase.Options options)
        : IRecorderMcpRepository
    {
        #region *** Constants    ***
        // Names the MCP protocol version every recorder implements.
        private const string ProtocolVersion = "2025-06-18";

        // Versions the recorder in initialize results; clients use it for display, not for negotiation.
        private const string ServerVersion = "1.0.0";

        // Serializes recording and input results as the REST routes do: camel case, without null members.
        private static readonly JsonSerializerOptions ContractJsonOptions = new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        // Marks an MCP content block that carries an image.
        private const string ImageContent = "image";

        // Marks an MCP content block that carries text.
        private const string TextContent = "text";
        #endregion

        #region *** Fields       ***
        // Holds the recorder's identity, encoder, and tool source for the lifetime of this repository.
        private readonly Options _options = options;

        // Runs every tool; shared with the recorder's REST routes so both surfaces behave the same.
        private readonly IRecorderRepository<object> _repository = repository;

        // Holds the tools this recorder serves: its catalog, without the recording tools when it cannot record and
        // without the input tools when it has no input device or they are switched off.
        private readonly Dictionary<string, McpToolDefinitionModel> _tools = GetTools(options);
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public McpResponseModel CallTool(JsonElement parameters, object id)
        {
            // Serve synchronous hosts through the complete operation; only a recording stop actually waits.
            return CallToolAsync(parameters, id, cancellationToken: CancellationToken.None)
                .GetAwaiter()
                .GetResult();
        }

        /// <inheritdoc />
        public async Task<McpResponseModel> CallToolAsync(JsonElement parameters, object id, CancellationToken cancellationToken)
        {
            // Read the MCP tools/call shape: { name, arguments }.
            var isObject = parameters.ValueKind == JsonValueKind.Object;
            var toolName = isObject && parameters.TryGetProperty("name", out var nameElement)
                ? nameElement.GetString()
                : null;
            var arguments = isObject && parameters.TryGetProperty("arguments", out var argumentsElement)
                ? argumentsElement
                : default;

            // Report an unknown tool as a JSON-RPC error rather than an exception, so the caller gets a response.
            if (string.IsNullOrWhiteSpace(toolName) || !_tools.ContainsKey(toolName))
            {
                return new McpResponseModel
                {
                    Id = id,
                    Error = new McpErrorModel { Code = -32601, Message = $"Tool '{toolName}' not found." }
                };
            }

            // Run an input tool against the input repository; it returns after the recorder handled the input.
            if (RecorderToolNames.Input.Contains(toolName))
            {
                var inputResult = await InvokeInputToolAsync(instance: this, toolName, arguments, cancellationToken)
                    .ConfigureAwait(false);

                return new McpResponseModel { Id = id, Result = inputResult };
            }

            // Run a recording tool against the recording repository; stopping waits for the last events.
            if (RecorderToolNames.Recording.Contains(toolName))
            {
                var recordingResult = await InvokeRecordingToolAsync(instance: this, toolName, arguments, cancellationToken)
                    .ConfigureAwait(false);

                return new McpResponseModel { Id = id, Result = recordingResult };
            }

            // Run a screen tool; a screenshot becomes image content so clients hand its pixels to the model, and
            // every other result keeps the text-plus-structured shape. A tool this recorder has not solved yet, and
            // a recorder that could not reach its target in time, are expected outcomes, so they come back as a
            // tool error the caller can read rather than as a failed request.
            try
            {
                var result = InvokeTool(instance: this, toolName, arguments);

                return new McpResponseModel
                {
                    Id = id,
                    Result = toolName == RecorderToolNames.GetScreenshot
                        ? NewScreenshotResult(encoder: _options.Encoder, screenshot: (RecorderScreenshotModel)result)
                        : NewStructuredResult(result)
                };
            }
            catch (Exception exception) when (exception is NotImplementedException or TimeoutException)
            {
                return new McpResponseModel { Id = id, Result = NewErrorResult(message: exception.Message) };
            }
        }

        /// <inheritdoc />
        public McpResponseModel FindTools(object id)
        {
            return new McpResponseModel
            {
                Id = id,
                Result = new McpToolsListResultModel { Tools = _tools.Values }
            };
        }

        /// <inheritdoc />
        public McpResponseModel Initialize(object id)
        {
            return new McpResponseModel
            {
                Id = id,
                Result = new McpInitializeResultModel
                {
                    ProtocolVersion = ProtocolVersion,
                    Capabilities = new McpCapabilitiesModel
                    {
                        Tools = new McpToolsCapabilityModel { ListChanged = true }
                    },
                    ServerInfo = new McpServerInfoModel { Name = _options.ServerName, Version = ServerVersion }
                }
            };
        }

        // Converts a pixel picked on one screenshot image, reading the current metrics from the recorder so the
        // caller supplies no geometry. The published result keeps its original member names.
        private static Dictionary<string, object> ConvertScreenshotPoint(RecorderMcpRepositoryBase instance, int imageNumber, int x, int y)
        {
            // Read the metrics only; the conversion needs the capture size and origin, never the pixels.
            var metrics = instance._repository.GetScreenshot(metricsOnly: true);
            var point = RecorderScreenshotLayout.ConvertPoint(metrics, imageNumber, x, y);

            return new Dictionary<string, object>
            {
                ["sourcePixel"] = NewPoint(x: point.SourceX, y: point.SourceY),
                ["physicalDesktopPixel"] = NewPoint(x: point.TargetX, y: point.TargetY),
                ["coordinateSpace"] = point.CoordinateSpace
            };
        }

        // Reads an optional boolean argument; anything but a literal JSON true (missing, mistyped, false) is false.
        private static bool GetBooleanOrDefault(JsonElement arguments, string propertyName)
        {
            return arguments.ValueKind == JsonValueKind.Object
                && arguments.TryGetProperty(propertyName, out var propertyElement)
                && propertyElement.ValueKind == JsonValueKind.True;
        }

        // Reads a required integer argument. A missing or non-numeric value fails with a message that names the
        // tool and the argument, because a required argument cannot be defaulted silently.
        private static int GetInt32OrThrow(JsonElement arguments, string propertyName, string toolName)
        {
            // Accept a JSON number that fits a 32-bit integer.
            var isNumber = arguments.ValueKind == JsonValueKind.Object
                && arguments.TryGetProperty(propertyName, out var propertyElement)
                && propertyElement.ValueKind == JsonValueKind.Number
                && propertyElement.TryGetInt32(out _);

            if (isNumber)
            {
                return arguments.GetProperty(propertyName).GetInt32();
            }

            var message = $"Tool '{toolName}' requires a numeric '{propertyName}' argument.";
            throw new ArgumentException(message);
        }

        // Reads this recorder's tools from its catalog and leaves out what it cannot run: the recording tools
        // without a recording repository, and the input tools without an input repository or while they are
        // switched off. A tool that is left out is neither listed nor served.
        private static Dictionary<string, McpToolDefinitionModel> GetTools(Options options)
        {
            var catalog = RecorderToolCatalog.GetTools(options.ToolsAssembly);
            var isRecording = options.Recordings != null;
            var isInput = options.Input?.Enabled == true;

            return catalog
                .Where(tool => isRecording || !RecorderToolNames.Recording.Contains(tool.Key))
                .Where(tool => isInput || !RecorderToolNames.Input.Contains(tool.Key))
                .ToDictionary(tool => tool.Key, tool => tool.Value, StringComparer.Ordinal);
        }

        // Runs one input tool. A bad argument (an unknown key, a character the layout cannot type) is an expected
        // outcome, so it comes back as a tool error the caller can read and correct.
        private static async Task<McpToolCallResultModel> InvokeInputToolAsync(
            RecorderMcpRepositoryBase instance,
            string toolName,
            JsonElement arguments,
            CancellationToken cancellationToken)
        {
            var input = instance._options.Input;

            try
            {
                // Read each tool's own arguments; a required number that is missing fails with a named message.
                var result = toolName switch
                {
                    RecorderToolNames.InvokePointerClick => await input
                        .InvokePointerClickAsync(
                            click: new RecorderPointerClickModel
                            {
                                Button = GetStringOrDefault(arguments, "button"),
                                Count = GetInt32OrDefault(arguments, "count"),
                                X = GetInt32OrThrow(arguments, "x", toolName),
                                Y = GetInt32OrThrow(arguments, "y", toolName)
                            },
                            cancellationToken)
                        .ConfigureAwait(false),

                    RecorderToolNames.InvokePointerDrag => await input
                        .InvokePointerDragAsync(
                            from: NewPointModel(x: GetInt32OrThrow(arguments, "fromX", toolName), y: GetInt32OrThrow(arguments, "fromY", toolName)),
                            to: NewPointModel(x: GetInt32OrThrow(arguments, "toX", toolName), y: GetInt32OrThrow(arguments, "toY", toolName)),
                            cancellationToken)
                        .ConfigureAwait(false),

                    RecorderToolNames.InvokePointerScroll => await input
                        .InvokePointerScrollAsync(
                            point: NewPointModel(x: GetInt32OrThrow(arguments, "x", toolName), y: GetInt32OrThrow(arguments, "y", toolName)),
                            notches: GetInt32OrThrow(arguments, "notches", toolName),
                            cancellationToken)
                        .ConfigureAwait(false),

                    RecorderToolNames.SendKeyboardKeys => await input
                        .SendKeyboardKeysAsync(keys: GetStringsOrDefault(arguments, "keys"), cancellationToken)
                        .ConfigureAwait(false),

                    _ => await input
                        .SendKeyboardTextAsync(text: GetStringOrDefault(arguments, "text"), cancellationToken)
                        .ConfigureAwait(false)
                };

                return NewContractResult(result);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException
                or NotImplementedException)
            {
                return NewErrorResult(message: exception.Message);
            }
        }

        // Reads an optional integer argument; zero when it is absent or mistyped, which the click tool reads as
        // "use the default".
        private static int GetInt32OrDefault(JsonElement arguments, string propertyName)
        {
            return arguments.ValueKind == JsonValueKind.Object
                && arguments.TryGetProperty(propertyName, out var propertyElement)
                && propertyElement.ValueKind == JsonValueKind.Number
                && propertyElement.TryGetInt32(out var value)
                ? value
                : 0;
        }

        // Reads an optional array of strings; empty when it is absent or mistyped, and items that are not strings
        // are skipped. The key tool rejects an empty chord with its own message.
        private static List<string> GetStringsOrDefault(JsonElement arguments, string propertyName)
        {
            var isArray = arguments.ValueKind == JsonValueKind.Object
                && arguments.TryGetProperty(propertyName, out var propertyElement)
                && propertyElement.ValueKind == JsonValueKind.Array;

            return isArray
                ? [.. arguments.GetProperty(propertyName).EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString())]
                : [];
        }

        // Builds a point model from two coordinates.
        private static RecorderPointModel NewPointModel(int x, int y)
        {
            return new RecorderPointModel { XPos = x, YPos = y };
        }

        // Runs one recording tool. A start conflict and an unknown identifier are expected outcomes, so they come
        // back as tool errors the caller can read, never as exceptions.
        private static async Task<McpToolCallResultModel> InvokeRecordingToolAsync(
            RecorderMcpRepositoryBase instance,
            string toolName,
            JsonElement arguments,
            CancellationToken cancellationToken)
        {
            var recordings = instance._options.Recordings;
            var id = GetStringOrDefault(arguments, "id");

            // Start takes optional settings; a recording that is already open is reported, not thrown.
            if (toolName == RecorderToolNames.StartRecording)
            {
                var hasSettings = arguments.ValueKind == JsonValueKind.Object
                    && arguments.TryGetProperty("settings", out var settingsElement)
                    && settingsElement.ValueKind == JsonValueKind.Object;
                var settings = hasSettings
                    ? arguments.GetProperty("settings").Deserialize<RecorderRecordingSettingsModel>(JsonSerializerOptions.Web)
                    : null;

                try
                {
                    var started = await recordings.StartAsync(settings, cancellationToken).ConfigureAwait(false);

                    return NewContractResult(started);
                }
                catch (InvalidOperationException exception)
                {
                    return NewErrorResult(message: exception.Message);
                }
            }

            // Status and stop both answer for one identifier; null means the recorder does not know it.
            var recording = toolName == RecorderToolNames.StopRecording
                ? await recordings.StopAsync(id).ConfigureAwait(false)
                : recordings.GetStatus(id);

            return recording == null
                ? NewErrorResult(message: $"Recording '{id}' was not found.")
                : NewContractResult(recording);
        }

        // Builds the result of a recording or input tool. Its text carries the same camel-case JSON the REST routes
        // return, without null members, so a client that saves the text gets the wire form of the model.
        private static McpToolCallResultModel NewContractResult(object result)
        {
            return new McpToolCallResultModel
            {
                Content =
                [
                    new McpToolCallContentModel { Type = TextContent, Text = JsonSerializer.Serialize(result, ContractJsonOptions) }
                ],
                StructuredContent = result
            };
        }

        // Builds a tool result that reports an expected failure as text, flagged so the client reads it as one.
        private static McpToolCallResultModel NewErrorResult(string message)
        {
            return new McpToolCallResultModel
            {
                Content =
                [
                    new McpToolCallContentModel { Type = TextContent, Text = message }
                ],
                IsError = true
            };
        }

        // Reads an optional string argument; null when it is absent or mistyped, which the focus tool reads as
        // "skip this identifier".
        private static string GetStringOrDefault(JsonElement arguments, string propertyName)
        {
            return arguments.ValueKind == JsonValueKind.Object
                && arguments.TryGetProperty(propertyName, out var propertyElement)
                && propertyElement.ValueKind == JsonValueKind.String
                ? propertyElement.GetString()
                : null;
        }

        // Runs the recorder operation behind one tool, reading its typed arguments from the raw JSON. The caller
        // has already checked the name against the catalog, so an unhandled name is a catalog and dispatch mismatch.
        private static object InvokeTool(RecorderMcpRepositoryBase instance, string toolName, JsonElement arguments)
        {
            var repository = instance._repository;

            return toolName switch
            {
                RecorderToolNames.GetScreenshot => repository.GetScreenshot(GetBooleanOrDefault(arguments, "metricsOnly")),

                RecorderToolNames.ConvertScreenshotPoint => ConvertScreenshotPoint(
                    instance,
                    imageNumber: GetInt32OrThrow(arguments, "imageNumber", toolName),
                    x: GetInt32OrThrow(arguments, "x", toolName),
                    y: GetInt32OrThrow(arguments, "y", toolName)),

                RecorderToolNames.MovePointer => repository.MovePointer(
                    x: GetInt32OrThrow(arguments, "x", toolName),
                    y: GetInt32OrThrow(arguments, "y", toolName)),

                RecorderToolNames.ResolveGroundedElement => repository.ResolveGroundedElement(
                    x: GetInt32OrThrow(arguments, "x", toolName),
                    y: GetInt32OrThrow(arguments, "y", toolName),
                    skipOffset: GetBooleanOrDefault(arguments, "skipOffset")),

                RecorderToolNames.SetWindowFocus => repository.SetWindowFocus(
                    windowTitle: GetStringOrDefault(arguments, "windowTitle"),
                    processName: GetStringOrDefault(arguments, "processName")),

                _ => throw new InvalidOperationException($"Tool '{toolName}' has no dispatch handler.")
            };
        }

        // Builds the published { x, y } shape of a pixel.
        private static Dictionary<string, object> NewPoint(int x, int y)
        {
            return new Dictionary<string, object>
            {
                ["x"] = x,
                ["y"] = y
            };
        }

        // Builds the screenshot result: for every view its metadata, then its image, and last the complete
        // metadata, which is also the structured content. A metrics-only capture has no views and no images.
        private static McpToolCallResultModel NewScreenshotResult(IRecorderScreenshotEncoder encoder, RecorderScreenshotModel screenshot)
        {
            // Lay the capture out and encode its views only when pixels were captured.
            var hasPixels = !string.IsNullOrWhiteSpace(screenshot.ImageBase64);
            var views = hasPixels
                ? RecorderScreenshotLayout.NewViews(sourceWidth: screenshot.Width, sourceHeight: screenshot.Height)
                : [];
            var images = hasPixels
                ? encoder.ConvertViews(screenshot, views)
                : [];

            // Report the first image's size as the screenshot size, or the capture size when there are no images.
            var primarySize = views.Count > 0
                ? views[0].ImageSize
                : new Size(screenshot.Width, screenshot.Height);
            var metadata = new Dictionary<string, object>
            {
                ["height"] = primarySize.Height,
                ["mimeType"] = screenshot.MimeType,
                ["originX"] = screenshot.OriginX,
                ["originY"] = screenshot.OriginY,
                ["views"] = views.Select(NewViewMetadata).ToArray(),
                ["width"] = primarySize.Width
            };

            // Put each image number right before its image, so the reader can copy it into a conversion call.
            var content = new List<McpToolCallContentModel>();
            for (var index = 0; index < views.Count; index++)
            {
                var viewMetadata = new Dictionary<string, object> { ["screenshotView"] = NewViewMetadata(views[index]) };

                content.Add(new McpToolCallContentModel { Text = JsonSerializer.Serialize(viewMetadata), Type = TextContent });
                content.Add(new McpToolCallContentModel { Data = images[index], MimeType = screenshot.MimeType, Type = ImageContent });
            }

            content.Add(new McpToolCallContentModel { Text = JsonSerializer.Serialize(metadata), Type = TextContent });

            return new McpToolCallResultModel
            {
                Content = content,
                StructuredContent = metadata
            };
        }

        // Builds the text-plus-structured shape every tool but the screenshot returns.
        private static McpToolCallResultModel NewStructuredResult(object result)
        {
            return new McpToolCallResultModel
            {
                Content =
                [
                    new McpToolCallContentModel { Type = TextContent, Text = JsonSerializer.Serialize(result) }
                ],
                StructuredContent = result
            };
        }

        // Builds the published metadata of one view; only a detail tile carries its row and column.
        private static Dictionary<string, object> NewViewMetadata(RecorderScreenshotViewModel view)
        {
            var metadata = new Dictionary<string, object>
            {
                ["height"] = view.ImageSize.Height,
                ["kind"] = view.Kind,
                ["imageNumber"] = view.ImageNumber,
                ["width"] = view.ImageSize.Width
            };

            // Place a tile on the grid so the reader can relate neighboring tiles.
            if (view.Kind == RecorderScreenshotViewKinds.Detail)
            {
                metadata["column"] = view.Column;
                metadata["row"] = view.Row;
            }

            return metadata;
        }
        #endregion

        #region *** Nested Types ***
        /// <summary>
        /// Carries what a recorder family supplies to the shared MCP repository.
        /// </summary>
        public class Options
        {
            #region *** Properties   ***
            /// <summary>
            /// Gets or sets the platform's screenshot encoder, used to deliver a capture as overview and tiles.
            /// </summary>
            public IRecorderScreenshotEncoder Encoder { get; set; }

            /// <summary>
            /// Gets or sets the repository that performs input on the target surface.
            /// </summary>
            /// <remarks>
            /// Null when the recorder has no input device; the input tools are then not served. They are also not
            /// served while the repository reports itself switched off.
            /// </remarks>
            public IRecorderInputRepository Input { get; set; }

            /// <summary>
            /// Gets or sets the repository that runs recorder-side recordings.
            /// </summary>
            /// <remarks>Null when the recorder cannot record on its own; the recording tools are then not served.</remarks>
            public IRecorderRecordingRepository Recordings { get; set; }

            /// <summary>
            /// Gets or sets the server name reported by the initialize handshake, for example <c>g4-recorders-uia-mcp</c>.
            /// </summary>
            public string ServerName { get; set; }

            /// <summary>
            /// Gets or sets the recorder's domain assembly, which embeds its family-specific tool definitions.
            /// </summary>
            public Assembly ToolsAssembly { get; set; }
            #endregion
        }
        #endregion
    }
}
