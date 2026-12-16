/**
 * Live element values for the assertion and wait builder of the G4 Chromium Recorder extension.
 *
 * The builder shows the current value of the element it was opened on and suggests it as the
 * expected value. This module reads that value the way the G4 web driver reads it on replay, so
 * a suggested value passes when the recorded step runs.
 *
 * @remarks
 * Loaded as a content script in every frame, after the locator module it builds on. Every
 * function is compute-only: nothing here changes the page or keeps state. A value source is a
 * name from the recorder's assertions.json (the `Source` of a condition); an unknown source
 * reads as no value, so a newer recorder file never breaks an older extension.
 */
(function initializeElementValuesModule(globalScope) {
    // Create or reuse the single extension namespace shared across every context.
    const namespace = globalScope.g4Recorder = globalScope.g4Recorder || {};

    // The locator module owns the rendered-text reading that link-text locators already use.
    const { locator } = namespace;

    // The value sources a condition of the recorder's assertions.json can name.
    const VALUE_SOURCES = Object.freeze({
        isDisabled: "IsDisabled",
        isEnabled: "IsEnabled",
        isNotSelected: "IsNotSelected",
        isNotVisible: "IsNotVisible",
        isSelected: "IsSelected",
        isVisible: "IsVisible",
        text: "Text",
        textLength: "TextLength"
    });

    // The names the web driver reads as a live property instead of a markup attribute: the typed
    // value of a field and the markup of an element.
    const PROPERTY_NAMES = Object.freeze({
        innerhtml: "innerHTML",
        outerhtml: "outerHTML",
        value: "value"
    });

    // The attributes suggested first in the builder, because assertions use them most.
    const PREFERRED_ATTRIBUTE_NAMES = ["value", "href", "src", "title", "placeholder", "aria-label"];

    // The longest element caption the builder shows; a longer name is cut with an ellipsis.
    const MAXIMUM_CAPTION_LENGTH = 60;

    /**
     * Lists the attribute names the builder suggests for an element.
     *
     * @remarks
     * Compute-only. The common assertion attributes the element can answer come first, then its
     * other markup attributes in document order. Inline event handlers and the style attribute
     * are left out, because nobody asserts them and they crowd the list.
     *
     * @param {Element} element The element the builder was opened on.
     * @returns {string[]} The suggested names, without duplicates.
     */
    function getAttributeNames(element) {
        // Start with the common names this element has a value for.
        const preferredNames = PREFERRED_ATTRIBUTE_NAMES.filter(
            (name) => getAttributeValue(element, name) !== null
        );

        // Add the element's own attributes, skipping the ones that are never asserted.
        const ownNames = Array.from(element.attributes)
            .map((attribute) => attribute.name)
            .filter((name) => !name.startsWith("on") && name !== "style");

        return Array.from(new Set([...preferredNames, ...ownNames]));
    }

    /**
     * Reads one attribute of an element the way the G4 ElementAttribute condition reads it.
     *
     * @remarks
     * Compute-only. On replay the condition asks the driver for the live value of `value` and
     * for the markup of `innerHTML` and `outerHTML`; every other name is a plain markup attribute.
     * A boolean attribute such as `disabled` reads as "true" while present, which is what the
     * WebDriver attribute command answers.
     *
     * @param {Element} element The element to read.
     * @param {string} attributeName The attribute name the user typed.
     * @returns {string|null} The value, or null when the name is blank or the attribute is absent.
     */
    function getAttributeValue(element, attributeName) {
        // A blank name reads nothing, so the builder shows no value until the user names one.
        const name = typeof attributeName === "string"
            ? attributeName.trim()
            : "";

        if (name === "") {
            return null;
        }

        // Read the names the driver answers from live properties, so typed text is seen.
        const propertyName = PROPERTY_NAMES[name.toLowerCase()];

        if (propertyName) {
            const propertyValue = element[propertyName];

            return typeof propertyValue === "string"
                ? propertyValue
                : null;
        }

        // Every other name is a markup attribute; an absent one reads as no value.
        const attributeValue = element.getAttribute(name);
        const isAbsent = attributeValue === null;

        if (isAbsent) {
            return null;
        }

        // A boolean attribute has no text of its own; the driver reports it as "true".
        const isBooleanAttribute = attributeValue === "" && typeof element[name] === "boolean";

        return isBooleanAttribute
            ? "true"
            : attributeValue;
    }

    /**
     * Describes an element in one short line for the top of the builder.
     *
     * @remarks
     * Compute-only. The caption is the tag with the best identity the element offers: its id,
     * otherwise its accessible name. A sensitive element never contributes its content.
     *
     * @param {Element} element The element the builder was opened on.
     * @param {string} accessibleName The accessible name resolved by the accessibility module.
     * @returns {string} The caption, for example `button "Save"` or `input #email`.
     */
    function getElementCaption(element, accessibleName) {
        // Name the tag first, because it tells the user what kind of element was picked.
        const tagName = element.localName || "element";

        // Prefer the id; it is short and the user recognises it from the page source.
        if (element.id) {
            return `${tagName} #${element.id}`;
        }

        // Fall back to the accessible name, cut to a length that fits one line.
        const name = typeof accessibleName === "string"
            ? accessibleName.trim()
            : "";

        if (name === "") {
            return tagName;
        }

        const isLongName = name.length > MAXIMUM_CAPTION_LENGTH;
        const shortName = isLongName
            ? `${name.slice(0, MAXIMUM_CAPTION_LENGTH)}...`
            : name;

        return `${tagName} "${shortName}"`;
    }

    /**
     * Reads the live value a condition source names.
     *
     * @remarks
     * Compute-only. Each source mirrors the G4 condition that asserts it on replay: the rendered
     * text, its length, and the enabled, selected and visible state as "true" or "false". Every
     * state has a negated source, so the builder shows "true" exactly when its condition holds.
     *
     * @param {Element} element The element to read.
     * @param {string} source The source name from the recorder's assertions.json.
     * @returns {string|null} The value as text, or null for a missing or unknown source.
     */
    function getSourceValue(element, source) {
        // Each known source maps to one reader; an unknown source has none and reads as no value.
        const readers = {
            [VALUE_SOURCES.isDisabled]: () => `${element.matches(":disabled")}`,
            [VALUE_SOURCES.isEnabled]: () => `${!element.matches(":disabled")}`,
            [VALUE_SOURCES.isNotSelected]: () => `${!testSelected(element)}`,
            [VALUE_SOURCES.isNotVisible]: () => `${!testVisible(element)}`,
            [VALUE_SOURCES.isSelected]: () => `${testSelected(element)}`,
            [VALUE_SOURCES.isVisible]: () => `${testVisible(element)}`,
            [VALUE_SOURCES.text]: () => locator.getRenderedText(element),
            [VALUE_SOURCES.textLength]: () => `${locator.getRenderedText(element).length}`
        };
        const reader = typeof source === "string"
            ? readers[source]
            : undefined;

        return reader
            ? reader()
            : null;
    }

    /**
     * Tests whether an element holds content that must never be read or suggested.
     *
     * @remarks
     * Compute-only. A password field and anything the page marked with `data-sensitive` count,
     * matching what the DOM context module blanks.
     *
     * @param {Element} element The element the builder was opened on.
     * @returns {boolean} True when the builder must not show or prefill the value.
     */
    function testSensitiveElement(element) {
        const isPasswordField = element.localName === "input" && element.type === "password";
        const isMarkedSensitive = Boolean(element.closest("[data-sensitive]"));

        return isPasswordField || isMarkedSensitive;
    }

    /**
     * Tests whether an element is selected the way the WebDriver selected command answers.
     *
     * @param {Element} element The element to read.
     * @returns {boolean} True for a checked checkbox or radio button and for a selected option.
     */
    function testSelected(element) {
        // Only an option and a checkable input have a selected state; everything else is not selected.
        if (element.localName === "option") {
            return element.selected === true;
        }

        return element.localName === "input" && element.checked === true;
    }

    /**
     * Tests whether an element is displayed the way the driver's visible condition sees it.
     *
     * @remarks
     * Compute-only. The browser's own visibility check covers `display`, `visibility` and
     * `opacity` on the element and its ancestors; an element without a box is not displayed.
     *
     * @param {Element} element The element to read.
     * @returns {boolean} True when the element is rendered and takes up space.
     */
    function testVisible(element) {
        // Ask the browser first, when it offers the check, because it also reads the ancestors.
        const isCheckAvailable = typeof element.checkVisibility === "function";
        const isRendered = isCheckAvailable
            ? element.checkVisibility({ opacityProperty: true, visibilityProperty: true })
            : true;

        // An element without a box is not displayed even when no style hides it.
        const bounds = element.getBoundingClientRect();
        const isBoxed = bounds.width > 0 && bounds.height > 0;

        return isRendered && isBoxed;
    }

    // Expose the value readers on the shared namespace.
    namespace.elementValues = {
        VALUE_SOURCES,
        getAttributeNames,
        getAttributeValue,
        getElementCaption,
        getSourceValue,
        testSensitiveElement
    };
})(globalThis);
