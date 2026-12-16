using System;
using System.Globalization;
using System.Text.RegularExpressions;

using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Uia.Domain.Overlays
{
    /// <summary>
    /// Judges whether an assertion or a wait would pass against the live value of its element right now.
    /// </summary>
    /// <remarks>
    /// The builder shows the verdict under its fields, so the user sees the effect of a condition, an operator and an
    /// expected value before adding the step. The verdict is a hint: replay evaluates the step with the G4 engine. A
    /// step the check cannot judge, such as a count or a value that was never read, gets no verdict instead of a guess.
    /// The class is stateless and safe to call from any thread.
    /// </remarks>
    internal static class OverlayStepCheck
    {
        #region *** Constants    ***
        /// <summary>
        /// The step does not hold against the live value.
        /// </summary>
        internal const string Fails = "Fails";

        /// <summary>
        /// The expected value is a regular expression that does not compile.
        /// </summary>
        internal const string Invalid = "Invalid";

        /// <summary>
        /// The step cannot be judged: there is no live value, the operator is unknown, or a number is not a number.
        /// </summary>
        internal const string None = "None";

        /// <summary>
        /// The step holds against the live value.
        /// </summary>
        internal const string Passes = "Passes";

        // Names the condition that only asks whether the element is there, which holds while the builder is open on it.
        private const string ExistsCondition = "ElementExists";

        // Names the condition that asks whether the element is gone, which never holds while the builder is open on it.
        private const string NotExistsCondition = "ElementNotExists";

        // Limits one regular expression match, so a pattern that backtracks without end never freezes the builder.
        private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(250);
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Judges a step against the live value of its element.
        /// </summary>
        /// <param name="options">The condition, the operator, the expected value and the live value.</param>
        /// <returns>
        /// <see cref="Passes"/>, <see cref="Fails"/>, <see cref="Invalid"/> for a regular expression that does not
        /// compile, or <see cref="None"/> when the step cannot be judged.
        /// </returns>
        /// <exception cref="ArgumentNullException">The options are missing.</exception>
        internal static string GetVerdict(CheckOptions options)
        {
            // Require the inputs; a missing condition inside them simply cannot be judged.
            ArgumentNullException.ThrowIfNull(argument: options);
            var condition = options.Condition;
            if (condition == null)
            {
                return None;
            }

            // A condition that only asks for presence needs no value: the builder is open on a live element.
            var isPresenceCondition = !condition.RequiresExpected && string.IsNullOrWhiteSpace(condition.Source);
            if (isPresenceCondition)
            {
                return GetPresenceVerdict(conditionValue: condition.Value);
            }

            // Everything else needs a live value; a protected or missing one cannot be judged.
            if (options.Actual == null)
            {
                return None;
            }

            // A state condition holds exactly when its source reads true.
            if (!condition.RequiresExpected)
            {
                return string.Equals(options.Actual, bool.TrueString, StringComparison.OrdinalIgnoreCase) ? Passes : Fails;
            }

            return GetComparisonVerdict(options);
        }

        // Compares the live value with the expected one through the operator. Text operators compare exactly; number
        // operators need both sides to be numbers; a pattern that does not compile is invalid, and one that runs out
        // of time cannot be judged.
        private static string GetComparisonVerdict(CheckOptions options)
        {
            var actual = options.Actual;
            var expected = options.Expected ?? string.Empty;
            try
            {
                bool? isPassed = options.Operator switch
                {
                    "Equal" => string.Equals(actual, expected, StringComparison.Ordinal),
                    "NotEqual" => !string.Equals(actual, expected, StringComparison.Ordinal),
                    "Match" => Regex.IsMatch(actual, expected, RegexOptions.None, MatchTimeout),
                    "NotMatch" => !Regex.IsMatch(actual, expected, RegexOptions.None, MatchTimeout),
                    "Greater" => TestNumbers(actual, expected, compare: (left, right) => left > right),
                    "GreaterEqual" => TestNumbers(actual, expected, compare: (left, right) => left >= right),
                    "Lower" => TestNumbers(actual, expected, compare: (left, right) => left < right),
                    "LowerEqual" => TestNumbers(actual, expected, compare: (left, right) => left <= right),
                    _ => null
                };

                // Report what the operator decided; an operator that could not decide gives no verdict.
                if (isPassed == null)
                {
                    return None;
                }

                return isPassed.Value ? Passes : Fails;
            }
            catch (ArgumentException)
            {
                // The expected value is no regular expression.
                return Invalid;
            }
            catch (RegexMatchTimeoutException)
            {
                // The pattern is too slow on this value to judge it here.
                return None;
            }
        }

        // Gets the verdict of a condition that only asks whether the element is there. Any other condition without a
        // source, such as a count, cannot be judged from the builder.
        private static string GetPresenceVerdict(string conditionValue)
        {
            if (string.Equals(conditionValue, ExistsCondition, StringComparison.OrdinalIgnoreCase))
            {
                return Passes;
            }

            return string.Equals(conditionValue, NotExistsCondition, StringComparison.OrdinalIgnoreCase) ? Fails : None;
        }

        // Compares two texts as numbers in the invariant culture; null when either text is not a number.
        private static bool? TestNumbers(string actual, string expected, Func<double, double, bool> compare)
        {
            const NumberStyles Style = NumberStyles.Float;
            var culture = CultureInfo.InvariantCulture;
            var isActualNumber = double.TryParse(s: actual, style: Style, provider: culture, result: out var left);
            var isExpectedNumber = double.TryParse(s: expected, style: Style, provider: culture, result: out var right);
            var isComparable = isActualNumber && isExpectedNumber && double.IsFinite(left) && double.IsFinite(right);

            return isComparable ? compare(arg1: left, arg2: right) : null;
        }
        #endregion

        #region *** Nested Types ***
        /// <summary>
        /// The inputs of one check: the step as the builder describes it and the live value it is judged on.
        /// </summary>
        internal sealed class CheckOptions
        {
            /// <summary>
            /// Gets the live value of the element, or null when it was never read or the element does not expose it.
            /// </summary>
            internal string Actual { get; init; }

            /// <summary>
            /// Gets the selected condition of the recorder vocabulary, or null when none is selected.
            /// </summary>
            internal RecorderAssertionConditionModel Condition { get; init; }

            /// <summary>
            /// Gets the expected value the user typed; null reads as empty text.
            /// </summary>
            internal string Expected { get; init; }

            /// <summary>
            /// Gets the operator value, or null when the condition takes none.
            /// </summary>
            internal string Operator { get; init; }
        }
        #endregion
    }
}
