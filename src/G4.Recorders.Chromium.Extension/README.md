# G4 Chromium Recorder

A vanilla-JavaScript Manifest V3 browser extension that records interactions in the
browser and streams them to the G4 **Chromium recorder** SignalR hub (`ChromiumRecorderHub`) using the same response
contract as the **UIA** desktop recorder. A consumer client connected to the hub
receives each interaction as a `ReceiveRecordingEvent` broadcast whose payload is shaped
like a UIA recorder event.

The extension is fully offline: the official Microsoft SignalR client is vendored into
the project and no script is ever fetched from a network at runtime.

## How it works

```text
DOM event (any frame)
  -> content-script.js builds a RecorderEventModel (ranked, verified locators + ARIA mapping)
  -> chrome.runtime message to the background service worker
  -> background.js invokes SendRecordingEvent on the hub (SignalR over WebSocket)
  -> C# ChromiumRecorderHub re-broadcasts ReceiveRecordingEvent { value: <event> }
  -> consumer clients receive the event
```

Recording is **always-on while connected**. Each successful connect (including an
automatic reconnect) starts a new session and clears the captured-event stack shown in
the popup.

## Contract

The payload matches the shared recorder C# models in `G4.Recorders.Common.Domain` (camelCase on the wire):

- `RecorderEventModel` — `{ chain, event, machineName, timestamp, type, value }`
- `ChainModel` — `{ locator, path[], point, mouseOffset, topWindow, trigger }`
- `RecorderNodeModel` — `{ automationId, bounds, className, controlTypeId, controlType,
  frameworkId, isTopWindow, isTriggerElement, machine, name, patterns[], processId,
  properties, runtimeId[] }`
- `BoundsRectangle` — `{ height, width, X, Y }` (X = Left, Y = Top)
- `RecorderPointModel` — `{ X, Y }`
- `RecorderOffsetModel` — `{ x, y }`, the shape of `chain.mouseOffset`. The extension does not set it today.

The extension's contract builder (`lib/recorder-contract.js`) still adds an event-level `offset`. The hub models have no such property, so it is not part of the contract and is not forwarded to consumers.

### DOM → contract mapping

| Contract field | Source in the browser |
| --- | --- |
| `locator` | best verified XPath of the trigger element, built from what the user sees (`lib/locator-candidates.js`) |
| `properties.locators` / `properties.locatorStrength` / `properties.locatorId` | trigger node of element events only: the ranked locator list, its strength label, and the identifier a locator amendment refers to |
| `properties.shadowPath` / `properties.originalLocator` | trigger node only, when they apply: the path into a shadow root, and the raw target of a retargeted click |
| `properties.cssSelector` | structural CSS selector of the element |
| `properties.domContext` / `properties.domContextLength` | trigger node of element events only: Base64 (UTF-8) of the cleaned markup around the element, and its decoded byte count (`lib/dom-context.js`) |
| `controlType` | ARIA `role`, else the tag name |
| `automationId` | element `id`, else `data-test-id` |
| `name` | accessible name (aria-labelledby, aria-label, `<label>`, alt/placeholder/title, text) |
| `className` | the element `class` attribute |
| `bounds` | `getBoundingClientRect()` |
| `machine.name` / `machine.publicAddress` | page hostname / page origin |

UI Automation-only fields (`controlTypeId`, `frameworkId`, `patterns`, `processId`,
`runtimeId`) have no DOM equivalent and are emitted as empty/zero defaults so the JSON
shape stays identical.

### Captured events

The event catalog moved to [docs/events/chromium-events.md](../../docs/events/chromium-events.md). It lists every `event` name, its trigger, its `type` and its `value`.

### Assertions and waits

