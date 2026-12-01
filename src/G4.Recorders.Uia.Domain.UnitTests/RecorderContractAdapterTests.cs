using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Common.Domain.Models.Mcp;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Uia.Domain.UnitTests
{
    [TestClass]
    [TestCategory(nameof(RecorderRepositoryAdapter))]
    [TestCategory("UnitTest")]
    public sealed class RecorderContractAdapterTests
    {
        // Names the tools a recorder without a solved target surface reports as not implemented.
        private static readonly string[] UnsolvedTools =
        [
            "g4.ConvertScreenshotPoint",
            "g4.GetScreenshot",
            "g4.InvokePointerClick",
            "g4.MovePointer"
        ];

        /// <summary>
        /// Gets or sets the runner context whose cancellation token bounds the tool calls.
        /// </summary>
        public TestContext TestContext { get; set; }

        [TestMethod(DisplayName = "Verify the capabilities list every shared tool and name the unsolved ones in order.")]
        public void GetCapabilitiesTest()
        {
            // Arrange: a recorder that has not solved four of the tools.
            var subject = NewAdapter(primitives: new UnsolvedPrimitives());

            // Act: read the capabilities report.
            var capabilities = subject.GetCapabilities();

            // Assert: the identity is the recorder's own, all thirteen shared tools are listed, and the unsolved
            // ones are named in a stable order.
            Assert.AreEqual(expected: "chromium", actual: capabilities.Kind);
            Assert.AreEqual(expected: RecorderSurfaces.BrowserViewport, actual: capabilities.Surface);
            Assert.AreEqual(expected: RecorderCoordinateSpaces.ViewportCssPixels, actual: capabilities.CoordinateSpace);
            Assert.IsTrue(condition: capabilities.Recording);
            Assert.HasCount(expected: 13, collection: capabilities.Tools);
            Assert.AreSequenceEqual(expected: UnsolvedTools, actual: capabilities.NotImplementedTools.ToArray());
        }

        [TestMethod(DisplayName = "Verify element resolution waits for the recorder's asynchronous answer, and a " +
            "screen primitive the recorder refuses keeps its own failure.")]
        public void ResolveAndPrimitivesTest()
        {
            // Arrange: a recorder that answers element requests and refuses the screen primitives.
            var subject = NewAdapter(primitives: new UnsolvedPrimitives());

            // Act: ground a point, read the focused element, and ask for a screenshot.
            var grounded = subject.ResolveGroundedElement(x: 10, y: 20, skipOffset: true);
            var focused = subject.GetElementChain();
            var refusal = Assert.ThrowsExactly<NotImplementedException>(action: () => subject.GetScreenshot(metricsOnly: true));

            // Assert: the answers are the recorder's own, and the refusal is not wrapped or replaced.
            Assert.AreEqual(expected: "ground 10,20 True", actual: grounded);
            Assert.AreEqual(expected: "chain Focused", actual: focused);
            Assert.Contains(substring: "GetScreenshot is not solved", value: refusal.Message);
        }

        [TestMethod(DisplayName = "Verify the tool endpoint lists every tool and answers an unsolved screen or input " +
            "tool with a tool error instead of a failed request.")]
        [DataRow("g4.GetScreenshot", "{}", "GetScreenshot is not solved")]
        [DataRow("g4.ConvertScreenshotPoint", "{ \"imageNumber\": 1, \"x\": 1, \"y\": 1 }", "GetScreenshot is not solved")]
        [DataRow("g4.SendKeyboardKeys", "{ \"keys\": [\"Enter\"] }", "'keyboardKeys' input action is not implemented for the chromium")]
        [DataRow("g4.InvokePointerClick", "{ \"x\": 1, \"y\": 1 }", "'pointerClick' input action is not implemented for the chromium")]
        public async Task CallUnsolvedToolTestAsync(string toolName, string argumentsJson, string expectedMessage)
        {
            // Arrange: the shared tool endpoint over a recorder that has not solved its target surface.
            var subject = new ContractRecorderMcpRepository(
                repository: NewAdapter(primitives: new UnsolvedPrimitives()),
                recordings: null,
                input: new NotImplementedRecorderInputRepository(kind: "chromium"),
                serverName: "g4-recorders-test-mcp");
            using var parameters = JsonDocument.Parse(json: $"{{ \"name\": \"{toolName}\", \"arguments\": {argumentsJson} }}");

            // Act: list the tools and call the unsolved one.
            var listing = (McpToolsListResultModel)subject.FindTools(id: 1).Result;
            var response = await subject.CallToolAsync(parameters.RootElement, id: 2, TestContext.CancellationToken);
            var result = (McpToolCallResultModel)response.Result;

            // Assert: the tool is listed, and the call answers with a readable error rather than a protocol error.
            Assert.IsTrue(condition: listing.Tools.Any(tool => tool.Name == toolName));
            Assert.IsNull(value: response.Error);
            Assert.IsTrue(condition: result.IsError == true);
            Assert.Contains(substring: expectedMessage, value: result.Content.First().Text);
        }

        // Builds the adapter of a browser recorder whose element resolution answers with readable text.
        private static RecorderRepositoryAdapter NewAdapter(IRecorderPrimitivesRepository primitives)
        {
            return new RecorderRepositoryAdapter(primitives, options: new RecorderRepositoryAdapter.Options
            {
                CoordinateSpace = RecorderCoordinateSpaces.ViewportCssPixels,
                GetElementChainAsync = (request, _) => Task.FromResult<object>(result: $"chain {request.Mode}"),
                Kind = "chromium",
                NotImplementedTools = [.. UnsolvedTools.Reverse()],
                ResolveGroundedElementAsync = (x, y, skipOffset, _) => Task.FromResult<object>(result: $"ground {x},{y} {skipOffset}"),
                Surface = RecorderSurfaces.BrowserViewport
            });
        }

        // Stands in for a recorder that has not solved any screen primitive.
        private sealed class UnsolvedPrimitives : IRecorderPrimitivesRepository
        {
            public RecorderScreenshotModel GetScreenshot(bool metricsOnly)
            {
                throw new NotImplementedException(message: "GetScreenshot is not solved.");
            }

            public RecorderPointModel MovePointer(int x, int y)
            {
                throw new NotImplementedException(message: "MovePointer is not solved.");
            }

            public RecorderWindowFocusModel SetWindowFocus(string windowTitle, string processName)
            {
                throw new NotImplementedException(message: "SetWindowFocus is not solved.");
            }
        }
    }
}
