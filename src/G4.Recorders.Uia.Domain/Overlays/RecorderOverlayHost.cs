using Microsoft.Extensions.Logging;

using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Common.Domain.Overlays;
using G4.Recorders.Uia.Domain.Models;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Runs the recorder overlay windows on one dedicated UI thread and connects them to the capture service.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The capture service publishes hover and focus targets and input notifications from its worker and hook threads.
    /// Those calls only write in-memory fields; a timer on the overlay thread reads them every
    /// <see cref="TickMilliseconds"/> milliseconds and moves the frame, shows or hides the chip, and keeps the
    /// builder's target frozen. The thread starts with the first hover target, so a recorder that never gets a client
    /// never creates a window.
    /// </para>
    /// <para>
    /// The overlay thread is per-monitor DPI aware, so window positions are physical pixels like the snapshots. The
    /// chip and the builder publish their bounds for the hook filter, and the builder publishes its window handle, so
    /// the recorder never records its own windows. When the last client disconnects, every window hides and the
    /// builder returns focus to the window that had it.
    /// </para>
    /// </remarks>
    public sealed class RecorderOverlayHost : IRecorderOverlay
    {
        #region *** Constants    ***
        // Holds the pixels added around the element and the chip when testing whether the pointer still rests on them.
        private const int PointerTolerancePixels = 4;

        // Holds the overlay refresh interval; short enough for the frame to follow the pointer without visible lag.
        private const int TickMilliseconds = 50;
        #endregion

        #region *** Fields       ***
        // Holds the frame of the element the builder was opened on, in physical pixels, which the builder is placed
        // against.
        private Rectangle _builderFrame;

        // Holds the builder window handle while it is shown, read by the keyboard hook; zero otherwise.
        private long _builderHandle;

        // Holds the place the overlay last gave the builder; a different location means the user moved it.
        private Point _builderPlacedLocation;

        // Holds the work area of the monitor that shows the element the builder was opened on.
        private Rectangle _builderWorkArea;

        // Holds the monotonic time at which the focus target last changed to another element, for the Both mode.
        private long _focusChangedMilliseconds;

        // Holds the latest focus target published by the capture worker, or null.
        private OverlayTarget _focusTarget;

        // Holds the monotonic time at which the hover target last changed to another element, for the Both mode.
        private long _hoverChangedMilliseconds;

        // Holds the latest hover target published by the capture worker, or null.
        private OverlayTarget _hoverTarget;

        // Indicates whether a client is connected; the overlay hides everything while it is zero.
        private int _isActive;

        // Indicates that input arrived since the last tick, which hides the chip.
        private int _isInputPending;

        // Holds the monotonic time of the last captured input, written by the hooks.
        private long _lastInputMilliseconds;

        // Reports overlay failures, which never stop the recorder.
        private readonly ILogger<RecorderOverlayHost> _logger;

        // Holds the bounds of the chip and the builder while shown, read by the hooks; replaced as a whole.
        private Rectangle[] _ownBounds = [];

        // Provides the overlay settings in effect.
        private readonly RecorderOverlaySettingsProvider _settingsProvider;

        // Serializes the one-time thread start.
        private readonly object _startLock = new();

        // Holds the overlay UI thread once it started.
        private Thread _thread;

        // Holds the capture-exclusion setting applied to the windows, or null before the first application. This field
        // and every field below belong to the overlay UI thread and are never touched by other threads.
        private bool? _appliedExclusion;

        // Holds the assertion builder window.
        private AssertionBuilderForm _builder;

        // Holds the chip window.
        private OverlayChipForm _chip;

        // Holds the chip bounds while the chip is shown.
        private Rectangle _chipBounds;

        // Holds the frame window.
        private OverlayFrameForm _frame;

        // Holds the target the chip or the builder was opened on; the frame stays on it while either is shown.
        private OverlayTarget _frozenTarget;

        // Indicates whether the builder is shown.
        private bool _isBuilderShown;

        // Indicates whether the chip is shown.
        private bool _isChipShown;

        // Holds the window that had focus before the builder opened, restored when it closes.
        private IntPtr _previousForeground;

        // Holds the refresh timer of the overlay thread.
        private System.Windows.Forms.Timer _timer;

        // Decides when the chip may appear.
        private readonly AssertionChipTracker _tracker = new();

        /// <inheritdoc />
        public event EventHandler<RecorderStepEventArgs> StepAdded;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="RecorderOverlayHost"/> class. No window or thread is created
        /// until the first hover target arrives.
        /// </summary>
        /// <param name="settingsProvider">The provider of the overlay settings in effect.</param>
        /// <param name="logger">The logger that reports overlay failures.</param>
        public RecorderOverlayHost(RecorderOverlaySettingsProvider settingsProvider, ILogger<RecorderOverlayHost> logger)
        {
            _settingsProvider = settingsProvider ?? throw new ArgumentNullException(nameof(settingsProvider));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public void AddInput()
        {
            // Record the time and flag the input for the next tick; the hook returns at once.
            Interlocked.Exchange(ref _lastInputMilliseconds, Environment.TickCount64);
            Volatile.Write(ref _isInputPending, 1);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            // Stop the overlay thread when it runs; its loop disposes the windows on the way out.
            var frame = _frame;
            if (_thread == null || frame == null || frame.IsDisposed)
            {
                return;
            }

            try
            {
                frame.BeginInvoke(new Action(Application.ExitThread));
                _thread.Join(millisecondsTimeout: 2000);
            }
            catch (InvalidOperationException exception)
            {
                // The window handle is already gone, so the thread has nothing left to close.
                _logger.LogDebug(exception, "The recorder overlay was already closed.");
            }
        }

        /// <inheritdoc />
        public void Reset()
        {
            // Mark the overlay inactive and forget both targets; the next tick hides every window.
            Volatile.Write(ref _isActive, 0);
            Volatile.Write(ref _hoverTarget, null);
            Volatile.Write(ref _focusTarget, null);
        }

        /// <inheritdoc />
        public void SetFocusTarget(UiaChainModel chain)
        {
            // Ignore chains without usable bounds and focus inside the recorder's own windows.
            var target = OverlayTarget.New(chain);
            if (target == null || target.ProcessId == Environment.ProcessId)
            {
                return;
            }

            // Stamp a change to another element, so the Both mode knows which target moved last.
            var previous = Volatile.Read(ref _focusTarget);
            if (previous?.Key != target.Key)
            {
                Interlocked.Exchange(ref _focusChangedMilliseconds, Environment.TickCount64);
            }

            Volatile.Write(ref _focusTarget, target);
        }

        /// <inheritdoc />
        public void SetHoverTarget(UiaChainModel chain)
        {
            // Ignore chains without usable trigger bounds, because there is nothing to frame.
            var target = OverlayTarget.New(chain);
            if (target == null)
            {
                return;
            }

            // Stamp a change to another element, so the Both mode knows which target moved last.
            var previous = Volatile.Read(ref _hoverTarget);
            if (previous?.Key != target.Key)
            {
                Interlocked.Exchange(ref _hoverChangedMilliseconds, Environment.TickCount64);
            }

            // Publish the target, mark the overlay active, and start the overlay thread on first use.
            Volatile.Write(ref _hoverTarget, target);
            Volatile.Write(ref _isActive, 1);
            StartThread();
        }

        /// <inheritdoc />
        public bool TestOwnForeground()
        {
            // Compare the foreground window with the builder handle; zero means the builder is closed.
            var handle = new IntPtr(Interlocked.Read(ref _builderHandle));
            return handle != IntPtr.Zero && OverlayNativeMethods.GetForegroundWindow() == handle;
        }

        /// <inheritdoc />
        public bool TestOwnPoint(int x, int y)
        {
            // Read the published bounds once; the overlay thread replaces the array as a whole.
            var bounds = Volatile.Read(ref _ownBounds);
            var point = new Point(x, y);
            return bounds.Any(item => item.Contains(point));
        }

        // Raises the assertion or the wait for the frozen target with the time the user pressed Add. The builder mode is
        // the event type, and each type has its own configured event name.
        private void AddBuilderStep(object sender, AssertionBuilderEventArgs e)
        {
            // Ignore an answer that arrives after the builder lost its element.
            var target = _frozenTarget;
            if (target == null)
            {
                return;
            }

            // Name the event after the mode's settings, so a client maps assertions and waits by its own names.
            var settings = _settingsProvider.Current;
            var isWait = e.Mode == OverlayBuilderModes.Wait;
            var eventName = isWait ? settings.Waits.EventName : settings.Assertions.EventName;

            // Hand the step to the capture service, which queues it behind the input already captured.
            var stepEvent = NewStepEvent(chain: target.Chain, type: e.Mode, eventName, value: e.Value);
            StepAdded?.Invoke(this, new RecorderStepEventArgs(stepEvent));
        }

        // Closes the builder session: restores focus, unfreezes the frame, and keeps the chip away from the element
        // until the pointer leaves it.
        private void CloseBuilder(object sender, EventArgs e)
        {
            // Stop treating the builder as an own window before focus returns to the application.
            _isBuilderShown = false;
            Interlocked.Exchange(ref _builderHandle, 0);
            PublishOwnBounds();

            // Return focus to the window the user worked in before the builder opened.
            if (_previousForeground != IntPtr.Zero)
            {
                OverlayNativeMethods.SetForegroundWindow(_previousForeground);
                _previousForeground = IntPtr.Zero;
            }

            // Release the element and hold the chip away from it until the pointer leaves.
            _frozenTarget = null;
            _tracker.Suppress();
        }

        // Hides every window, closing the builder first so it returns focus, and forgets the current target.
        private void HideAll(long nowMilliseconds)
        {
            // Close the builder through its normal path, which restores focus and releases the element.
            if (_isBuilderShown)
            {
                _builder.Hide();
            }

            if (_isChipShown)
            {
                HideChip();
            }

            // Hide the frame and forget the target, so the next session starts counting from zero.
            _frozenTarget = null;
            _frame.Hide();
            _tracker.Update(targetKey: null, timestampMilliseconds: nowMilliseconds);
        }

        // Hides the chip and stops guarding its bounds; the frozen target stays when the builder opens from the chip.
        private void HideChip()
        {
            _chip.Hide();
            _isChipShown = false;
            PublishOwnBounds();
        }

        // Runs the overlay UI thread: creates the windows, starts the refresh timer, and pumps messages until disposal.
        private void InvokeOverlayThread(ManualResetEventSlim ready)
        {
            try
            {
                // Work in physical pixels on this thread, like the snapshots, independent of the process mode.
                OverlayNativeMethods.SetThreadDpiAwarenessContext(OverlayNativeMethods.PerMonitorAwareV2);

                // Create the windows and their handles up front, so the first tick and the hooks can use them.
                _frame = new OverlayFrameForm();
                _chip = new OverlayChipForm();
                _builder = new AssertionBuilderForm();
                _ = _frame.Handle;
                _ = _chip.Handle;
                _ = _builder.Handle;

                // Wire the chip and the builder to the overlay flow.
                _chip.Pressed += OpenBuilder;
                _builder.Added += AddBuilderStep;
                _builder.Dismissed += CloseBuilder;
                _builder.ValueRequested += ReadElementValue;
                _builder.Move += (_, _) => PublishOwnBounds();
                _builder.SizeChanged += (_, _) => UpdateBuilderBounds();

                // Start the refresh loop, release the starter, and pump messages until the thread exits.
                _timer = new System.Windows.Forms.Timer { Interval = TickMilliseconds };
                _timer.Tick += (_, _) => UpdateOverlay();
                _timer.Start();
                ready.Set();
                Application.Run();
            }
            catch (Exception exception)
            {
                // Keep the recorder running without overlays when the window system refuses them.
                _logger.LogError(exception, "The recorder overlay stopped; recording continues without it.");
            }
            finally
            {
                // Release the starter in every case, then the timer and the windows with the thread.
                ready.Set();
                _timer?.Dispose();
                _builder?.Dispose();
                _chip?.Dispose();
                _frame?.Dispose();
            }
        }

        // Opens the builder on the chip's target in the mode of the clicked part: remembers the focused window, fills
        // the builder, places it outside the element, and gives it focus.
        private void OpenBuilder(object sender, OverlayChipPressedEventArgs e)
        {
            // Read the element the chip belongs to; without one there is nothing to assert or wait for.
            var target = _frozenTarget;
            var settings = _settingsProvider.Current;
            if (target == null)
            {
                return;
            }

            // Remember the window to give focus back to, and swap the chip for the builder on the same target.
            _previousForeground = OverlayNativeMethods.GetForegroundWindow();
            HideChip();
            _isBuilderShown = true;

            // Fill the builder for this element in the clicked mode; the password flag decides whether any value is
            // ever read.
            var element = UiaElementPropertyReader.GetTriggerElement(target.Chain);
            _builder.Reset(new AssertionBuilderForm.ResetOptions
            {
                IsPassword = UiaElementPropertyReader.TestPassword(element),
                Mode = e.Mode,
                Settings = settings,
                TargetText = NewTargetText(target)
            });
            _builder.PerformLayout();

            // Place the builder against the frame on the element's monitor, then show it and take focus. The frame
            // and the work area are kept, so the builder can be placed again when its height changes.
            _builderFrame = OverlayPlacement.NewFrameBounds(target.Bounds, settings.Frame.Thickness);
            _builderWorkArea = Screen.FromRectangle(target.Bounds).WorkingArea;
            SetBuilderLocation();
            _builder.Show();
            _builder.Activate();
            OverlayNativeMethods.SetForegroundWindow(_builder.Handle);

            // Publish the builder as an own window, so its clicks and keys are never recorded.
            Interlocked.Exchange(ref _builderHandle, _builder.Handle.ToInt64());
            PublishOwnBounds();
        }

        // Places the builder against the frame of its element and remembers the place, so a later move by the user
        // can be told apart from this one.
        private void SetBuilderLocation()
        {
            var bounds = OverlayPlacement.NewAnchoredBounds(_builderFrame, _builder.Size, _builderWorkArea);
            _builderPlacedLocation = bounds.Location;
            _builder.Location = bounds.Location;
        }

        // Follows a change of the builder height, which happens when the mode or the condition shows or hides a row.
        // A builder the user has not moved is placed against its element again, so it never grows over the element; a
        // moved builder stays where the user put it. The new bounds are published either way, so clicks on the grown
        // part are not recorded.
        private void UpdateBuilderBounds()
        {
            var isAnchored = _isBuilderShown && _builder.Visible && _builder.Location == _builderPlacedLocation;
            if (isAnchored)
            {
                SetBuilderLocation();
            }

            PublishOwnBounds();
        }

        // Publishes the bounds of the shown chip and builder for the hooks, replacing the array as a whole.
        private void PublishOwnBounds()
        {
            // Collect the clickable own windows; the frame is click-through and never listed.
            Rectangle[] bounds = [];
            if (_isChipShown)
            {
                bounds = [.. bounds, _chipBounds];
            }

            if (_isBuilderShown)
            {
                bounds = [.. bounds, _builder.Bounds];
            }

            Volatile.Write(ref _ownBounds, bounds);
        }

        // Reads the requested live value off the UI thread and hands it back to the builder.
        private void ReadElementValue(object sender, AssertionValueRequestEventArgs e)
        {
            // Capture the element and the builder now, because the frozen target can change before the read ends.
            var element = UiaElementPropertyReader.GetTriggerElement(_frozenTarget?.Chain);
            var builder = _builder;

            // Read in the background, because a provider can block, and post the answer to the builder's thread.
            Task.Run(() =>
            {
                var value = UiaElementPropertyReader.Read(element, e.Source, e.Attribute);
                try
                {
                    builder.BeginInvoke(new Action(() => builder.SetActual(e.RequestNumber, value)));
                }
                catch (InvalidOperationException exception)
                {
                    // The builder closed with the recorder; the value is no longer needed.
                    _logger.LogDebug(exception, "Skipped a live value because the builder was closed.");
                }
            });
        }

        // Applies the capture-exclusion setting to every overlay window when it changes.
        private void SetCaptureExclusion(bool isExcluded)
        {
            // Skip the system calls while the setting is unchanged.
            if (_appliedExclusion == isExcluded)
            {
                return;
            }

            // Hide the windows from screenshots and recordings, or show them again, as configured.
            var affinity = isExcluded ? OverlayNativeMethods.WdaExcludeFromCapture : OverlayNativeMethods.WdaNone;
            foreach (var form in new Form[] { _frame, _chip, _builder })
            {
                OverlayNativeMethods.SetWindowDisplayAffinity(hWnd: form.Handle, dwAffinity: affinity);
            }

            _appliedExclusion = isExcluded;
        }

        // Shows the chip against the frame of a target, with one part per enabled mode, and freezes the frame on it.
        private void ShowChip(OverlayTarget target, RecorderOverlaySettingsModel settings)
        {
            // Offer the assert part and the wait part when each is enabled, in that order.
            string[] modes = [];
            if (settings.Assertions.Enabled)
            {
                modes = [.. modes, OverlayBuilderModes.Assertion];
            }

            if (settings.Waits.Enabled)
            {
                modes = [.. modes, OverlayBuilderModes.Wait];
            }

            // Size the chip for the element's monitor and place it at the frame corner, above or below.
            var frame = OverlayPlacement.NewFrameBounds(target.Bounds, settings.Frame.Thickness);
            var size = _chip.SetParts(point: frame.Location, modes, caption: NewTargetText(target));
            var workArea = Screen.FromRectangle(target.Bounds).WorkingArea;
            _chipBounds = OverlayPlacement.NewAnchoredBounds(frame, size, workArea);

            // Show it in the frame color and guard its bounds against recording.
            _chip.ShowChip(_chipBounds, color: ColorTranslator.FromHtml(settings.Frame.Color));
            _frozenTarget = target;
            _isChipShown = true;
            PublishOwnBounds();
        }

        // Shows the frame on a target when the frame is enabled, and hides it otherwise.
        private void ShowFrame(OverlayTarget target, RecorderOverlaySettingsModel settings)
        {
            // Hide the frame without a target or when the frame is switched off.
            if (target == null || !settings.Frame.Enabled)
            {
                _frame.Hide();
                return;
            }

            var color = ColorTranslator.FromHtml(settings.Frame.Color);
            _frame.ShowFrame(target.Bounds, settings.Frame.Thickness, color);
        }

        // Starts the overlay thread once, and waits until its windows exist so the first tick finds them.
        private void StartThread()
        {
            // Skip the lock on every hover update once the thread runs.
            if (Volatile.Read(ref _thread) != null)
            {
                return;
            }

            lock (_startLock)
            {
                if (_thread != null)
                {
                    return;
                }

                // Run the windows on their own single-threaded apartment, away from the hooks and the capture worker.
                using var ready = new ManualResetEventSlim(initialState: false);
                var thread = new Thread(() => InvokeOverlayThread(ready))
                {
                    IsBackground = true,
                    Name = "G4 Recorder Overlay"
                };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                ready.Wait(millisecondsTimeout: 5000);
                Volatile.Write(ref _thread, thread);
            }
        }

        // Tests whether the shown chip lost its element. In focus mode the chip follows focus: it goes when focus moves
        // to another element. In hover mode it goes when the pointer left both the element and the chip, or rests on
        // another element inside the chip's element, so a window chip never blocks its children; the frame line and
        // the chip keep it, because the pointer crosses them on its way to the chip.
        private bool TestChipReleased(OverlayTarget liveTarget, Point point, bool isFocusMode)
        {
            // Release a chip that has no element at all.
            var frozen = _frozenTarget;
            if (frozen == null)
            {
                return true;
            }

            if (isFocusMode)
            {
                return liveTarget == null || liveTarget.Key != frozen.Key;
            }

            // Measure the pointer against the frozen element, its frame line, and the chip.
            var isOverElement = OverlayPlacement.TestInside(frozen.Bounds, point, PointerTolerancePixels);
            var isOverChip = OverlayPlacement.TestInside(_chipBounds, point, PointerTolerancePixels);
            var isOnFrameLine = isOverElement && !OverlayPlacement.TestInside(frozen.Bounds, point, tolerance: 0);
            var isReplaced = liveTarget != null && liveTarget.Key != frozen.Key;

            // Release when the pointer left, or when another element inside took over away from the chip and the line.
            var isLeft = !isOverElement && !isOverChip;
            var isReplacedInside = isReplaced && !isOverChip && !isOnFrameLine;
            return isLeft || isReplacedInside;
        }

        // Tests whether the overlay follows focus now: always in Focused mode, and in Both mode when focus changed
        // after the pointer last moved to another element.
        private bool TestFocusMode(string targetMode)
        {
            // Follow focus unconditionally in Focused mode.
            if (targetMode == RecorderTargetModes.Focused)
            {
                return true;
            }

            // Follow the pointer in Hover mode, and in Both mode until a focus target exists.
            if (targetMode != RecorderTargetModes.Both || Volatile.Read(ref _focusTarget) == null)
            {
                return false;
            }

            // Follow whichever target changed last.
            return Interlocked.Read(ref _focusChangedMilliseconds) > Interlocked.Read(ref _hoverChangedMilliseconds);
        }

        // Refreshes the overlay once: follows the live target, hides what the pointer left, and offers the chip
        // after the configured wait. Runs on the overlay thread every tick; a failure is logged and the next tick
        // starts over.
        private void UpdateOverlay()
        {
            try
            {
                UpdateOverlay(settings: _settingsProvider.Current, nowMilliseconds: Environment.TickCount64);
            }
            catch (Exception exception)
            {
                _logger.LogDebug(exception, "Skipped one recorder overlay refresh.");
            }
        }

        // Refreshes the overlay with the given settings and time.
        private void UpdateOverlay(RecorderOverlaySettingsModel settings, long nowMilliseconds)
        {
            // Apply capture exclusion first, so no window is ever captured with the wrong setting.
            SetCaptureExclusion(settings.Frame.ExcludeFromCapture);

            // Hide everything while no client is connected.
            if (Volatile.Read(ref _isActive) == 0)
            {
                HideAll(nowMilliseconds);
                return;
            }

            // Feed input into the wait.
            _tracker.AddInput(Interlocked.Read(ref _lastInputMilliseconds));
            var isInputPending = Interlocked.Exchange(ref _isInputPending, 0) == 1;

            // Keep the frame on the builder's element while the builder is open.
            if (_isBuilderShown)
            {
                ShowFrame(_frozenTarget, settings);
                return;
            }

            // Hide the chip when the user clicked elsewhere or typed, and keep it away from that element.
            if (isInputPending && _isChipShown)
            {
                HideChip();
                _frozenTarget = null;
                _tracker.Suppress();
            }

            // Pick the live target for the configured mode, and stay on the chip's target while the chip is shown.
            var isFocusMode = TestFocusMode(settings.Target);
            var liveTarget = isFocusMode ? Volatile.Read(ref _focusTarget) : Volatile.Read(ref _hoverTarget);
            OverlayNativeMethods.GetPhysicalCursorPos(out var cursor);
            var point = new Point(cursor.X, cursor.Y);

            // Release the chip once its element is no longer the target, then follow the live target again.
            if (_isChipShown && TestChipReleased(liveTarget, point, isFocusMode))
            {
                HideChip();
                _frozenTarget = null;
            }

            // Frame the focused element wherever the pointer is, and the hovered element only while the pointer
            // rests on it or on its chip.
            var target = _isChipShown ? _frozenTarget : liveTarget;
            var isOverTarget = target != null && OverlayPlacement.TestInside(target.Bounds, point, PointerTolerancePixels);
            var isOverChip = _isChipShown && OverlayPlacement.TestInside(_chipBounds, point, PointerTolerancePixels);
            var isFramed = target != null && (isFocusMode || isOverTarget || isOverChip);
            if (!isFramed)
            {
                _frame.Hide();
                _tracker.Update(targetKey: null, timestampMilliseconds: nowMilliseconds);
                return;
            }

            // Frame the element and count the wait on it.
            ShowFrame(target, settings);
            _tracker.Update(target.Key, nowMilliseconds);

            // Offer the chip once the wait elapsed with no input and no button held, when it has a part to show.
            var wait = settings.Assertions.WaitMilliseconds;
            var isButtonDown = OverlayNativeMethods.TestMouseButtonDown();
            var isAnyPartEnabled = settings.Assertions.Enabled || settings.Waits.Enabled;
            var isChipOffered = !_isChipShown && isAnyPartEnabled;
            var isChipDue = isChipOffered && _tracker.TestDue(nowMilliseconds, wait, isButtonDown);
            if (isChipDue)
            {
                ShowChip(target, settings);
            }
        }

        // Creates the assertion or wait event for a chain: the mode as the type, the configured name, the time the user
        // pressed Add, and a copy of the chain without a pointer offset, because a step is not a click and must not
        // share the retained hover chain that click events change.
        private static UiaEventModel NewStepEvent(
            UiaChainModel chain,
            string type,
            string eventName,
            RecorderAssertionValueModel value)
        {
            // Copy the chain fields the contract documents, leaving the pointer offset out.
            var stepChain = new UiaChainModel
            {
                FallbackLocator = chain.FallbackLocator,
                Locator = chain.Locator,
                Path = chain.Path,
                Point = chain.Point,
                TopWindow = chain.TopWindow,
                Trigger = chain.Trigger
            };

            // Stamp the step with the time the user pressed Add, so it keeps its place among the captured input.
            return new UiaEventModel
            {
                Chain = stepChain,
                Event = eventName,
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                Type = type,
                Value = value
            };
        }

        // Describes the framed element for the builder title, for example: Button "Save".
        private static string NewTargetText(OverlayTarget target)
        {
            // Read the trigger node, which the root-first path flags or ends with.
            var path = target.Chain.Path;
            var trigger = path.FindLast(node => node != null && node.IsTriggerElement) ?? path[^1];

            // Name the control type and the element name, leaving out what the element does not have.
            var controlType = string.IsNullOrWhiteSpace(trigger?.ControlType) ? "Element" : trigger.ControlType;
            return string.IsNullOrWhiteSpace(trigger?.Name) ? controlType : $"{controlType} \"{trigger.Name}\"";
        }
        #endregion

        #region *** Nested Types ***
        // Holds one targeted element: its chain, a stable identity, and its bounds in physical pixels. Immutable, so
        // the capture worker can publish it to the overlay thread with a single reference write.
        private sealed class OverlayTarget
        {
            // Gets the element bounds in physical pixels.
            internal Rectangle Bounds { get; private init; }

            // Gets the chain of the element.
            internal UiaChainModel Chain { get; private init; }

            // Gets the element identity: the UIA runtime id when known, otherwise the locator and the bounds.
            internal string Key { get; private init; }

            // Gets the process that owns the element, which tells the recorder's own windows apart.
            internal int ProcessId { get; private init; }

            // Creates a target from a chain, or returns null when the trigger node has no usable bounds.
            internal static OverlayTarget New(UiaChainModel chain)
            {
                // Read the trigger node, which the root-first path flags or ends with.
                var path = chain?.Path;
                if (path == null || path.Count == 0)
                {
                    return null;
                }

                var trigger = path.FindLast(node => node != null && node.IsTriggerElement) ?? path[^1];
                var bounds = trigger?.Bounds;
                var isSized = bounds != null && bounds.Width > 0 && bounds.Height > 0;
                var isUsable = isSized && double.IsFinite(bounds.Left) && double.IsFinite(bounds.Top);
                if (!isUsable)
                {
                    return null;
                }

                // Identify the element by its runtime id, which survives a moved window, or by locator and bounds.
                var rectangle = new Rectangle(
                    x: (int)Math.Round(bounds.Left),
                    y: (int)Math.Round(bounds.Top),
                    width: (int)Math.Round(bounds.Width),
                    height: (int)Math.Round(bounds.Height));
                var key = trigger.RuntimeId?.Length > 0
                    ? string.Join('.', trigger.RuntimeId)
                    : $"{chain.Locator}|{rectangle}";

                return new OverlayTarget { Bounds = rectangle, Chain = chain, Key = key, ProcessId = trigger.ProcessId };
            }
        }
        #endregion
    }
}
