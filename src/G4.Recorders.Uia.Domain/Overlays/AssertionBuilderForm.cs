using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Uia.Domain.Overlays.Controls;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// The assertion builder: the small window that lets the user pick a condition, an operator and an expected value
    /// for the framed element, as an assertion or as a wait with a timeout.
    /// </summary>
    /// <remarks>
    /// The builder paints itself with the overlay palette from <see cref="OverlayTheme"/>: the G4 theme, or the system
    /// colors when Windows High Contrast is on, read again each time it opens. It is a borderless window with square
    /// corners, a soft shadow and its own title bar, which holds the switch between the assertion and the wait mode
    /// and the close button; dragging the title bar moves it, and with High Contrast on it draws a one-pixel border
    /// in the border color. The overlay opens the builder from a chip part, in that part's mode, gives it keyboard
    /// focus, and restores the previous foreground window when it closes. Both modes use the same assertion
    /// vocabulary, so switching keeps the condition and the expected value; the wait mode adds a timeout row
    /// prefilled from the wait settings. The condition and its operator share one row, and a live check line under
    /// the inputs says whether the step would pass against the element right now. <c>Add</c> or Enter sends the step
    /// and closes, <c>Add another</c> sends and stays open in the same mode, and Esc or the close box only close. The
    /// builder never reads the element itself: it raises
    /// <see cref="ValueRequested"/> and the overlay answers through <see cref="SetActual"/> from a background read, so a
    /// slow provider never freezes the window. Closing hides the window instead of destroying it, so one instance
    /// serves the whole recorder lifetime on the overlay UI thread.
    /// </remarks>
    internal sealed class AssertionBuilderForm : Form
    {
        #region *** Constants    ***
        // Holds the space between the window edges and the content in pixels at 100% scaling; the title starts at the
        // same distance from the left edge.
        private const int ContentPadding = 12;

        // Holds the gap between the condition and the operator on their shared row, in pixels at 100% scaling.
        private const int FieldGap = 8;

        // Holds the width of the condition and of the operator on their shared row, in pixels at 100% scaling.
        private const int HalfWidth = 146;

        // Holds the width of an input that takes a row alone: both halves and the gap between them.
        private const int InputWidth = (HalfWidth * 2) + FieldGap;

        // Holds the check line message while the live value is being read.
        private const string ReadingText = "Reading the current value...";

        // Holds the current value message for a password field, whose value is never read; short enough for one line
        // of the current value box.
        private const string PasswordText = "Password field: never read.";

        // Holds the margin of each button: a gap on the left only, so the last button ends at the right content edge.
        private static readonly Padding ButtonMargin = new(left: 6, top: 3, right: 0, bottom: 3);

        // Holds the margin of a field caption: a small gap above it, and none below, so it sits on its input.
        private static readonly Padding CaptionMargin = new(left: 0, top: 4, right: 0, bottom: 0);

        // Holds the margin of each input: no gap on the sides, so every input runs from one content edge to the other.
        private static readonly Padding InputMargin = new(left: 0, top: 2, right: 0, bottom: 2);

        // Holds the margin of the operator caption and list, which start after the gap that follows the condition.
        private static readonly Padding SecondColumnMargin = new(left: FieldGap, top: 2, right: 0, bottom: 2);
        #endregion

        #region *** Fields       ***
        // Holds the latest live value, sent as the actual value of the assertion.
        private string _actual;

        // Sends the assertion and closes the builder; the Enter key presses it.
        private readonly OverlayButton _addButton;

        // Sends the assertion and keeps the builder open for another one on the same element.
        private readonly OverlayButton _addAnotherButton;

        // Takes the element attribute for conditions that read an attribute.
        private readonly OverlayTextField _attributeBox;

        // Labels the attribute box; hidden together with it.
        private readonly Label _attributeLabel;

        // Shows whether the step would pass against the live value, and the value itself, on one line.
        private readonly OverlayCheckLine _checkLine;

        // Lists the configured conditions by label, in configuration order.
        private readonly OverlayComboBox _conditionBox;

        // Labels the condition list: Condition for an assertion and Wait until for a wait.
        private readonly Label _conditionLabel;

        // Takes the expected value, prefilled from the live value until the user edits it.
        private readonly OverlayTextField _expectedBox;

        // Labels the expected box; hidden together with it.
        private readonly Label _expectedLabel;

        // Names the keys that add and close, in muted text beside the buttons.
        private readonly Label _hintLabel;

        // Indicates whether the user typed in the expected box, which stops further prefills.
        private bool _isExpectedEdited;

        // Indicates whether the element is a password field, which never gets a prefill or an actual value.
        private bool _isPassword;

        // Indicates whether the expected box is being filled by the builder rather than by the user.
        private bool _isPrefilling;

        // Lays the rows out; kept so the condition list can take its row alone when the condition has no operator.
        private readonly TableLayoutPanel _layout;

        // Holds the mode of this builder session, one of the OverlayBuilderModes values; the switch changes it.
        private string _mode = OverlayBuilderModes.Assertion;

        // Switches the session between the assertion and the wait mode, in the title bar.
        private readonly OverlayModeSwitch _modeSwitch;

        // Lists the operators the selected condition accepts.
        private readonly OverlayComboBox _operatorBox;

        // Labels the operator box; hidden together with it.
        private readonly Label _operatorLabel;

        // Holds the palette the builder was last painted with; the G4 palette until the first session.
        private OverlayPalette _palette = OverlayTheme.G4;

        // Counts value requests, so a late answer for an earlier condition is ignored.
        private int _requestNumber;

        // Holds the assertion settings the builder was opened with.
        private RecorderAssertionSettingsModel _settings;

        // Names the framed element, so the user knows what is being asserted.
        private readonly Label _targetLabel;

        // Takes the wait timeout in milliseconds; its range starts at one, so it can never hold zero or less.
        private readonly OverlayNumberField _timeoutBox;

        // Labels the timeout box; shown together with it in the wait mode only.
        private readonly Label _timeoutLabel;

        // Holds the mode switch and the close button, and moves the window when the user drags it.
        private readonly OverlayTitleBar _titleBar;

        // Shows the whole current value when the pointer rests on the check line, which cuts a long value.
        private readonly ToolTip _toolTip;

        /// <summary>
        /// Occurs when the user adds an assertion or a wait with <c>Add</c> or <c>Add another</c>.
        /// </summary>
        internal event EventHandler<AssertionBuilderEventArgs> Added;

        /// <summary>
        /// Occurs when the builder closes for any reason.
        /// </summary>
        internal event EventHandler Dismissed;

        /// <summary>
        /// Occurs when the builder needs the live value for the selected condition or the typed attribute.
        /// </summary>
        internal event EventHandler<AssertionValueRequestEventArgs> ValueRequested;
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="AssertionBuilderForm"/> class with its controls laid out and the
        /// window hidden.
        /// </summary>
        public AssertionBuilderForm()
        {
            // Configure a small topmost borderless window that sizes itself to its content and scales with the monitor
            // DPI; the title bar below replaces the Windows one. The maximize box stays off, so a double click on the
            // title bar never maximizes the window.
            AutoScaleDimensions = new SizeF(width: 96f, height: 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = new Font(familyName: "Segoe UI", emSize: 9f);
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;

            // Create the title bar with the mode switch at its left; the close button hides the window.
            _titleBar = new OverlayTitleBar
            {
                Dock = DockStyle.Top,
                Padding = new Padding(left: ContentPadding, top: 0, right: 0, bottom: 0)
            };
            _modeSwitch = new OverlayModeSwitch();
            _titleBar.Controls.Add(_modeSwitch);
            _titleBar.Layout += (_, _) => SetSwitchLocation();
            Text = "Add assertion";

            // Create the element name: muted monospace text after a small accent mark, painted by the label itself.
            _targetLabel = new Label
            {
                AutoEllipsis = true,
                AutoSize = false,
                Font = new Font(familyName: "Consolas", emSize: 8.25f),
                Margin = new Padding(left: 0, top: 0, right: 0, bottom: 2),
                Padding = new Padding(left: 12, top: 0, right: 0, bottom: 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Width = InputWidth
            };
            _targetLabel.Paint += (_, e) => WriteTargetMark(graphics: e.Graphics);

            // Create the inputs; the condition and operator lists only accept configured values, and each input carries
            // its caption as its accessible name, because the themed inputs sit inside panels the labels cannot name.
            // Every caption sits above its input, and the condition and the operator share one row.
            _conditionLabel = NewFieldLabel(text: "Condition");
            _conditionBox = new OverlayComboBox
            {
                AccessibleName = "Condition",
                Margin = InputMargin,
                Width = HalfWidth
            };
            _operatorLabel = NewFieldLabel(text: "Operator");
            _operatorLabel.Margin = new Padding(left: FieldGap, top: 4, right: 0, bottom: 0);
            _operatorBox = new OverlayComboBox
            {
                AccessibleName = "Operator",
                Margin = SecondColumnMargin,
                Width = HalfWidth
            };
            _attributeLabel = NewFieldLabel(text: "Attribute");
            _attributeBox = new OverlayTextField { Margin = InputMargin, Width = InputWidth };
            _attributeBox.TextBox.AccessibleName = "Attribute";
            _expectedLabel = NewFieldLabel(text: "Expected");
            _expectedBox = new OverlayTextField { Margin = InputMargin, Width = InputWidth };
            _expectedBox.TextBox.AccessibleName = "Expected";
            _timeoutLabel = NewFieldLabel(text: "Timeout (ms)");
            _timeoutBox = new OverlayNumberField
            {
                Increment = 1000,
                Margin = InputMargin,
                Value = 10000,
                Width = InputWidth
            };
            _timeoutBox.TextBox.AccessibleName = "Timeout in milliseconds";

            // Create the live check line under the inputs, with the whole value as its tooltip.
            _checkLine = new OverlayCheckLine
            {
                Height = OverlayCheckLine.GetLineHeight(fontHeight: Font.Height),
                Margin = new Padding(left: 0, top: 6, right: 0, bottom: 2),
                Width = InputWidth
            };
            _toolTip = new ToolTip();

            // Create the footer: the keys that add and close on the left, then Add another and the primary Add, which
            // ends the row at the right content edge.
            _hintLabel = new Label
            {
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                Font = new Font(familyName: "Segoe UI", emSize: 8f),
                Margin = Padding.Empty,
                Text = "Enter add \u00B7 Esc close"
            };
            _addButton = new OverlayButton { IsPrimary = true, Margin = ButtonMargin, Text = "Add" };
            _addAnotherButton = new OverlayButton { Margin = ButtonMargin, Text = "Add another" };
            var buttons = new FlowLayoutPanel
            {
                Anchor = AnchorStyles.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Margin = Padding.Empty,
                WrapContents = false
            };
            buttons.Controls.AddRange([_addButton, _addAnotherButton]);
            var footer = new TableLayoutPanel
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                AutoSize = true,
                ColumnCount = 2,
                Margin = new Padding(left: 0, top: 6, right: 0, bottom: 0)
            };
            footer.ColumnStyles.Add(new ColumnStyle(sizeType: SizeType.Percent, width: 100f));
            footer.ColumnStyles.Add(new ColumnStyle(sizeType: SizeType.AutoSize));
            footer.Controls.Add(_hintLabel, column: 0, row: 0);
            footer.Controls.Add(buttons, column: 1, row: 0);

            // Lay the rows out inside the content padding: the element name, the condition beside its operator, the
            // attribute, the expected value and the wait timeout each under its caption, the live check, and the footer.
            _layout = new TableLayoutPanel
            {
                AutoSize = true,
                ColumnCount = 2,
                Dock = DockStyle.Fill,
                Padding = new Padding(
                    left: ContentPadding,
                    top: 10,
                    right: ContentPadding,
                    bottom: ContentPadding
                )
            };
            AddRow(control: _targetLabel, row: 0);
            _layout.Controls.Add(_conditionLabel, column: 0, row: 1);
            _layout.Controls.Add(_operatorLabel, column: 1, row: 1);
            _layout.Controls.Add(_conditionBox, column: 0, row: 2);
            _layout.Controls.Add(_operatorBox, column: 1, row: 2);
            AddRow(control: _attributeLabel, row: 3);
            AddRow(control: _attributeBox, row: 4);
            AddRow(control: _expectedLabel, row: 5);
            AddRow(control: _expectedBox, row: 6);
            AddRow(control: _timeoutLabel, row: 7);
            AddRow(control: _timeoutBox, row: 8);
            AddRow(control: _checkLine, row: 9);
            AddRow(control: footer, row: 10);

            // Add the content before the title bar, because WinForms docks the last added control first, which puts the
            // title bar at the top and the content below it.
            Controls.Add(_layout);
            Controls.Add(_titleBar);

            // Wire the keyboard default and the input events; Esc is handled by the window itself, because the builder
            // has no Cancel button to press.
            AcceptButton = _addButton;
            _addButton.Click += (_, _) => AddAssertion(isClosing: true);
            _addAnotherButton.Click += (_, _) => AddAssertion(isClosing: false);
            _titleBar.CloseClicked += (_, _) => Hide();
            _modeSwitch.ModeChanged += (_, _) => SetMode(mode: _modeSwitch.Mode);
            _conditionBox.SelectedIndexChanged += (_, _) => UpdateCondition();
            _operatorBox.SelectedIndexChanged += (_, _) => UpdateCheck();
            _attributeBox.TextBox.Leave += (_, _) => RequestValue();
            _attributeBox.TextBox.TextChanged += (_, _) => UpdateButtons();
            _expectedBox.TextBox.TextChanged += (_, _) => OnExpectedChanged();

            // Paint with the G4 palette until the first session reads the Windows setting.
            SetPalette(palette: OverlayTheme.G4);

            return;

            // Adds a control that takes its row alone, across both columns.
            void AddRow(Control control, int row)
            {
                _layout.Controls.Add(control, column: 0, row);
                _layout.SetColumnSpan(control, value: 2);
            }
        }
        #endregion

        #region *** Properties   ***
        /// <inheritdoc />
        protected override CreateParams CreateParams
        {
            get
            {
                // Give the borderless window the soft system shadow, which sets it apart from the application behind it
                // without a border.
                var parameters = base.CreateParams;
                parameters.ClassStyle |= OverlayNativeMethods.CsDropShadow;

                return parameters;
            }
        }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the value text of the check line: the live value itself, or a status message that says why there is
        /// none.
        /// </summary>
        /// <param name="actual">The live value, or null when the element does not expose it.</param>
        /// <param name="isPassword">Whether the element is a password field, whose value is never read.</param>
        /// <returns>The value, or the status message.</returns>
        internal static string NewActualText(string actual, bool isPassword)
        {
            // Explain the missing value of a password field, which is never read.
            if (isPassword)
            {
                return PasswordText;
            }

            // Show the value as it is, and name a missing or an empty value, which would otherwise show a blank box.
            if (actual == null)
            {
                return "No current value.";
            }

            return actual.Length == 0 ? "The current value is empty." : actual;
        }

        /// <summary>
        /// Gets the wording of a live check verdict in a builder mode.
        /// </summary>
        /// <param name="verdict">The verdict, one of the <see cref="OverlayStepCheck"/> values.</param>
        /// <param name="mode">The builder mode, one of the <see cref="OverlayBuilderModes"/> values.</param>
        /// <returns>
        /// The wording, or an empty text for a step that cannot be judged. A wait that does not hold yet reads as
        /// pending, because that is the usual state before a wait is over; an assertion that does not hold fails.
        /// </returns>
        internal static string NewVerdictText(string verdict, string mode)
        {
            var isWait = mode == OverlayBuilderModes.Wait;

            return verdict switch
            {
                OverlayStepCheck.Passes => isWait ? "Met now" : "Passes now",
                OverlayStepCheck.Fails => isWait ? "Not met yet" : "Fails now",
                OverlayStepCheck.Invalid => "Invalid pattern",
                _ => string.Empty
            };
        }

        /// <summary>
        /// Fills the builder for a new element in a mode and resets every input.
        /// </summary>
        /// <param name="options">The settings in effect, the mode, and the element to describe.</param>
        internal void Reset(ResetOptions options)
        {
            // Require the session inputs, because every row below is filled from them.
            ArgumentNullException.ThrowIfNull(argument: options);

            // Keep the vocabulary, the mode and the password flag for the rest of this builder session.
            _settings = options.Settings.Assertions;
            _isPassword = options.IsPassword;
            _targetLabel.Text = options.TargetText;

            // Read the palette again, so a High Contrast switch since the last session takes effect now, and give the
            // text fields the height of the drop-down lists, which Windows sizes for the current DPI.
            SetPalette(palette: OverlayTheme.GetPalette());
            _attributeBox.FieldHeight = _conditionBox.Height;
            _expectedBox.FieldHeight = _conditionBox.Height;
            _timeoutBox.FieldHeight = _conditionBox.Height;
            _targetLabel.Height = _conditionBox.Height;

            // Prefill the timeout with the suggested one, so the default wait needs no typing, then word the builder
            // for the mode of the clicked chip part; the switch can change it later.
            _timeoutBox.Value = options.Settings.Waits.TimeoutMilliseconds;
            _modeSwitch.Mode = options.Mode;
            SetMode(mode: options.Mode);

            // Reload the conditions in configuration order.
            _conditionBox.BeginUpdate();
            _conditionBox.Items.Clear();
            _conditionBox.Items.AddRange([.. _settings.Conditions.Select(condition => condition.Label)]);
            _conditionBox.EndUpdate();

            // Clear the inputs so nothing from the previous element leaks into this one, then select the first
            // condition, which loads its operators and reads its live value.
            _attributeBox.TextBox.Text = string.Empty;
            SetExpected(text: string.Empty);
            _isExpectedEdited = false;
            _conditionBox.SelectedIndex = _settings.Conditions.Length > 0 ? 0 : -1;

            // Start every session on the condition list, so the keyboard flow is the same for every element and the
            // focus never stays on a button from the previous session.
            ActiveControl = _conditionBox;
        }

        /// <summary>
        /// Applies the live value read for an earlier request.
        /// </summary>
        /// <param name="requestNumber">The number of the request the value answers.</param>
        /// <param name="value">The live value, or null when the element does not expose it.</param>
        internal void SetActual(int requestNumber, string value)
        {
            // Ignore answers for a condition or attribute the user already changed.
            if (requestNumber != _requestNumber)
            {
                return;
            }

            // Keep the value for the event, never for a password field.
            _actual = _isPassword ? null : value;

            // Prefill Expected until the user types in it, so the default assertion matches the live state.
            if (!_isExpectedEdited && _actual != null)
            {
                SetExpected(text: _actual);
            }

            // Judge the step against the new value and show it on the check line.
            UpdateCheck();
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            // Release the tooltip together with the window; the controls are released by the base class.
            if (disposing)
            {
                _toolTip.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <inheritdoc />
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Hide instead of closing when the user closes the window, so the same instance serves the next element.
            base.OnFormClosing(e);
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }

        /// <inheritdoc />
        protected override void OnHandleCreated(EventArgs e)
        {
            // Square the corners and drop the system border as soon as the window exists, because DWM attributes need a
            // handle.
            base.OnHandleCreated(e);
            OverlayTheme.SetSquareFrame(handle: Handle);
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            // Draw a one-pixel border in the border color with High Contrast only, where the window needs a visible
            // edge; the G4 window has none, and the padding keeps the border pixel free of child controls.
            base.OnPaint(e);
            if (!_palette.IsHighContrast)
            {
                return;
            }

            using var pen = new Pen(_palette.Border);
            var outlineSize = new Size(width: ClientSize.Width - 1, height: ClientSize.Height - 1);
            e.Graphics.DrawRectangle(pen, new Rectangle(location: Point.Empty, size: outlineSize));
        }

        /// <inheritdoc />
        protected override bool ProcessDialogKey(Keys keyData)
        {
            // Close on Esc from any input, because the builder has no Cancel button for the key to press.
            if (keyData == Keys.Escape)
            {
                Hide();

                return true;
            }

            return base.ProcessDialogKey(keyData);
        }

        /// <inheritdoc />
        protected override void OnVisibleChanged(EventArgs e)
        {
            // Report every hide as a dismissal, so the overlay restores focus and unfreezes the frame.
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                Dismissed?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            // Let Windows answer first, then report a point of the title bar outside its close button as the caption,
            // so dragging the bar moves the window; the bar passes those hit tests here.
            base.WndProc(ref m);
            var isClientHit = m.Msg == OverlayNativeMethods.WmNcHitTest && m.Result == OverlayNativeMethods.HtClient;
            if (!isClientHit)
            {
                return;
            }

            // Turn a point on the title bar into the caption.
            var point = PointToClient(OverlayNativeMethods.GetScreenPoint(m.LParam));
            if (_titleBar.Bounds.Contains(point))
            {
                m.Result = new IntPtr(OverlayNativeMethods.HtCaption);
            }
        }

        // Builds the assertion or the wait from the inputs and raises Added; the builder closes unless the user asked
        // for another, which stays in the same mode.
        private void AddAssertion(bool isClosing)
        {
            // Read the selected condition; without one there is nothing to send.
            var condition = GetCondition();
            if (condition == null)
            {
                return;
            }

            // Leave out every field the condition does not take, so the event carries only meaningful values; only a
            // wait carries a timeout.
            var selectedOperator = _operatorBox.SelectedItem as RecorderAssertionOperatorModel;
            var isWait = _mode == OverlayBuilderModes.Wait;
            var value = new RecorderAssertionValueModel
            {
                Actual = _actual,
                Attribute = condition.RequiresAttribute ? _attributeBox.TextBox.Text.Trim() : null,
                Condition = condition.Value,
                Expected = condition.RequiresExpected ? _expectedBox.TextBox.Text : null,
                Operator = _operatorBox.Items.Count > 0 ? selectedOperator?.Value : null,
                TimeoutMilliseconds = isWait ? _timeoutBox.Value : null
            };

            // Send the step, then close unless the user wants to add another on the same element.
            Added?.Invoke(this, new AssertionBuilderEventArgs(mode: _mode, value));
            if (isClosing)
            {
                Hide();
            }
        }

        // Gets the selected condition model, or null when none is selected.
        private RecorderAssertionConditionModel GetCondition()
        {
            // Map the list index back to the configured condition, guarding against an empty list.
            var index = _conditionBox.SelectedIndex;
            var isSelected = _settings != null && index >= 0 && index < _settings.Conditions.Length;
            return isSelected ? _settings.Conditions[index] : null;
        }

        // Counts a change of the expected box as a user edit unless the builder made it, then judges the step again.
        private void OnExpectedChanged()
        {
            _isExpectedEdited |= !_isPrefilling;
            UpdateCheck();
        }

        // Asks the overlay for the live value of the selected condition, numbering the request.
        private void RequestValue()
        {
            // Clear the shown value until the new answer arrives, and drop a prefill that belonged to the previous
            // condition, so a stale value is never sent as the expected value of this one.
            var condition = GetCondition();
            _requestNumber++;
            _actual = null;
            SetCheckMessage(text: _isPassword ? PasswordText : ReadingText);
            if (!_isExpectedEdited)
            {
                SetExpected(text: string.Empty);
            }

            // Skip the read for a password field, a condition without a source, or a missing attribute name.
            var attribute = condition?.RequiresAttribute == true ? _attributeBox.TextBox.Text.Trim() : null;
            var hasSource = !string.IsNullOrWhiteSpace(condition?.Source) || !string.IsNullOrWhiteSpace(attribute);
            var isReadable = condition != null && !_isPassword && hasSource;
            if (!isReadable)
            {
                UpdateCheck();

                return;
            }

            // Hand the read to the overlay, which answers through SetActual.
            var source = condition.RequiresAttribute ? null : condition.Source;
            ValueRequested?.Invoke(this, new AssertionValueRequestEventArgs(_requestNumber, source, attribute));
        }

        // Shows a status message on the check line, without a verdict, and drops the value tooltip.
        private void SetCheckMessage(string text)
        {
            _checkLine.SetCheck(new OverlayCheckLine.CheckLineOptions { ValueText = text });
            _toolTip.SetToolTip(control: _checkLine, caption: string.Empty);
        }

        // Fills the expected box without counting the change as a user edit.
        private void SetExpected(string text)
        {
            // Mark the change as the builder's own while the text changes, so the edit flag stays as it was.
            _isPrefilling = true;
            _expectedBox.TextBox.Text = text;
            _isPrefilling = false;
        }

        // Switches the session between the assertion and the wait mode. Both modes share the vocabulary, so the
        // condition, the operator and the expected value stay; only the wording and the timeout row change.
        private void SetMode(string mode)
        {
            _mode = mode == OverlayBuilderModes.Wait ? OverlayBuilderModes.Wait : OverlayBuilderModes.Assertion;
            var isWait = _mode == OverlayBuilderModes.Wait;
            Text = isWait ? "Add wait" : "Add assertion";
            _conditionLabel.Text = isWait ? "Wait until" : "Condition";
            _timeoutLabel.Visible = isWait;
            _timeoutBox.Visible = isWait;

            // Reword the live check, which names a wait that does not hold yet differently.
            UpdateCheck();
        }

        // Paints the window, its title bar, captions and inputs with a palette.
        private void SetPalette(OverlayPalette palette)
        {
            // Keep the palette for the High Contrast border, and keep its pixel free of child controls with High
            // Contrast only, so the G4 title bar reaches the window edges.
            _palette = palette;
            Padding = palette.IsHighContrast ? new Padding(all: 1) : Padding.Empty;
            Invalidate();

            // Color the window with the one text color, which the input captions take from the window, and the
            // element name and the key hints with the muted color.
            BackColor = palette.Background;
            ForeColor = palette.Text;
            foreach (var caption in (Label[])[_conditionLabel, _operatorLabel, _attributeLabel, _expectedLabel, _timeoutLabel])
            {
                caption.ForeColor = palette.MutedText;
            }

            _targetLabel.ForeColor = palette.MutedText;
            _hintLabel.ForeColor = palette.MutedText;

            // Hand the palette to the title bar, its switch, and every themed input and button.
            _titleBar.SetPalette(palette);
            _modeSwitch.SetPalette(palette);
            _checkLine.SetPalette(palette);
            _conditionBox.SetPalette(palette);
            _operatorBox.SetPalette(palette);
            _attributeBox.SetPalette(palette);
            _expectedBox.SetPalette(palette);
            _timeoutBox.SetPalette(palette);
            _addButton.SetPalette(palette);
            _addAnotherButton.SetPalette(palette);
        }

        // Places the mode switch at the left content edge of the title bar, vertically centered.
        private void SetSwitchLocation()
        {
            var size = _modeSwitch.GetPreferredSize(proposedSize: Size.Empty);
            _modeSwitch.Bounds = new Rectangle(
                x: _titleBar.Padding.Left,
                y: Math.Max(0, (_titleBar.Height - size.Height) / 2),
                width: size.Width,
                height: size.Height);
        }

        // Enables Add and Add another only when the assertion is complete: a condition is selected and, when the
        // condition reads an attribute, the attribute is named. An incomplete assertion could not be replayed.
        private void UpdateButtons()
        {
            // Decide completeness from the selected condition and the attribute box.
            var condition = GetCondition();
            var isAttributeMissing = condition?.RequiresAttribute == true &&
                string.IsNullOrWhiteSpace(_attributeBox.TextBox.Text);
            var isComplete = condition != null && !isAttributeMissing;

            // Apply the decision to both sending buttons, which also disables Enter through the accept button.
            _addButton.Enabled = isComplete;
            _addAnotherButton.Enabled = isComplete;
        }

        // Judges the step against the live value and shows the verdict with the value on the check line. The verdict
        // is worded and colored only. A step that cannot be judged, such as a count or a password field, shows the
        // value text alone.
        private void UpdateCheck()
        {
            // Show a password field or a missing value as a status message, which has no verdict.
            var condition = GetCondition();
            var valueText = NewActualText(_actual, _isPassword);
            var selectedOperator = _operatorBox.SelectedItem as RecorderAssertionOperatorModel;
            var verdict = OverlayStepCheck.GetVerdict(new OverlayStepCheck.CheckOptions
            {
                Actual = _actual,
                Condition = condition,
                Expected = _expectedBox.TextBox.Text,
                Operator = _operatorBox.Items.Count > 0 ? selectedOperator?.Value : null
            });

            // Word the verdict for the mode; a value that was read follows it after "current:".
            var verdictText = NewVerdictText(verdict, mode: _mode);
            var isValueRead = !string.IsNullOrEmpty(_actual);
            var isPending = _mode == OverlayBuilderModes.Wait && verdict == OverlayStepCheck.Fails;
            _checkLine.SetCheck(new OverlayCheckLine.CheckLineOptions
            {
                IsPassed = verdict == OverlayStepCheck.Passes,
                IsPending = isPending,
                ValueText = isValueRead ? $"current: {_actual}" : valueText,
                VerdictText = verdictText
            });
            _toolTip.SetToolTip(control: _checkLine, caption: isValueRead ? _actual : string.Empty);
        }

        // Shows the inputs the selected condition takes and loads its operators, then reads its live value.
        private void UpdateCondition()
        {
            // Show the attribute and expected rows only for conditions that take them.
            var condition = GetCondition();
            var isAttributeShown = condition?.RequiresAttribute == true;
            var isExpectedShown = condition?.RequiresExpected != false;
            _attributeLabel.Visible = isAttributeShown;
            _attributeBox.Visible = isAttributeShown;
            _expectedLabel.Visible = isExpectedShown;
            _expectedBox.Visible = isExpectedShown;

            // Load every operator the condition accepts, in configuration order: null means all, empty means none.
            var configuredOperators = _settings?.Operators ?? [];
            var operators = condition?.Operators == null
                ? configuredOperators
                : configuredOperators
                    .Where(item => condition.Operators.Contains(item.Value, StringComparer.OrdinalIgnoreCase))
                    .ToArray();
            _operatorBox.BeginUpdate();
            _operatorBox.Items.Clear();
            _operatorBox.Items.AddRange(operators);
            _operatorBox.DisplayMember = nameof(RecorderAssertionOperatorModel.Label);
            _operatorBox.EndUpdate();

            // Select the first operator, and hide the operator for a condition that takes none; the condition list
            // then takes the row alone, at the width of the inputs below it.
            var isOperatorShown = operators.Length > 0;
            _operatorBox.SelectedIndex = isOperatorShown ? 0 : -1;
            _operatorLabel.Visible = isOperatorShown;
            _operatorBox.Visible = isOperatorShown;
            _layout.SetColumnSpan(_conditionBox, value: isOperatorShown ? 1 : 2);
            _conditionBox.Width = isOperatorShown ? _operatorBox.Width : _expectedBox.Width;

            // Refresh the buttons, then read the live value of the new condition for the prefill.
            UpdateButtons();
            RequestValue();
        }

        // Draws the small accent square that marks the element name, at the left edge of its label.
        private void WriteTargetMark(Graphics graphics)
        {
            var side = Math.Max(4, _targetLabel.Font.Height / 2);
            var top = (_targetLabel.Height - side) / 2;
            using var brush = new SolidBrush(_palette.Accent);
            graphics.FillRectangle(brush, new Rectangle(x: 0, y: top, width: side, height: side));
        }

        // Creates a field caption that sits above its input, starting at the left edge of that input.
        private static Label NewFieldLabel(string text)
        {
            return new Label
            {
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                Margin = CaptionMargin,
                Text = text
            };
        }
        #endregion

        #region *** Nested Types ***
        /// <summary>
        /// The inputs of one builder session: the settings in effect, the mode, and the element being described.
        /// </summary>
        internal sealed class ResetOptions
        {
            /// <summary>
            /// Gets a value indicating whether the element is a password field, which never gets a prefill or an actual
            /// value.
            /// </summary>
            internal bool IsPassword { get; init; }

            /// <summary>
            /// Gets the builder mode, one of the <see cref="OverlayBuilderModes"/> values.
            /// </summary>
            internal string Mode { get; init; }

            /// <summary>
            /// Gets the overlay settings in effect: the assertion vocabulary and the suggested wait timeout.
            /// </summary>
            internal RecorderOverlaySettingsModel Settings { get; init; }

            /// <summary>
            /// Gets the element description shown at the top, for example: Button "Save".
            /// </summary>
            internal string TargetText { get; init; }
        }
        #endregion
    }
}
