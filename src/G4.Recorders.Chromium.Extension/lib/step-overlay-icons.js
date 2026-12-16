/**
 * Icons of the in-page recorder overlay: the list icon of an assertion and the stopwatch icon of
 * a wait.
 *
 * The chip parts and the mode switch of the builder show the same two icons, so a user learns one
 * sign per step type. The UIA recorder draws the same shapes from the same path data.
 *
 * @remarks
 * Loaded as a content script in every frame, before the overlay view. An icon is built through
 * the DOM as an inline SVG element, never from markup, and takes the text color of its parent, so
 * it follows every state of the button it sits in. Each shape is drawn on a 640 by 640 grid.
 */
(function initializeStepOverlayIconsModule(globalScope) {
    // Create or reuse the single extension namespace shared across every context.
    const namespace = globalScope.g4Recorder = globalScope.g4Recorder || {};

    // The namespace every SVG element has to be created in.
    const SVG_NAMESPACE = "http://www.w3.org/2000/svg";

    // The grid both shapes are drawn on.
    const ICON_VIEW_BOX = "0 0 640 640";

    // The assertion icon: a check list with two ticked rows.
    const ASSERTION_PATH = [
        "M197.8 100.3C208.7 107.9 211.3 122.9 203.7 133.7L147.7 213.7C143.6 219.5 137.2 223.2 130.1 223.8",
        "C123 224.4 116 222 111 217L71 177C61.7 167.6 61.7 152.4 71 143C80.3 133.6 95.6 133.7 105 143",
        "L124.8 162.8L164.4 106.2C172 95.3 187 92.7 197.8 100.3z",
        "M197.8 260.3C208.7 267.9 211.3 282.9 203.7 293.7L147.7 373.7C143.6 379.5 137.2 383.2 130.1 383.8",
        "C123 384.4 116 382 111 377L71 337C61.6 327.6 61.6 312.4 71 303.1C80.4 293.8 95.6 293.7 104.9 303.1",
        "L124.7 322.9L164.3 266.3C171.9 255.4 186.9 252.8 197.7 260.4z",
        "M288 160C288 142.3 302.3 128 320 128L544 128C561.7 128 576 142.3 576 160C576 177.7 561.7 192 544 192",
        "L320 192C302.3 192 288 177.7 288 160z",
        "M288 320C288 302.3 302.3 288 320 288L544 288C561.7 288 576 302.3 576 320C576 337.7 561.7 352 544 352",
        "L320 352C302.3 352 288 337.7 288 320z",
        "M224 480C224 462.3 238.3 448 256 448L544 448C561.7 448 576 462.3 576 480C576 497.7 561.7 512 544 512",
        "L256 512C238.3 512 224 497.7 224 480z",
        "M128 440C150.1 440 168 457.9 168 480C168 502.1 150.1 520 128 520C105.9 520 88 502.1 88 480",
        "C88 457.9 105.9 440 128 440z"
    ].join("");

    // The wait icon: a stopwatch.
    const WAIT_PATH = [
        "M264.5 64C251.2 64 240.5 74.7 240.5 88C240.5 101.3 251.2 112 264.5 112L296.5 112L296.5 137.3",
        "C188.5 149.2 104.5 240.8 104.5 352C104.5 471.3 201.2 568 320.5 568C439.8 568 536.5 471.3 536.5 352",
        "C536.5 312.2 525.7 274.9 506.9 242.8L535.1 214.6C547.6 202.1 547.6 181.8 535.1 169.3",
        "C522.6 156.8 502.3 156.8 489.8 169.3L466.4 192.7C433.5 162.5 391.2 142.4 344.4 137.2L344.4 111.9",
        "L376.4 111.9C389.7 111.9 400.4 101.2 400.4 87.9C400.4 74.6 389.7 63.9 376.4 63.9L264.4 63.9z",
        "M344.5 248L344.5 352C344.5 365.3 333.8 376 320.5 376C307.2 376 296.5 365.3 296.5 352L296.5 248",
        "C296.5 234.7 307.2 224 320.5 224C333.8 224 344.5 234.7 344.5 248z"
    ].join("");

    // The icons by name. The names are the step modes, so a part finds its icon by its mode.
    const ICON_PATHS = Object.freeze({
        Assertion: ASSERTION_PATH,
        Wait: WAIT_PATH
    });

    /**
     * Creates the icon of a step mode.
     *
     * @remarks
     * Compute-only. The icon is decorative, because the part it sits in always carries its label,
     * so it is hidden from assistive technology.
     *
     * @param {string} mode The step mode, "Assertion" or "Wait".
     * @returns {SVGElement} The icon element.
     */
    function newIcon(mode) {
        const iconElement = document.createElementNS(SVG_NAMESPACE, "svg");
        const pathElement = document.createElementNS(SVG_NAMESPACE, "path");

        pathElement.setAttribute("d", ICON_PATHS[mode] || "");
        iconElement.setAttribute("class", "overlay-icon");
        iconElement.setAttribute("aria-hidden", "true");
        iconElement.setAttribute("viewBox", ICON_VIEW_BOX);
        iconElement.append(pathElement);

        return iconElement;
    }

    // Expose the icon factory on the shared namespace.
    namespace.stepOverlayIcons = {
        newIcon
    };
})(globalThis);
