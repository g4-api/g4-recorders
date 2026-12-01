using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;

using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Uia.Domain.UnitTests
{
    [TestClass]
    [TestCategory(nameof(RecorderInputRepository))]
    [TestCategory("UnitTest")]
    [OSCondition(OperatingSystems.Windows)]
    public sealed class RecorderInputRepositoryTests
    {
        /// <summary>
        /// Gets or sets the runner context whose cancellation token bounds the repository calls.
        /// </summary>
        public TestContext TestContext { get; set; }

        [TestMethod(DisplayName = "Verify that the input tools are served unless the settings switch them off")]
        #region *** Data Set ***
        [DataRow(null, true)]
        [DataRow("false", true)]
        [DataRow("true", false)]
        #endregion
        public void EnabledFollowsSettingTest(string disabledValue, bool expected)
        {
            // Arrange: build the repository over settings that omit the switch or set it explicitly.
            using var subject = NewSubject(device: new FakeDevice(), queue: new FakeQueue(), disabledValue);

            // Act: read whether the input tools are served.
            var actual = subject.Enabled;

            // Assert: only an explicit "true" switches the tools off; an absent switch leaves them on.
            Assert.AreEqual(expected, actual);
        }

        [TestMethod(DisplayName = "Verify that a click applies the default button and count and reports the settled point")]
        public async Task InvokePointerClickDefaultsTestAsync()
        {
            // Arrange: send a click that names neither a button nor a count, as a minimal call does.
            var device = new FakeDevice();
            using var subject = NewSubject(device, queue: new FakeQueue(), disabledValue: null);
            var click = new RecorderPointerClickModel { X = 40, Y = 50 };

            // Act: perform the click.
            var result = await subject.InvokePointerClickAsync(click, TestContext.CancellationToken);

            // Assert: the device received the point with the primary button and a single press.
            Assert.AreEqual("click 40,50 left 1", device.Calls[0]);

            // Assert: the outcome names the action, carries where the pointer settled, and reports the drain.
            Assert.AreEqual(RecorderInputActions.PointerClick, result.Action);
            Assert.AreEqual(40, result.Point.XPos);
            Assert.AreEqual(50, result.Point.YPos);
            Assert.IsTrue(result.Flushed);
        }

        [TestMethod(DisplayName = "Verify that every action waits for the recorder's capture queue after the input")]
        public async Task ActionsWaitForCaptureQueueTestAsync()
        {
            // Arrange: record the order of device calls and queue waits in one shared log.
            var log = new List<string>();
            var device = new FakeDevice { Log = log };
            var queue = new FakeQueue { Log = log, IsDrained = false };
            using var subject = NewSubject(device, queue, disabledValue: null);

            // Act: press a chord and type a text.
            var keysResult = await subject.SendKeyboardKeysAsync(keys: ["Ctrl", "A"], TestContext.CancellationToken);
            var textResult = await subject.SendKeyboardTextAsync(text: "abc", TestContext.CancellationToken);

            // Assert: each input is followed by its own wait, so events are handled before the call returns.
            string[] expectedLog = ["keys Ctrl+A", "drain", "text abc", "drain"];
            Assert.AreSequenceEqual(expectedLog, log.ToArray());

            // Assert: a queue that did not drain is reported, and keyboard actions carry no point.
            Assert.IsFalse(keysResult.Flushed);
            Assert.IsNull(keysResult.Point);
            Assert.AreEqual(RecorderInputActions.KeyboardText, textResult.Action);
        }

        [TestMethod(DisplayName = "Verify that switched-off input tools refuse every action before touching the device")]
        public async Task ActionsRefusedWhenDisabledTestAsync()
        {
            // Arrange: switch the input tools off explicitly.
            var device = new FakeDevice();
            using var subject = NewSubject(device, queue: new FakeQueue(), disabledValue: "true");
            var point = new RecorderPointModel { XPos = 1, YPos = 2 };

            // Act and Assert: the refusal names the setting, so an operator knows what to change.
            var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => subject.InvokePointerScrollAsync(point, notches: 3, TestContext.CancellationToken));
            Assert.Contains(RecorderInputRepository.DisabledSetting, exception.Message);

            // Assert: nothing was injected.
            Assert.IsEmpty(device.Calls);
        }

        [TestMethod(DisplayName = "Verify that a device failure surfaces unchanged and the next action still runs")]
        public async Task DeviceFailureReleasesGateTestAsync()
        {
            // Arrange: fail the first drag the way a device rejects a bad argument.
            var device = new FakeDevice { Failure = new ArgumentException("bad drag") };
            using var subject = NewSubject(device, queue: new FakeQueue(), disabledValue: null);
            var from = new RecorderPointModel { XPos = 1, YPos = 2 };
            var to = new RecorderPointModel { XPos = 3, YPos = 4 };

            // Act and Assert: the caller sees the device's own failure.
            await Assert.ThrowsExactlyAsync<ArgumentException>(
                () => subject.InvokePointerDragAsync(from, to, TestContext.CancellationToken));

            // Act: clear the failure and run another action.
            device.Failure = null;
            var result = await subject.InvokePointerDragAsync(from, to, TestContext.CancellationToken);

            // Assert: the failed action did not keep the gate, so the second one completed.
            Assert.AreEqual(RecorderInputActions.PointerDrag, result.Action);
            Assert.AreEqual("drag 1,2 3,4", device.Calls[^1]);
        }

        // Builds the repository over fakes and settings that hold only the off switch, when a value is given.
        private static RecorderInputRepository NewSubject(FakeDevice device, FakeQueue queue, string disabledValue)
        {
            var values = new Dictionary<string, string>();
            if (disabledValue != null)
            {
                values[RecorderInputRepository.DisabledSetting] = disabledValue;
            }

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(values)
                .Build();

            return new RecorderInputRepository(device, queue, configuration);
        }

        // Stands in for the platform input device: it records each call as text and injects nothing.
        private sealed class FakeDevice : IRecorderInputDevice
        {
            // Gets the calls received, in order.
            public List<string> Calls { get; } = [];

            // Gets or sets the failure every call throws; null performs the call.
            public Exception Failure { get; set; }

            // Gets or sets a log shared with the queue fake, so a test can assert the order across both.
            public List<string> Log { get; set; }

            public RecorderPointModel InvokeClick(RecorderPointModel point, string button, int count)
            {
                AddCall($"click {point.XPos},{point.YPos} {button} {count}");

                return point;
            }

            public RecorderPointModel InvokeDrag(RecorderPointModel from, RecorderPointModel to)
            {
                AddCall($"drag {from.XPos},{from.YPos} {to.XPos},{to.YPos}");

                return to;
            }

            public RecorderPointModel InvokeScroll(RecorderPointModel point, int notches)
            {
                AddCall($"scroll {point.XPos},{point.YPos} {notches}");

                return point;
            }

            public void SendKeys(IReadOnlyList<string> keys)
            {
                AddCall($"keys {string.Join('+', keys)}");
            }

            public void SendText(string text)
            {
                AddCall($"text {text}");
            }

            // Fails when a failure is configured; otherwise records the call in both logs.
            private void AddCall(string call)
            {
                if (Failure != null)
                {
                    throw Failure;
                }

                Calls.Add(call);
                Log?.Add(call);
            }
        }

        // Stands in for the recorder's capture queue: it answers at once with a configured outcome.
        private sealed class FakeQueue : IRecorderCaptureQueue
        {
            // Gets or sets the outcome every wait reports.
            public bool IsDrained { get; set; } = true;

            // Gets or sets a log shared with the device fake.
            public List<string> Log { get; set; }

            public Task<bool> WaitForDrainAsync(TimeSpan timeout, CancellationToken cancellationToken)
            {
                Log?.Add("drain");

                return Task.FromResult(IsDrained);
            }
        }
    }
}
