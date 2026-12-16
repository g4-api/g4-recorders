/**
 * Controller of the in-page recorder overlay: which element is targeted, when the chip appears,
 * and what an added assertion or wait becomes.
 *
 * The Chromium recorder mirrors the overlay of the UIA recorder. While a client records, a frame
 * follows the targeted element. After the element stays targeted for the configured wait, with no
 * button held and no key pressed, a chip names the element and offers `Assert` and `Wait`. Either part opens the
 * builder, and `Add` hands one step to the content script, which records it like any other event.
 *
 * @remarks
 * Loaded as a content script in every frame, after the view and the value readers. Each frame
 * runs its own controller, so the overlay of an element is drawn inside the frame that owns it.
 * The recorder process owns the settings and the assertion vocabulary; the controller receives
 * them through setSettings and is idle until then, so a browser that is not being recorded shows
 * nothing. Listeners are passive and never cancel a page event.
 */
(function initializeStepOverlayModule(globalScope) {
    // Create or reuse the single extension namespace shared across every context.
    const namespace = globalScope.g4Recorder = globalScope.g4Recorder || {};

    // The sibling modules this controller composes. All are loaded earlier in the list.
    const { accessibility, elementValues, stepOverlayView } = namespace;
    const { STEP_MODES } = stepOverlayView;

    // The target modes of the recorder settings: the element under the pointer, the element with
    // the keyboard focus, or whichever changed last.
    const TARGET_MODES = Object.freeze({
        both: "Both",
        focused: "Focused",
        hover: "Hover"
    });

    // How often the frame is moved to its element while one is targeted, so it follows layout
    // changes that fire no scroll or resize event, such as an animation or late content.
    const TRACKING_INTERVAL_MILLISECONDS = 250;

    // Matches a dialog the page opened as modal, which makes everything outside it inert.
    const MODAL_DIALOG_SELECTOR = "dialog:modal";

    // The elements that are never targeted: the page root and body would frame the whole page on
    // every gap between elements, and a frame element belongs to the controller inside it.
    const UNTARGETED_TAG_NAMES = new Set(["body", "frame", "html", "iframe"]);

    /**
     * Creates the overlay controller of one frame.
     *
     * @remarks
     * Owns the overlay state of this frame and its document listeners. Uses explicit callbacks
     * for everything the content script owns: resolving elements through shadow roots and
     * recording a step. The controller never records by itself.
     *
     * @param {object} options Controller inputs.
     * @param {(addition: object) => void} options.onStepAdded Called with an added step
     *   ({ element, eventName, step }).
     * @param {(clientX: number, clientY: number) => Element|null} options.resolveElementFromPoint
     *   Resolves the deepest page element at a viewport point.
     * @param {() => Element|null} options.resolveFocusedElement Resolves the deepest focused page element.
     * @param {string} [options.shadowMode] The shadow root mode of the view; a test opens it.
     * @returns {object} The controller handle ({ getHost, setSettings, testOwnEvent }).
     */
    function newStepOverlay(options) {
        const {
            onStepAdded,
            resolveElementFromPoint,
            resolveFocusedElement,
            shadowMode
        } = options;

        // The settings in effect, or null while no client records.
        let overlaySettings = null;

        // The targeted element and the element the open builder belongs to.
        let targetElement = null;
        let builderElement = null;

        // The element the chip stays away from after a dismissal, a cancel or an add, until the
        // target changes.
        let suppressedElement = null;

        // The element that had the keyboard focus before the builder took it.
        let restoreFocusElement = null;

        // Input that holds the chip back: a pressed button and a pressed key.
        let isButtonHeld = false;
        let isKeyHeld = false;

        // The key whose press closed the builder. Its release arrives on the page and belongs to
        // the overlay, so it must not be recorded.
        let pendingKeyUpCode = null;

        // The running timers: the rest before the chip and the frame tracking.
        let dwellTimerId = null;
        let trackingTimerId = null;

        const view = stepOverlayView.newOverlayView({
            onBuilderClosed,
            onBuilderSubmitted,
            onChipPressed,
            onValueRequested,
            shadowMode
        });

        startListeners();

        /**
         * Returns the overlay host element.
         *
         * @returns {Element} The host, so the content script can tell it from page elements.
         */
        function getHost() {
            return view.getHost();
        }

        /**
         * Replaces the settings in effect and redraws the overlay for them.
         *
         * @remarks
         * Owns the overlay lifecycle. Settings arrive when a client starts recording and whenever
         * the recorder file or a client override changes; null arrives when the last client left
         * and removes everything, including an open builder.
         *
         * @param {object|null} settings The recorder overlay settings, or null for no overlay.
         * @returns {void}
         */
        function setSettings(settings) {
            overlaySettings = newOverlaySettings(settings);

            // Without settings nothing is drawn; an open builder closes without recording.
            if (!overlaySettings) {
                view.closeBuilder();
                builderElement = null;
                restoreFocusElement = null;
                setTarget(null);

                return;
            }

            // Apply the frame look, then redraw the current target under the new switches.
            view.setFrameStyle(overlaySettings.frameColor, overlaySettings.frameThickness);
            view.hideChip();
            stopDwell();

            if (!targetElement) {
                return;
            }

            updatePosition();
            startDwell();
        }

        /**
         * Tests whether a DOM event belongs to the overlay and must not be recorded.
         *
         * @remarks
         * Compute-only. An event inside the overlay is its own, and so is the release of the key
         * that closed the builder, which the browser delivers to the page element that got the
         * focus back.
         *
         * @param {Event} domEvent The event the content script is about to record.
         * @returns {boolean} True when the event is the overlay's own.
         */
        function testOwnEvent(domEvent) {
            if (view.testOwnEvent(domEvent)) {
                return true;
            }

            const isPendingKeyUp = domEvent.type === "keyup"
                && pendingKeyUpCode !== null
                && domEvent.code === pendingKeyUpCode;

            return isPendingKeyUp;
        }

        /**
         * Ends the builder session and returns the keyboard focus to the page.
         *
         * @param {string|null} keyCode The key that closed the builder, or null for a click.
         * @returns {void}
         */
        function closeBuilderSession(keyCode) {
            // Keep the chip away from the element until the target changes, like a dismissal.
            suppressedElement = builderElement;
            builderElement = null;
            pendingKeyUpCode = keyCode;

            // Give the focus back to the element that had it, when it is still on the page.
            const isFocusRestorable = Boolean(restoreFocusElement)
                && restoreFocusElement.isConnected
                && typeof restoreFocusElement.focus === "function";

            if (isFocusRestorable) {
                restoreFocusElement.focus({ preventScroll: true });
            }

            restoreFocusElement = null;
        }

        /**
         * Hides the chip on input elsewhere and keeps it away from the current element.
         *
         * @returns {void}
         */
        function closeChip() {
            stopDwell();

            // Only a shown chip is dismissed; input before it appeared just restarts the rest.
            if (!view.testChipVisible()) {
                return;
            }

            view.hideChip();
            suppressedElement = targetElement;
        }

        /**
         * Describes an element in one short line, for the chip and the top of the builder.
         *
         * @param {Element} element The element to describe.
         * @returns {string} The caption, for example `button "Save"`.
         */
        function getCaption(element) {
            return elementValues.getElementCaption(element, accessibility.getAccessibleName(element));
        }

        /**
         * Describes what the chip of the current target shows.
         *
         * @returns {object} The chip parts ({ caption, isAssertionOffered, isWaitOffered }).
         */
        function getChipParts() {
            return {
                caption: getCaption(targetElement),
                isAssertionOffered: overlaySettings.isAssertionOffered,
                isWaitOffered: overlaySettings.isWaitOffered
            };
        }

        /**
         * Normalizes the recorder settings into the values the controller reads.
         *
         * @remarks
         * Compute-only. The recorder already repaired the file values; this only guards against a
         * missing section, so a partial message never throws inside a page.
         *
         * @param {object|null} settings The settings as the recorder sent them.
         * @returns {object|null} The normalized settings, or null when nothing would be shown.
         */
        function newOverlaySettings(settings) {
            if (!settings || typeof settings !== "object") {
                return null;
            }

            // Read each section with an empty fallback, so every value below has a default.
            const assertions = settings.assertions || {};
            const frame = settings.frame || {};
            const waits = settings.waits || {};
            const conditions = Array.isArray(assertions.conditions)
                ? assertions.conditions
                : [];
            const isVocabularyPresent = conditions.length > 0;
            const normalizedSettings = {
                assertionEventName: assertions.eventName || "Assert",
                conditions,
                frameColor: frame.color || "#00B4FF",
                frameThickness: Number.isFinite(frame.thickness)
                    ? frame.thickness
                    : 2,
                isAssertionOffered: assertions.enabled === true && isVocabularyPresent,
                isFrameEnabled: frame.enabled !== false,
                isWaitOffered: waits.enabled === true && isVocabularyPresent,
                operators: Array.isArray(assertions.operators)
                    ? assertions.operators
                    : [],
                target: settings.target || TARGET_MODES.hover,
                timeoutMilliseconds: Number.isFinite(waits.timeoutMilliseconds)
                    ? waits.timeoutMilliseconds
                    : 10000,
                waitEventName: waits.eventName || "WaitFlow",
                waitMilliseconds: Number.isFinite(assertions.waitMilliseconds)
                    ? assertions.waitMilliseconds
                    : 1500
            };

            // Settings that show neither a frame nor a chip are the same as no settings.
            const isAnythingShown = normalizedSettings.isFrameEnabled
                || normalizedSettings.isAssertionOffered
                || normalizedSettings.isWaitOffered;

            return isAnythingShown
                ? normalizedSettings
                : null;
        }

        /**
         * Handles a builder the user closed without adding.
         *
         * @param {object} closing How it was closed ({ keyCode }).
         * @returns {void}
         */
        function onBuilderClosed(closing) {
            closeBuilderSession(closing.keyCode);
        }

        /**
         * Hands an added step to the content script.
         *
         * @remarks
         * A step needs its element on the page, because its locator is built from the live
         * element. An element that left the page, such as a menu that closed when the builder
         * took the focus, is refused, and the view tells the user.
         *
         * @param {object} step The step the builder described.
         * @param {object} submission How it was submitted ({ isKeepOpen, keyCode }).
         * @returns {boolean} True when the step was recorded.
         */
        function onBuilderSubmitted(step, submission) {
            const isElementUsable = Boolean(builderElement) && builderElement.isConnected && Boolean(overlaySettings);

            if (!isElementUsable) {
                return false;
            }

            // Name the event after the step type, as the recorder file configures it.
            const eventName = step.mode === STEP_MODES.wait
                ? overlaySettings.waitEventName
                : overlaySettings.assertionEventName;

            onStepAdded({ element: builderElement, eventName, step });

            // "Add another" keeps the session; a plain add ends it and frees the focus.
            if (!submission.isKeepOpen) {
                closeBuilderSession(submission.keyCode);
            }

            return true;
        }

        /**
         * Opens the builder for the targeted element in the mode of the pressed chip part.
         *
         * @param {string} mode One of the STEP_MODES values.
         * @returns {void}
         */
        function onChipPressed(mode) {
            // The chip can outlive its element by a moment; a detached element has nothing to assert.
            const isTargetUsable = Boolean(targetElement) && targetElement.isConnected && Boolean(overlaySettings);

            if (!isTargetUsable) {
                view.hideChip();

                return;
            }

            // Start the session: remember the element and who had the focus, then hide the chip.
            builderElement = targetElement;
            restoreFocusElement = resolveFocusedElement();
            stopDwell();
            view.hideChip();

            view.openBuilder({
                anchorBounds: builderElement.getBoundingClientRect(),
                attributeNames: elementValues.getAttributeNames(builderElement),
                caption: getCaption(builderElement),
                conditions: overlaySettings.conditions,
                mode,
                operators: overlaySettings.operators,
                timeoutMilliseconds: overlaySettings.timeoutMilliseconds
            });
        }

        /**
         * Shows the chip once the target rested for the configured wait.
         *
         * @returns {void}
         */
        function onDwellElapsed() {
            dwellTimerId = null;

            // The rest only counts for a live target with no builder open and nothing held.
            const isChipDue = Boolean(overlaySettings)
                && Boolean(targetElement)
                && targetElement.isConnected
                && targetElement !== suppressedElement
                && !view.testBuilderOpen()
                && !isButtonHeld
                && !isKeyHeld;

            if (!isChipDue) {
                return;
            }

            view.showChip(targetElement.getBoundingClientRect(), getChipParts());
        }

        /**
         * Targets the element that received the keyboard focus, in the modes that follow focus.
         *
         * @param {FocusEvent} focusEvent The focus change.
         * @returns {void}
         */
        function onFocusIn(focusEvent) {
            const isFocusFollowed = Boolean(overlaySettings)
                && overlaySettings.target !== TARGET_MODES.hover
                && !view.testBuilderOpen()
                && !view.testOwnEvent(focusEvent);

            if (!isFocusFollowed) {
                return;
            }

            setTarget(resolveTarget(resolveFocusedElement()));
        }

        /**
         * Holds the chip back while a key is pressed and dismisses a shown chip.
         *
         * @param {KeyboardEvent} keyboardEvent The key press.
         * @returns {void}
         */
        function onKeyDown(keyboardEvent) {
            // Keys typed into the builder are the overlay's own and change nothing here.
            if (view.testOwnEvent(keyboardEvent)) {
                return;
            }

            // A new press on the page ends the wait for the release of the key that closed the builder.
            pendingKeyUpCode = null;
            isKeyHeld = true;

            closeChip();
        }

        /**
         * Lets the rest before the chip start again once the key is released.
         *
         * @returns {void}
         */
        function onKeyUp() {
            isKeyHeld = false;

            startDwell();
        }

        /**
         * Holds the chip back while a button is pressed and dismisses a shown chip on a click elsewhere.
         *
         * @param {MouseEvent} mouseEvent The button press.
         * @returns {void}
         */
        function onMouseDown(mouseEvent) {
            // A press on the chip or the builder is the overlay's own.
            if (view.testOwnEvent(mouseEvent)) {
                return;
            }

            isButtonHeld = true;

            closeChip();
        }

        /**
         * Targets the element under the pointer, in the modes that follow the pointer.
         *
         * @remarks
         * Owns the hover targeting. While the chip is shown the target is kept as long as the
         * pointer stays inside the element's rectangle or on the chip, so the pointer can cross a
         * child element on its way to the chip without losing it.
         *
         * @param {MouseEvent} mouseEvent The pointer move.
         * @returns {void}
         */
        function onMouseMove(mouseEvent) {
            const isPointerFollowed = Boolean(overlaySettings)
                && overlaySettings.target !== TARGET_MODES.focused
                && !view.testBuilderOpen();

            if (!isPointerFollowed) {
                return;
            }

            // The pointer on the chip keeps the target the chip belongs to.
            const clientX = mouseEvent.clientX;
            const clientY = mouseEvent.clientY;
            const isOnOverlay = view.testOwnEvent(mouseEvent) || view.testOwnPoint(clientX, clientY);

            if (isOnOverlay) {
                return;
            }

            // The pointer inside the framed element keeps it while its chip is shown.
            const isInsideTarget = view.testChipVisible()
                && Boolean(targetElement)
                && testPointInElement(targetElement, clientX, clientY);

            if (isInsideTarget) {
                return;
            }

            setTarget(resolveTarget(resolveElementFromPoint(clientX, clientY)));
        }

        /**
         * Lets the rest before the chip start again once the button is released.
         *
         * @returns {void}
         */
        function onMouseUp() {
            isButtonHeld = false;

            startDwell();
        }

        /**
         * Drops a pointer target when the pointer leaves the document or the window loses focus.
         *
         * @returns {void}
         */
        function onPointerLost() {
            // A focus target stays, and so does the element of an open builder.
            const isPointerTarget = Boolean(overlaySettings)
                && overlaySettings.target === TARGET_MODES.hover
                && !view.testBuilderOpen();

            if (isPointerTarget) {
                setTarget(null);
            }
        }

        /**
         * Reads the live value of a condition for the builder.
         *
         * @param {object} request What to read ({ condition, attributeName }).
         * @returns {object} The reading ({ actual, isSensitive }).
         */
        function onValueRequested(request) {
            // A protected element is never read, whatever the condition asks for.
            const isReadable = Boolean(builderElement) && !elementValues.testSensitiveElement(builderElement);

            if (!isReadable) {
                return { actual: null, isSensitive: Boolean(builderElement) };
            }

            // A condition that names an attribute reads it; every other one reads its source.
            const actual = request.condition.requiresAttribute === true
                ? elementValues.getAttributeValue(builderElement, request.attributeName)
                : elementValues.getSourceValue(builderElement, request.condition.source);

            return { actual, isSensitive: false };
        }

        /**
         * Drops a pointer target when the browser window loses the focus.
         *
         * @remarks
         * The listener runs in the capture phase, where the window also sees the blur of every
         * element in the page. Only the blur of the window itself means the pointer left; an
         * element blur, such as a field losing the focus to the chip, must keep the target.
         *
         * @param {FocusEvent} focusEvent The blur seen on the window.
         * @returns {void}
         */
        function onWindowBlur(focusEvent) {
            if (focusEvent.target !== globalScope) {
                return;
            }

            onPointerLost();
        }

        /**
         * Resolves the modal dialog that holds an element, through shadow roots.
         *
         * @remarks
         * Compute-only. A modal dialog makes the page outside it inert, so the overlay of an
         * element inside one has to be mounted inside the same dialog to stay clickable.
         *
         * @param {Element|null} element The targeted element.
         * @returns {Element|null} The closest modal dialog, or null when the element is in none.
         */
        function resolveModalDialog(element) {
            let currentElement = element;

            // Climb one tree at a time: closest stops at a shadow root, so continue from its host.
            while (currentElement) {
                const dialogElement = currentElement.closest(MODAL_DIALOG_SELECTOR);

                if (dialogElement) {
                    return dialogElement;
                }

                const rootNode = currentElement.getRootNode();

                currentElement = rootNode && rootNode.host
                    ? rootNode.host
                    : null;
            }

            return null;
        }

        /**
         * Resolves the element a candidate stands for as a target.
         *
         * @param {Element|null} element The element under the pointer or with the focus.
         * @returns {Element|null} The element, or null when it is never targeted.
         */
        function resolveTarget(element) {
            const isTargetable = Boolean(element)
                && element !== view.getHost()
                && !UNTARGETED_TAG_NAMES.has(element.localName);

            return isTargetable
                ? element
                : null;
        }

        /**
         * Changes the targeted element and restarts the frame and the rest before the chip.
         *
         * @param {Element|null} element The new target, or null for none.
         * @returns {void}
         */
        function setTarget(element) {
            if (element === targetElement) {
                return;
            }

            // A new target starts clean: no chip, no suppression and a fresh rest.
            targetElement = element;
            suppressedElement = null;
            view.hideChip();
            stopDwell();

            // Without a target nothing is drawn or tracked.
            if (!targetElement) {
                view.hideFrame();
                stopTracking();

                return;
            }

            // Mount the overlay where it can be clicked: inside the modal dialog of the target, if any.
            view.setMountParent(resolveModalDialog(targetElement));

            updatePosition();
            startTracking();
            startDwell();
        }

        /**
         * Starts the rest before the chip, when a chip part is offered and nothing holds it back.
         *
         * @returns {void}
         */
        function startDwell() {
            stopDwell();

            const isChipOffered = Boolean(overlaySettings)
                && (overlaySettings.isAssertionOffered || overlaySettings.isWaitOffered);
            const isDwellDue = isChipOffered
                && Boolean(targetElement)
                && targetElement !== suppressedElement
                && !view.testChipVisible()
                && !view.testBuilderOpen()
                && !isButtonHeld
                && !isKeyHeld;

            if (!isDwellDue) {
                return;
            }

            dwellTimerId = globalScope.setTimeout(onDwellElapsed, overlaySettings.waitMilliseconds);
        }

        /**
         * Binds the document listeners of this frame.
         *
         * @remarks
         * Capture phase, so the overlay still follows input a page stops, and passive, so the
         * overlay can never affect page behaviour. Leaving the document is heard on the root
         * element without capture, where it fires once instead of for every element crossed.
         *
         * @returns {void}
         */
        function startListeners() {
            const listenerOptions = { capture: true, passive: true };

            document.addEventListener("focusin", onFocusIn, listenerOptions);
            document.addEventListener("keydown", onKeyDown, listenerOptions);
            document.addEventListener("keyup", onKeyUp, listenerOptions);
            document.addEventListener("mousedown", onMouseDown, listenerOptions);
            document.addEventListener("mousemove", onMouseMove, listenerOptions);
            document.addEventListener("mouseup", onMouseUp, listenerOptions);
            document.addEventListener("scroll", updatePosition, listenerOptions);
            document.documentElement.addEventListener("mouseleave", onPointerLost, { passive: true });
            globalScope.addEventListener("blur", onWindowBlur, listenerOptions);
            globalScope.addEventListener("resize", updatePosition, listenerOptions);
        }

        /**
         * Starts moving the frame with its element.
         *
         * @returns {void}
         */
        function startTracking() {
            if (trackingTimerId !== null) {
                return;
            }

            trackingTimerId = globalScope.setInterval(updatePosition, TRACKING_INTERVAL_MILLISECONDS);
        }

        /**
         * Stops the rest before the chip.
         *
         * @returns {void}
         */
        function stopDwell() {
            if (dwellTimerId === null) {
                return;
            }

            globalScope.clearTimeout(dwellTimerId);
            dwellTimerId = null;
        }

        /**
         * Stops moving the frame.
         *
         * @returns {void}
         */
        function stopTracking() {
            if (trackingTimerId === null) {
                return;
            }

            globalScope.clearInterval(trackingTimerId);
            trackingTimerId = null;
        }

        /**
         * Tests whether a viewport point lies inside an element's rectangle.
         *
         * @param {Element} element The element to test against.
         * @param {number} clientX The horizontal viewport coordinate.
         * @param {number} clientY The vertical viewport coordinate.
         * @returns {boolean} True when the point is inside the rectangle.
         */
        function testPointInElement(element, clientX, clientY) {
            const bounds = element.getBoundingClientRect();
            const isInsideHorizontally = clientX >= bounds.left && clientX <= bounds.right;
            const isInsideVertically = clientY >= bounds.top && clientY <= bounds.bottom;

            return isInsideHorizontally && isInsideVertically;
        }

        /**
         * Moves the frame and the chip to where the target is now.
         *
         * @remarks
         * Runs on scroll, on resize and on the tracking timer. A target that left the page is
         * dropped, unless the builder is open on it: the builder then stays, so the user can read
         * why the step cannot be added.
         *
         * @returns {void}
         */
        function updatePosition() {
            if (!overlaySettings || !targetElement) {
                return;
            }

            // Drop a target that left the page; the element of an open builder only loses its frame.
            if (!targetElement.isConnected) {
                view.hideFrame();
                view.hideChip();

                if (!view.testBuilderOpen()) {
                    setTarget(null);
                }

                return;
            }

            // Redraw the frame when it is switched on, and keep a shown chip on the frame's edge. An
            // element without a box, such as one the page just hid, has nothing to frame.
            const bounds = targetElement.getBoundingClientRect();
            const isBoxed = bounds.width > 0 || bounds.height > 0;

            if (overlaySettings.isFrameEnabled && isBoxed) {
                view.showFrame(bounds, overlaySettings.frameThickness);
            } else {
                view.hideFrame();
            }

            if (view.testChipVisible()) {
                view.showChip(bounds, getChipParts());
            }
        }

        return {
            getHost,
            setSettings,
            testOwnEvent
        };
    }

    // Expose the controller factory on the shared namespace.
    namespace.stepOverlay = {
        TARGET_MODES,
        newStepOverlay
    };
})(globalThis);