While a client records, the content script frames the targeted element and offers an `Assert` and `Wait` chip that
opens a builder, like the UIA recorder. An added step is sent as an event of type `Assertion` or `Wait`. The recorder
host owns the settings and the vocabulary in its `assertions.json` and sends them through `ReceiveRecorderSettings`;
the worker keeps them in `chrome.storage.session`, where every frame reads them. See
[docs/events/assertions.md](../../docs/events/assertions.md#chromium-recorder).

## Project layout

```text
manifest.json
js/
  signalr.min.js        vendored official @microsoft/signalr 8.0.7 (offline)
  background.js         classic service worker: connection, session, stack, relay
  content-script.js     DOM capture in every frame
lib/
  constants.js          shared config, channels, defaults
  settings-store.js     chrome.storage.sync wrapper
  recorder-contract.js  contract builders
  dom-locator.js        locator primitives: absolute XPath, CSS selector, literals, evaluator
  dom-accessibility.js  role, accessible name, label, actionable ancestor
  locator-candidates.js ranked, verified locator candidates (user-facing first)
  locator-monitor.js    hot testing: settle test and revisit test
  dom-context.js        Base64 snapshot of the markup around the target
  dom-mapper.js         element -> node, chain builder
  event-catalog.js      DOM event -> { type, event, value }
  element-values.js     live element values for the assertion and wait builder
  step-check.js         live check of the builder: would the step pass right now
  step-overlay-icons.js the check list and stopwatch icons of the two step types
  step-overlay-styles.js style sheet of the in-page overlay (parameters, layout, visual)
  step-overlay-view.js  target frame, chip and builder inside a closed shadow root
  step-overlay.js       overlay controller: targeting, the rest before the chip, added steps
  signalr-connection.js wrapper over the official SignalR client
  form-controls.js      on/off switch + themed number field enhancers
css/                    parameters / layout / visual split per component (+ fonts.css,
                        form-controls.*), palette matched to the G4 designer
fonts/                  Inter (body/UI) + Space Grotesk (titles), self-hosted (offline)
components/
  popup/                popup.html / popup.js (+ layout, parameters, visual CSS)
  options/              options.html / options.js (+ layout, parameters, visual CSS)
  form-controls/        form-controls.js (+ layout, parameters, visual CSS)
icons/
```

## Location & loading

The extension lives in the `src\G4.Recorders.Chromium.Extension` folder of this repository
and is linked into the `G4.Recorders.Chromium` host project. On build,
`G4.Recorders.Chromium.csproj` copies it into the output under
`G4.Recorders.Chromium.Extension`, and `ChromiumRecorderLauncher` launches
Chrome with the browser load-extension argument pointing at that output folder. So
running `G4.Recorders.Chromium` auto-loads the extension — no manual step required.

### Manual load (optional)

1. Build/start the C# `G4.Recorders.Chromium` hub so it listens on `http://localhost:9956`.
2. Open `chrome://extensions` in a Chromium browser.
3. Enable **Developer mode**.
4. Click **Load unpacked** and select the `src\G4.Recorders.Chromium.Extension` folder
   of this repository.
5. Open the popup to confirm the status shows **Connected**.

## Settings

Open the popup and click **Settings** (or use the browser's extension options):

- **Hub URL** — the SignalR hub endpoint (default `http://localhost:9956/hub/v4/g4/peek`).
- **Connect automatically** — connect on browser start.
- **Reconnect delays** — backoff for automatic reconnect.
- **Redact passwords** — mask values from password/sensitive fields (default off).
- **Maximum events per session** — popup stack cap (default 200).
- **Events to capture** — per-event-type toggles.
- **Locators** — whether test hooks rank above user-facing locators, the test hook attribute
  list, retargeting a click to its control, and hot testing while recording.

> Changing the hub host or port may require updating `host_permissions` in
> `manifest.json`, because extension host permissions are static.

## Server-side requirement

The C# `G4.Recorders.Chromium` hub exposes a relay method the extension invokes:

```csharp
[HubMethodName(name: nameof(SendRecordingEvent))]
public Task SendRecordingEvent(ChromiumEventModel recordingEvent)
{
    return _eventCapture.BroadcastRecordingEventAsync(recordingEvent);
}

// ChromiumEventCaptureService.BroadcastRecordingEventAsync
return _hubContext.Clients.All.SendAsync(
    method: "ReceiveRecordingEvent",
    arg1: new { Value = recordingEvent });
```

The hub's CORS origin check must also allow the extension origin
(`chrome-extension://...`) so the WebSocket upgrade passes SignalR origin validation.

## Notes & limitations

- The connection uses `skipNegotiation` with the WebSockets transport so the official
  SignalR client runs inside a service worker (no `XMLHttpRequest`/`document`).
- Browser coordinates are viewport-relative (`clientX`/`clientY`); true screen
  coordinates are not available to web pages.
- Locators are scoped to each frame's own document; cross-frame interactions are
  recorded with the frame's local path.
- A target inside a shadow root, open or closed, is addressed by a CSS shadow path
  (`host >>> inner`). Closed roots are read through `chrome.dom.openOrClosedShadowRoot`, which
  needs no extra permission.
- A drag and drop is recorded as one `InvokeDragAndDrop` event with the drop element's chain in
  `value.target.chain`, for HTML drags and for drags a page runs on mouse events.
- The locator rules, strategies and verdicts are described in
  [docs/events/chromium-events.md](../../docs/events/chromium-events.md#locators).
- The locator lab (`recorder-locator-lab.html` on the recorder host) and its automated test
  (`src/G4.Recorders.Chromium.Extension.Tests`, run with `node run-locator-lab.mjs`) prove that
  recorded locators survive inserted content, reordering, regenerated ids and a re-render.
