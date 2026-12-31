using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Swing.Domain;
using G4.Recorders.Swing.Domain.Middlewares;
using G4.Recorders.Swing.Domain.Models;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Swing.DriverServer.Domain;
using Swing.DriverServer.Models;

namespace G4.Recorders.Swing.Domain.UnitTests;

[TestClass]
public class SwingRecorderRepositoryTests
{
    [TestMethod(DisplayName = "Verify that a recording of a lost client goes on until the next client starts.")]
    public async Task AbandonTestAsync()
    {
        // Arrange: the client goes away without a stop.
        var host = new FakeHost();
        await using var repository = NewRepository(host, new FakeBroadcaster());
        await StartAsync(repository, connectionId: "a");
        repository.RemoveOwner("other");
        repository.RemoveOwner("a");
        Assert.IsTrue(host.Applications[0].Agent.IsConnected);

        // Act: another client starts.
        await StartAsync(repository, connectionId: "b");

        // Assert: the first application is left, and the second one is recorded.
        Assert.IsFalse(host.Applications[0].Agent.IsConnected);
        Assert.IsTrue(host.Applications[1].Agent.IsConnected);
    }

    [TestMethod(DisplayName = "Verify that an application that ended by itself does not block the next recording.")]
    public async Task EndedApplicationTestAsync()
    {
        // Arrange: the user closes the recorded application.
        var host = new FakeHost();
        await using var repository = NewRepository(host, new FakeBroadcaster());
        await StartAsync(repository, connectionId: "a");
        host.Applications[0].Agent.Dispose();

        // Assert: a flush is complete, a peek says what is missing, and a new recording starts.
        Assert.IsTrue(await repository.FlushAsync(TimeSpan.FromSeconds(1), CancellationToken.None));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => repository.GetElementChainAsync(
                new RecorderPeekRequestModel(),
                CancellationToken.None
            )
        );
        await StartAsync(repository, connectionId: "a");
        Assert.HasCount(2, host.Applications);
    }

    [TestMethod(DisplayName = "Verify that a flush and a stop deliver the step that still waits in the application.")]
    public async Task FlushTestAsync()
    {
        // Arrange: the agent holds back one step until it is asked.
        var host = new FakeHost();
        var broadcaster = new FakeBroadcaster();
        await using var repository = NewRepository(host, broadcaster);
        var processId = await StartAsync(repository, connectionId: "a");
        var agent = (FakeAgent)host.Applications[0].Agent;
        agent.Waiting = NewStep("SendKeys");

        // Act: flush, and later stop with another step.
        Assert.IsTrue(await repository.FlushAsync(TimeSpan.FromSeconds(1), CancellationToken.None));
        Assert.HasCount(1, broadcaster.Events);
        agent.Waiting = NewStep("InvokeClick");
        await repository.StopAsync(processId);

        // Assert: both steps arrived in their order.
        var names = broadcaster.Events.Select(i => i.Event).ToArray();
        Assert.HasCount(2, names);
        Assert.AreEqual("SendKeys", names[0]);
        Assert.AreEqual("InvokeClick", names[1]);
    }

    [TestMethod(DisplayName = "Verify that parameters without swing:options are refused, " +
        "and that the recorder stays free.")]
    public async Task InvalidParametersTestAsync()
    {
        // Arrange: a recorder that nobody uses.
        var host = new FakeHost();
        await using var repository = NewRepository(host, new FakeBroadcaster());

        // Assert: the driver's own message reaches the client.
        var e = await Assert.ThrowsExactlyAsync<SwingDriverException>(
            () => repository.StartAsync(
                new NewSessionModel(),
                connectionId: "a",
                CancellationToken.None
            )
        );
        Assert.Contains("swing:options", e.Message);

        // Assert: the next start works.
        await StartAsync(repository, connectionId: "a");
    }

    [TestMethod(DisplayName = "Verify that one application is recorded at a time, and that a stop ends the right one.")]
    public async Task StartStopTestAsync()
    {
        // Arrange: a client records an application.
        var host = new FakeHost();
        await using var repository = NewRepository(host, new FakeBroadcaster());
        var processId = await StartAsync(repository, connectionId: "a");

        // Act: let a second client start, and expect that nobody else can record now.
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => StartAsync(repository, connectionId: "b")
        );
        Assert.HasCount(1, host.Applications);

        // Act: stop with a wrong and with the right number, and expect that only the right one ends the recording.
        Assert.IsFalse(await repository.StopAsync(processId + 1));
        Assert.IsTrue(host.Applications[0].Agent.IsConnected);
        Assert.IsTrue(await repository.StopAsync(processId));
        Assert.IsFalse(host.Applications[0].Agent.IsConnected);
        Assert.IsFalse(await repository.StopAsync(processId));
    }

    // Creates the parameters a client also replays with.
    private static NewSessionModel NewParameters()
    {
        const string json = """
            {
                "capabilities": {
                    "alwaysMatch": {
                        "swing:options": {
                            "attach": {
                                "processId": 1
                            }
                        }
                    }
                },
                "driver": "SwingDriver"
            }
            """;

        return JsonSerializer.Deserialize<NewSessionModel>(json, JsonSerializerOptions.Web);
    }

    // Creates the repository on applications and clients that exist in memory only.
    private static SwingRecorderRepository NewRepository(FakeHost host, FakeBroadcaster broadcaster)
    {
        return new SwingRecorderRepository(
            host,
            new SessionsRepository(host, new SwingDriverSettings()),
            broadcaster,
            NullLogger<SwingRecorderRepository>.Instance
        );
    }

    // Creates a step on a control without any details.
    private static SwingStepModel NewStep(string name)
    {
        return new SwingStepModel
        {
            Name = name,
            Nodes = [new SwingNodeModel()]
        };
    }

    // Starts a recording for one client.
    private static Task<int> StartAsync(SwingRecorderRepository repository, string connectionId)
    {
        return repository.StartAsync(
            NewParameters(),
            connectionId,
            CancellationToken.None
        );
    }

    // Stands for an application. Its agent answers only what the recorder asks.
    private sealed class FakeAgent(int processId) : ISwingAgent
    {
        public event EventHandler<SwingStepEventArgs> StepRecorded;

        public string Architecture => "amd64";

        public bool IsConnected { get; private set; } = true;

        public string JavaVersion => "21";

        public int ProcessId { get; } = processId;

        // The step that the agent sends only when it is asked, such as an open text.
        internal SwingStepModel Waiting { get; set; }

        public void Dispose()
        {
            IsConnected = false;
        }

        public Task<T> InvokeAsync<T>(
            string method,
            object parameters,
            TimeSpan timeout,
            CancellationToken cancellationToken
        )
        {
            // Every call that starts or ends the recording delivers the open step.
            if (method == SwingAgentMethods.Record && Waiting is { } step)
            {
                Waiting = null;
                StepRecorded?.Invoke(this, new SwingStepEventArgs(step));
            }

            // One window is open, so a new session is ready at once.
            var json = method == SwingAgentMethods.GetWindows
                ? "[{\"ref\":\"1\",\"reference\":\"1\"}]"
                : "null";

            return Task.FromResult(JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web));
        }
    }

    // Remembers the events instead of sending them.
    private sealed class FakeBroadcaster : ISwingEventBroadcaster
    {
        internal ConcurrentQueue<SwingEventModel> Events { get; } = new();

        public void Add(SwingEventModel recordingEvent)
        {
            Events.Enqueue(recordingEvent);
        }

        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }

        public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
        {
            return Task.FromResult(true);
        }
    }

    // Holds one application.
    private sealed class FakeApplication(int processId) : ISwingApplication
    {
        public ISwingAgent Agent { get; } = new FakeAgent(processId);

        public bool IsOwned => false;

        public ValueTask DisposeAsync()
        {
            Agent.Dispose();

            return ValueTask.CompletedTask;
        }
    }

    // Gives a new application to every session and remembers all of them.
    private sealed class FakeHost : ISwingApplicationHost
    {
        internal List<FakeApplication> Applications { get; } = [];

        public Task<ISwingApplication> ConnectApplicationAsync(
            SwingAttachOptionsModel options,
            TimeSpan timeout,
            CancellationToken cancellationToken
        )
        {
            Applications.Add(new FakeApplication(processId: 100 + Applications.Count));

            return Task.FromResult<ISwingApplication>(Applications[^1]);
        }

        public Task<IReadOnlyList<SwingApplicationModel>> GetApplicationsAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<SwingApplicationModel>>([]);
        }

        public Task<ISwingApplication> StartApplicationAsync(
            SwingLaunchOptionsModel options,
            TimeSpan timeout,
            CancellationToken cancellationToken
        )
        {
            throw new NotSupportedException();
        }
    }
}
