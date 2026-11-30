namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Names the element properties an assertion condition can read its live value from.
    /// </summary>
    /// <remarks>
    /// The values are the exact strings accepted as a condition <c>Source</c> in the recorder configuration file. A
    /// condition that names an attribute instead reads any attribute name the UIA driver reports.
    /// </remarks>
    public static class UiaPropertySources
    {
        #region *** Constants    ***
        /// <summary>
        /// Reads the automation identifier.
        /// </summary>
        public const string AutomationId = "AutomationId";

        /// <summary>
        /// Reads the class name.
        /// </summary>
        public const string ClassName = "ClassName";

        /// <summary>
        /// Reads the control type name, for example <c>Button</c>.
        /// </summary>
        public const string ControlType = "ControlType";

        /// <summary>
        /// Reads the help text.
        /// </summary>
        public const string HelpText = "HelpText";

        /// <summary>
        /// Reads whether the element is enabled, as <c>true</c> or <c>false</c>.
        /// </summary>
        public const string IsEnabled = "IsEnabled";

        /// <summary>
        /// Reads whether a selectable item is selected, as <c>true</c> or <c>false</c>.
        /// </summary>
        public const string IsSelected = "IsSelected";

        /// <summary>
        /// Reads the accessible name.
        /// </summary>
        public const string Name = "Name";

        /// <summary>
        /// Reads the element text the way the UIA driver does: the value pattern, then the text patterns, then the
        /// accessible name.
        /// </summary>
        public const string Text = "Text";

        /// <summary>
        /// Reads the number of characters in the element text, as read by <see cref="Text"/>.
        /// </summary>
        public const string TextLength = "TextLength";

        /// <summary>
        /// Reads the toggle state, as <c>On</c>, <c>Off</c> or <c>Indeterminate</c>.
        /// </summary>
        public const string ToggleState = "ToggleState";

        /// <summary>
        /// Reads the value pattern value.
        /// </summary>
        public const string Value = "Value";
        #endregion
    }
}
