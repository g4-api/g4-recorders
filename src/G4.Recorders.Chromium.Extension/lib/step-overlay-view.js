/**
 * View of the in-page recorder overlay: the target frame, the chip and the builder.
 *
 * The Chromium recorder mirrors the overlay of the UIA recorder. A frame marks the element the
 * recorder targets, a chip that names the element and offers `Assert` and `Wait` appears when the
 * pointer rests on it, and either chip part opens the builder that records an assertion or a wait
 * step. The builder switches between the two modes in its title bar and shows, under its fields,
 * whether the step would pass against the element right now. This module owns
 * the DOM of those three pieces and nothing else: it draws what it is told and reports what the
 * user did. The overlay controller decides when to show them and what a step becomes.
 *
 * @remarks
 * Loaded as a content script in every frame, after the style sheet module. The overlay lives in
 * one host element with a closed shadow root, so page styles cannot reach it and page scripts
 * cannot read the builder. The host is placed in the browser's top layer when the popover API is
 * available, which keeps the overlay above page dialogs; otherwise it relies on the highest
 * stacking order. A modal dialog makes everything outside it inert, so while the target is inside
 * one the host is mounted inside that dialog, where it stays clickable. Every style is applied through the CSS object model, never through markup, so
 * a strict page content security policy does not block it. Events that start inside the overlay
 * stop at its root, so page shortcuts do not react to typing in the builder.
 */
