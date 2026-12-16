/**
 * Live check of the assertion and wait builder: would the step pass against the element right now?
 *
 * The builder shows one line under its fields, "Passes now" or "Fails now", so the user sees the
 * effect of a condition, an operator and an expected value before adding the step.
 *
 * @remarks
 * Loaded as a content script in every frame, before the overlay view. Compute-only and stateless.
 * The verdict is a hint, not a promise: replay evaluates the step with the G4 engine, whose
 * regular expressions are .NET expressions, while this module uses the browser's. A value the
 * check cannot judge gives no verdict instead of a guess.
 */
(function initializeStepCheckModule(globalScope) {
    // Create or reuse the single extension namespace shared across every context.
    const namespace = globalScope.g4Recorder = globalScope.g4Recorder || {};

    // The verdicts of a check.
    const VERDICTS = Object.freeze({
        fails: "Fails",
        invalid: "Invalid",
        none: "None",
        passes: "Passes"
    });

    // The conditions that only ask whether the element is there. The builder is open on a live
    // element, so the first holds and the second does not.
    const PRESENCE_VERDICTS = Object.freeze({
        ElementExists: VERDICTS.passes,
        ElementNotExists: VERDICTS.fails
    });

    /**
     * Judges a step against the live value of its element.
     *
     * @remarks
     * Compute-only. A condition without an expected value is judged by its source, which reads
     * "true" exactly when the condition holds. Every other condition compares the live value
     * with the expected one through the operator.
     *
     * @param {object} check Check inputs.
     * @param {string|null} check.actual The live value, or null when there is none.
     * @param {object} check.condition The condition model of the recorder vocabulary.
     * @param {string} check.expected The expected value the user typed.
     * @param {string} check.operator The operator value, or an empty string for none.
     * @returns {string} One of the VERDICTS values.
     */
    function getVerdict(check) {
        const { actual, condition, expected, operator } = check;

        // A condition that only asks for presence needs no value at all.
        const presenceVerdict = PRESENCE_VERDICTS[condition.value];

        if (presenceVerdict && condition.requiresExpected === false) {
            return presenceVerdict;
        }

        // Everything else needs a live value; a protected or missing one cannot be judged.
        if (typeof actual !== "string") {
            return VERDICTS.none;
        }

        // A state condition holds exactly when its source reads "true".
        if (condition.requiresExpected === false) {
            return actual === "true"
                ? VERDICTS.passes
                : VERDICTS.fails;
        }

        return getComparisonVerdict({ actual, expected, operator });
    }

    /**
     * Compares a live value with an expected value through an operator.
     *
     * @param {object} comparison Comparison inputs ({ actual, expected, operator }).
     * @returns {string} One of the VERDICTS values; none for an unknown operator or a number
     *   comparison of text that is no number.
     */
    function getComparisonVerdict(comparison) {
        const { actual, expected, operator } = comparison;

        // Each operator is one test that answers true, false, or null when it cannot judge.
        const tests = {
            Equal: () => actual === expected,
            Greater: () => testNumbers(actual, expected, (left, right) => left > right),
            GreaterEqual: () => testNumbers(actual, expected, (left, right) => left >= right),
            Lower: () => testNumbers(actual, expected, (left, right) => left < right),
            LowerEqual: () => testNumbers(actual, expected, (left, right) => left <= right),
            Match: () => new RegExp(expected).test(actual),
            NotEqual: () => actual !== expected,
            NotMatch: () => !new RegExp(expected).test(actual)
        };
        const test = tests[operator];

        if (!test) {
            return VERDICTS.none;
        }

        // Only a regular expression can throw here, for a pattern that does not compile.
        try {
            const isPassed = test();

            if (isPassed === null) {
                return VERDICTS.none;
            }

            return isPassed
                ? VERDICTS.passes
                : VERDICTS.fails;
        } catch {
            return VERDICTS.invalid;
        }
    }

    /**
     * Compares two texts as numbers.
     *
     * @param {string} actualText The live value.
     * @param {string} expectedText The expected value.
     * @param {(left: number, right: number) => boolean} compare The number comparison.
     * @returns {boolean|null} The result, or null when either text is not a number.
     */
    function testNumbers(actualText, expectedText, compare) {
        const isBlank = actualText.trim() === "" || expectedText.trim() === "";
        const actualNumber = Number(actualText);
        const expectedNumber = Number(expectedText);
        const isComparable = !isBlank && Number.isFinite(actualNumber) && Number.isFinite(expectedNumber);

        return isComparable
            ? compare(actualNumber, expectedNumber)
            : null;
    }

    // Expose the check on the shared namespace.
    namespace.stepCheck = {
        VERDICTS,
        getVerdict
    };
})(globalThis);
