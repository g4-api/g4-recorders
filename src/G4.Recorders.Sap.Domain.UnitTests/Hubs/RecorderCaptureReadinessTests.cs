using G4.Recorders.Sap.Domain.Hubs;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace G4.Recorders.Sap.Domain.UnitTests.Hubs
{
    [TestClass]
    [TestCategory("RecorderCaptureReadiness")]
    [TestCategory("UnitTest")]
    public sealed class RecorderCaptureReadinessTests
    {
        // Bounds a wait that the test expects to complete, so a lost signal fails the test instead of hanging it.
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Gets or sets the runner context whose cancellation token bounds the waits.
        /// </summary>
        public TestContext TestContext { get; set; }

        [TestMethod(DisplayName = "Verify a wait returns false at once when no capture service runs its passes.")]
        public async Task WaitWithoutServiceTestAsync()
        {
            // Arrange: a state no service has marked as served.
            var subject = new RecorderCaptureReadiness();
            var clock = Stopwatch.StartNew();

            // Act: wait for a pass that nobody will run.
            var isReady = await subject.WaitForPassAsync(timeout: Deadline, TestContext.CancellationToken);

            // Assert: the caller continues without waiting for the timeout.
            Assert.IsFalse(condition: isReady);
            Assert.IsLessThan(upperBound: 1000L, value: clock.ElapsedMilliseconds);
        }

        [TestMethod(DisplayName = "Verify a wait completes with the pass that began after it, and not with a " +
            "pass that began before it.")]
        public async Task WaitCompletesWithFollowingPassTestAsync()
        {
            // Arrange: a served state, and a pass that begins before any client asks.
            var subject = new RecorderCaptureReadiness();
            subject.SetServed(isServed: true);
            var earlierPass = subject.GetWaiters();

            // Act: a client asks while the earlier pass runs; that pass finishes, then the next one begins and finishes.
            var wait = subject.WaitForPassAsync(timeout: Deadline, TestContext.CancellationToken);
            RecorderCaptureReadiness.SetCompleted(waiters: earlierPass);
            var isCompletedByEarlierPass = wait.IsCompleted;
            var followingPass = subject.GetWaiters();
            RecorderCaptureReadiness.SetCompleted(waiters: followingPass);
            var isReady = await wait;

            // Assert: only the pass that began after the request completed it.
            Assert.IsEmpty(collection: earlierPass);
            Assert.IsFalse(condition: isCompletedByEarlierPass);
            Assert.HasCount(expected: 1, collection: followingPass);
            Assert.IsTrue(condition: isReady);
        }

        [TestMethod(DisplayName = "Verify a request wakes the service ahead of its interval, and one pass serves " +
            "every request that arrived before it.")]
        public async Task RequestWakesServiceTestAsync()
        {
            // Arrange: a served state whose service waits a long interval between passes.
            var subject = new RecorderCaptureReadiness();
            subject.SetServed(isServed: true);
            var clock = Stopwatch.StartNew();
            var idle = subject.WaitForRequestAsync(interval: TimeSpan.FromMinutes(1), TestContext.CancellationToken);

            // Act: two clients ask; the service wakes, runs one pass, and waits again.
            var first = subject.WaitForPassAsync(timeout: Deadline, TestContext.CancellationToken);
            var second = subject.WaitForPassAsync(timeout: Deadline, TestContext.CancellationToken);
            await idle.WaitAsync(timeout: Deadline, TestContext.CancellationToken);
            var pass = subject.GetWaiters();
            RecorderCaptureReadiness.SetCompleted(waiters: pass);
            var results = await Task.WhenAll(first, second);

            // Assert: the service woke long before its interval and the single pass completed both clients.
            Assert.IsLessThan(upperBound: 5000L, value: clock.ElapsedMilliseconds);
            Assert.HasCount(expected: 2, collection: pass);
            Assert.IsTrue(condition: results[0] && results[1]);
        }

        [TestMethod(DisplayName = "Verify a waiting client is released with false when the pass does not finish in " +
            "time, and when the service stops.")]
        public async Task WaitReleasedTestAsync()
        {
            // Arrange: a served state whose passes never run.
            var subject = new RecorderCaptureReadiness();
            subject.SetServed(isServed: true);

            // Act: one client times out; another is still waiting when the service stops.
            var isReadyAfterTimeout = await subject.WaitForPassAsync(
                timeout: TimeSpan.FromMilliseconds(100),
                TestContext.CancellationToken);
            var pending = subject.WaitForPassAsync(timeout: Deadline, TestContext.CancellationToken);
            subject.SetServed(isServed: false);
            var isReadyAfterStop = await pending;

            // Assert: both callers continue, and neither reads the capture as ready.
            Assert.IsFalse(condition: isReadyAfterTimeout);
            Assert.IsFalse(condition: isReadyAfterStop);
        }
    }
}
