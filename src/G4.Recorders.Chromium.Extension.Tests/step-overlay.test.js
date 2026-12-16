/**
 * Step overlay test for the G4 Chromium Recorder extension.
 *
 * Proves the in-page overlay end to end without a browser extension: the value readers, the
 * frame, the chip after the rest, the builder fields of each kind of condition, the mode switch,
 * the live check, the step an `Add` hands over, and that the overlay's own events are told apart
 * from page events.
 *
 * @remarks
 * Run through run-step-overlay.mjs, which starts headless Chrome and reads the JSON this script
 * writes into the page. The overlay modules are loaded by the test page in their manifest order.
 * The shadow root is opened for the test, so the checks can read the overlay; the extension
 * keeps it closed.
 */
(function initializeStepOverlayTest(globalScope) {
    const { elementValues, stepCheck, stepOverlay } = globalScope.g4Recorder;

    // The rest before the chip, short enough for a fast test and long enough to observe.
    const CHIP_WAIT_MILLISECONDS = 60;

    // The overlay settings as the recorder sends them, with a small vocabulary of each kind.
    const OVERLAY_SETTINGS = {
        assertions: {
            conditions: [
                { label: "Text", operators: ["Equal", "NotEqual"], source: "Text", value: "ElementText" },
                { label: "Attribute", operators: ["Equal"], requiresAttribute: true, value: "ElementAttribute" },
                { label: "Exists", operators: [], requiresExpected: false, value: "ElementExists" },
                { label: "Disabled", operators: [], requiresExpected: false, source: "IsDisabled", value: "ElementDisabled" }
            ],
            enabled: true,
            eventName: "Assert",
            operators: [{ label: "equals", value: "Equal" }, { label: "does not equal", value: "NotEqual" }],
            waitMilliseconds: CHIP_WAIT_MILLISECONDS
        },
        frame: { color: "#00B4FF", enabled: true, thickness: 2 },
        target: "Hover",
        waits: { enabled: true, eventName: "WaitFlow", timeoutMilliseconds: 10000 }
    };

    // The checks, collected in run order and published as one JSON document.
    const checks = [];

    // The steps the overlay handed over, and the element the pointer is on for the resolver.
    const addedSteps = [];
    let pointedElement = null;

    /**
     * Records one check.
     *
     * @param {string} name What the check proves.
     * @param {boolean} isPassed Whether it held.
     * @returns {void}
     */
    function addCheck(name, isPassed) {
        checks.push({ isPassed: isPassed === true, name });
    }

    /**
     * Finds one overlay element by its test id inside the opened shadow root.
     *
     * @param {object} overlay The overlay controller under test.
     * @param {string} testId The data-test-id of the element.
     * @returns {Element|null} The element, or null when the overlay is not mounted.
     */
    function getOverlayElement(overlay, testId) {
        const shadowRoot = overlay.getHost().shadowRoot;

        return shadowRoot.querySelector(`[data-test-id="${testId}"]`);
    }

    /**
     * Moves the pointer onto an element the way a user does, as far as the overlay can tell.
     *
     * @param {Element} element The element to point at.
     * @returns {void}
     */
    function invokePointerMove(element) {
        const bounds = element.getBoundingClientRect();

        pointedElement = element;
        element.dispatchEvent(new MouseEvent("mousemove", {
            bubbles: true,
            clientX: bounds.left + 2,
            clientY: bounds.top + 2,
            composed: true
        }));
    }

    /**
     * Rests the pointer on an element until the chip appears, then opens the builder.
     *
     * @param {object} overlay The overlay controller under test.
     * @param {Element} element The element to open the builder on.
     * @param {string} partTestId The test id of the chip part to press.
     * @returns {Promise<void>} Resolves once the builder is open.
     */
    async function openBuilder(overlay, element, partTestId) {
        // Leave the previous element first, so the chip is not held back by an earlier dismissal.
        invokePointerMove(document.getElementById("fixture"));
        invokePointerMove(element);

        await waitFor(CHIP_WAIT_MILLISECONDS * 3);

        getOverlayElement(overlay, partTestId).click();
    }

    /**
     * Selects a condition in the open builder the way the list reports a user's choice.
     *
     * @param {object} overlay The overlay controller under test.
     * @param {string} conditionValue The condition value to select.
     * @returns {void}
     */
    function setCondition(overlay, conditionValue) {
        const select = getOverlayElement(overlay, "recorder-overlay-builder-condition-select");

        select.value = conditionValue;
        select.dispatchEvent(new Event("change", { bubbles: true }));
    }

    /**
     * Checks the value readers against the fixture elements.
     *
     * @returns {void}
     */
    function testElementValues() {
        const status = document.getElementById("status-text");
        const customer = document.getElementById("customer-name");
        const submit = document.getElementById("submit-order");
        const newsletter = document.getElementById("newsletter");

        // A typed value is read from the live property, not from the markup attribute.
        customer.value = "Dana Smith";

        addCheck("Text source reads the rendered text", elementValues.getSourceValue(status, "Text") === "Order received");
        addCheck("TextLength source reads its length", elementValues.getSourceValue(status, "TextLength") === "14");
        addCheck("An unknown source reads no value", elementValues.getSourceValue(status, "Unknown") === null);
        addCheck("The value attribute reads the typed value", elementValues.getAttributeValue(customer, "value") === "Dana Smith");
        addCheck("A boolean attribute reads true", elementValues.getAttributeValue(submit, "disabled") === "true");
        addCheck("A missing attribute reads no value", elementValues.getAttributeValue(status, "href") === null);
        addCheck("IsDisabled reads true on a disabled button", elementValues.getSourceValue(submit, "IsDisabled") === "true");
        addCheck("IsSelected reads true on a checked box", elementValues.getSourceValue(newsletter, "IsSelected") === "true");
        addCheck("IsVisible reads true on a shown element", elementValues.getSourceValue(status, "IsVisible") === "true");
        addCheck("A password field is sensitive", elementValues.testSensitiveElement(document.getElementById("customer-secret")));
        addCheck("The caption names the tag and the id", elementValues.getElementCaption(status, "") === "p #status-text");
        addCheck("Suggested attributes start with value", elementValues.getAttributeNames(customer)[0] === "value");

        customer.value = "Dana";
    }

    /**
     * Checks the verdicts of the live check.
     *
     * @returns {void}
     */
    function testStepCheck() {
        const text = { operators: ["Equal"], source: "Text", value: "ElementText" };
        const state = { operators: [], requiresExpected: false, source: "IsDisabled", value: "ElementDisabled" };
        const exists = { operators: [], requiresExpected: false, value: "ElementExists" };
        const count = { operators: ["Equal"], value: "ElementCount" };
        const getVerdict = (condition, operator, expected, actual) => stepCheck.getVerdict({
            actual,
            condition,
            expected,
            operator
        });

        addCheck("Equal passes on the same text", getVerdict(text, "Equal", "Order", "Order") === "Passes");
        addCheck("Equal fails on other text", getVerdict(text, "Equal", "Order", "Loaded") === "Fails");
        addCheck("Match passes on a matching pattern", getVerdict(text, "Match", "^Ord", "Order") === "Passes");
        addCheck("A broken pattern is invalid", getVerdict(text, "Match", "(", "Order") === "Invalid");
        addCheck("Greater compares numbers", getVerdict(text, "Greater", "9", "14") === "Passes");
        addCheck("Greater cannot judge text", getVerdict(text, "Greater", "nine", "14") === "None");
        addCheck("A state passes when its source reads true", getVerdict(state, "", "", "true") === "Passes");
        addCheck("A state fails when its source reads false", getVerdict(state, "", "", "false") === "Fails");
        addCheck("Exists passes on a live element", getVerdict(exists, "", "", null) === "Passes");
        addCheck("A step without a value gets no verdict", getVerdict(count, "Equal", "1", null) === "None");
    }

    /**
     * Checks the frame, the chip, the builder and the steps it hands over.
     *
     * @returns {Promise<void>} Resolves once every overlay check ran.
     */
    async function testOverlay() {
        const overlay = stepOverlay.newStepOverlay({
            onStepAdded: (addition) => addedSteps.push(addition),
            resolveElementFromPoint: () => pointedElement,
            resolveFocusedElement: () => null,
            shadowMode: "open"
        });
        const status = document.getElementById("status-text");

        // Without settings nothing is drawn, whatever the pointer does.
        invokePointerMove(status);
        addCheck("No settings draw nothing", !overlay.getHost().isConnected);

        // With settings the frame follows the pointer at once and the chip follows the rest.
        overlay.setSettings(OVERLAY_SETTINGS);
        invokePointerMove(document.getElementById("fixture"));
        invokePointerMove(status);
        addCheck("The frame is mounted on the first target", overlay.getHost().isConnected);
        addCheck("The chip waits for the rest", getOverlayElement(overlay, "recorder-overlay-chip").hidden);

        await waitFor(CHIP_WAIT_MILLISECONDS * 3);

        addCheck("The chip appears after the rest", !getOverlayElement(overlay, "recorder-overlay-chip").hidden);
        addCheck("The chip names the element",
            getOverlayElement(overlay, "recorder-overlay-chip-caption").textContent === "p #status-text");
        addCheck("A chip part shows its icon and no plus sign",
            getOverlayElement(overlay, "recorder-overlay-chip-assert-button").textContent === "Assert"
            && getOverlayElement(overlay, "recorder-overlay-chip-assert-button").querySelector("svg") !== null);

        // A key press dismisses the chip and keeps it away from the element.
        document.dispatchEvent(new KeyboardEvent("keydown", { bubbles: true, code: "ShiftLeft", key: "Shift" }));
        document.dispatchEvent(new KeyboardEvent("keyup", { bubbles: true, code: "ShiftLeft", key: "Shift" }));

        await waitFor(CHIP_WAIT_MILLISECONDS * 3);

        addCheck("A key press keeps the chip away", getOverlayElement(overlay, "recorder-overlay-chip").hidden);

        // The assert part opens the builder with the live text as the suggestion.
        await openBuilder(overlay, status, "recorder-overlay-chip-assert-button");

        const expectedInput = getOverlayElement(overlay, "recorder-overlay-builder-expected-input");
        const addButton = getOverlayElement(overlay, "recorder-overlay-builder-add-button");

        addCheck("The builder opens", !getOverlayElement(overlay, "recorder-overlay-builder").hidden);
        addCheck("Expected is prefilled from the element", expectedInput.value === "Order received");

        // The live check judges the step as the user edits it, in words and color only.
        const verdictElement = getOverlayElement(overlay, "recorder-overlay-builder-check-verdict");

        addCheck("The live check passes on the suggested value", verdictElement.textContent === "Passes now"
            && verdictElement.classList.contains("overlay-check-passes"));
        expectedInput.value = "Order lost";
        expectedInput.dispatchEvent(new Event("input", { bubbles: true }));
        addCheck("The live check fails on another value", verdictElement.textContent === "Fails now"
            && verdictElement.classList.contains("overlay-check-fails"));
        expectedInput.value = "Order received";
        expectedInput.dispatchEvent(new Event("input", { bubbles: true }));

        // The switch in the title bar changes the step type and keeps the fields.
        const timeoutInput = getOverlayElement(overlay, "recorder-overlay-builder-timeout-input");

        getOverlayElement(overlay, "recorder-overlay-builder-wait-mode-button").click();
        addCheck("The switch shows the timeout in wait mode", timeoutInput.closest("[hidden]") === null
            && expectedInput.value === "Order received");
        addCheck("A wait that holds reads Met now", verdictElement.textContent === "Met now"
            && verdictElement.classList.contains("overlay-check-passes"));
        expectedInput.value = "Order lost";
        expectedInput.dispatchEvent(new Event("input", { bubbles: true }));
        addCheck("A wait that does not hold yet is pending, not failed", verdictElement.textContent === "Not met yet"
            && verdictElement.classList.contains("overlay-check-pending")
            && !verdictElement.classList.contains("overlay-check-fails"));
        expectedInput.value = "Order received";
        expectedInput.dispatchEvent(new Event("input", { bubbles: true }));
        getOverlayElement(overlay, "recorder-overlay-builder-assert-mode-button").click();
        addCheck("The switch hides the timeout in assertion mode", timeoutInput.closest("[hidden]") !== null
            && verdictElement.textContent === "Passes now");
        addCheck("The builder has no Cancel button",
            getOverlayElement(overlay, "recorder-overlay-builder-cancel-button") === null);

        // The overlay's own events are told apart from page events.
        const ownEvent = new MouseEvent("click", { bubbles: true, composed: true });
        let isOwnEvent = false;

        document.addEventListener("click", (domEvent) => { isOwnEvent = overlay.testOwnEvent(domEvent); }, { capture: true, once: true });
        getOverlayElement(overlay, "recorder-overlay-builder").dispatchEvent(ownEvent);
        addCheck("A builder event is the overlay's own", isOwnEvent);

        // An attribute condition needs its name before it can be added.
        setCondition(overlay, "ElementAttribute");

        const attributeInput = getOverlayElement(overlay, "recorder-overlay-builder-attribute-input");

        addCheck("Add waits for the attribute name", addButton.disabled);
        setCondition(overlay, "ElementText");
        addButton.click();

        const textStep = addedSteps[0];

        addCheck("Add hands over the text step", Boolean(textStep)
            && textStep.element === status
            && textStep.eventName === "Assert"
            && textStep.step.mode === "Assertion"
            && textStep.step.condition === "ElementText"
            && textStep.step.operator === "Equal"
            && textStep.step.expected === "Order received"
            && textStep.step.actual === "Order received");
        addCheck("Add closes the builder", getOverlayElement(overlay, "recorder-overlay-builder").hidden);

        // An attribute step names its attribute and reads its live value.
        await openBuilder(overlay, document.getElementById("help-link"), "recorder-overlay-chip-assert-button");
        setCondition(overlay, "ElementAttribute");
        attributeInput.value = "href";
        attributeInput.dispatchEvent(new Event("input", { bubbles: true }));
        addButton.click();

        const attributeStep = addedSteps[1];

        addCheck("An attribute step carries the attribute and its value", Boolean(attributeStep)
            && attributeStep.step.attribute === "href"
            && attributeStep.step.expected === "https://example.com/help");

        // A state condition takes neither operator nor expected value; a wait adds its timeout.
        await openBuilder(overlay, document.getElementById("submit-order"), "recorder-overlay-chip-wait-button");
        setCondition(overlay, "ElementDisabled");
        addButton.click();

        const waitStep = addedSteps[2];

        addCheck("A wait step carries its timeout and no operator", Boolean(waitStep)
            && waitStep.eventName === "WaitFlow"
            && waitStep.step.mode === "Wait"
            && waitStep.step.timeoutMilliseconds === 10000
            && waitStep.step.actual === "true"
            && !("operator" in waitStep.step)
            && !("expected" in waitStep.step));

        // A password field is never read or suggested.
        await openBuilder(overlay, document.getElementById("customer-secret"), "recorder-overlay-chip-assert-button");
        addCheck("A password is not suggested", expectedInput.value === "");
        addButton.click();
        addCheck("A password step carries no actual value", Boolean(addedSteps[3]) && !("actual" in addedSteps[3].step));

        // Losing the settings removes the overlay from the page.
        overlay.setSettings(null);
        addCheck("No settings remove the overlay", !overlay.getHost().isConnected);
    }

    /**
     * Waits for a number of milliseconds.
     *
     * @param {number} milliseconds How long to wait.
     * @returns {Promise<void>} Resolves after the delay.
     */
    function waitFor(milliseconds) {
        return new Promise((resolve) => {
            globalScope.setTimeout(resolve, milliseconds);
        });
    }

    /**
     * Runs every check and publishes the result for the runner.
     *
     * @returns {Promise<void>} Resolves once the result is written into the page.
     */
    async function onTestPageLoaded() {
        const result = { checks, error: "" };

        // A check that throws is a failed run; the runner reports the reason.
        try {
            testElementValues();
            testStepCheck();
            await testOverlay();
        } catch (error) {
            result.error = error instanceof Error
                ? error.message
                : "The test threw a value that is not an error.";
        }

        // Publish URI-encoded, so no character of the result can end the script element early.
        document.getElementById("overlay-results").textContent = encodeURIComponent(JSON.stringify(result));
    }

    // Start when the whole page, including the overlay modules, has loaded.
    globalScope.addEventListener("load", onTestPageLoaded);
})(globalThis);
