using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using G4.Recorders.Swing.Domain;
using G4.Recorders.Swing.Domain.Hubs;
using G4.Recorders.Swing.Domain.Middlewares;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Swing.DriverServer.Agents;
using Swing.DriverServer.Domain;
using Swing.DriverServer.Models;

namespace G4.Recorders.Swing.Domain.UnitTests;

// Records the simulator of the Swing driver over the hub, the way the G4 Hub does. The two variables below name the
// Java runtime and the simulator; without them the tests are skipped.
[TestClass]
public class SwingRecorderLiveTests
{
    // Limits every wait, so a broken connection fails the test instead of holding it.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    // The folder of a JDK, whose Java runs the simulator and attaches to it.
    private static readonly string JavaHome = Environment.GetEnvironmentVariable("SWING_RECORDER_JAVA_HOME");

    // The path of swing-simulator.jar.
    private static readonly string Simulator = Environment.GetEnvironmentVariable("SWING_RECORDER_SIMULATOR");

    // The steps of a logon in their order.
    private static readonly string[] LogonSteps =
    [
        "SendKeys",
        "SendKeys",
        "InvokeClick"
    ];

    /// <summary>
    /// Gets or sets the context that carries the cancellation of the run.
    /// </summary>
    public TestContext TestContext { get; set; }

    [TestMethod(DisplayName = "Verify that a client records a logon over the hub, " +
        "and that the application ends with the stop.")]
    public async Task RecordTestAsync()
    {
        // Arrange: start the recorder and connect like the G4 Hub.
        AssertEnvironment();
        await using var application = await StartHostAsync(TestContext.CancellationToken);
        await using var connection = NewConnection(application);
        var events = new ConcurrentQueue<JsonElement>();
        var peek = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>(
            "ReceiveRecordingEvent",
            i => events.Enqueue(i.GetProperty("value").Clone())
        );
        connection.On<JsonElement>(
            "ReceivePeek",
            i => peek.TrySetResult(i.GetProperty("value").Clone())
        );
        await connection.StartAsync(TestContext.CancellationToken);

        // Act: record the simulator, and use it through a connection of its own.
        var processId = await connection.InvokeAsync<int>(
            "StartRecorder",
            NewParameters(screen: "logon"),
            TestContext.CancellationToken
        );
        var host = application.Services.GetRequiredService<ISwingApplicationHost>();
        await using (var user = await host.ConnectApplicationAsync(
            new SwingAttachOptionsModel { ProcessId = processId },
            Timeout,
            CancellationToken.None
        ))
        {
            await InvokeAsync(
                user,
                new InvokeOptions
                {
                    Method = SwingAgentMethods.Type,
                    Name = "user",
                    Text = "anna"
                }
            );

            // Ask for the focused control now, because the next step moves the focus away from the user field.
            await connection.InvokeAsync("SendPeekFocused", TestContext.CancellationToken);

            // Type a password, so the events can prove that it never leaves the application.
            await InvokeAsync(
                user,
                new InvokeOptions
                {
                    Method = SwingAgentMethods.Type,
                    Name = "password",
                    Text = "secret"
                }
            );

            // Click the button, because leaving the password field completes its step.
            await InvokeAsync(
                user,
                new InvokeOptions
                {
                    Method = SwingAgentMethods.Click,
                    Name = "logon"
                }
            );

            // Ask for the step that still waits, so the events are complete before the checks.
            var isFlushed = await connection.InvokeAsync<bool>(
                "FlushRecorder",
                TestContext.CancellationToken
            );
            Assert.IsTrue(isFlushed);
        }

        // Assert: every event arrived, and none holds the password.
        var chain = await peek.Task.WaitAsync(Timeout, TestContext.CancellationToken);
        await WaitForAsync(() => events.Count >= 3);
        Assert.AreSequenceEqual(LogonSteps, events.Select(i => i.GetProperty("event").GetString()));
        Assert.AreEqual("//JTextField[@name='user']", chain.GetProperty("locator").GetString());
        Assert.DoesNotContain("secret", JsonSerializer.Serialize(events));

        // Assert: the recorder started the application, so it also ends it.
        var isStopped = await connection.InvokeAsync<bool>(
            "StopRecorder",
            processId,
            TestContext.CancellationToken
        );
        Assert.IsTrue(isStopped);
        var applications = await host.GetApplicationsAsync(TestContext.CancellationToken);
        Assert.DoesNotContain(processId, applications.Select(i => i.ProcessId));
    }

