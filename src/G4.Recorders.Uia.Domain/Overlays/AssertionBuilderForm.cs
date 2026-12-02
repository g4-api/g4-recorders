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
    /// corners, a soft shadow and its own title bar, whose close button the Windows title bar could not place evenly;
    /// dragging the title bar moves it, and with High Contrast on it draws a one-pixel border in the border color.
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
        // Holds the space between the window edges and the content in pixels at 100% scaling; the title starts at the
        // same distance from the left edge.
        private const int ContentPadding = 12;

        // Holds the input width in pixels at 100% scaling; WinForms scales it with the monitor DPI.
        private const int InputWidth = 260;

        // Holds the current value message for a password field, whose value is never read; short enough for one line
        // of the current value box.
        private const string PasswordText = "Password field: never read.";

        // Holds the margin of each button: a gap on the left only, so the last button ends at the right content edge.
        private static readonly Padding ButtonMargin = new(left: 6, top: 3, right: 0, bottom: 3);

        // Holds the margin of each input: no gap on the right, so every input ends at the right content edge.
        private static readonly Padding InputMargin = new(left: 3, top: 3, right: 0, bottom: 3);
        #endregion

        #region *** Fields       ***
        // Holds the latest live value, sent as the actual value of the assertion.
        private string _actual;

        // Shows the live value read for the selected condition in a few scrolling monospace lines, or why there is none.
        private readonly OverlayTextArea _actualBox;

        // Labels the current value box, level with its first text line.
        private readonly Label _actualLabel;

        // Sends the assertion and closes the builder; the Enter key presses it.
        private readonly OverlayButton _addButton;

        // Sends the assertion and keeps the builder open for another one on the same element.
        private readonly OverlayButton _addAnotherButton;

        // Takes the element attribute for conditions that read an attribute.
        private readonly OverlayTextField _attributeBox;

        // Labels the attribute box; hidden together with it.
        private readonly Label _attributeLabel;

        // Closes the builder without sending anything; the Esc key presses it.
        private readonly OverlayButton _cancelButton;

        // Lists the configured conditions by label, in configuration order.
        private readonly OverlayComboBox _conditionBox;

        // Labels the condition list: Condition for an assertion and Wait until for a wait.
        private readonly Label _conditionLabel;

        // Takes the expected value, prefilled from the live value until the user edits it.
        private readonly OverlayTextField _expectedBox;

        // Labels the expected box; hidden together with it.
        private readonly Label _expectedLabel;

        // Separates the buttons from the inputs with a line in the border color.
        private readonly Label _footerDivider;

        // Separates the element name from the inputs with a line in the border color.
        private readonly Label _headerDivider;

        // Indicates whether the user typed in the expected box, which stops further prefills.
        private bool _isExpectedEdited;

        // Indicates whether the element is a password field, which never gets a prefill or an actual value.
        private bool _isPassword;

        // Indicates whether the expected box is being filled by the builder rather than by the user.
        private bool _isPrefilling;

        // Holds the mode of this builder session, one of the OverlayBuilderModes values; Add another keeps it.
        private string _mode = OverlayBuilderModes.Assertion;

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

        // Shows the window title and the close button, and moves the window when the user drags it.
        private readonly OverlayTitleBar _titleBar;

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

            // Create the title bar, whose title follows the window text and whose close button hides the window.
            _titleBar = new OverlayTitleBar
            {
                Dock = DockStyle.Top,
                Padding = new Padding(left: ContentPadding, top: 0, right: 0, bottom: 0)
            };

            // Set the title only after the bar exists, because OnTextChanged copies it to the bar.
            Text = "Add assertion";

            // Create the inputs; the condition and operator lists only accept configured values, and each input carries
            // its caption as its accessible name, because the themed inputs sit inside panels the labels cannot name.
            // Every caption starts at the left content edge and every input ends at the right one.
            _targetLabel = new Label
            {
                AutoSize = true,
                Font = new Font(prototype: Font, newStyle: FontStyle.Bold),
                Margin = new Padding(left: 0, top: 0, right: 0, bottom: 2)
            };
            _headerDivider = NewDivider();
            _conditionLabel = NewFieldLabel(text: "Condition");
            _conditionBox = new OverlayComboBox
            {
                AccessibleName = "Condition",
                Margin = InputMargin,
                Width = InputWidth
            };
            _operatorLabel = NewFieldLabel(text: "Operator");
            _operatorBox = new OverlayComboBox
            {
                AccessibleName = "Operator",
                Margin = InputMargin,
                Width = InputWidth
            };
            _attributeLabel = NewFieldLabel(text: "Attribute");
            _attributeBox = new OverlayTextField { Margin = InputMargin, Width = InputWidth };
            _attributeBox.TextBox.AccessibleName = "Attribute";
            _expectedLabel = NewFieldLabel(text: "Expected");
            _expectedBox = new OverlayTextField { Margin = InputMargin, Width = InputWidth };
            _expectedBox.TextBox.AccessibleName = "Expected";

            // Create the current value row under Expected: a read-only box of a few monospace lines that scrolls instead
            // of growing with the value, and a caption at the top of the row, which Reset lines up with the first text
            // line for the DPI of the session.
            _actualLabel = NewFieldLabel(text: "Current value");
            _actualLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            _actualBox = new OverlayTextArea { Margin = InputMargin, Width = InputWidth };
            _actualBox.TextBox.AccessibleName = "Current value";
            _timeoutLabel = NewFieldLabel(text: "Timeout (ms)");
            _timeoutBox = new OverlayNumberField
            {
                Increment = 1000,
                Margin = InputMargin,
                Value = 10000,
                Width = InputWidth
            };
            _timeoutBox.TextBox.AccessibleName = "Timeout in milliseconds";
            _footerDivider = NewDivider();
            _addButton = new OverlayButton { IsPrimary = true, Margin = ButtonMargin, Text = "Add" };
            _addAnotherButton = new OverlayButton { Margin = ButtonMargin, Text = "Add another" };
            _cancelButton = new OverlayButton
            {
                DialogResult = DialogResult.Cancel,
                Margin = ButtonMargin,
                Text = "Cancel"
            };

            // Lay the buttons out right to left, so the primary Add ends the row at the right content edge, next to Add
            // another, and Cancel starts it; the tab order follows the same sequence from Add.
            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                Margin = new Padding(left: 0, top: 4, right: 0, bottom: 0)
            };
            buttons.Controls.AddRange([_addButton, _addAnotherButton, _cancelButton]);

            // Lay the rows out inside the content padding: the element name and a divider, the label and input rows
            // with the live value under Expected, the wait timeout, then a divider and the buttons.
            var layout = new TableLayoutPanel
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
            layout.Controls.Add(_targetLabel, column: 0, row: 0);
            layout.SetColumnSpan(_targetLabel, value: 2);
            layout.Controls.Add(_headerDivider, column: 0, row: 1);
            layout.SetColumnSpan(_headerDivider, value: 2);
            layout.Controls.Add(_conditionLabel, column: 0, row: 2);
            layout.Controls.Add(_conditionBox, column: 1, row: 2);
            layout.Controls.Add(_operatorLabel, column: 0, row: 3);
            layout.Controls.Add(_operatorBox, column: 1, row: 3);
            layout.Controls.Add(_attributeLabel, column: 0, row: 4);
            layout.Controls.Add(_attributeBox, column: 1, row: 4);
            layout.Controls.Add(_expectedLabel, column: 0, row: 5);
            layout.Controls.Add(_expectedBox, column: 1, row: 5);
            layout.Controls.Add(_actualLabel, column: 0, row: 6);
            layout.Controls.Add(_actualBox, column: 1, row: 6);
            layout.Controls.Add(_timeoutLabel, column: 0, row: 7);
            layout.Controls.Add(_timeoutBox, column: 1, row: 7);
            layout.Controls.Add(_footerDivider, column: 0, row: 8);
            layout.SetColumnSpan(_footerDivider, value: 2);
            layout.Controls.Add(buttons, column: 0, row: 9);
            layout.SetColumnSpan(buttons, value: 2);

            // Add the content before the title bar, because WinForms docks the last added control first, which puts the
            // title bar at the top and the content below it.
            Controls.Add(layout);
            Controls.Add(_titleBar);

            // Wire the keyboard defaults and the input events.
            AcceptButton = _addButton;
            CancelButton = _cancelButton;
            _addButton.Click += (_, _) => AddAssertion(isClosing: true);
            _addAnotherButton.Click += (_, _) => AddAssertion(isClosing: false);
            _cancelButton.Click += (_, _) => Hide();
            _titleBar.CloseClicked += (_, _) => Hide();
            _conditionBox.SelectedIndexChanged += (_, _) => UpdateCondition();
            _attributeBox.TextBox.Leave += (_, _) => RequestValue();
            _attributeBox.TextBox.TextChanged += (_, _) => UpdateButtons();
            _expectedBox.TextBox.TextChanged += (_, _) => _isExpectedEdited |= !_isPrefilling;

            // Paint with the G4 palette until the first session reads the Windows setting.
            SetPalette(palette: OverlayTheme.G4);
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
        /// Gets the text of the current value box: the live value itself, or a status message that says why there is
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

            // Read the palette again, so a High Contrast switch since the last session takes effect now, and give the
            // text fields the height of the drop-down lists, which Windows sizes for the current DPI.
            SetPalette(palette: OverlayTheme.GetPalette());
            _attributeBox.FieldHeight = _conditionBox.Height;
            _expectedBox.FieldHeight = _conditionBox.Height;
            _timeoutBox.FieldHeight = _conditionBox.Height;

            // Line the current value caption up with the first text line of its box, measured from the scaled margin and
            // font of that box, so the two stay level at the DPI of this session.
            var actualMargin = _actualLabel.Margin;
            actualMargin.Top = _actualBox.Margin.Top + OverlayTextArea.GetTextTop(_actualBox.Font.Height);
            _actualLabel.Margin = actualMargin;

            // Name the window and the condition row after the mode, and show the timeout row for a wait only, prefilled
            // with the suggested timeout so the default wait needs no typing.
            var isWait = options.Mode == OverlayBuilderModes.Wait;
            Text = isWait ? "Add wait" : "Add assertion";
            _conditionLabel.Text = isWait ? "Wait until" : "Condition";
            _timeoutLabel.Visible = isWait;
            _timeoutBox.Visible = isWait;
            _timeoutBox.Value = options.Settings.Waits.TimeoutMilliseconds;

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

            // Keep the value for the event and show it, never for a password field; a missing or empty value shows a
            // status message in the muted color.
            _actual = _isPassword ? null : value;
            var actualText = NewActualText(_actual, _isPassword);
            _actualBox.SetText(text: actualText, isMuted: string.IsNullOrEmpty(_actual));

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
        protected override void OnTextChanged(EventArgs e)
        {
            // Show the window text in the title bar, which replaces the Windows one.
            base.OnTextChanged(e);
            _titleBar.Text = Text;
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

        // Asks the overlay for the live value of the selected condition, numbering the request.
        private void RequestValue()
        {
            // Clear the shown value until the new answer arrives, and drop a prefill that belonged to the previous
            // condition, so a stale value is never sent as the expected value of this one.
            var condition = GetCondition();
            _requestNumber++;
            _actual = null;
            const string ReadingText = "Reading the current value...";
            _actualBox.SetText(text: _isPassword ? PasswordText : ReadingText, isMuted: true);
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
                _actualBox.SetText(text: NewActualText(actual: null, _isPassword), isMuted: true);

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
            _expectedBox.TextBox.Text = text;
            _isPrefilling = false;
        }

        // Paints the window, its title bar, captions, dividers and inputs with a palette.
        private void SetPalette(OverlayPalette palette)
        {
            // Keep the palette for the High Contrast border, and keep its pixel free of child controls with High
            // Contrast only, so the G4 title bar reaches the window edges.
            _palette = palette;
            Padding = palette.IsHighContrast ? new Padding(all: 1) : Padding.Empty;
            Invalidate();

            // Color the window and every caption with the one text color, which the labels take from the window, and
            // the dividers with the border color.
            BackColor = palette.Background;
            ForeColor = palette.Text;
            _headerDivider.BackColor = palette.Border;
            _footerDivider.BackColor = palette.Border;

            // Hand the palette to the title bar and every themed input and button.
            _titleBar.SetPalette(palette);
            _conditionBox.SetPalette(palette);
            _operatorBox.SetPalette(palette);
            _attributeBox.SetPalette(palette);
            _expectedBox.SetPalette(palette);
            _actualBox.SetPalette(palette);
            _timeoutBox.SetPalette(palette);
            _addButton.SetPalette(palette);
            _addAnotherButton.SetPalette(palette);
            _cancelButton.SetPalette(palette);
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

        // Creates a one-pixel line across both columns, colored by the palette, that separates groups of rows.
        private static Label NewDivider()
        {
            return new Label
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                AutoSize = false,
                Height = 1,
                Margin = new Padding(left: 0, top: 4, right: 0, bottom: 6)
            };
        }

        // Creates a field caption aligned with its input, starting at the left content edge like the title and the
        // element name.
        private static Label NewFieldLabel(string text)
        {
            return new Label
            {
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                Margin = new Padding(left: 0, top: 3, right: 3, bottom: 3),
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
