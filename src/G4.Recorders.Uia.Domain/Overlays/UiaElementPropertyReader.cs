using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

using G4.Recorders.Uia.Domain.Models;

using UIAutomationClient;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Reads the live value of an element property for the assertion builder.
    /// </summary>
    /// <remarks>
    /// The builder asks for a value when it opens and again when the user changes the condition or the attribute. The
    /// overlay always calls the reader off its UI thread, because a provider can block. Every read is guarded: a
    /// property the element does not expose, or a provider that fails, yields null rather than an exception, and the
    /// builder then leaves Expected empty. A password element never exposes its value.
    /// </remarks>
    internal static class UiaElementPropertyReader
    {
        #region *** Constants    ***
        // Holds the text pattern identifiers in the order the UIA driver tries them after the value pattern.
        private static readonly int[] TextPatternIds =
        [
            UIA_PatternIds.UIA_TextPatternId,
            UIA_PatternIds.UIA_TextPattern2Id,
            UIA_PatternIds.UIA_TextEditPatternId
        ];
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the live element of a chain's trigger node.
        /// </summary>
        /// <param name="chain">The chain the overlay targets.</param>
        /// <returns>The trigger element, or null when the chain carries no live element.</returns>
        internal static IUIAutomationElement GetTriggerElement(UiaChainModel chain)
        {
            // Read nothing from a chain without nodes.
            var path = chain?.Path;
            if (path == null || path.Count == 0)
            {
                return null;
            }

            // Prefer the node the recorder flagged as the trigger, and fall back to the last node of the root-first path.
            var trigger = path.FindLast(node => node != null && node.IsTriggerElement) ?? path[^1];
            return trigger?.Element;
        }

        /// <summary>
        /// Reads one property of an element.
        /// </summary>
        /// <param name="element">The live element.</param>
        /// <param name="source">One of the <see cref="UiaPropertySources"/> values, or null when an attribute is read.</param>
        /// <param name="attribute">The attribute to read when <paramref name="source"/> is empty, or null.</param>
        /// <returns>The value as text, or null when the element does not expose it.</returns>
        internal static string Read(IUIAutomationElement element, string source, string attribute)
        {
            // Read nothing without an element, and never read a password element.
            if (element == null || TestPassword(element))
            {
                return null;
            }

            // Read the named attribute when the condition asks for one, otherwise the configured source.
            var name = string.IsNullOrWhiteSpace(source) ? attribute : source;
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            // Guard the provider calls, because a closing window or a failing provider throws COM exceptions.
            return InvokeRead(() => ReadProperty(element, name: name.Trim()));
        }

        /// <summary>
        /// Tests whether an element is a password field.
        /// </summary>
        /// <param name="element">The live element.</param>
        /// <returns><see langword="true"/> for a password field; an unreadable flag counts as not a password.</returns>
        internal static bool TestPassword(IUIAutomationElement element)
        {
            // Treat an unreadable flag as not a password, because the provider then exposes no value either.
            try
            {
                return element?.CurrentIsPassword == 1;
            }
            catch (COMException)
            {
                return false;
            }
        }

        // Converts a UI Automation Boolean into the lowercase text the UIA driver reports.
        private static string ConvertToText(int value) => value != 0 ? "true" : "false";

        // Runs one provider read and turns a provider failure into no value, so callers try the next source instead
        // of failing. Only the exception types a UI Automation provider raises are absorbed.
        private static string InvokeRead(Func<string> read)
        {
            try
            {
                return read();
            }
            catch (Exception exception) when (exception is COMException or InvalidCastException or InvalidOperationException)
            {
                return null;
            }
        }

        // Reads a property by its source or attribute name. Unknown names return null so a typo in the configuration
        // leaves Expected empty instead of breaking the builder.
        private static string ReadProperty(IUIAutomationElement element, string name)
        {
            // Route each documented source, then the attribute names the UIA driver reports, case-insensitively.
            return name.ToUpperInvariant() switch
            {
                "ACCELERATORKEY" => element.CurrentAcceleratorKey,
                "ACCESSKEY" => element.CurrentAccessKey,
                "ARIAPROPERTIES" => element.CurrentAriaProperties,
                "ARIAROLE" => element.CurrentAriaRole,
                "AUTOMATIONID" => element.CurrentAutomationId,
                "CLASSNAME" => element.CurrentClassName,
                "CONTROLTYPE" => Cache.ControlTypeNames.GetValueOrDefault(key: element.CurrentControlType),
                "FRAMEWORKID" => element.CurrentFrameworkId,
                "HELPTEXT" => element.CurrentHelpText,
                "ISCONTENTELEMENT" => ConvertToText(element.CurrentIsContentElement),
                "ISCONTROLELEMENT" => ConvertToText(element.CurrentIsControlElement),
                "ISENABLED" => ConvertToText(element.CurrentIsEnabled),
                "ISKEYBOARDFOCUSABLE" => ConvertToText(element.CurrentIsKeyboardFocusable),
                "ISREQUIREDFORFORM" => ConvertToText(element.CurrentIsRequiredForForm),
                "ISSELECTED" => ReadSelection(element),
                "ITEMSTATUS" => element.CurrentItemStatus,
                "ITEMTYPE" => element.CurrentItemType,
                "NAME" => element.CurrentName,
                "PROCESSID" => element.CurrentProcessId.ToString(provider: CultureInfo.InvariantCulture),
                "TEXT" => ReadText(element),
                "TEXTLENGTH" => ReadText(element).Length.ToString(provider: CultureInfo.InvariantCulture),
                "TOGGLESTATE" => ReadToggle(element),
                "VALUE" => ReadValue(element),
                _ => null
            };
        }

        // Reads whether a selectable item is selected; elements without the selection item pattern return null.
        private static string ReadSelection(IUIAutomationElement element)
        {
            // Ask for the selection item pattern, which only selectable items expose.
            var patternId = UIA_PatternIds.UIA_SelectionItemPatternId;
            var pattern = element.GetCurrentPattern(patternId) as IUIAutomationSelectionItemPattern;
            return pattern == null ? null : ConvertToText(pattern.CurrentIsSelected);
        }

        // Reads the element text in the UIA driver's order: the value pattern, the text patterns, the text child range,
        // and finally the accessible name. The first non-empty text wins and a failing pattern is skipped, so the
        // prefill matches what the driver reads when the flow replays.
        private static string ReadText(IUIAutomationElement element)
        {
            // Prefer the value pattern, which holds the editable or displayed value.
            var value = InvokeRead(() => ReadValue(element));
            if (!string.IsNullOrEmpty(value))
            {
                return value;
            }

            // Fall back to the document range of each text pattern the element supports.
            foreach (var patternId in TextPatternIds)
            {
                var text = InvokeRead(() => ReadDocumentText(element, patternId));
                if (!string.IsNullOrEmpty(text))
                {
                    return text;
                }
            }

            // Fall back to the text child range, which covers a child of a larger document.
            var childText = InvokeRead(() => ReadTextChild(element));
            if (!string.IsNullOrEmpty(childText))
            {
                return childText;
            }

            // Fall back to the accessible name, as the driver does when no pattern produced text.
            return element.CurrentName ?? string.Empty;

            // Reads the whole document range of one text pattern; elements without the pattern return null.
            static string ReadDocumentText(IUIAutomationElement element, int patternId)
            {
                var pattern = element.GetCurrentPattern(patternId) as IUIAutomationTextPattern;
                return pattern?.DocumentRange?.GetText(-1);
            }

            // Reads the range of a text child; elements without the text child pattern return null.
            static string ReadTextChild(IUIAutomationElement element)
            {
                var patternId = UIA_PatternIds.UIA_TextChildPatternId;
                var pattern = element.GetCurrentPattern(patternId) as IUIAutomationTextChildPattern;
                return pattern?.TextRange?.GetText(int.MaxValue);
            }
        }

        // Reads the toggle state as the UIA enumeration name; elements without the toggle pattern return null.
        private static string ReadToggle(IUIAutomationElement element)
        {
            // Ask for the toggle pattern, which check boxes and toggle buttons expose, and name its state.
            var pattern = element.GetCurrentPattern(UIA_PatternIds.UIA_TogglePatternId) as IUIAutomationTogglePattern;
            return pattern?.CurrentToggleState switch
            {
                ToggleState.ToggleState_On => "On",
                ToggleState.ToggleState_Off => "Off",
                ToggleState.ToggleState_Indeterminate => "Indeterminate",
                _ => null
            };
        }

        // Reads the value pattern value; elements without the value pattern return null.
        private static string ReadValue(IUIAutomationElement element)
        {
            // Ask for the value pattern, which edit boxes and many value controls expose.
            var pattern = element.GetCurrentPattern(UIA_PatternIds.UIA_ValuePatternId) as IUIAutomationValuePattern;
            return pattern?.CurrentValue;
        }
        #endregion
    }
}
