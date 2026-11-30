using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// The assertion builder: the small window that lets the user pick a condition, an operator and an expected value
    /// for the framed element, as an assertion or as a wait with a timeout.
    /// </summary>
    /// <remarks>
    /// The overlay opens the builder from a chip part, in that part's mode, gives it keyboard focus, and restores the
    /// previous foreground window when it closes. Both modes use the same assertion vocabulary; the wait mode adds a
    /// timeout row prefilled from the wait settings. <c>Add</c> sends the step and closes, <c>Add another</c> sends and
    /// stays open in the same mode, and <c>Cancel</c>, Esc or the close box only close. The builder never reads the
    /// element itself: it raises
    /// <see cref="ValueRequested"/> and the overlay answers through <see cref="SetActual"/> from a background read, so a
    /// slow provider never freezes the window. Closing hides the window instead of destroying it, so one instance
    /// serves the whole recorder lifetime on the overlay UI thread.
    /// </remarks>
    internal sealed class AssertionBuilderForm : Form
    {
        #region *** Constants    ***
        // Holds the input width in pixels at 100% scaling; WinForms scales it with the monitor DPI.
        private const int InputWidth = 260;
        #endregion

        #region *** Fields       ***
        // Shows the live value read when the builder opened, or why there is none.
        private readonly Label _actualLabel;

        // Holds the latest live value, sent as the actual value of the assertion.
        private string _actual;

        // Sends the assertion and closes the builder; the Enter key presses it.
        private readonly Button _addButton;

        // Sends the assertion and keeps the builder open for another one on the same element.
        private readonly Button _addAnotherButton;

        // Takes the element attribute for conditions that read an attribute.
        private readonly TextBox _attributeBox;

        // Labels the attribute box; hidden together with it.
        private readonly Label _attributeLabel;

        // Lists the configured conditions by label, in configuration order.
        private readonly ComboBox _conditionBox;

        // Labels the condition list: Condition for an assertion and Wait until for a wait.
        private readonly Label _conditionLabel;

        // Takes the expected value, prefilled from the live value until the user edits it.
        private readonly TextBox _expectedBox;

        // Labels the expected box; hidden together with it.
        private readonly Label _expectedLabel;

        // Indicates whether the user typed in the expected box, which stops further prefills.
        private bool _isExpectedEdited;

        // Indicates whether the element is a password field, which never gets a prefill or an actual value.
        private bool _isPassword;

        // Indicates whether the expected box is being filled by the builder rather than by the user.
        private bool _isPrefilling;

        // Holds the mode of this builder session, one of the OverlayBuilderModes values; Add another keeps it.
        private string _mode = OverlayBuilderModes.Assertion;

        // Lists the operators the selected condition accepts.
        private readonly ComboBox _operatorBox;

        // Labels the operator box; hidden together with it.
        private readonly Label _operatorLabel;

        // Counts value requests, so a late answer for an earlier condition is ignored.
        private int _requestNumber;

        // Holds the assertion settings the builder was opened with.
        private RecorderAssertionSettingsModel _settings;

        // Names the framed element, so the user knows what is being asserted.
        private readonly Label _targetLabel;

        // Takes the wait timeout in milliseconds; its range starts at one, so it can never hold zero or less.
        private readonly NumericUpDown _timeoutBox;

        // Labels the timeout box; shown together with it in the wait mode only.
        private readonly Label _timeoutLabel;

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
            // Configure a small topmost tool window that sizes itself to its content and scales with the monitor DPI.
            AutoScaleDimensions = new SizeF(width: 96f, height: 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = new Font(familyName: "Segoe UI", emSize: 9f);
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            MaximizeBox = false;
            MinimizeBox = false;
            Padding = new Padding(all: 8);
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "Add assertion";
            TopMost = true;

            // Create the inputs; the condition and operator lists only accept configured values.
            _targetLabel = new Label
            {
                AutoSize = true,
                Font = new Font(prototype: Font, newStyle: FontStyle.Bold),
                Margin = new Padding(left: 0, top: 0, right: 0, bottom: 6)
            };
            _conditionLabel = NewFieldLabel(text: "Condition");
            _conditionBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = InputWidth };
            _operatorLabel = NewFieldLabel(text: "Operator");
            _operatorBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = InputWidth };
            _attributeLabel = NewFieldLabel(text: "Attribute");
            _attributeBox = new TextBox { Width = InputWidth };
            _expectedLabel = NewFieldLabel(text: "Expected");
            _expectedBox = new TextBox { Width = InputWidth };
            _actualLabel = new Label
            {
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                MaximumSize = new Size(width: 340, height: 0)
            };
            _timeoutLabel = NewFieldLabel(text: "Timeout (ms)");
            _timeoutBox = new NumericUpDown
            {
                Increment = 1000,
                Maximum = int.MaxValue,
                Minimum = 1,
                Value = 10000,
                Width = InputWidth
            };
            _addButton = new Button { AutoSize = true, Text = "Add" };
            _addAnotherButton = new Button { AutoSize = true, Text = "Add another" };
            var cancelButton = new Button { AutoSize = true, DialogResult = DialogResult.Cancel, Text = "Cancel" };

            // Lay the buttons out right to left, so Add sits next to Add another and Cancel ends the row.
            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                Margin = new Padding(left: 0, top: 8, right: 0, bottom: 0)
            };
            buttons.Controls.AddRange([cancelButton, _addAnotherButton, _addButton]);

            // Lay the fields out as label and input rows, followed by the live value, the wait timeout and the buttons.
            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
            layout.Controls.Add(_targetLabel, column: 0, row: 0);
            layout.SetColumnSpan(_targetLabel, value: 2);
            layout.Controls.Add(_conditionLabel, column: 0, row: 1);
            layout.Controls.Add(_conditionBox, column: 1, row: 1);
            layout.Controls.Add(_operatorLabel, column: 0, row: 2);
            layout.Controls.Add(_operatorBox, column: 1, row: 2);
            layout.Controls.Add(_attributeLabel, column: 0, row: 3);
            layout.Controls.Add(_attributeBox, column: 1, row: 3);
            layout.Controls.Add(_expectedLabel, column: 0, row: 4);
            layout.Controls.Add(_expectedBox, column: 1, row: 4);
            layout.Controls.Add(_actualLabel, column: 1, row: 5);
            layout.Controls.Add(_timeoutLabel, column: 0, row: 6);
            layout.Controls.Add(_timeoutBox, column: 1, row: 6);
            layout.Controls.Add(buttons, column: 0, row: 7);
            layout.SetColumnSpan(buttons, value: 2);
            Controls.Add(layout);

            // Wire the keyboard defaults and the input events.
            AcceptButton = _addButton;
            CancelButton = cancelButton;
            _addButton.Click += (_, _) => AddAssertion(isClosing: true);
            _addAnotherButton.Click += (_, _) => AddAssertion(isClosing: false);
            cancelButton.Click += (_, _) => Hide();
            _conditionBox.SelectedIndexChanged += (_, _) => UpdateCondition();
            _attributeBox.Leave += (_, _) => RequestValue();
            _attributeBox.TextChanged += (_, _) => UpdateButtons();
            _expectedBox.TextChanged += (_, _) => _isExpectedEdited |= !_isPrefilling;
        }
        #endregion

        #region *** Methods      ***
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
            _mode = options.Mode;
            _isPassword = options.IsPassword;
            _targetLabel.Text = options.TargetText;

            // Name the window and the condition row after the mode, and show the timeout row for a wait only, prefilled
            // with the suggested timeout so the default wait needs no typing.
            var isWait = options.Mode == OverlayBuilderModes.Wait;
            Text = isWait ? "Add wait" : "Add assertion";
            _conditionLabel.Text = isWait ? "Wait until" : "Condition";
            _timeoutLabel.Visible = isWait;
            _timeoutBox.Visible = isWait;
            _timeoutBox.Value = Math.Max(val1: 1, val2: options.Settings.Waits.TimeoutMilliseconds);

            // Reload the conditions in configuration order.
            _conditionBox.BeginUpdate();
            _conditionBox.Items.Clear();
            _conditionBox.Items.AddRange([.. _settings.Conditions.Select(condition => condition.Label)]);
            _conditionBox.EndUpdate();

            // Clear the inputs so nothing from the previous element leaks into this one, then select the first
            // condition, which loads its operators and reads its live value.
            _attributeBox.Text = string.Empty;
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

            // Keep the value for the event and show it, never for a password field.
            _actual = _isPassword ? null : value;
            _actualLabel.Text = NewActualText(_actual, _isPassword);

            // Prefill Expected until the user types in it, so the default assertion matches the live state.
            if (!_isExpectedEdited && _actual != null)
            {
                SetExpected(text: _actual);
            }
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
        protected override void OnVisibleChanged(EventArgs e)
        {
            // Report every hide as a dismissal, so the overlay restores focus and unfreezes the frame.
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                Dismissed?.Invoke(this, EventArgs.Empty);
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
                Attribute = condition.RequiresAttribute ? _attributeBox.Text.Trim() : null,
                Condition = condition.Value,
                Expected = condition.RequiresExpected ? _expectedBox.Text : null,
                Operator = _operatorBox.Items.Count > 0 ? selectedOperator?.Value : null,
                TimeoutMilliseconds = isWait ? (int)_timeoutBox.Value : null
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

        // Asks the overlay for the live value of the selected condition, numbering the request.
        private void RequestValue()
        {
            // Clear the shown value until the new answer arrives, and drop a prefill that belonged to the previous
            // condition, so a stale value is never sent as the expected value of this one.
            var condition = GetCondition();
            _requestNumber++;
            _actual = null;
            _actualLabel.Text = _isPassword ? NewActualText(actual: null, isPassword: true) : "Reading the current value...";
            if (!_isExpectedEdited)
            {
                SetExpected(text: string.Empty);
            }

            // Skip the read for a password field, a condition without a source, or a missing attribute name.
            var attribute = condition?.RequiresAttribute == true ? _attributeBox.Text.Trim() : null;
            var hasSource = !string.IsNullOrWhiteSpace(condition?.Source) || !string.IsNullOrWhiteSpace(attribute);
            var isReadable = condition != null && !_isPassword && hasSource;
            if (!isReadable)
            {
                _actualLabel.Text = NewActualText(actual: null, _isPassword);
                return;
            }

            // Hand the read to the overlay, which answers through SetActual.
            var source = condition.RequiresAttribute ? null : condition.Source;
            ValueRequested?.Invoke(this, new AssertionValueRequestEventArgs(_requestNumber, source, attribute));
        }

        // Fills the expected box without counting the change as a user edit.
        private void SetExpected(string text)
        {
            // Mark the change as the builder's own while the text changes, so the edit flag stays as it was.
            _isPrefilling = true;
            _expectedBox.Text = text;
            _isPrefilling = false;
        }

        // Enables Add and Add another only when the assertion is complete: a condition is selected and, when the
        // condition reads an attribute, the attribute is named. An incomplete assertion could not be replayed.
        private void UpdateButtons()
        {
            // Decide completeness from the selected condition and the attribute box.
            var condition = GetCondition();
            var isAttributeMissing = condition?.RequiresAttribute == true && string.IsNullOrWhiteSpace(_attributeBox.Text);
            var isComplete = condition != null && !isAttributeMissing;

            // Apply the decision to both sending buttons, which also disables Enter through the accept button.
            _addButton.Enabled = isComplete;
            _addAnotherButton.Enabled = isComplete;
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

            // Select the first operator, and hide the operator row for a condition that takes none.
            _operatorBox.SelectedIndex = operators.Length > 0 ? 0 : -1;
            _operatorLabel.Visible = operators.Length > 0;
            _operatorBox.Visible = operators.Length > 0;

            // Refresh the buttons, then read the live value of the new condition for the prefill.
            UpdateButtons();
            RequestValue();
        }

        // Describes the live value under the inputs, or why there is none.
        private static string NewActualText(string actual, bool isPassword)
        {
            // Explain the missing value of a password field, which is never read.
            if (isPassword)
            {
                return "Password field: the value is never read.";
            }

            return actual == null ? "No current value." : $"Current value: {actual}";
        }

        // Creates a field caption aligned with its input.
        private static Label NewFieldLabel(string text)
        {
            return new Label { Anchor = AnchorStyles.Left, AutoSize = true, Text = text };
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
