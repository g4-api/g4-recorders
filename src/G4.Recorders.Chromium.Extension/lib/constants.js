/**
 * Shared constants for the G4 Chromium Recorder extension.
 *
 * This module defines every value that more than one part of the extension needs
 * to agree on: the SignalR hub URL and method names, the runtime message channels
 * used between the content scripts and the background service worker, the storage
 * key, and the default user settings.
 *
 * @remarks
 * The file attaches its exports to a single global namespace (`globalThis.g4Recorder`)
 * instead of using ES imports. This is intentional: the same file must load in three
 * different execution contexts that do not share a module system here:
 *   - content scripts (classic scripts listed in the manifest, isolated world),
 *   - the background service worker (loaded with `importScripts`),
 *   - the popup and options HTML pages (loaded with `<script>` tags).
 * A shared global namespace is the only loading strategy that works the same way in
 * all three contexts while keeping the extension fully offline.
 */
(function initializeConstantsModule(globalScope) {
    // Create or reuse the single extension namespace shared across every context.
    const namespace = globalScope.g4Recorder = globalScope.g4Recorder || {};

    // The default SignalR hub endpoint. The official SignalR client receives the
    // http(s) URL and upgrades it to a WebSocket connection at runtime.
    const DEFAULT_HUB_URL = "http://localhost:9956/hub/v4/g4/peek";

    // Names of the hub methods the extension invokes on the server. These must match
    // the C# ChromiumPeekHub method names exactly (case-insensitive on the wire).
    const HUB_METHOD_NAMES = {
        registerRecorder: "RegisterRecorder",
        sendLocatorAmendment: "SendLocatorAmendment",
        sendLocatorTestResponse: "SendLocatorTestResponse",
        sendPeekResponse: "SendPeekResponse",
        sendRecordingEvent: "SendRecordingEvent"
    };

    // Name of the server-to-client broadcast. The extension does not consume it, but
    // it is documented here so the contract with consumer clients stays discoverable.
    const SERVER_BROADCAST_NAME = "ReceiveRecordingEvent";

    // Name of the server-to-client message the hub sends to ask this extension to close its
    // browser windows for a graceful stop. Must match ChromiumPeekHub.CloseBrowserClientMethod.
    const SERVER_CLOSE_BROWSER_NAME = "CloseBrowser";

    // Name of the server-to-extension request that asks the active browser context to resolve a DOM element.
    const SERVER_PEEK_REQUEST_NAME = "ReceivePeekRequest";

    // Name of the server-to-extension request that asks the active tab to evaluate one locator, so a
    // client can test a locator against the live browser while the recording is running.
    const SERVER_LOCATOR_TEST_REQUEST_NAME = "ReceiveLocatorTestRequest";

    // Name of the server-to-extension message that carries the overlay settings: the target frame,
    // and the assertion and wait chip with their vocabulary. The payload is null while no client
    // records, which removes the overlay. Must match ChromiumRecorderHub.ReceiveRecorderSettingsClientMethod.
    const SERVER_RECORDER_SETTINGS_NAME = "ReceiveRecorderSettings";

    // The hub path appended to a server origin to form a full hub URL. Used when the launcher's
    // bootstrap page reports which server this freshly launched browser must connect to.
    const SERVER_HUB_PATH = "/hub/v4/g4/peek";

    // The <meta> name that marks the launcher's bootstrap page. When the content script sees this
    // marker it reports the page origin's hub to the background worker instead of recording, so an
    // auto-launched browser connects back to the exact server that launched it.
    const BOOTSTRAP_META_NAME = "g4-recorder-bootstrap";

    // The path of the launcher's bootstrap page on the recorder host. The worker recognizes an open
    // bootstrap tab by it when the page loaded before the extension did, so its content script
    // never ran there. Must match the path ChromiumRecorderLauncher opens.
    const BOOTSTRAP_PAGE_PATH = "/recorder-bootstrap.html";

    // Runtime message channel names used with chrome.runtime messaging. Every message
    // exchanged between the content scripts, popup, options page, and background worker
    // uses one of these stable identifiers as its `channel` field.
    const MESSAGE_CHANNELS = {
        recordingEvent: "g4-recorder/recording-event",
        peekRequest: "g4-recorder/peek-request",
        // Sent by the worker to every frame of the active tab to evaluate one locator on demand.
        locatorTest: "g4-recorder/locator-test",
        // Sent by a content script when a page loads, to fetch the locators an earlier load of the
        // same page recorded so they can be re-tested on the fresh document.
        locatorRevisit: "g4-recorder/locator-revisit",
        // Sent by a content script when a hot test changed the verdicts of recorded locators.
        locatorVerdict: "g4-recorder/locator-verdict",
        requestStatus: "g4-recorder/request-status",
        statusChanged: "g4-recorder/status-changed",
        clearStack: "g4-recorder/clear-stack",
        reconnect: "g4-recorder/reconnect",
        settingsChanged: "g4-recorder/settings-changed",
        // Sent by the content script from the launcher's bootstrap page to tell the worker which
        // hub this launched browser must connect to (the launching server's origin + hub path).
        setHub: "g4-recorder/set-hub"
    };

    // Logical event-type buckets carried in the `type` field of a recording event.
    // These mirror the UiaPeek convention (Mouse/Keyboard) and extend it for the web.
    // "Context" covers frame and window switches that change the interaction surface
    // rather than acting on an element.
    const EVENT_TYPES = {
        mouse: "Mouse",
        keyboard: "Keyboard",
        form: "Form",
        navigation: "Navigation",
        context: "Context",
        // Steps the user adds through the in-page builder. Clients detect them by this type, so
        // the recorder is free to name the event after the plugin that replays it.
        assertion: "Assertion",
        wait: "Wait"
    };

    // The chrome.storage.sync key under which all user settings are persisted.
    const SETTINGS_STORAGE_KEY = "g4RecorderSettings";

    // The chrome.storage.session key under which the worker keeps the overlay settings the
    // recorder sent. Content scripts read it and watch it, so every frame of every tab draws the
    // same overlay; the worker removes it when the connection drops. Session storage is used
    // because the settings belong to one recording and must not survive a browser restart.
    const OVERLAY_SETTINGS_STORAGE_KEY = "g4RecorderOverlaySettings";

    // Default user settings. The settings store merges any stored values on top of
    // these defaults so a missing key always resolves to a safe value.
    const DEFAULT_SETTINGS = {
        hubUrl: DEFAULT_HUB_URL,
        isAutoConnectEnabled: true,
        isRedactPasswordsEnabled: false,
        maximumStackSize: 200,
        // How long the mouse must rest over an element before a Hover MoveMouseCursor is
        // recorded. Only used when enabledEvents.hover is on.
        hoverDwellMilliseconds: 5000,
        // How far, in pixels on either axis, the pointer has to move with the button down before
        // a press becomes a recorded drag and drop. Smaller moves stay a click. Only used when
        // enabledEvents.dragAndDrop is on.
        dragThresholdPixels: 8,
        // DOM context: element events carry a cleaned, Base64-encoded HTML snapshot of the markup
        // around the target (properties.domContext on the trigger node), rooted this many ancestors
        // above it and limited to this size before encoding. Clients use it to heal or optimise
        // locators; VS Code leaves it out of its flows unless a recorder opts in.
        isDomContextEnabled: true,
        domContextAncestorLevels: 2,
        domContextMaximumKilobytes: 16,
        // Locators: every element event carries a ranked list of verified locators. The best one is
        // an XPath built from what the user sees (label, role and name, placeholder); "UserFacing"
        // ranks those first, "TestHooks" ranks the explicit test attributes below first.
        locatorPreference: "UserFacing",
        // Attributes treated as explicit test hooks, in priority order.
        locatorTestHookAttributes: [
            "data-testid",
            "data-test-id",
            "data-test",
            "data-qa",
            "data-cy",
            "data-automation-id"
        ],
        // The longest text a locator matches in full; longer text is matched by its beginning.
        locatorMaximumTextLength: 80,
        // Record the control the user acted on (the button) instead of the innermost node the
        // click landed on (the icon inside it).
        isLocatorRetargetEnabled: true,
        // Keep re-testing recorded locators while recording: after the page settles and whenever
        // the same page loads again. Changed verdicts correct the already recorded locator.
        isLocatorHotTestingEnabled: true,
        reconnectDelaysMilliseconds: [0, 2000, 5000, 10000, 30000],
        enabledEvents: {
            click: true,
            doubleClick: true,
            contextMenu: true,
            // A middle click (auxclick with button 1) replays with InvokeMiddleClick.
            middleClick: true,
            // Drag and drop is on by default: without it a native drag is lost and a pointer drag
            // is recorded as a stray click.
            dragAndDrop: true,
            input: true,
            change: true,
            keyDown: true,
            keyUp: true,
            keyCombination: true,
            submit: true,
            // Scroll/wheel is off by default: a single gesture fires many wheel events,
            // which floods the recording. It can be re-enabled on the settings page.
            wheel: false,
            // Hover is off by default: it would otherwise fire whenever the mouse pauses.
            // Enable it to record a MoveMouseCursor for grabbing hard-to-inspect locators.
            hover: false,
            navigation: true,
            switchFrame: true,
            switchParentFrame: true,
            switchWindow: true,
            closeWindow: true
        }
    };

    // Expose the constants on the shared namespace as a frozen object so no consumer
    // can accidentally mutate cross-context configuration at runtime.
    namespace.constants = Object.freeze({
        BOOTSTRAP_META_NAME,
        BOOTSTRAP_PAGE_PATH,
        DEFAULT_HUB_URL,
        DEFAULT_SETTINGS,
        EVENT_TYPES,
        HUB_METHOD_NAMES,
        MESSAGE_CHANNELS,
        OVERLAY_SETTINGS_STORAGE_KEY,
        SERVER_BROADCAST_NAME,
        SERVER_CLOSE_BROWSER_NAME,
        SERVER_HUB_PATH,
        SERVER_LOCATOR_TEST_REQUEST_NAME,
        SERVER_PEEK_REQUEST_NAME,
        SERVER_RECORDER_SETTINGS_NAME,
        SETTINGS_STORAGE_KEY
    });
})(globalThis);
