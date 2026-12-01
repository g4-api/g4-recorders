using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Common.Domain.Models.Mcp;

using G4.Recorders.Uia.Domain.Models;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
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
    public sealed class RecorderMcpRecordingToolsTests
    {
        [TestMethod(DisplayName = "Verify that the catalog serves the recording tools only when the recorder can record")]
        public void FindToolsRecordingToolsTest()
        {
            // Arrange: build one endpoint with a recording repository and one without.
            var recordingSubject = new RecorderMcpRepository(new StubRecorderRepository(), new FakeRecordingRepository());
            var screenSubject = new RecorderMcpRepository(new StubRecorderRepository());

            // Act: list the tools of both endpoints.
            var recordingTools = GetToolNames(subject: recordingSubject);
            var screenTools = GetToolNames(subject: screenSubject);

            // Assert: the recording tools appear only on the endpoint that can run them.
            string[] expectedRecordingTools = ["g4.GetRecordingStatus", "g4.StartRecording", "g4.StopRecording"];
            Assert.IsTrue(expectedRecordingTools.All(recordingTools.Contains));
            foreach (var toolName in expectedRecordingTools)
            {
                Assert.DoesNotContain(toolName, screenTools);
            }

            // Assert: the screen tools are served either way.
            Assert.IsTrue(screenTools.All(recordingTools.Contains));
            Assert.HasCount(5, screenTools);
        }

        [TestMethod(DisplayName = "Verify that a recording tool without a recording repository is reported as unknown")]
        public void CallToolRecordingWithoutRepositoryTest()
        {
            // Arrange: build an endpoint that cannot record.
            var subject = new RecorderMcpRepository(new StubRecorderRepository());

            // Act: call a recording tool the endpoint does not list.
            var response = subject.CallTool(parameters: Parse("{ \"name\": \"g4.StartRecording\", \"arguments\": {} }"), id: 1);

            // Assert: the call is a JSON-RPC "method not found", exactly like any other unlisted tool.
            Assert.IsNull(response.Result);
            Assert.AreEqual(-32601, response.Error.Code);
        }

        [TestMethod(DisplayName = "Verify that start, status, and stop reach the recording repository and return its recording")]
        public async Task CallToolRecordingLifecycleTestAsync()
        {
            // Arrange: record the calls of one start, one status read, and one stop.
            var recordings = new FakeRecordingRepository();
            var subject = new RecorderMcpRepository(new StubRecorderRepository(), recordings);
            var startRequest = Parse("{ \"name\": \"g4.StartRecording\", \"arguments\": { \"settings\": { \"options\": { \"target\": \"Hover\" } } } }");
            var idRequest = "{ \"name\": \"TOOL\", \"arguments\": { \"id\": \"recording-1\" } }";

            // Act: run the lifecycle through the asynchronous entry point a host uses.
            var started = await subject.CallToolAsync(startRequest, id: 1, CancellationToken.None);
            var status = await subject.CallToolAsync(Parse(idRequest.Replace("TOOL", "g4.GetRecordingStatus")), id: 2, CancellationToken.None);
            var stopped = await subject.CallToolAsync(Parse(idRequest.Replace("TOOL", "g4.StopRecording")), id: 3, CancellationToken.None);

            // Assert: the start forwarded the client's options unchanged.
            Assert.AreEqual("Hover", recordings.StartSettings.Options.Value.GetProperty("target").GetString());

            // Assert: every tool returned the repository's recording as structured content, without an error flag.
            foreach (var response in new[] { started, status, stopped })
            {
                var result = (McpToolCallResultModel)response.Result;
                Assert.IsNull(result.IsError);
                Assert.AreEqual("recording-1", ((RecorderRecordingModel)result.StructuredContent).Id);
            }

            // Assert: status and stop were asked for the identifier the client sent.
            Assert.AreEqual("recording-1", recordings.StatusId);
            Assert.AreEqual("recording-1", recordings.StopId);
        }

        [TestMethod(DisplayName = "Verify that an open recording and an unknown identifier come back as tool errors")]
        public void CallToolRecordingExpectedFailuresTest()
        {
            // Arrange: refuse the start as a recorder with an open recording does, and know no identifier.
            var recordings = new FakeRecordingRepository { IsOpen = true, IsKnown = false };
            var subject = new RecorderMcpRepository(new StubRecorderRepository(), recordings);

            // Act: start a second recording and stop one the recorder does not know.
            var startResult = (McpToolCallResultModel)subject
                .CallTool(parameters: Parse("{ \"name\": \"g4.StartRecording\", \"arguments\": {} }"), id: 1)
                .Result;
            var stopResult = (McpToolCallResultModel)subject
                .CallTool(parameters: Parse("{ \"name\": \"g4.StopRecording\", \"arguments\": { \"id\": \"missing\" } }"), id: 2)
                .Result;

            // Assert: both are tool results flagged as errors, with a message the caller can act on.
            Assert.IsTrue(startResult.IsError);
            Assert.Contains("already open", startResult.Content.Single().Text);
            Assert.IsTrue(stopResult.IsError);
            Assert.Contains("'missing' was not found", stopResult.Content.Single().Text);
        }

        // Lists the tool names an endpoint serves, in ordinal order.
        private static string[] GetToolNames(RecorderMcpRepository subject)
        {
            var result = (McpToolsListResultModel)subject.FindTools(id: 1).Result;

            return result.Tools
                .Select(tool => tool.Name)
                .OrderBy(toolName => toolName, StringComparer.Ordinal)
                .ToArray();
        }

        // Parses a tools/call parameters object; the element is cloned so it outlives its document.
        private static JsonElement Parse(string json)
        {
            using var document = JsonDocument.Parse(json);

            return document.RootElement.Clone();
        }

        // Stands in for the recording repository: records what it was asked and answers with one fixed recording.
        private sealed class FakeRecordingRepository : IRecorderRecordingRepository
        {
            // Gets or sets a value indicating whether status and stop know the identifier they are asked for.
            public bool IsKnown { get; set; } = true;

            // Gets or sets a value indicating whether a recording is already open, which refuses a start.
            public bool IsOpen { get; set; }

            // Gets the settings the last start received.
            public RecorderRecordingSettingsModel StartSettings { get; private set; }

            // Gets the identifier the last status read received.
            public string StatusId { get; private set; }

            // Gets the identifier the last stop received.
            public string StopId { get; private set; }

            public RecorderRecordingModel GetStatus(string id)
            {
                StatusId = id;

                return IsKnown
                    ? NewRecording()
                    : null;
            }

            public Task<RecorderRecordingModel> StartAsync(RecorderRecordingSettingsModel settings, CancellationToken cancellationToken)
            {
                // Refuse the start the way the real repository does when a recording is open.
                if (IsOpen)
                {
                    throw new InvalidOperationException("Recording 'recording-0' is already open. Stop it before starting another.");
                }

                StartSettings = settings;

                return Task.FromResult(NewRecording());
            }

            public Task<RecorderRecordingModel> StopAsync(string id)
            {
                StopId = id;

                return Task.FromResult(IsKnown ? NewRecording() : null);
            }

            // Builds the one recording this fake answers with.
            private static RecorderRecordingModel NewRecording()
            {
                return new RecorderRecordingModel { Id = "recording-1", State = RecorderRecordingStates.Recording };
            }
        }

        // Stands in for the UIA recorder repository; the recording tools never touch it.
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