    [TestMethod(DisplayName = "Verify that a second client is refused with the reason, " +
        "and that wrong options name the mistake.")]
    public async Task RefuseTestAsync()
    {
        // Arrange: one client records.
        AssertEnvironment();
        await using var application = await StartHostAsync(TestContext.CancellationToken);
        await using var first = NewConnection(application);
        await using var second = NewConnection(application);
        await first.StartAsync(TestContext.CancellationToken);
        await second.StartAsync(TestContext.CancellationToken);
        var processId = await first.InvokeAsync<int>(
            "StartRecorder",
            NewParameters(screen: "form"),
            TestContext.CancellationToken
        );

        // Assert: the messages reach the client, which shows them to the user.
        var used = await Assert.ThrowsExactlyAsync<HubException>(
            () => second.InvokeAsync<int>(
                "StartRecorder",
                NewParameters(screen: "form"),
                TestContext.CancellationToken
            )
        );
        Assert.Contains($"Process {processId} is already recorded", used.Message);

        // Assert: the recorder is free after the stop, and then it names the missing options.
        var isStopped = await first.InvokeAsync<bool>(
            "StopRecorder",
            processId,
            TestContext.CancellationToken
        );
        Assert.IsTrue(isStopped);
        var wrong = await Assert.ThrowsExactlyAsync<HubException>(
            () => second.InvokeAsync<int>(
                "StartRecorder",
                new { capabilities = new { alwaysMatch = new { } } },
                TestContext.CancellationToken
            )
        );
        Assert.Contains("swing:options", wrong.Message);
    }

    // Skips the test on a computer without the simulator.
    private static void AssertEnvironment()
    {
        if (string.IsNullOrEmpty(JavaHome) || string.IsNullOrEmpty(Simulator))
        {
            Assert.Inconclusive("Set SWING_RECORDER_JAVA_HOME and SWING_RECORDER_SIMULATOR to run this test.");
        }
    }

    // Returns a control and everything inside it.
    private static IEnumerable<SwingNodeModel> GetNodes(SwingNodeModel node)
    {
        return (node.Children ?? []).SelectMany(GetNodes).Prepend(node);
    }

    // Does one action on a control, which it finds by the name that the developer gave it.
    private static async Task InvokeAsync(ISwingApplication user, InvokeOptions options)
    {
        // Read the controls that are on the screen now, because an action can replace them with others.
        var windows = await user.Agent.InvokeAsync<SwingNodeModel[]>(
            SwingAgentMethods.GetTree,
            parameters: null,
            Timeout,
            CancellationToken.None
        );
        var control = windows.SelectMany(GetNodes).First(i => i.Name == options.Name);
        var parameters = new Dictionary<string, object>
        {
            ["ref"] = control.Reference
        };

        // Only typing has a text.
        if (options.Text is not null)
        {
            parameters["text"] = options.Text;
        }

        // The answer arrives after the action, so the steps are recorded in this order.
        await user.Agent.InvokeAsync<object>(
            options.Method,
            parameters,
            Timeout,
            CancellationToken.None
        );
    }

    // Creates a client of the hub on the free port that the recorder chose.
    private static HubConnection NewConnection(WebApplication application)
    {
        return new HubConnectionBuilder()
            .WithUrl($"{application.Urls.Single()}/hub/v4/g4/peek")
            .Build();
    }

    // Creates the parameters that start the simulator beside the screen, where it disturbs nobody.
    private static object NewParameters(string screen)
    {
        var javaName = OperatingSystem.IsWindows()
            ? "java.exe"
            : "java";
        var options = new SwingOptionsModel
        {
            App = Simulator,
            Arguments =
            [
                "--screen",
                screen,
                "--offscreen",
                "--exit-after",
                "120"
            ],
            JavaPath = Path.Combine(JavaHome, "bin", javaName)
        };
        var capabilities = new Dictionary<string, object>
        {
            [SwingOptionsModel.CapabilityName] = options
        };

        return new
        {
            capabilities = new { alwaysMatch = capabilities },
            driver = "SwingDriver"
        };
    }

    // Starts the parts of the recorder on a free port of this computer.
    private static async Task<WebApplication> StartHostAsync(CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateBuilder();

        // The settings file of the recorder lies next to the tests, and its port can be in use.
        builder.Configuration["Kestrel:Endpoints:Http:Url"] = "http://127.0.0.1:0";
        builder.Services.AddSignalR();
        builder.Services.AddSingleton(new SwingAgentSettings { AttachRuntime = JavaHome });
        builder.Services.AddSingleton(new SwingDriverSettings());
        builder.Services.AddSingleton<ISwingApplicationHost, SwingApplicationHost>();
        builder.Services.AddSingleton<SessionsRepository>();
        builder.Services.AddSingleton<ISwingEventBroadcaster, SwingEventBroadcaster>();
        builder.Services.AddSingleton<ISwingRecorderRepository, SwingRecorderRepository>();
        var application = builder.Build();
        application.MapHub<SwingRecorderHub>("/hub/v4/g4/peek");
        await application.StartAsync(cancellationToken);

        return application;
    }

    // Waits for messages that are still on their way to the client.
    private static async Task WaitForAsync(Func<bool> condition)
    {
        var end = DateTime.UtcNow + Timeout;

        while (!condition() && DateTime.UtcNow < end)
        {
            await Task.Delay(millisecondsDelay: 25);
        }
    }

    // Names one action on one control.
    private sealed class InvokeOptions
    {
        // The method of the agent that does the action.
        internal string Method { get; init; }

        // The name that the developer gave the control.
        internal string Name { get; init; }

        // The text to type, or null for an action without one.
        internal string Text { get; init; }
    }
}
