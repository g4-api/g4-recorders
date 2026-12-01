using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Uia.Domain.UnitTests
{
    [TestClass]
    [TestCategory(nameof(RecorderRecordingRepository))]
    [TestCategory("UnitTest")]
    [OSCondition(OperatingSystems.Windows)]
    public sealed class RecorderRecordingRepositoryTests
    {
        /// <summary>
        /// Gets or sets the runner context whose cancellation token bounds the broadcasts a test sends.
        /// </summary>
        public TestContext TestContext { get; set; }

        [TestMethod(DisplayName = "Verify that a recording buffers the events broadcast while it is open and returns them on stop")]
        public async Task StopReturnsBroadcastEventsTestAsync()
        {
            // Arrange: host a recorder event hub on a free local port and listen to it through the server itself,
            // which is how a recorder host constructs the repository.
            await using var host = await NewHostAsync();
            await using var subject = new RecorderRecordingRepository(server: host.Services.GetRequiredService<IServer>());
            var hub = host.Services.GetRequiredService<IHubContext<TestRecorderHub>>();

            // Act: open a recording, broadcast two events in the recorder's envelope, and wait for them to land.
            var started = await subject.StartAsync(settings: null, CancellationToken.None);
            await hub.Clients.All.SendAsync("ReceiveRecordingEvent", new { Value = new { Type = "Keyboard", Order = 1 } }, TestContext.CancellationToken);
            await hub.Clients.All.SendAsync("ReceiveRecordingEvent", new { Value = new { Type = "Mouse", Order = 2 } }, TestContext.CancellationToken);
            await WaitForEventsAsync(subject, id: started.Id, expectedCount: 2);
            var status = subject.GetStatus(started.Id);
            var stopped = await subject.StopAsync(started.Id);

            // Assert: the open recording reports its count without carrying the events.
            Assert.AreEqual(RecorderRecordingStates.Recording, status.State);
            Assert.AreEqual(2, status.EventCount);
            Assert.IsNull(status.Events);

            // Assert: the stopped recording carries the unwrapped events in arrival order and the flush outcome.
            Assert.AreEqual(RecorderRecordingStates.Stopped, stopped.State);
            Assert.IsTrue(stopped.Flushed);
            Assert.IsNotNull(stopped.StoppedAt);
            Assert.HasCount(2, stopped.Events);
            Assert.AreEqual("Keyboard", stopped.Events[0]["type"].GetValue<string>());
            Assert.AreEqual("Mouse", stopped.Events[1]["type"].GetValue<string>());
        }

        [TestMethod(DisplayName = "Verify that a second start is refused while a recording is open and allowed after it stopped")]
        public async Task StartWhileOpenTestAsync()
        {
            // Arrange: host a recorder event hub and open one recording on it.
            await using var host = await NewHostAsync();
            await using var subject = new RecorderRecordingRepository(server: host.Services.GetRequiredService<IServer>());
            var first = await subject.StartAsync(settings: null, CancellationToken.None);

            // Act and Assert: the recorder has one event stream, so a second recording is refused and names the first.
            var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => subject.StartAsync(settings: null, CancellationToken.None));
            Assert.Contains(first.Id, exception.Message);

            // Act: stop the first recording and start again.
            await subject.StopAsync(first.Id);
            var second = await subject.StartAsync(settings: null, CancellationToken.None);

            // Assert: the new recording has its own identifier and replaced the stopped one.
            Assert.AreNotEqual(first.Id, second.Id);
            Assert.IsNull(subject.GetStatus(first.Id));

            // Cleanup: close the stream the second recording opened before the host shuts down.
            await subject.StopAsync(second.Id);
        }

        [TestMethod(DisplayName = "Verify that an unknown identifier is reported as null and a repeated stop returns the same result")]
        public async Task StopUnknownAndRepeatedTestAsync()
        {
            // Arrange: host a recorder event hub and run one complete recording.
            await using var host = await NewHostAsync();
            await using var subject = new RecorderRecordingRepository(server: host.Services.GetRequiredService<IServer>());
            var started = await subject.StartAsync(settings: null, CancellationToken.None);
            var stopped = await subject.StopAsync(started.Id);

            // Act: stop it again, and ask for an identifier the recorder never issued.
            var repeated = await subject.StopAsync(started.Id);
            var unknownStop = await subject.StopAsync(id: "missing");
            var unknownStatus = subject.GetStatus(id: "missing");

            // Assert: the repeated stop answers with the same stopped recording.
            Assert.AreEqual(stopped.Id, repeated.Id);
            Assert.AreEqual(stopped.StoppedAt, repeated.StoppedAt);

            // Assert: an unknown identifier is an ordinary outcome, not a failure.
            Assert.IsNull(unknownStop);
            Assert.IsNull(unknownStatus);
        }

        [TestMethod(DisplayName = "Verify that start forwards the client's options and reports a rejected value")]
        public async Task StartForwardsOptionsTestAsync()
        {
            // Arrange: host a recorder event hub whose options method records what it receives and rejects one value.
            await using var host = await NewHostAsync();
            await using var subject = new RecorderRecordingRepository(server: host.Services.GetRequiredService<IServer>());
            var acceptedSettings = NewSettings(optionsJson: "{ \"target\": \"Hover\" }");
            var rejectedSettings = NewSettings(optionsJson: "{ \"target\": \"Nowhere\" }");

            // Act: start once with a value the recorder accepts.
            var started = await subject.StartAsync(acceptedSettings, CancellationToken.None);
            await subject.StopAsync(started.Id);

            // Assert: the recorder received the options the client sent.
            Assert.AreEqual("Hover", TestRecorderHub.LastTarget);

            // Act and Assert: a value the recorder rejects fails the start with the recorder's message.
            var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
                () => subject.StartAsync(rejectedSettings, CancellationToken.None));
            Assert.Contains("Nowhere", exception.Message);
        }

        // Starts a minimal recorder host: one event hub on a free loopback port, with logging silenced so a test
        // run prints nothing. The caller disposes the host, which closes the port.
        private static async Task<WebApplication> NewHostAsync()
        {
            var builder = WebApplication.CreateBuilder();

            // Bind port zero so parallel test runs never collide on a fixed port.
            builder.WebHost.UseUrls("http://127.0.0.1:0");

            // Close the host promptly; the client's pooled keep-alive connections otherwise hold shutdown for seconds.
            builder.WebHost.UseShutdownTimeout(TimeSpan.FromMilliseconds(200));
            builder.Logging.ClearProviders();
            builder.Services.AddSignalR();

            var host = builder.Build();
            host.MapHub<TestRecorderHub>("/hub/v4/g4/peek");
            await host.StartAsync();

            return host;
        }

        // Builds start settings that carry the given recorder options.
        private static RecorderRecordingSettingsModel NewSettings(string optionsJson)
        {
            using var document = JsonDocument.Parse(optionsJson);

            return new RecorderRecordingSettingsModel { Options = document.RootElement.Clone() };
        }

        // Waits until the open recording has buffered the expected number of events, because the client handles
        // broadcasts on its own receive loop. Fails the test after five seconds instead of hanging it.
        private static async Task WaitForEventsAsync(RecorderRecordingRepository subject, string id, int expectedCount)
        {
            var stopwatch = Stopwatch.StartNew();
            while (subject.GetStatus(id).EventCount < expectedCount)
            {
                Assert.IsLessThan(5_000, stopwatch.ElapsedMilliseconds, "The broadcast events did not arrive in time.");
                await Task.Delay(millisecondsDelay: 20);
            }
        }

        // Stands in for a recorder's event hub: it confirms a flush and records the options a client sends.
        private sealed class TestRecorderHub : Hub
        {
            // Holds the target of the last options a client sent, so a test can read what the hub received.
            internal static string LastTarget { get; private set; }

            // SignalR dispatches hub methods on an instance, so these members cannot be static even though
            // this stand-in keeps no per-connection state.
#pragma warning disable CA1822
            public Task<bool> FlushRecorder()
            {
                return Task.FromResult(true);
            }

            public void SetRecorderOptions(JsonElement options)
            {
                // Reject the one value the tests use as invalid, the way a recorder rejects an unknown target.
                var target = options.GetProperty("target").GetString();
                if (target == "Nowhere")
                {
                    throw new HubException("The target 'Nowhere' is not Hover, Focused or Both.");
                }

                LastTarget = target;
            }
#pragma warning restore CA1822
        }
    }
}