(function initializeStepOverlayViewModule(globalScope) {
    // Create or reuse the single extension namespace shared across every context.
    const namespace = globalScope.g4Recorder = globalScope.g4Recorder || {};

    // The style sheet, the icons and the live check are owned by their own modules, loaded before
    // this one.
    const { stepCheck, stepOverlayIcons, stepOverlayStyles } = namespace;

    // The step types, which are also the `type` of the recorded event and the mode of the builder.
    const STEP_MODES = Object.freeze({
        assertion: "Assertion",
        wait: "Wait"
    });

    // The tag of the overlay host. A hyphenated name can never collide with a native element.
    const HOST_TAG_NAME = "g4-recorder-overlay";

    // The gap, in pixels, kept between the builder and the element or the viewport edge.
    const BUILDER_GAP_PIXELS = 8;

    // How far the timeout field steps with its arrow buttons, the arrow keys and the wheel.
    const TIMEOUT_STEP_MILLISECONDS = 1000;

    // What the live check line shows instead of a value.
    const ACTUAL_TEXTS = Object.freeze({
        empty: "The current value is empty.",
        missing: "No current value.",
        sensitive: "Protected field: never read."
    });

    // The wording and the style class of each verdict of the live check, by builder mode. The color
    // alone tells the verdicts apart next to the words; no mark is drawn. A verdict without an entry
    // shows none. A wait that does not hold yet is the usual state before the wait is over, so it
    // is worded as pending and drawn in the dimmed color instead of the failure color.
    const VERDICT_VIEWS = Object.freeze({
        [STEP_MODES.assertion]: Object.freeze({
            [stepCheck.VERDICTS.fails]: { className: "overlay-check-fails", text: "Fails now" },
            [stepCheck.VERDICTS.invalid]: { className: "overlay-check-fails", text: "Invalid pattern" },
            [stepCheck.VERDICTS.passes]: { className: "overlay-check-passes", text: "Passes now" }
        }),
        [STEP_MODES.wait]: Object.freeze({
            [stepCheck.VERDICTS.fails]: { className: "overlay-check-pending", text: "Not met yet" },
            [stepCheck.VERDICTS.invalid]: { className: "overlay-check-fails", text: "Invalid pattern" },
            [stepCheck.VERDICTS.passes]: { className: "overlay-check-passes", text: "Met now" }
        })
    });

    // The accessible name of the builder in each mode.
    const BUILDER_NAMES = Object.freeze({
        [STEP_MODES.assertion]: "Add assertion",
        [STEP_MODES.wait]: "Add wait"
    });

    // A whole number without a sign, which is what the timeout field accepts. Linear: anchored, one
    // character class with a single quantifier.
    const WHOLE_NUMBER_PATTERN = /^\d+$/;

    // The message shown when the element left the page while the builder was open.
    const DETACHED_MESSAGE = "The element is no longer on the page.";

    // The events that stop at the overlay root, so the page never reacts to the builder.
    const ISOLATED_EVENT_NAMES = [
        "change",
        "click",
        "contextmenu",
        "dblclick",
        "input",
        "keydown",
        "keypress",
        "keyup",
        "mousedown",
        "mouseup",
        "pointerdown",
        "pointerup",
        "wheel"
    ];

    // The inline styles of the host. Each is set as important, so a page rule that matches every
    // element cannot move, hide or restyle the overlay. `all` comes first and resets the rest.
    const HOST_STYLES = [
        ["all", "initial"],
        ["position", "fixed"],
        ["inset", "0"],
        ["display", "block"],
        ["width", "100vw"],
        ["height", "100vh"],
        ["margin", "0"],
        ["padding", "0"],
        ["border", "0"],
        ["background", "transparent"],
        ["overflow", "visible"],
        ["pointer-events", "none"],
        ["z-index", "2147483647"]
    ];

    /**
     * Creates the overlay view of one frame.
     *
     * @remarks
     * Owns the host element, its shadow tree and the builder state of this frame. Nothing is
     * added to the page until the first piece is shown, so a page that is never targeted keeps an
     * untouched document. Uses explicit callbacks instead of shared state, because the controller
     * owns every decision and the view only reports.
     *
     * @param {object} options View inputs.
     * @param {(closing: object) => void} options.onBuilderClosed Called when the user closed the
     *   builder without adding ({ keyCode }); keyCode is the key that closed it, or null.
     * @param {(step: object, submission: object) => boolean} options.onBuilderSubmitted Called with
     *   the built step and how it was submitted ({ isKeepOpen, keyCode }); returns false when the
     *   element left the page and the step could not be recorded.
     * @param {(mode: string) => void} options.onChipPressed Called with the mode of the pressed chip part.
     * @param {(request: object) => object} options.onValueRequested Called to read the live value
     *   of a condition ({ condition, attributeName }); returns { actual, isSensitive }.
     * @param {string} [options.shadowMode] The shadow root mode; "closed" unless a test opens it.
     * @returns {object} The view handle.
     */
    function newOverlayView(options) {
        const {
            onBuilderClosed,
            onBuilderSubmitted,
            onChipPressed,
            onValueRequested,
            shadowMode = "closed"
        } = options;

        // Build the host and its shadow tree once; the pieces start hidden and unmounted.
        const hostElement = document.createElement(HOST_TAG_NAME);
        const shadowRoot = hostElement.attachShadow({ mode: shadowMode });
        const rootElement = newElement("div", { className: "overlay" });
        const frameElement = newElement("div", { className: "overlay-frame", isHidden: true });
        const chip = newChip();
        const builder = newBuilder();

        // Where the host is mounted while a piece is shown: the page root, or the modal dialog that
        // holds the target. Null stands for the page root, read when the host is mounted.
        let mountParentElement = null;

        // The builder state of the open session: its mode, vocabulary and prefill bookkeeping.
        let builderMode = STEP_MODES.assertion;
        let builderConditions = [];
        let builderOperators = [];
        let builderActual = null;
        let isExpectedEdited = false;

        setHostStyles();
        setStyleSheet();
        rootElement.append(frameElement, chip.element, builder.element);
        shadowRoot.append(rootElement);
        startListeners();

        /**
         * Closes the builder without reporting anything.
         *
         * @returns {void}
         */
        function closeBuilder() {
            builder.element.hidden = true;

            updateTopLayer({ isRaised: false });
        }

        /**
         * Returns the overlay host element, so the controller can tell it from page elements.
         *
         * @returns {Element} The host element.
         */
        function getHost() {
            return hostElement;
        }

        /**
         * Hides the chip.
         *
         * @returns {void}
         */
        function hideChip() {
            chip.element.hidden = true;

            updateTopLayer({ isRaised: false });
        }

        /**
         * Hides the target frame.
         *
         * @returns {void}
         */
        function hideFrame() {
            frameElement.hidden = true;

            updateTopLayer({ isRaised: false });
        }

        /**
         * Opens the builder for one element.
         *
         * @remarks
         * Owns the builder session: it fills the lists from the recorder vocabulary, shows the
         * fields the first condition needs, reads the live value, places the window next to the
         * element and takes the keyboard focus.
         *
         * @param {object} session Builder inputs.
         * @param {object} session.anchorBounds The viewport rectangle of the element.
         * @param {string[]} session.attributeNames The attribute names to suggest.
         * @param {string} session.caption The one-line description of the element.
         * @param {object[]} session.conditions The conditions of the recorder vocabulary.
         * @param {string} session.mode One of the STEP_MODES values.
         * @param {object[]} session.operators The operators of the recorder vocabulary.
         * @param {number} session.timeoutMilliseconds The suggested wait timeout.
         * @returns {void}
         */
        function openBuilder(session) {
            // Keep the session vocabulary, so later condition changes read the same lists.
            builderConditions = session.conditions;
            builderOperators = session.operators;

            // Name the element and suggest the wait timeout, which shows only in wait mode.
            builder.targetText.textContent = session.caption;
            builder.targetElement.title = session.caption;
            builder.timeoutInput.value = `${session.timeoutMilliseconds}`;
            builder.messageElement.hidden = true;

            // Word the builder for the mode of the pressed chip part.
            setMode(session.mode);

            // Fill the condition list and the attribute suggestions from the session.
            setOptions(builder.conditionSelect, builderConditions);
            builder.attributeList.replaceChildren(
                ...session.attributeNames.map((name) => newElement("option", { attributes: { value: name } }))
            );
            builder.attributeInput.value = "";

            // Show the fields of the first condition and read its live value.
            updateConditionFields();

            // Mount and show the window before measuring it, then place it next to the element.
            builder.element.hidden = false;
            updateTopLayer({ isRaised: true });
            setBuilderPosition(session.anchorBounds);

            // Take the keyboard, so the user can pick a condition without another click.
            builder.conditionSelect.focus({ preventScroll: true });
        }

        /**
         * Sets the color and the line thickness of the target frame.
         *
         * @param {string} color The frame color, as an HTML color.
         * @param {number} thicknessPixels The frame line in pixels.
         * @returns {void}
         */
        function setFrameStyle(color, thicknessPixels) {
            rootElement.style.setProperty("--overlay-frame-color", color);
            rootElement.style.setProperty("--overlay-frame-thickness", `${thicknessPixels}px`);
        }

        /**
         * Sets the element the overlay host is mounted in.
         *
         * @remarks
         * The page root serves every ordinary target. A target inside a modal dialog needs the
         * host inside that dialog, because the dialog makes the rest of the page inert and an
         * inert chip cannot be clicked. A mounted host moves at once, and moving it takes it out
         * of the top layer, so it is raised again.
         *
         * @param {Element|null} parentElement The modal dialog that holds the target, or null for the page root.
         * @returns {void}
         */
        function setMountParent(parentElement) {
            if (parentElement === mountParentElement) {
                return;
            }

            mountParentElement = parentElement;

            if (hostElement.isConnected) {
                updateTopLayer({ isRaised: true });
            }
        }

        /**
         * Shows the chip at the top edge of the target, or below it when there is no room above.
         *
         * @param {object} bounds The viewport rectangle of the target.
         * @param {object} parts What to show ({ caption, isAssertionOffered, isWaitOffered }); the
         *   caption names the element the chip belongs to.
         * @returns {void}
         */
        function showChip(bounds, parts) {
            // Name the element, and show only the parts whose feature is on.
            chip.captionElement.textContent = parts.caption;
            chip.assertionButton.hidden = !parts.isAssertionOffered;
            chip.waitButton.hidden = !parts.isWaitOffered;

            // Mount and show the chip before measuring it. A chip that is only being moved keeps its
            // place in the top layer; a new one is raised above anything the page opened since.
            const isNewlyShown = chip.element.hidden;

            chip.element.hidden = false;
            updateTopLayer({ isRaised: isNewlyShown });

            // Sit on the top edge of the frame; flip below the target when the top is out of view.
            const chipHeight = chip.element.offsetHeight;
            const chipWidth = chip.element.offsetWidth;
            const isRoomAbove = bounds.top - chipHeight >= 0;
            const top = isRoomAbove
                ? bounds.top - chipHeight
                : Math.min(bounds.bottom, globalScope.innerHeight - chipHeight);
            const left = Math.min(Math.max(bounds.left, 0), Math.max(globalScope.innerWidth - chipWidth, 0));

            chip.element.style.top = `${Math.max(top, 0)}px`;
            chip.element.style.left = `${left}px`;
        }

        /**
         * Draws the target frame around a viewport rectangle.
         *
         * @param {object} bounds The viewport rectangle of the target.
         * @param {number} thicknessPixels The frame line in pixels, drawn outside the rectangle.
         * @returns {void}
         */
        function showFrame(bounds, thicknessPixels) {
            // Draw the line outside the element, so the frame never covers its content.
            frameElement.style.top = `${bounds.top - thicknessPixels}px`;
            frameElement.style.left = `${bounds.left - thicknessPixels}px`;
            frameElement.style.width = `${bounds.width + 2 * thicknessPixels}px`;
            frameElement.style.height = `${bounds.height + 2 * thicknessPixels}px`;

            // Mount on the first frame of this document; later frames only move the element.
            const isShown = !frameElement.hidden;

            if (isShown) {
                return;
            }

            frameElement.hidden = false;

            updateTopLayer({ isRaised: false });
        }

        /**
         * Tests whether the builder is open.
         *
         * @returns {boolean} True while the builder is shown.
         */
        function testBuilderOpen() {
            return !builder.element.hidden;
        }

        /**
         * Tests whether the chip is shown.
         *
         * @returns {boolean} True while the chip is shown.
         */
        function testChipVisible() {
            return !chip.element.hidden;
        }

        /**
         * Tests whether a DOM event started inside the overlay.
         *
         * @remarks
         * Compute-only. The shadow root is closed, so the event path of an outside listener ends
         * at the host; an event whose path holds the host is the overlay's own.
         *
         * @param {Event} domEvent The event to test.
         * @returns {boolean} True when the event belongs to the overlay and must not be recorded.
         */
        function testOwnEvent(domEvent) {
            const eventPath = typeof domEvent.composedPath === "function"
                ? domEvent.composedPath()
                : [];

            return domEvent.target === hostElement || eventPath.includes(hostElement);
        }

        /**
         * Tests whether a viewport point lies on the chip or the builder.
         *
         * @param {number} clientX The horizontal viewport coordinate.
         * @param {number} clientY The vertical viewport coordinate.
         * @returns {boolean} True when the point is on a visible, clickable overlay piece.
         */
        function testOwnPoint(clientX, clientY) {
            // Only the chip and the builder take the pointer; the frame is click-through.
            const testPiece = (element) => {
                if (element.hidden) {
                    return false;
                }

                const bounds = element.getBoundingClientRect();
                const isInsideHorizontally = clientX >= bounds.left && clientX <= bounds.right;
                const isInsideVertically = clientY >= bounds.top && clientY <= bounds.bottom;

                return isInsideHorizontally && isInsideVertically;
            };

            return testPiece(chip.element) || testPiece(builder.element);
        }

        /**
         * Returns the condition selected in the builder.
         *
         * @returns {object} The condition model of the recorder vocabulary.
         */
        function getSelectedCondition() {
            const selectedCondition = builderConditions.find(
                (condition) => condition.value === builder.conditionSelect.value
            );

            return selectedCondition || builderConditions[0];
        }

        /**
         * Builds the step the builder currently describes.
         *
         * @remarks
         * Compute-only over the builder fields. A part the condition does not take is left out;
         * an empty expected value is kept, because the user can assert empty text.
         *
         * @returns {object} The step ({ mode, condition, operator, expected, attribute, actual,
         *   timeoutMilliseconds }), with only the parts that apply.
         */
        function getStep() {
            const condition = getSelectedCondition();
            const step = {
                condition: condition.value,
                mode: builderMode
            };

            // Add each part only when its field is shown for this condition.
            if (!builder.operatorField.hidden) {
                step.operator = builder.operatorSelect.value;
            }

            if (!builder.expectedField.hidden) {
                step.expected = builder.expectedInput.value;
            }

            if (!builder.attributeField.hidden) {
                step.attribute = builder.attributeInput.value.trim();
            }

            // Report the value read from the live element; a protected value was never read.
            if (typeof builderActual === "string") {
                step.actual = builderActual;
            }

            if (builderMode === STEP_MODES.wait) {
                step.timeoutMilliseconds = Number.parseInt(builder.timeoutInput.value, 10);
            }

            return step;
        }

        /**
         * Builds the builder window with every field it can show.
         *
         * @remarks
         * Compute-only. Every interactive element carries a `data-test-id`, so UI tests address
         * the builder without depending on its layout.
         *
         * @returns {object} The builder elements by role.
         */
        function newBuilder() {
            // Build the title bar: the switch picks the step type, the bar drags the window and the
            // button closes it.
            const assertionModeButton = newModeButton(STEP_MODES.assertion, "Assert", "recorder-overlay-builder-assert-mode-button");
            const waitModeButton = newModeButton(STEP_MODES.wait, "Wait", "recorder-overlay-builder-wait-mode-button");
            const modeSwitch = newElement("div", {
                attributes: { "aria-label": "Step type", role: "group" },
                className: "overlay-builder-switch"
            });

            modeSwitch.append(assertionModeButton, waitModeButton);

            const closeButton = newElement("button", {
                attributes: {
                    "aria-label": "Close",
                    "data-test-id": "recorder-overlay-builder-close-button",
                    type: "button"
                },
                className: "overlay-builder-close",
                text: "×"
            });
            const titleBar = newElement("div", { className: "overlay-builder-title-bar" });

            titleBar.append(modeSwitch, closeButton);

            // Build the fields in reading order: what, which part, how, against what, how long.
            const targetText = newElement("span", { className: "overlay-builder-target-text" });
            const targetElement = newElement("div", { className: "overlay-builder-target" });

            targetElement.append(newElement("span", { className: "overlay-builder-target-mark" }), targetText);
            const conditionSelect = newElement("select", {
                attributes: { "data-test-id": "recorder-overlay-builder-condition-select" },
                className: "overlay-input"
            });
            const conditionField = newField("Condition", conditionSelect);
            const attributeList = newElement("datalist", { attributes: { id: "overlay-attribute-names" } });
            const attributeInput = newElement("input", {
                attributes: {
                    autocomplete: "off",
                    "data-test-id": "recorder-overlay-builder-attribute-input",
                    list: "overlay-attribute-names",
                    spellcheck: "false",
                    type: "text"
                },
                className: "overlay-input"
            });
            const attributeField = newField("Attribute", attributeInput);
            const operatorSelect = newElement("select", {
                attributes: { "data-test-id": "recorder-overlay-builder-operator-select" },
                className: "overlay-input"
            });
            const operatorField = newField("Operator", operatorSelect);
            const expectedInput = newElement("textarea", {
                attributes: {
                    "data-test-id": "recorder-overlay-builder-expected-input",
                    rows: "2",
                    spellcheck: "false"
                },
                className: "overlay-input overlay-input-expected"
            });
            const expectedField = newField("Expected", expectedInput);
            const timeoutInput = newElement("input", {
                attributes: {
                    "data-test-id": "recorder-overlay-builder-timeout-input",
                    inputmode: "numeric",
                    min: "1",
                    step: `${TIMEOUT_STEP_MILLISECONDS}`,
                    type: "number"
                },
                className: "overlay-input"
            });
            const timeoutField = newField("Timeout (ms)", timeoutInput);
            // Build the live check: a verdict in its color, then the value it was judged on.
            const verdictElement = newElement("span", {
                attributes: { "data-test-id": "recorder-overlay-builder-check-verdict" },
                className: "overlay-check-verdict"
            });
            const actualElement = newElement("span", {
                attributes: { "data-test-id": "recorder-overlay-builder-actual-value" },
                className: "overlay-check-value"
            });
            const checkElement = newElement("div", {
                attributes: { "data-test-id": "recorder-overlay-builder-check", role: "status" },
                className: "overlay-check"
            });

            checkElement.append(verdictElement, actualElement);

            // Put the condition and its operator on one row; the condition takes the row alone
            // when it has no operator.
            const conditionRow = newElement("div", { className: "overlay-field-row" });

            conditionRow.append(conditionField.element, operatorField.element);
            const messageElement = newElement("div", {
                attributes: { role: "status" },
                className: "overlay-message",
                isHidden: true
            });
            const bodyElement = newElement("div", { className: "overlay-builder-body" });

            attributeField.element.append(attributeList);
            bodyElement.append(
                targetElement,
                conditionRow,
                attributeField.element,
                expectedField.element,
                timeoutField.element,
                checkElement,
                messageElement
            );

            // Build the footer: the keys that add and close, then the button that keeps the window
            // open and the primary one that adds and closes. Escape and the close box cancel.
            const hintElement = newElement("span", { className: "overlay-builder-hint" });

            hintElement.append(
                newElement("kbd", { className: "overlay-key", text: "Enter" }),
                " add \u00B7 ",
                newElement("kbd", { className: "overlay-key", text: "Esc" }),
                " close"
            );

            const addAnotherButton = newElement("button", {
                attributes: { "data-test-id": "recorder-overlay-builder-add-another-button", type: "button" },
                className: "overlay-button",
                text: "Add another"
            });
            const addButton = newElement("button", {
                attributes: { "data-test-id": "recorder-overlay-builder-add-button", type: "button" },
                className: "overlay-button overlay-button-primary",
                text: "Add"
            });
            const buttonsElement = newElement("div", { className: "overlay-builder-buttons" });

            buttonsElement.append(hintElement, addAnotherButton, addButton);

            // Assemble the window as a dialog that starts hidden.
            const element = newElement("div", {
                attributes: {
                    "data-test-id": "recorder-overlay-builder",
                    role: "dialog"
                },
                className: "overlay-builder",
                isHidden: true
            });

            element.append(titleBar, bodyElement, buttonsElement);

            return {
                actualElement,
                addAnotherButton,
                addButton,
                assertionModeButton,
                attributeField: attributeField.element,
                attributeInput,
                attributeList,
                checkElement,
                closeButton,
                conditionCaption: conditionField.caption,
                conditionSelect,
                element,
                expectedField: expectedField.element,
                expectedInput,
                messageElement,
                operatorField: operatorField.element,
                operatorSelect,
                targetElement,
                targetText,
                timeoutField: timeoutField.element,
                timeoutInput,
                titleBar,
                verdictElement,
                waitModeButton
            };
        }

        /**
         * Builds the chip with its two parts.
         *
         * @returns {object} The chip elements ({ assertionButton, captionElement, element, waitButton }).
         */
        function newChip() {
            // The caption names the element; each part carries the icon of its step type.
            const captionElement = newElement("span", {
                attributes: { "data-test-id": "recorder-overlay-chip-caption" },
                className: "overlay-chip-caption"
            });
            const assertionButton = newElement("button", {
                attributes: {
                    "data-mode": STEP_MODES.assertion,
                    "data-test-id": "recorder-overlay-chip-assert-button",
                    type: "button"
                },
                className: "overlay-chip-part"
            });
            const waitButton = newElement("button", {
                attributes: {
                    "data-mode": STEP_MODES.wait,
                    "data-test-id": "recorder-overlay-chip-wait-button",
                    type: "button"
                },
                className: "overlay-chip-part"
            });
            const element = newElement("div", {
                attributes: { "data-test-id": "recorder-overlay-chip" },
                className: "overlay-chip",
                isHidden: true
            });

            assertionButton.append(stepOverlayIcons.newIcon(STEP_MODES.assertion), "Assert");
            waitButton.append(stepOverlayIcons.newIcon(STEP_MODES.wait), "Wait");
            element.append(captionElement, assertionButton, waitButton);

            return { assertionButton, captionElement, element, waitButton };
        }

        /**
         * Builds one captioned builder field around its control.
         *
         * @param {string} captionText The caption shown above the control.
         * @param {Element} controlElement The control of the field.
         * @returns {object} The field ({ element, caption }).
         */
        function newField(captionText, controlElement) {
            const caption = newElement("span", { className: "overlay-field-caption", text: captionText });
            const element = newElement("label", { className: "overlay-field" });

            element.append(caption, controlElement);

            return { caption, element };
        }

        /**
         * Builds one part of the mode switch in the title bar.
         *
         * @param {string} mode The step mode the part selects.
         * @param {string} labelText The label next to the icon.
         * @param {string} testId The data-test-id of the part.
         * @returns {HTMLButtonElement} The switch part.
         */
        function newModeButton(mode, labelText, testId) {
            const button = newElement("button", {
                attributes: {
                    "data-mode": mode,
                    "data-test-id": testId,
                    "aria-pressed": "false",
                    type: "button"
                },
                className: "overlay-switch-part"
            });

            button.append(stepOverlayIcons.newIcon(mode), labelText);

            return button;
        }

        /**
         * Closes the builder on the user's request and reports it.
         *
         * @param {string|null} keyCode The key that closed the builder, or null for a click.
         * @returns {void}
         */
        function onBuilderCancel(keyCode) {
            closeBuilder();
            onBuilderClosed({ keyCode });
        }

        /**
         * Handles the keys the builder owns: Escape, Enter and the focus loop.
         *
         * @param {KeyboardEvent} keyboardEvent The key press inside the builder.
         * @returns {void}
         */
        function onBuilderKeyDown(keyboardEvent) {
            // Escape closes the builder from any field.
            if (keyboardEvent.key === "Escape") {
                keyboardEvent.preventDefault();
                onBuilderCancel(keyboardEvent.code);

                return;
            }

            // Enter adds from every field but the expected value, which keeps it for a line break
            // and adds on Ctrl+Enter. A button keeps its own meaning of the key.
            const isButtonTarget = keyboardEvent.target instanceof HTMLButtonElement;
            const isLineBreak = keyboardEvent.target === builder.expectedInput && !keyboardEvent.ctrlKey;
            const isSubmitKey = keyboardEvent.key === "Enter" && !isButtonTarget && !isLineBreak;

            if (isSubmitKey) {
                keyboardEvent.preventDefault();
                onBuilderSubmit({ isKeepOpen: false, keyCode: keyboardEvent.code });

                return;
            }

            // Keep Tab inside the builder, so the focus never lands on the page behind it.
            if (keyboardEvent.key === "Tab") {
                setLoopedFocus(keyboardEvent);
            }
        }

        /**
         * Reports the built step, and closes the builder unless the user asked for another.
         *
         * @param {object} submission How the step was submitted ({ isKeepOpen, keyCode }).
         * @returns {void}
         */
        function onBuilderSubmit(submission) {
            // An incomplete step cannot be added; the buttons are disabled, and Enter is ignored.
            if (!testStepComplete()) {
                return;
            }

            // Hand the step over first; a refused step keeps the builder open with the reason.
            const isRecorded = onBuilderSubmitted(getStep(), submission);

            if (!isRecorded) {
                showDetachedMessage();

                return;
            }

            if (!submission.isKeepOpen) {
                closeBuilder();

                return;
            }

            // "Add another" starts the next step at the condition, so the keyboard keeps working.
            builder.conditionSelect.focus({ preventScroll: true });
        }

        /**
         * Moves the builder with its title bar.
         *
         * @remarks
         * Owns one drag. The title bar captures the pointer, so the drag continues when the
         * pointer leaves the window, and the window stays inside the viewport.
         *
         * @param {PointerEvent} pointerEvent The press on the title bar.
         * @returns {void}
         */
        function onTitleBarPointerDown(pointerEvent) {
            // A press on the switch or the close button belongs to that button; only the bar itself drags.
            const isButtonPress = pointerEvent.target instanceof Element
                && pointerEvent.target.closest("button") !== null;
            const isPrimaryPress = pointerEvent.button === 0 && !isButtonPress;

            if (!isPrimaryPress) {
                return;
            }

            // Remember where the window was grabbed, so it moves with the pointer without a jump.
            const bounds = builder.element.getBoundingClientRect();
            const grabOffsetX = pointerEvent.clientX - bounds.left;
            const grabOffsetY = pointerEvent.clientY - bounds.top;

            const onPointerMove = (moveEvent) => {
                setBuilderOffset(moveEvent.clientX - grabOffsetX, moveEvent.clientY - grabOffsetY);
            };

            const onPointerUp = () => {
                // End the drag and release the pointer, so the page gets it back.
                builder.titleBar.removeEventListener("pointermove", onPointerMove);
                builder.titleBar.removeEventListener("pointerup", onPointerUp);
                builder.titleBar.removeEventListener("pointercancel", onPointerUp);
            };

            builder.titleBar.setPointerCapture(pointerEvent.pointerId);
            builder.titleBar.addEventListener("pointermove", onPointerMove);
            builder.titleBar.addEventListener("pointerup", onPointerUp);
            builder.titleBar.addEventListener("pointercancel", onPointerUp);
        }

        /**
         * Places the builder at a viewport position, kept inside the viewport.
         *
         * @param {number} left The wanted left edge.
         * @param {number} top The wanted top edge.
         * @returns {void}
         */
        function setBuilderOffset(left, top) {
            const maximumLeft = Math.max(globalScope.innerWidth - builder.element.offsetWidth - BUILDER_GAP_PIXELS, 0);
            const maximumTop = Math.max(globalScope.innerHeight - builder.element.offsetHeight - BUILDER_GAP_PIXELS, 0);

            builder.element.style.left = `${Math.min(Math.max(left, BUILDER_GAP_PIXELS), maximumLeft)}px`;
            builder.element.style.top = `${Math.min(Math.max(top, BUILDER_GAP_PIXELS), maximumTop)}px`;
        }

        /**
         * Places the builder next to the element it was opened on.
         *
         * @remarks
         * The window goes below the element, or above it when there is no room below, so the
         * element stays visible while its step is built.
         *
         * @param {object} anchorBounds The viewport rectangle of the element.
         * @returns {void}
         */
        function setBuilderPosition(anchorBounds) {
            const builderHeight = builder.element.offsetHeight;
            const topBelow = anchorBounds.bottom + BUILDER_GAP_PIXELS;
            const isRoomBelow = topBelow + builderHeight + BUILDER_GAP_PIXELS <= globalScope.innerHeight;
            const top = isRoomBelow
                ? topBelow
                : anchorBounds.top - builderHeight - BUILDER_GAP_PIXELS;

            setBuilderOffset(anchorBounds.left, top);
        }

        /**
         * Applies the inline styles that keep the host out of reach of page styles.
         *
         * @returns {void}
         */
        function setHostStyles() {
            HOST_STYLES.forEach(([propertyName, propertyValue]) => {
                hostElement.style.setProperty(propertyName, propertyValue, "important");
            });
        }

        /**
         * Keeps the Tab key inside the builder.
         *
         * @param {KeyboardEvent} keyboardEvent The Tab press inside the builder.
         * @returns {void}
         */
        function setLoopedFocus(keyboardEvent) {
            // Collect the controls that can take the focus right now, in tab order.
            const selector = "select, input, textarea, button";
            const controls = Array.from(builder.element.querySelectorAll(selector)).filter(
                (control) => !control.disabled && control.closest("[hidden]") === null
            );
            const firstControl = controls[0];
            const lastControl = controls.at(-1);
            const focusedControl = shadowRoot.activeElement;

            // Wrap at both ends; everywhere else the browser moves the focus itself.
            const isLeavingForward = !keyboardEvent.shiftKey && focusedControl === lastControl;
            const isLeavingBackward = keyboardEvent.shiftKey && focusedControl === firstControl;

            if (isLeavingForward) {
                keyboardEvent.preventDefault();
                firstControl.focus();
            }

            if (isLeavingBackward) {
                keyboardEvent.preventDefault();
                lastControl.focus();
            }
        }

        /**
         * Switches the builder between the assertion and the wait mode.
         *
         * @remarks
         * Owns the mode of the open session. The condition, the operator and the expected value
         * stay as they are, because both step types share the vocabulary; only the wording and
         * the timeout field change.
         *
         * @param {string} mode One of the STEP_MODES values.
         * @returns {void}
         */
        function setMode(mode) {
            builderMode = mode;

            // Mark the pressed part, and word the builder for its mode: a wait asks until when.
            const isWait = builderMode === STEP_MODES.wait;

            builder.assertionModeButton.setAttribute("aria-pressed", `${!isWait}`);
            builder.waitModeButton.setAttribute("aria-pressed", `${isWait}`);
            builder.element.setAttribute("aria-label", BUILDER_NAMES[builderMode]);
            builder.conditionCaption.textContent = isWait
                ? "Wait until"
                : "Condition";
            builder.timeoutField.hidden = !isWait;

            // Reword the live check, which names a wait that does not hold yet differently.
            updateButtons();
            updateCheck();
        }

        /**
         * Fills a list with vocabulary entries.
         *
         * @param {HTMLSelectElement} selectElement The list to fill.
         * @param {object[]} entries The entries ({ value, label }).
         * @returns {void}
         */
        function setOptions(selectElement, entries) {
            selectElement.replaceChildren(
                ...entries.map((entry) => newElement("option", {
                    attributes: { value: entry.value },
                    text: entry.label || entry.value
                }))
            );
        }

        /**
         * Adopts the overlay style sheet into the shadow root.
         *
         * @remarks
         * A constructed style sheet is not subject to the page's content security policy. A
         * browser that cannot construct one falls back to a style element inside the shadow root.
         *
         * @returns {void}
         */
        function setStyleSheet() {
            try {
                const styleSheet = new CSSStyleSheet();

                styleSheet.replaceSync(stepOverlayStyles.styleSheetText);
                shadowRoot.adoptedStyleSheets = [styleSheet];
            } catch {
                // Fall back to a style element; the overlay must not fail because of its styles.
                shadowRoot.append(newElement("style", { text: stepOverlayStyles.styleSheetText }));
            }
        }

        /**
         * Shows the detached-element message in the open builder and blocks adding.
         *
         * @returns {void}
         */
        function showDetachedMessage() {
            builder.messageElement.textContent = DETACHED_MESSAGE;
            builder.messageElement.hidden = false;
            builder.addButton.disabled = true;
            builder.addAnotherButton.disabled = true;
        }

        /**
         * Binds the listeners of the chip, the builder and the event isolation.
         *
         * @returns {void}
         */
        function startListeners() {
            // A chip part opens the builder in its mode.
            [chip.assertionButton, chip.waitButton].forEach((button) => {
                button.addEventListener("click", () => {
                    onChipPressed(button.dataset.mode);
                });
            });

            // The builder buttons add, add and stay, or close.
            builder.addButton.addEventListener("click", () => {
                onBuilderSubmit({ isKeepOpen: false, keyCode: null });
            });

            builder.addAnotherButton.addEventListener("click", () => {
                onBuilderSubmit({ isKeepOpen: true, keyCode: null });
            });

            // A switch part changes the step type without closing the builder.
            [builder.assertionModeButton, builder.waitModeButton].forEach((button) => {
                button.addEventListener("click", () => {
                    setMode(button.dataset.mode);
                });
            });

            builder.closeButton.addEventListener("click", () => {
                onBuilderCancel(null);
            });

            // A new condition shows its own fields and reads its own live value.
            builder.conditionSelect.addEventListener("change", updateConditionFields);

            // A typed attribute name reads that attribute; a typed expected value is kept.
            builder.attributeInput.addEventListener("input", () => {
                updateActualValue();
                updateButtons();
            });

            builder.expectedInput.addEventListener("input", () => {
                isExpectedEdited = true;

                updateCheck();
            });

            // A new operator judges the same values differently.
            builder.operatorSelect.addEventListener("change", updateCheck);

            builder.timeoutInput.addEventListener("input", updateButtons);

            // The builder owns Escape, Enter and Tab, and its title bar moves the window.
            builder.element.addEventListener("keydown", onBuilderKeyDown);
            builder.titleBar.addEventListener("pointerdown", onTitleBarPointerDown);

            // Stop overlay events at the root, so page shortcuts and handlers never see them.
            ISOLATED_EVENT_NAMES.forEach((eventName) => {
                rootElement.addEventListener(eventName, (domEvent) => {
                    domEvent.stopPropagation();
                });
            });
        }

        /**
         * Tests whether the builder holds everything its condition and mode need.
         *
         * @returns {boolean} True when the step can be added.
         */
        function testStepComplete() {
            // A condition that reads an attribute needs its name.
            const isAttributeMissing = !builder.attributeField.hidden
                && builder.attributeInput.value.trim() === "";

            // A wait needs a whole timeout of at least one millisecond.
            const timeoutText = builder.timeoutInput.value.trim();
            const isTimeoutInvalid = builderMode === STEP_MODES.wait
                && !(WHOLE_NUMBER_PATTERN.test(timeoutText) && Number.parseInt(timeoutText, 10) >= 1);

            return builder.messageElement.hidden && !isAttributeMissing && !isTimeoutInvalid;
        }

        /**
         * Reads the live value of the selected condition and shows it.
         *
         * @remarks
         * The value also becomes the suggested expected value, unless the user already typed one
         * for this condition. A protected value is neither shown nor suggested.
         *
         * @returns {void}
         */
        function updateActualValue() {
            // Ask the controller, which owns the element, for the value of this condition.
            const reading = onValueRequested({
                attributeName: builder.attributeInput.value,
                condition: getSelectedCondition()
            });
            const isValueRead = typeof reading.actual === "string";

            builderActual = reading.isSensitive
                ? null
                : reading.actual;

            // Show the value on one line, or say why there is none. The full value is the tooltip,
            // because a long or multi-line value is cut on the line.
            const isValueShown = isValueRead && !reading.isSensitive && reading.actual !== "";
            const emptyText = isValueRead
                ? ACTUAL_TEXTS.empty
                : ACTUAL_TEXTS.missing;
            const placeholderText = reading.isSensitive
                ? ACTUAL_TEXTS.sensitive
                : emptyText;

            builder.actualElement.textContent = isValueShown
                ? `current: ${reading.actual}`
                : placeholderText;
            builder.actualElement.title = isValueShown
                ? reading.actual
                : "";

            // Suggest the live value as the expected one while the user has not typed their own.
            const isPrefillWanted = !builder.expectedField.hidden && !isExpectedEdited;

            if (isPrefillWanted) {
                builder.expectedInput.value = typeof builderActual === "string"
                    ? builderActual
                    : "";
            }

            updateCheck();
        }

        /**
         * Enables the add buttons only while the step is complete.
         *
         * @returns {void}
         */
        function updateButtons() {
            const isComplete = testStepComplete();

            builder.addButton.disabled = !isComplete;
            builder.addAnotherButton.disabled = !isComplete;
        }

        /**
         * Judges the step against the live value and shows the verdict.
         *
         * @remarks
         * The verdict is worded for the builder mode and colored; nothing else marks it. A step the
         * check cannot judge, such as a count or a protected field, shows the value line alone.
         *
         * @returns {void}
         */
        function updateCheck() {
            const verdict = stepCheck.getVerdict({
                actual: builderActual,
                condition: getSelectedCondition(),
                expected: builder.expectedInput.value,
                operator: builder.operatorField.hidden
                    ? ""
                    : builder.operatorSelect.value
            });
            const verdictView = VERDICT_VIEWS[builderMode][verdict];

            // Replace the previous verdict as a whole, so no class of an earlier one is left behind.
            builder.verdictElement.className = "overlay-check-verdict";
            builder.verdictElement.textContent = "";
            builder.verdictElement.hidden = !verdictView;

            if (!verdictView) {
                return;
            }

            builder.verdictElement.classList.add(verdictView.className);
            builder.verdictElement.textContent = verdictView.text;
        }

        /**
         * Shows the fields the selected condition takes and reads its live value.
         *
         * @remarks
         * A condition without an operator list accepts every operator; an empty list means the
         * condition takes none. A condition takes an expected value unless it says otherwise.
         *
         * @returns {void}
         */
        function updateConditionFields() {
            const condition = getSelectedCondition();

            // Offer the operators of this condition, or every operator when it names none.
            const isOperatorListPresent = Array.isArray(condition.operators);
            const conditionOperators = isOperatorListPresent
                ? builderOperators.filter((entry) => condition.operators.includes(entry.value))
                : builderOperators;

            setOptions(builder.operatorSelect, conditionOperators);
            builder.operatorField.hidden = conditionOperators.length === 0;
            builder.attributeField.hidden = condition.requiresAttribute !== true;
            builder.expectedField.hidden = condition.requiresExpected === false;

            // A new condition starts with its own suggestion, so an earlier edit no longer counts.
            isExpectedEdited = false;

            updateActualValue();
            updateButtons();
        }

        /**
         * Mounts the host while a piece is shown and keeps it above the page.
         *
         * @remarks
         * Owns the only change the overlay makes to the page tree. The host is added on the first
         * shown piece and removed with the last, so an idle overlay leaves no element behind. The
         * popover is reopened when the chip or the builder appears, which moves it above a page
         * dialog that opened in the meantime; moving or hiding a piece never reopens it.
         *
         * @param {object} layer Layer inputs.
         * @param {boolean} layer.isRaised True to move the overlay above everything in the top layer.
         * @returns {void}
         */
        function updateTopLayer(layer) {
            const isAnyPieceShown = !frameElement.hidden || !chip.element.hidden || !builder.element.hidden;

            // Remove the host with the last piece, so the page tree is left as it was found.
            if (!isAnyPieceShown) {
                hostElement.remove();

                return;
            }

            // Add the host on the first piece, or move it when its mount element changed; a page
            // that rebuilt its root gets it back the same way.
            const parentElement = mountParentElement && mountParentElement.isConnected
                ? mountParentElement
                : document.documentElement;

            if (hostElement.parentNode !== parentElement) {
                parentElement.append(hostElement);
            }

            // Enter the top layer when the browser supports it; without it the stacking order of
            // the host keeps the overlay above ordinary page content.
            const isPopoverSupported = typeof hostElement.showPopover === "function";

            if (!isPopoverSupported) {
                return;
            }

            try {
                hostElement.popover = "manual";

                // An open popover stays where it is unless this call asks to raise it.
                const isOpen = hostElement.matches(":popover-open");

                if (isOpen && !layer.isRaised) {
                    return;
                }

                if (isOpen) {
                    hostElement.hidePopover();
                }

                hostElement.showPopover();
            } catch {
                // The overlay still shows through its stacking order when the top layer refuses it.
            }
        }

        return {
            closeBuilder,
            getHost,
            hideChip,
            hideFrame,
            openBuilder,
            setFrameStyle,
            setMountParent,
            showChip,
            showFrame,
            testBuilderOpen,
            testChipVisible,
            testOwnEvent,
            testOwnPoint
        };
    }

    /**
     * Creates an element with its class, text and attributes.
     *
     * @remarks
     * Compute-only. Text is set as text content and attributes through the DOM, never as markup,
     * so page data shown in the overlay cannot inject elements.
     *
     * @param {string} tagName The tag to create.
     * @param {object} [options] Element inputs ({ attributes, className, isHidden, text }).
     * @returns {Element} The new element.
     */
    function newElement(tagName, options = {}) {
        const {
            attributes = {},
            className = "",
            isHidden = false,
            text = ""
        } = options;
        const element = document.createElement(tagName);

        if (className !== "") {
            element.className = className;
        }

        if (text !== "") {
            element.textContent = text;
        }

        Object.entries(attributes).forEach(([attributeName, attributeValue]) => {
            element.setAttribute(attributeName, attributeValue);
        });

        element.hidden = isHidden;

        return element;
    }

    // Expose the view factory and the step modes on the shared namespace.
    namespace.stepOverlayView = {
        STEP_MODES,
        newOverlayView
    };
})(globalThis);
