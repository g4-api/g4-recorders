using Microsoft.Extensions.Configuration;

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Common.Domain.Overlays
{
    /// <summary>
    /// Reads the recorder overlay settings from the <c>G4</c> configuration section and repairs every value the
    /// recorder cannot use.
    /// </summary>
    /// <remarks>
    /// The reader walks the configuration by hand instead of using the configuration binder for two reasons: the binder
    /// appends configured arrays to initialized defaults, and it cannot tell a missing condition operator list (every
    /// operator) from an empty one (no operator). The reader never throws for configuration content. Each repair is
    /// reported through the returned warnings, so a broken or missing <c>assertions.json</c> turns assertions off
    /// instead of stopping the recorder. One instance serves one read and owns the warnings it collects.
    /// </remarks>
    internal sealed class RecorderOverlaySettingsReader
    {
        #region *** Constants    ***
        // Names the configuration section that holds the overlay settings next to the recorder's own G4 settings.
        private const string SectionName = "G4";

        // Bounds the frame thickness so a typo can neither hide the frame nor cover the element.
        private const int MaximumThickness = 20;

        // Bounds the dwell wait so a typo can neither flash the chip on every pause nor make it unreachable.
        private const int MaximumWaitMilliseconds = 60000;

        // Sets the smallest dwell wait, which keeps the chip from appearing while the pointer passes over elements.
        private const int MinimumWaitMilliseconds = 250;
        #endregion

        #region *** Fields       ***
        // Collects one message per repaired value, in reading order, for the caller to log.
        private readonly List<string> _warnings = [];
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Clamps a dwell wait into the range the overlay accepts.
        /// </summary>
        /// <param name="waitMilliseconds">The configured or requested wait.</param>
        /// <returns>The wait, raised to the minimum or lowered to the maximum when it is outside the range.</returns>
        internal static int ClampWait(int waitMilliseconds)
        {
            // Keep the chip from flashing on every pause and from becoming unreachable.
            return Math.Clamp(value: waitMilliseconds, min: MinimumWaitMilliseconds, max: MaximumWaitMilliseconds);
        }

        /// <summary>
        /// Reads the overlay settings and returns them with one warning for each value that was repaired.
        /// </summary>
        /// <param name="configuration">The configuration root that holds the <c>G4</c> section.</param>
        /// <returns>The usable settings and the repair warnings, in configuration order.</returns>
        internal static (RecorderOverlaySettingsModel Settings, List<string> Warnings) Read(IConfiguration configuration)
        {
            // Require the configuration root, because every value below is read from it.
            ArgumentNullException.ThrowIfNull(argument: configuration);

            // Read every part with one reader so all repairs land in one warnings list.
            var reader = new RecorderOverlaySettingsReader();
            var section = configuration.GetSection(key: SectionName);
            var assertions = reader.ReadAssertions(section: section.GetSection(key: "Assertions"));
            var waits = reader.ReadWaits(section: section.GetSection(key: "Waits"));

            // Turn both chips off when nothing can be asserted or waited for, because the builder would open with no
            // condition to pick; a missing or unreadable assertions.json ends here, with one warning for both.
            var isVocabularyMissing = assertions.Conditions.Length == 0;
            if (isVocabularyMissing && (assertions.Enabled || waits.Enabled))
            {
                var message = "No assertion conditions are configured (assertions.json is missing or invalid); " +
                    "assertions and waits are off.";
                reader._warnings.Add(message);
                assertions.Enabled = false;
                waits.Enabled = false;
            }

            var settings = new RecorderOverlaySettingsModel
            {
                Target = reader.ReadTarget(section),
                Frame = reader.ReadFrame(section: section.GetSection(key: "Frame")),
                Assertions = assertions,
                Waits = waits
            };

            return (settings, reader._warnings);
        }

        /// <summary>
        /// Resolves a target mode to its canonical spelling.
        /// </summary>
        /// <param name="value">The configured or requested mode, in any case.</param>
        /// <returns>The canonical <see cref="RecorderTargetModes"/> value, or null for an unknown mode.</returns>
        internal static string ResolveTargetMode(string value)
        {
            // Compare against the known modes without regard to case, because the file is edited by hand.
            string[] modes = [RecorderTargetModes.Hover, RecorderTargetModes.Focused, RecorderTargetModes.Both];
            return Array.Find(
                array: modes,
                match: mode => string.Equals(mode, value?.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        // Reads the assertion builder settings. The builder turns off when no usable condition remains, because the
        // chip would open a builder with nothing to pick; a missing or unreadable assertions.json ends here.
        private RecorderAssertionSettingsModel ReadAssertions(IConfigurationSection section)
        {
            // Read the scalar switches first, keeping the defaults for absent or unreadable values.
            var defaults = new RecorderAssertionSettingsModel();
            var enabled = ReadBoolean(section, key: "Enabled", defaultValue: defaults.Enabled);
            var eventName = section["EventName"];
            var wait = ReadInteger(section, key: "WaitMilliseconds", defaultValue: defaults.WaitMilliseconds);

            // Keep the configured event name unless it is blank, because clients match assertion events by name.
            if (string.IsNullOrWhiteSpace(eventName))
            {
                eventName = defaults.EventName;
            }

            // Clamp the wait into the usable range so the chip neither flashes nor becomes unreachable.
            var clampedWait = ClampWait(wait);
            if (clampedWait != wait)
            {
                _warnings.Add($"{section.Path}:WaitMilliseconds {wait} is out of range; {clampedWait} is used.");
            }

            // Read the vocabulary; entries without a wire value are dropped because they cannot be sent. The caller
            // turns the chips off when no condition remains.
            var operators = ReadOperators(section: section.GetSection(key: "Operators"));
            var conditions = ReadConditions(section: section.GetSection(key: "Conditions"));

            return new RecorderAssertionSettingsModel
            {
                Conditions = conditions,
                Enabled = enabled,
                EventName = eventName.Trim(),
                Operators = operators,
                WaitMilliseconds = clampedWait
            };
        }

        // Reads a Boolean value, keeping the default and recording a warning for unreadable text.
        private bool ReadBoolean(IConfigurationSection section, string key, bool defaultValue)
        {
            // Absent values keep the default silently, because every value is optional.
            var text = section[key];
            if (string.IsNullOrWhiteSpace(text))
            {
                return defaultValue;
            }

            // Accept true and false in any case; anything else keeps the default.
            if (bool.TryParse(value: text.Trim(), out var value))
            {
                return value;
            }

            _warnings.Add($"{section.Path}:{key} '{text}' is not true or false; {defaultValue} is used.");
            return defaultValue;
        }

        // Reads the configured conditions in order. A condition without a wire value is dropped; a blank label shows
        // the wire value instead. A missing operator list means every operator, and an empty list means none, so the
        // reader checks whether the key exists rather than whether it has children.
        private RecorderAssertionConditionModel[] ReadConditions(IConfigurationSection section)
        {
            // Walk the conditions in configuration order, which is the order the builder lists them in.
            var conditions = new List<RecorderAssertionConditionModel>();
            foreach (var item in section.GetChildren())
            {
                // Drop an entry that names no condition, because the client could not map it.
                var value = item["Value"]?.Trim();
                if (string.IsNullOrEmpty(value))
                {
                    _warnings.Add($"{item.Path} has no Value and is ignored.");
                    continue;
                }

                // Distinguish an absent operator list from an empty one by the presence of the key itself.
                var isOperatorListPresent = item.GetChildren().Any(predicate: child =>
                    string.Equals(child.Key, "Operators", StringComparison.OrdinalIgnoreCase));
                var operators = isOperatorListPresent ? ReadValues(section: item.GetSection(key: "Operators")) : null;

                // Fill the display defaults so the builder never shows an empty entry.
                var label = item["Label"];
                conditions.Add(new RecorderAssertionConditionModel
                {
                    Label = string.IsNullOrWhiteSpace(label) ? value : label.Trim(),
                    Operators = operators,
                    RequiresAttribute = ReadBoolean(item, key: "RequiresAttribute", defaultValue: false),
                    RequiresExpected = ReadBoolean(item, key: "RequiresExpected", defaultValue: true),
                    Source = item["Source"]?.Trim(),
                    Value = value
                });
            }

            return [.. conditions];
        }

        // Reads the frame settings. An unreadable color keeps the default color and the thickness is clamped, so a
        // typo never hides the frame or covers the element.
        private RecorderFrameSettingsModel ReadFrame(IConfigurationSection section)
        {
            // Read every switch, keeping the defaults for absent values.
            var defaults = new RecorderFrameSettingsModel();
            var color = section["Color"];
            var thickness = ReadInteger(section, key: "Thickness", defaultValue: defaults.Thickness);

            // Keep the configured color only when it is a readable HTML color.
            var isColorValid = TestColor(color);
            if (!string.IsNullOrWhiteSpace(color) && !isColorValid)
            {
                _warnings.Add($"{section.Path}:Color '{color}' is not an HTML color; {defaults.Color} is used.");
            }

            // Clamp the thickness into the visible range.
            var clampedThickness = Math.Clamp(value: thickness, min: 1, max: MaximumThickness);
            if (clampedThickness != thickness)
            {
                _warnings.Add($"{section.Path}:Thickness {thickness} is out of range; {clampedThickness} is used.");
            }

            return new RecorderFrameSettingsModel
            {
                Color = isColorValid ? color.Trim() : defaults.Color,
                Enabled = ReadBoolean(section, key: "Enabled", defaultValue: defaults.Enabled),
                ExcludeFromCapture = ReadBoolean(
                    section,
                    key: "ExcludeFromCapture",
                    defaultValue: defaults.ExcludeFromCapture),
                Thickness = clampedThickness
            };
        }

        // Reads an integer value, keeping the default and recording a warning for unreadable text.
        private int ReadInteger(IConfigurationSection section, string key, int defaultValue)
        {
            // Absent values keep the default silently, because every value is optional.
            var text = section[key];
            if (string.IsNullOrWhiteSpace(text))
            {
                return defaultValue;
            }

            // Accept invariant integers only, so the file reads the same on every machine culture.
            var isNumber = int.TryParse(
                s: text.Trim(),
                style: NumberStyles.Integer,
                provider: CultureInfo.InvariantCulture,
                result: out var value);
            if (isNumber)
            {
                return value;
            }

            _warnings.Add($"{section.Path}:{key} '{text}' is not a whole number; {defaultValue} is used.");
            return defaultValue;
        }

        // Reads the configured operators in order, dropping entries without a wire value.
        private RecorderAssertionOperatorModel[] ReadOperators(IConfigurationSection section)
        {
            // Walk the operators in configuration order, which is the order the builder lists them in.
            var operators = new List<RecorderAssertionOperatorModel>();
            foreach (var item in section.GetChildren())
            {
                // Drop an entry that names no operator, because the client could not map it.
                var value = item["Value"]?.Trim();
                if (string.IsNullOrEmpty(value))
                {
                    _warnings.Add($"{item.Path} has no Value and is ignored.");
                    continue;
                }

                // Show the wire value when no label is configured.
                var label = item["Label"];
                operators.Add(new RecorderAssertionOperatorModel
                {
                    Label = string.IsNullOrWhiteSpace(label) ? value : label.Trim(),
                    Value = value
                });
            }

            return [.. operators];
        }

        // Reads the target mode, accepting the documented values in any case and falling back to Hover.
        private string ReadTarget(IConfigurationSection section)
        {
            // Absent values keep the default silently.
            var text = section["Target"]?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                return RecorderTargetModes.Hover;
            }

            // Return the canonical spelling of a known mode so later comparisons can be exact.
            var mode = ResolveTargetMode(text);
            if (mode != null)
            {
                return mode;
            }

            _warnings.Add($"{section.Path}:Target '{text}' is not Hover, Focused or Both; Hover is used.");
            return RecorderTargetModes.Hover;
        }

        // Reads the wait settings. Waits share the assertion vocabulary, so the caller turns them off when no condition
        // is configured. The timeout has no upper limit, because some applications take many minutes to finish a step;
        // a timeout of zero or less cannot hold replay, so it falls back to the default with a warning.
        private RecorderWaitSettingsModel ReadWaits(IConfigurationSection section)
        {
            // Read the switches, keeping the defaults for absent or unreadable values.
            var defaults = new RecorderWaitSettingsModel();
            var enabled = ReadBoolean(section, key: "Enabled", defaultValue: defaults.Enabled);
            var eventName = section["EventName"];
            var timeout = ReadInteger(section, key: "TimeoutMilliseconds", defaultValue: defaults.TimeoutMilliseconds);

            // Keep the configured event name unless it is blank, because clients map wait events by name.
            if (string.IsNullOrWhiteSpace(eventName))
            {
                eventName = defaults.EventName;
            }

            // Replace a timeout that cannot hold replay, and say so; large values are kept as they are.
            if (timeout <= 0)
            {
                var message = $"{section.Path}:TimeoutMilliseconds {timeout} is not greater than zero; " +
                    $"{defaults.TimeoutMilliseconds} is used.";
                _warnings.Add(message);
                timeout = defaults.TimeoutMilliseconds;
            }

            // Return the repaired values; the caller turns waits off when the vocabulary is missing.
            return new RecorderWaitSettingsModel
            {
                Enabled = enabled,
                EventName = eventName.Trim(),
                TimeoutMilliseconds = timeout
            };
        }

        // Reads the non-blank values of a configuration list in order, trimmed.
        private static string[] ReadValues(IConfigurationSection section)
        {
            // Keep the configured order and drop blank entries, which name nothing.
            return section
                .GetChildren()
                .Select(child => child.Value?.Trim())
                .Where(value => !string.IsNullOrEmpty(value))
                .ToArray();
        }

        // Tests whether a text is an HTML color the overlay can paint.
        private static bool TestColor(string value)
        {
            // Treat blank text as unreadable so the default color applies.
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            // Let the framework parser decide, and treat a parser failure or an empty color as unreadable.
            try
            {
                return !ColorTranslator.FromHtml(htmlColor: value.Trim()).IsEmpty;
            }
            catch (Exception)
            {
                return false;
            }
        }
        #endregion
    }
}
