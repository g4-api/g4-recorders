using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Common.Domain.Models.Mcp;

using G4.Recorders.Uia.Domain.Models;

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
    [TestCategory(nameof(RecorderMcpRepository))]
    [TestCategory("UnitTest")]
    [OSCondition(OperatingSystems.Windows)]
    public sealed class RecorderMcpInputToolsTests
    {
        // Names the five input tools every recorder with an input device serves.
        private static readonly string[] InputTools =
        [
            "g4.InvokePointerClick",
            "g4.InvokePointerDrag",
            "g4.InvokePointerScroll",
            "g4.SendKeyboardKeys",
            "g4.SendKeyboardText"
        ];

        /// <summary>
        /// Gets or sets the runner context whose cancellation token bounds the tool calls.
        /// </summary>
        public TestContext TestContext { get; set; }

        [TestMethod(DisplayName = "Verify that the input tools are listed only while an enabled input repository serves them")]
        public void FindToolsInputToolsTest()
        {
            // Arrange: build one endpoint with input on, one with input switched off, and one without input.
            var enabledSubject = NewSubject(input: new FakeInputRepository());
            var disabledSubject = NewSubject(input: new FakeInputRepository { Enabled = false });
            var absentSubject = NewSubject(input: null);

            // Act: list the tools of all three endpoints.
            var enabledTools = GetToolNames(subject: enabledSubject);
            var disabledTools = GetToolNames(subject: disabledSubject);
            var absentTools = GetToolNames(subject: absentSubject);

            // Assert: only the endpoint with enabled input lists the input tools.
            foreach (var toolName in InputTools)
            {
                Assert.Contains(toolName, enabledTools);
                Assert.DoesNotContain(toolName, disabledTools);
                Assert.DoesNotContain(toolName, absentTools);
            }
        }

        [TestMethod(DisplayName = "Verify that a switched-off input tool is reported as unknown instead of being run")]
        public void CallToolInputDisabledTest()
        {
            // Arrange: build an endpoint whose input tools are switched off.
            var input = new FakeInputRepository { Enabled = false };
            var subject = NewSubject(input);

            // Act: call an input tool the endpoint does not list.
            var response = subject.CallTool(parameters: Parse("{ \"name\": \"g4.InvokePointerClick\", \"arguments\": { \"x\": 1, \"y\": 2 } }"), id: 1);

            // Assert: the call is a JSON-RPC "method not found" and nothing reached the input repository.
            Assert.AreEqual(-32601, response.Error.Code);
            Assert.IsEmpty(input.Calls);
        }

        [TestMethod(DisplayName = "Verify that every input tool passes its arguments to the input repository")]
        public async Task CallToolInputArgumentsTestAsync()
        {
            // Arrange: record what each of the five tools hands to the input repository.
            var input = new FakeInputRepository();
            var subject = NewSubject(input);
            string[] requests =
            [
                "{ \"name\": \"g4.InvokePointerClick\", \"arguments\": { \"x\": 10, \"y\": 20, \"button\": \"right\", \"count\": 2 } }",
                "{ \"name\": \"g4.InvokePointerClick\", \"arguments\": { \"x\": 11, \"y\": 21 } }",
                "{ \"name\": \"g4.InvokePointerDrag\", \"arguments\": { \"fromX\": 1, \"fromY\": 2, \"toX\": 3, \"toY\": 4 } }",
                "{ \"name\": \"g4.InvokePointerScroll\", \"arguments\": { \"x\": 5, \"y\": 6, \"notches\": -3 } }",
                "{ \"name\": \"g4.SendKeyboardKeys\", \"arguments\": { \"keys\": [\"Ctrl\", \"A\"] } }",
                "{ \"name\": \"g4.SendKeyboardText\", \"arguments\": { \"text\": \"Hello\" } }"
            ];

            // Act: call every tool through the asynchronous entry point a host uses.
            foreach (var request in requests)
            {
                var response = await subject.CallToolAsync(Parse(request), id: 1, TestContext.CancellationToken);

                // Assert: each call succeeds and returns the repository's outcome as structured content.
                var result = (McpToolCallResultModel)response.Result;
                Assert.IsNull(result.IsError);
                Assert.IsInstanceOfType<RecorderInputResultModel>(result.StructuredContent);
            }

            // Assert: the arguments arrived unchanged, and an omitted button and count stayed unset for the
            // repository to default.
            string[] expectedCalls =
            [
                "click 10,20 right 2",
                "click 11,21  0",
                "drag 1,2 3,4",
                "scroll 5,6 -3",
                "keys Ctrl+A",
                "text Hello"
            ];
            Assert.AreSequenceEqual(expectedCalls, input.Calls.ToArray());
        }

        [TestMethod(DisplayName = "Verify that a rejected input argument comes back as a tool error the caller can read")]
        public void CallToolInputRejectedArgumentTest()
        {
            // Arrange: reject the text the way a device does when the layout cannot type a character.
            var input = new FakeInputRepository { Failure = new ArgumentException("The active keyboard layout cannot type: 'x'. Nothing was typed.") };
            var subject = NewSubject(input);

            // Act: type the rejected text.
            var response = subject.CallTool(parameters: Parse("{ \"name\": \"g4.SendKeyboardText\", \"arguments\": { \"text\": \"x\" } }"), id: 1);
            var result = (McpToolCallResultModel)response.Result;

            // Assert: the failure is a tool result flagged as an error, with the device's message.
            Assert.IsNull(response.Error);
            Assert.IsTrue(result.IsError);
            Assert.Contains("cannot type", result.Content.Single().Text);
        }

        // Lists the tool names an endpoint serves.
        private static string[] GetToolNames(RecorderMcpRepository subject)
        {
            var result = (McpToolsListResultModel)subject.FindTools(id: 1).Result;

            return [.. result.Tools.Select(tool => tool.Name)];
        }

        // Builds the UIA endpoint over a recorder stub, without recordings, and with the given input repository.
        private static RecorderMcpRepository NewSubject(IRecorderInputRepository input)
        {
            return new RecorderMcpRepository(repository: new StubRecorderRepository(), recordings: null, input);
        }

        // Parses a tools/call parameters object; the element is cloned so it outlives its document.
        private static JsonElement Parse(string json)
        {
            using var document = JsonDocument.Parse(json);

            return document.RootElement.Clone();
        }

        // Stands in for the input repository: it records each action as text and performs nothing.
        private sealed class FakeInputRepository : IRecorderInputRepository
        {
            // Gets the actions received, in order.
            public List<string> Calls { get; } = [];

            // Gets or sets a value indicating whether the input tools are served.
            public bool Enabled { get; set; } = true;

            // Gets or sets the failure every action throws; null performs the action.
            public Exception Failure { get; set; }

            public Task<RecorderInputResultModel> InvokePointerClickAsync(RecorderPointerClickModel click, CancellationToken cancellationToken)
            {
                return AddCall($"click {click.X},{click.Y} {click.Button} {click.Count}");
            }

            public Task<RecorderInputResultModel> InvokePointerDragAsync(RecorderPointModel from, RecorderPointModel to, CancellationToken cancellationToken)
            {
                return AddCall($"drag {from.XPos},{from.YPos} {to.XPos},{to.YPos}");
            }

            public Task<RecorderInputResultModel> InvokePointerScrollAsync(RecorderPointModel point, int notches, CancellationToken cancellationToken)
            {
                return AddCall($"scroll {point.XPos},{point.YPos} {notches}");
            }

            public Task<RecorderInputResultModel> SendKeyboardKeysAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
            {
                return AddCall($"keys {string.Join('+', keys)}");
            }

            public Task<RecorderInputResultModel> SendKeyboardTextAsync(string text, CancellationToken cancellationToken)
            {
                return AddCall($"text {text}");
            }

            // Fails when a failure is configured; otherwise records the action and answers with a fixed outcome.
            private Task<RecorderInputResultModel> AddCall(string call)
            {
                if (Failure != null)
                {
                    throw Failure;
                }

                Calls.Add(call);

                return Task.FromResult(new RecorderInputResultModel { Action = call, Flushed = true });
            }
        }

        // Stands in for the UIA recorder repository; the input tools never touch it.
        private sealed class StubRecorderRepository : IUiaRecorderRepository
        {
            public RecorderCapabilitiesModel GetCapabilities() => new();

            public UiaChainModel GetElementChain() => new();

            public UiaChainModel GetElementChain(int x, int y) => new();

            public RecorderScreenshotModel GetScreenshot(bool metricsOnly) => new();

            public RecorderPointModel MovePointer(int x, int y) => new() { XPos = x, YPos = y };

            public UiaChainModel ResolveGroundedElement(int x, int y, bool skipOffset) => new();

            public RecorderWindowFocusModel SetWindowFocus(string windowTitle, string processName) => new();
        }
    }
}
