/**
 * Style sheet of the in-page recorder overlay: the target frame, the chip and the builder.
 *
 * The overlay lives inside a shadow root of the recorded page, so its styles cannot come from an
 * extension CSS file: a page only loads those through web-accessible resources, which would let
 * any site detect the extension. The sheet is therefore kept as text and adopted by the shadow
 * root. It follows the same three-part split as the extension's CSS components: parameters,
 * layout and visual language.
 *
 * @remarks
 * Loaded as a content script in every frame, before the overlay view that adopts it. The colors
 * are the G4 dark theme of the UIA recorder overlay, so both recorders look the same. The frame
 * color and thickness are the only values set at runtime, through the two frame parameters.
 */
(function initializeStepOverlayStylesModule(globalScope) {
    // Create or reuse the single extension namespace shared across every context.
    const namespace = globalScope.g4Recorder = globalScope.g4Recorder || {};

    // Parameters: custom properties only. The frame color and thickness are replaced at runtime
    // from the recorder settings; everything else is the fixed G4 dark theme.
    const PARAMETERS_STYLES = `
        .overlay {
            --overlay-frame-color: #00b4ff;
            --overlay-frame-thickness: 2px;
            --overlay-accent: #00b4ff;
            --overlay-accent-text: #050508;
            --overlay-background: #0a0a14;
            --overlay-border: #607080;
            --overlay-border-soft: #445264;
            --overlay-fails: #ff5c5c;
            --overlay-header: #050508;
            --overlay-highlight: #1a1a2a;
            --overlay-muted-text: #8796a6;
            --overlay-passes: #00e676;
            --overlay-selection: #0077b6;
            --overlay-surface: #11111c;
            --overlay-text: #ffffff;
            --overlay-font-family: "Segoe UI", system-ui, -apple-system, sans-serif;
            --overlay-monospace-font-family: ui-monospace, "Cascadia Code", "Consolas", monospace;
            --overlay-font-size: 12px;
            --overlay-space: 8px;
            --overlay-builder-width: 340px;
        }
    `;

    // Layout: position, size, spacing and flow. No colors.
    const LAYOUT_STYLES = `
        [hidden] {
            display: none !important;
        }

        .overlay {
            position: fixed;
            inset: 0;
            pointer-events: none;
        }

        .overlay-frame {
            position: fixed;
            box-sizing: border-box;
            pointer-events: none;
        }

        .overlay-chip {
            position: fixed;
            display: flex;
            pointer-events: auto;
        }

        .overlay-chip-caption,
        .overlay-chip-part {
            box-sizing: border-box;
            display: flex;
            align-items: center;
            gap: 5px;
            margin: 0;
            padding: 3px 8px;
            white-space: nowrap;
        }

        .overlay-chip-caption {
            display: block;
            max-width: 220px;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .overlay-chip-part {
            margin-left: -1px;
        }

        .overlay-icon {
            flex: none;
            width: 13px;
            height: 13px;
        }

        .overlay-builder {
            position: fixed;
            box-sizing: border-box;
            display: flex;
            flex-direction: column;
            width: var(--overlay-builder-width);
            max-width: calc(100vw - 2 * var(--overlay-space));
            max-height: calc(100vh - 2 * var(--overlay-space));
            pointer-events: auto;
        }

        .overlay-builder-title-bar {
            display: flex;
            align-items: center;
            padding: var(--overlay-space);
            touch-action: none;
        }

        .overlay-builder-switch {
            display: flex;
            margin-right: auto;
        }

        .overlay-switch-part {
            box-sizing: border-box;
            display: flex;
            align-items: center;
            gap: 5px;
            margin: 0;
            padding: 2px 10px;
            white-space: nowrap;
        }

        .overlay-switch-part + .overlay-switch-part {
            margin-left: -1px;
        }

        .overlay-builder-close {
            box-sizing: border-box;
            width: 22px;
            height: 22px;
            margin: 0;
            padding: 0;
        }

        .overlay-builder-body {
            display: flex;
            flex-direction: column;
            gap: var(--overlay-space);
            padding: var(--overlay-space);
            overflow: auto;
        }

        .overlay-builder-target {
            display: flex;
            align-items: center;
            gap: 6px;
            min-width: 0;
        }

        .overlay-builder-target-mark {
            flex: none;
            width: 6px;
            height: 6px;
        }

        .overlay-builder-target-text {
            min-width: 0;
            overflow: hidden;
            text-overflow: ellipsis;
            white-space: nowrap;
        }

        .overlay-field-row {
            display: flex;
            gap: var(--overlay-space);
        }

        .overlay-field-row > .overlay-field {
            flex: 1;
            min-width: 0;
        }

        .overlay-field {
            display: flex;
            flex-direction: column;
            gap: 3px;
        }

        .overlay-input {
            box-sizing: border-box;
            width: 100%;
            margin: 0;
            padding: 4px 6px;
        }

        .overlay-input-expected {
            min-height: 44px;
            resize: vertical;
        }

        .overlay-check {
            display: flex;
            align-items: center;
            gap: var(--overlay-space);
            min-width: 0;
            padding: 6px 8px;
        }

        .overlay-check-verdict {
            flex: none;
            white-space: nowrap;
        }

        .overlay-check-value {
            min-width: 0;
            overflow: hidden;
            text-overflow: ellipsis;
            white-space: nowrap;
        }

        .overlay-builder-buttons {
            display: flex;
            align-items: center;
            justify-content: flex-end;
            gap: var(--overlay-space);
            padding: var(--overlay-space);
        }

        .overlay-builder-hint {
            margin-right: auto;
            white-space: nowrap;
        }

        .overlay-key {
            padding: 0 4px;
        }

        .overlay-button {
            box-sizing: border-box;
            margin: 0;
            padding: 4px 12px;
            white-space: nowrap;
        }
    `;

    // Visual language: colors, borders, typography and states. No positioning.
    const VISUAL_STYLES = `
        .overlay {
            color: var(--overlay-text);
            font-family: var(--overlay-font-family);
            font-size: var(--overlay-font-size);
            font-style: normal;
            font-weight: 400;
            line-height: 1.35;
            letter-spacing: normal;
            text-align: left;
            text-transform: none;
            direction: ltr;
        }

        .overlay-frame {
            border: var(--overlay-frame-thickness) solid var(--overlay-frame-color);
        }

        .overlay-chip-part,
        .overlay-switch-part,
        .overlay-button,
        .overlay-builder-close {
            border: 1px solid var(--overlay-border-soft);
            border-radius: 0;
            background: var(--overlay-surface);
            color: var(--overlay-text);
            font: inherit;
            cursor: pointer;
        }

        .overlay-chip-caption {
            border: 1px solid var(--overlay-border-soft);
            background: var(--overlay-header);
            color: var(--overlay-muted-text);
            font-family: var(--overlay-monospace-font-family);
            font-size: 11px;
        }

        .overlay-icon {
            fill: currentColor;
        }

        .overlay-switch-part {
            color: var(--overlay-muted-text);
        }

        .overlay-switch-part[aria-pressed="true"] {
            border-color: var(--overlay-accent);
            background: var(--overlay-accent);
            color: var(--overlay-accent-text);
            font-weight: 600;
        }

        .overlay-switch-part:hover,
        .overlay-switch-part:focus-visible {
            position: relative;
            border-color: var(--overlay-accent);
            outline: none;
        }

        .overlay-chip-part:hover,
        .overlay-chip-part:focus-visible {
            position: relative;
            border-color: var(--overlay-frame-color);
            outline: none;
        }

        .overlay-chip-part:active,
        .overlay-button:active,
        .overlay-builder-close:active {
            background: var(--overlay-header);
        }

        .overlay-builder {
            border: 1px solid var(--overlay-border-soft);
            background: var(--overlay-background);
            box-shadow: 0 6px 24px rgb(0 0 0 / 55%);
        }

        .overlay-builder-title-bar {
            background: var(--overlay-header);
            cursor: move;
            user-select: none;
        }

        .overlay-builder-target,
        .overlay-field-caption,
        .overlay-builder-hint {
            color: var(--overlay-muted-text);
        }

        .overlay-builder-target {
            font-family: var(--overlay-monospace-font-family);
            font-size: 11px;
        }

        .overlay-builder-target-mark {
            background: var(--overlay-accent);
        }

        .overlay-builder-hint {
            font-size: 11px;
        }

        .overlay-key {
            border: 1px solid var(--overlay-border-soft);
            font-family: var(--overlay-monospace-font-family);
            font-size: 10px;
        }

        .overlay-input {
            border: 1px solid var(--overlay-border-soft);
            border-radius: 0;
            background: var(--overlay-surface);
            color: var(--overlay-text);
            font: inherit;
            color-scheme: dark;
        }

        .overlay-check {
            background: var(--overlay-highlight);
        }

        .overlay-check-verdict {
            font-weight: 600;
        }

        .overlay-check-passes {
            color: var(--overlay-passes);
        }

        .overlay-check-fails {
            color: var(--overlay-fails);
        }

        .overlay-check-pending {
            color: var(--overlay-muted-text);
        }

        .overlay-check-value {
            color: var(--overlay-muted-text);
            font-family: var(--overlay-monospace-font-family);
            user-select: text;
        }

        .overlay-input:hover,
        .overlay-input:focus,
        .overlay-button:hover,
        .overlay-button:focus-visible,
        .overlay-builder-close:hover,
        .overlay-builder-close:focus-visible {
            border-color: var(--overlay-accent);
            outline: none;
        }

        .overlay-input::selection,
        .overlay-check-value::selection {
            background: var(--overlay-selection);
            color: var(--overlay-text);
        }

        .overlay-button-primary {
            border-color: var(--overlay-accent);
            background: var(--overlay-accent);
            color: var(--overlay-accent-text);
        }

        .overlay-button:disabled {
            opacity: 0.45;
            cursor: default;
        }

        .overlay-message {
            color: var(--overlay-muted-text);
        }

        @media (forced-colors: active) {
            .overlay-builder,
            .overlay-chip-caption,
            .overlay-chip-part,
            .overlay-switch-part,
            .overlay-button,
            .overlay-input {
                border-color: CanvasText;
            }

            .overlay-switch-part[aria-pressed="true"] {
                background: Highlight;
                color: HighlightText;
            }
        }
    `;

    // Expose the complete sheet in cascade order: parameters, then layout, then visual language.
    namespace.stepOverlayStyles = Object.freeze({
        styleSheetText: [PARAMETERS_STYLES, LAYOUT_STYLES, VISUAL_STYLES].join("\n")
    });
})(globalThis);
