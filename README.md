# G4 Recorders — UI Automation, Chromium & SAP Recording Tools

[![Build & Release](https://github.com/g4-api/g4-recorders/actions/workflows/release-pipeline.yml/badge.svg)](https://github.com/g4-api/g4-recorders/actions/workflows/release-pipeline.yml)

## Table of Contents

* [What is this?](#what-is-this)
* [The Tools at a Glance](#the-tools-at-a-glance)
* [Quick Start](#quick-start)
  * [Download and Run](#download-and-run)
  * [Verify the Services](#verify-the-services)
* [Recording Event Contract (shared)](#recording-event-contract-shared)
* [UIA Recorder — Desktop Recorder](#uia-recorder--desktop-recorder)
  * [Command-Line Usage](#command-line-usage)
  * [cURL API Usage](#curl-api-usage)
  * [SignalR Hub Usage](#signalr-hub-usage)
* [Chromium Recorder — Browser Recorder](#chromium-recorder--browser-recorder)
  * [How It Works](#how-it-works)
  * [SignalR Hub Usage (Chromium Recorder)](#signalr-hub-usage-chromium-recorder)
  * [Launching and Stopping a Browser](#launching-and-stopping-a-browser)
  * [Health Check](#health-check)
* [SAP Recorder — SAP GUI Recorder](#sap-recorder--sap-gui-recorder)
  * [How the SAP Recorder Works](#how-the-sap-recorder-works)
  * [SAP Recording Messages](#sap-recording-messages)
  * [Starting the SAP Recorder](#starting-the-sap-recorder)
  * [SAP REST API](#sap-rest-api)
  * [SAP MCP Tools and Command Line](#sap-mcp-tools-and-command-line)
  * [SignalR Hub Usage (SAP Recorder)](#signalr-hub-usage-sap-recorder)
  * [SAP Requirements and Limits](#sap-requirements-and-limits)
  * [SAP Simulator Tests](#sap-simulator-tests)
* [Android Recorder — Android Device Recorder](#android-recorder--android-device-recorder)
  * [How the Android Recorder Works](#how-the-android-recorder-works)
  * [Starting and Stopping a Recording](#starting-and-stopping-a-recording)
  * [SignalR Hub Usage (Android Recorder)](#signalr-hub-usage-android-recorder)
  * [Android Requirements and Limits](#android-requirements-and-limits)
* [Swing Recorder — Java Swing Recorder](#swing-recorder--java-swing-recorder)
* [SignalR Client Examples](#signalr-client-examples)
  * [Python Example](#python-example)
  * [JavaScript Example](#javascript-example)
  * [C# Example](#c-example)
* [G4.Recorders.ClientApp — Monitor the Hubs](#g4recordersclientapp--monitor-the-hubs)
* [G4 Recorders Path Finder — Quick Start](#g4-recorders-path-finder--quick-start)
  * [Requirements](#requirements)
  * [Launch](#launch)
  * [Start peeking](#start-peeking)
  * [Adjust update speed](#adjust-update-speed)
  * [Copy the locator](#copy-the-locator)
  * [Stop peeking](#stop-peeking)
  * [Typical workflow](#typical-workflow)
  * [Tips](#tips)
  * [Troubleshooting](#troubleshooting)
  * [Keyboard & accessibility](#keyboard--accessibility)
  * [Exit](#exit)
* [License](#license)

---

## What is this?

G4 Recorders is a **growing suite of recording tools that share one event contract**. It currently ships four recorders, with an **iOS recorder planned** to extend the same contract further:

* **UIA Recorder** (`G4.Recorders.Uia`) — a Windows **UI Automation** inspection and recording tool. It peeks at desktop UI elements (returning their **ancestor chain**, like an XPath for Windows UI) and records global keyboard and mouse events enriched with UI context.
* **Chromium Recorder** (`G4.Recorders.Chromium`) — a **browser** recording tool. A bundled Chromium **recorder extension** captures in-page interactions (with a DOM locator chain) and streams them to a hub, which relays them to consumers.
* **SAP Recorder** (`G4.Recorders.Sap`) — a **SAP GUI for Windows** recording tool. It peeks at SAP GUI controls through SAP GUI Scripting and records two streams at once: user input (`user32`) and SAP's own actions (`nativeSap`).
* **Android Recorder** (`G4.Recorders.Android`) — an **Android device** recording tool. A bundled **recorder app** (`G4.Recorders.Android.App`) captures taps, typed text, scrolls and the Back key in any app through an accessibility service, with UiAutomator2 XPath locators, and streams them to the hub.
* **Swing Recorder** (`G4.Recorders.Swing`) — a **Java Swing** recording tool for Windows, Linux and macOS. An agent inside the application names every step after the G4 plugin that repeats it.

> **SAP recording has limits.** The SAP Recorder reports what SAP GUI Scripting reports. Some controls and windows
> report nothing, so actions on them are missing from a recording without an error, and drag and drop is disabled in
> SAP GUI while a recording is open. Read [SAP Requirements and Limits](#sap-requirements-and-limits) before relying on
> a SAP recording.

Every recorder in the suite **broadcasts the same `ReceiveRecordingEvent` message over SignalR**, so a consumer can watch interactions across desktop, browser, Android and Java through a single, uniform contract.

Use cases:

* Debug and inspect desktop applications and web pages to troubleshoot UI behavior.
* Build automated UI tests or robotic process automation (RPA) workflows.
* Record user input with UI context for replay or analysis.
* Monitor UI and user actions in real time.

---

## The Tools at a Glance

| Tool                 | Records                          | Hub port | How recording starts                | REST surface    |
| -------------------- | --------------------------------- | -------- | ------------------------------------ | --------------- |
| **UIA Recorder**     | Windows desktop (global input)   | `9955`   | Automatically (always-on capture)    | `peek` + `ping` |
| **Chromium Recorder** | Chromium browser (via extension) | `9956`   | When a recorder browser is running   | `peek` + `ping` |
| **SAP Recorder**     | SAP GUI (input and SAP actions)  | `9957`   | While a hub client is connected      | UIA surface + `status` + `logon` |
| **Android Recorder** | Android device (via recorder app) | `9958`   | When a recording is started on a device | `device` + `observe` + `element` + `ping` |
| **Swing Recorder** | Java Swing application (via agent) | `9959`   | When an application is chosen | `applications` + `application` + `element` + `ping` |

All hubs share the path `/hub/v4/g4/peek` and emit the same `ReceiveRecordingEvent` payload (see [Recording Event Contract](#recording-event-contract-shared)).

---

## Quick Start

> **Requirements:** .NET 10 Runtime/SDK. UIA Recorder requires **Windows** (and Administrator privileges are recommended for global input hooks). Chromium Recorder additionally requires a **Chromium/Chrome** browser with the recorder extension loaded.

### Download and Run

1. Go to **Releases** and download the latest artifact:
   👉 **Releases:** [https://github.com/g4-api/g4-recorders/releases](https://github.com/g4-api/g4-recorders/releases)
2. Unzip the archive to a folder with write permissions (e.g., `C:\Tools\G4.Recorders`).
3. Run the executable(s) from that folder:
   * `G4.Recorders.Uia.exe` — desktop recorder + peek API (listens on `9955`). Run **as administrator** for global hooks.
   * `G4.Recorders.Chromium.exe` — browser recorder hub (listens on `9956`).
   * `G4.Recorders.Sap.exe` — SAP GUI recorder + peek API (listens on `9957`); no administrator rights needed.
   * `G4.Recorders.Android.exe` — Android recorder hub (listens on `9958`); needs adb and a connected device.
   * `G4.Recorders.Swing.exe` — Java Swing recorder (listens on `9959`); no administrator rights needed.

### Verify the Services

Each service exposes a Swagger UI and a health-check endpoint:

```bash
# UIA Recorder
curl http://localhost:9955/api/v4/g4/recorders/uia/ping
# Output: Pong

# Chromium Recorder
curl http://localhost:9956/api/v4/g4/recorders/chromium/ping
# Output: Pong

# Android Recorder
curl http://localhost:9958/api/v4/g4/recorders/android/ping
# Output: Pong

# Swing Recorder
curl http://localhost:9959/api/v4/g4/recorders/swing/ping
# Output: Pong
```

* UIA Recorder Swagger: `http://localhost:9955/swagger`
* Chromium Recorder Swagger: `http://localhost:9956/swagger`
* Android Recorder Swagger: `http://localhost:9958/swagger`
* Swing Recorder Swagger: `http://localhost:9959/swagger`

> **CORS tip:** If you call from a webview or browser, ensure your origin is allowed via the `ORIGINS` env var or `AllowedOrigins` config. VS Code webviews (`vscode-webview://`) and the Chromium recorder extension (`chrome-extension://`) are already handled.

---

## Recording Event Contract (shared)

All tools broadcast recorded interactions to connected clients using the SignalR message **`ReceiveRecordingEvent`**. The payload is always wrapped in a `{ "value": { ... } }` envelope. JSON names are camelCase and null properties are omitted (`RecorderEventModel.cs`, `Program.cs` serializer options). The inner object has this shape:

* `chain`: the element chain (`RecorderChainModel`): `locator`, ordered `path` of nodes, `trigger`, and, when known, `point`, `mouseOffset` and `topWindow`.
* `event`: the specific event name (see the event names table below).
* `machineName`: the machine that recorded the event.
* `timestamp`: Unix epoch **milliseconds**.
* `type`: the event category (`Keyboard` or `Mouse`).
* `value`: the event payload (see the table below).

Each node in `chain.path` (`RecorderNodeModel`) can carry: `automationId`, `bounds` (`X`, `Y`, `width`, `height`), `className`, `controlTypeId`, `controlType`, `frameworkId`, `isTopWindow`, `isTriggerElement`, `machine` (`name`, `publicAddress`), `name`, `patterns` (`id`, `name`), `processId`, `properties` and `runtimeId`. The pointer `point` uses the names `X` and `Y`. The `mouseOffset` uses the names `x` and `y`.

**Sample `ReceiveRecordingEvent` payload (UIA Recorder keyboard event):**

```json
{
    "value": {
        "chain": {
            "locator": "/Desktop/Window[@Name='...']/Document[@Name='Text Area']",
            "path": [
                {
                    "automationId": "Console Window",
                    "className": "ConsoleWindowClass",
                    "controlTypeId": 50032,
                    "controlType": "Window",
                    "isTopWindow": true,
                    "isTriggerElement": false,
                    "name": "...exe",
                    "processId": 31036
                },
                {
                    "automationId": "Text Area",
                    "bounds": { "height": 519, "X": 104, "Y": 104, "width": 993 },
                    "controlTypeId": 50030,
                    "controlType": "Document",
                    "isTopWindow": false,
                    "isTriggerElement": true,
                    "name": "Text Area",
                    "processId": 31036
                }
            ],
            "trigger": "Focus"
        },
        "event": "Key Down",
        "machineName": "...",
        "timestamp": 1757618366611,
        "type": "Keyboard",
        "value": {
            "scanCode": 30,
            "virtualKey": 65,
            "key": "a",
            "modifiers": [],
            "targetSource": "CapturedSnapshot"
        }
    }
}
```

> **Note:** The `path` array is ordered **top-down**. The **last element** is always the **target element** (the trigger) and carries more metadata than its ancestors to keep the payload compact. Chromium Recorder events use the same top-level shape; only the chain **node contents** differ (DOM elements instead of UIA elements).

The complete field lists, event names per recorder, peek routes and flow mapping are in [docs/events](docs/events/contract.md).

### Event names

| Type | Event names | `value` fields | Source |
| --- | --- | --- | --- |
| Keyboard | `Key Down`, `Key Up` | `scanCode`, `virtualKey`, `key`, `modifiers` (for example `Ctrl`, `Alt`, `Shift`), `targetSource` | `UiaEventCaptureService.cs` (`ResolveKeyboardEvent`) |
| Mouse button | `Left Down`, `Left Up`, `Right Down`, `Right Up`, `Middle Down`, `Middle Up` | `x`, `y` (absolute pointer position); a `Left Up` that was a drag also carries `drag` | `UiaEventCaptureService.cs` (`GetMouseEventName`) |
| Mouse wheel | `Wheel Up`, `Wheel Down`, `Wheel Left`, `Wheel Right` | `notches`, `x`, `y` | `UiaEventCaptureService.cs` (`ResolveMouseEvent`) |

`targetSource` is one of `CapturedSnapshot`, `FocusFallback`, `MissingSnapshot`, `OrphanFallback`, `PairedRelease` or `RepeatedPress` (`KeyboardTargetResolver.cs`).

For UIA mouse events, `chain.mouseOffset.x` is the captured pointer X coordinate minus the trigger bounds' `X`, and
`chain.mouseOffset.y` is the pointer Y coordinate minus the trigger bounds' `Y`. The offset is not an event-level
property. Chromium events do not currently set `mouseOffset`.

---


## UIA Recorder — Desktop Recorder

UIA Recorder listens on **`http://localhost:9955`**. Recording events flow **automatically** as soon as the service is running — there is no session to start; move the mouse or type and events are broadcast to every connected client.

### Command-Line Usage

```bash
# Peek at focused element
G4.Recorders.Uia peek -f

# Peek at specific coordinates
G4.Recorders.Uia peek -x 100 -y 200
```

### cURL API Usage

The **RecorderController** provides REST endpoints to peek at UI elements.

```bash
# Peek at specific coordinates (x=250, y=300)
curl "http://localhost:9955/api/v4/g4/recorders/uia/recorder/element?x=250&y=300"

# Peek at the currently focused element
curl "http://localhost:9955/api/v4/g4/recorders/uia/recorder/element?focused=true"

# Peek at the current physical cursor position
curl "http://localhost:9955/api/v4/g4/recorders/uia/recorder/element"
```

The response is the ancestor `chain` object (same shape as the `chain` field in a recording event).

### SignalR Hub Usage

**Hub URL:** `http://localhost:9955/hub/v4/g4/peek`

**Client → Server Methods:**

* `SendHeartbeat()`
* `SendPeekAt({ X, Y })`
* `SendPeekFocused()`
* `SendPeekCurrent()`

**Server → Client Events:**

* `ReceiveHeartbeat` — heartbeat confirmation
* `ReceivePeek` — ancestor chain result
* `ReceiveRecordingEvent` — keyboard/mouse events with UI context (broadcast automatically)

See [SignalR Client Examples](#signalr-client-examples) for Python, JavaScript, and C# clients.

---

## Chromium Recorder — Browser Recorder

> **Docker sandbox:** only the Chromium recorder runs inside the Docker sandbox. The desktop (UIA), SAP and Android
> recorders run on a Windows machine or a device outside it, until running them in a container is technically
> possible.

Chromium Recorder listens on **`http://localhost:9956`**. Unlike UIA Recorder, it does not capture anything by itself — a **Chromium recorder extension** running in a browser produces the events.

### How It Works

1. A client asks Chromium Recorder to launch a browser (`StartRecorder`), or you start a browser that already has the recorder extension loaded.
2. The extension connects to the hub and pushes in-page interactions via `SendRecordingEvent`.
3. The hub re-broadcasts each interaction to every connected consumer as `ReceiveRecordingEvent` — the **same** message and envelope UIA Recorder uses.
4. On `StopRecorder`, the hub asks the extension to close the browser gracefully (a `CloseBrowser` message), then force-stops the process if it does not exit in time.

> The extension has its own setup and usage guide: **[`src/G4.Recorders.Chromium.Extension/README.md`](src/G4.Recorders.Chromium.Extension/README.md)**.

### SignalR Hub Usage (Chromium Recorder)

**Hub URL:** `http://localhost:9956/hub/v4/g4/peek`

**Client → Server Methods:**

* `StartRecorder(driverParameters)` → returns the launched browser **process id**
* `StopRecorder(processId)` → returns `true` if a tracked browser was stopped, `false` if the id is unknown/already closed
* `SendHeartbeat()`
* `SendPeekAt({ X, Y })`
* `SendPeekFocused()`
* `SendPeekCurrent()`
* `SendRecordingEvent(event)` — used by the **extension** (producer); consumers do not call this
* `SendLocatorAmendment(amendment)` — used by the **extension** to correct a locator it already sent; consumers do not call this

**Server → Client Events:**

* `ReceiveHeartbeat` — heartbeat confirmation
* `ReceivePeek` — DOM ancestor chain result
* `ReceiveRecordingEvent` — browser interactions with a DOM chain
* `ReceiveLocatorAmendment` — a correction to an earlier locator, in a `{ "value": { ... } }` envelope (see [Peek and Observe](docs/events/peek-and-observe.md#locator-amendments))
* `CloseBrowser` — sent to the **extension** to close the browser during a graceful stop

### Chromium Peek API

The REST endpoint delegates DOM resolution to the one connected recorder extension. Chromium coordinates are
relative to the active frame viewport.

```bash
# Peek at viewport coordinates
curl "http://localhost:9956/api/v4/g4/recorders/chromium/recorder/element?x=250&y=300"

# Peek at the focused element
curl "http://localhost:9956/api/v4/g4/recorders/chromium/recorder/element?focused=true"

# Peek at the extension's current pointer position
curl "http://localhost:9956/api/v4/g4/recorders/chromium/recorder/element"
```

Supplying either coordinate selects coordinate mode and defaults the omitted axis to zero. Coordinates take
precedence over `focused=true`; focus is used only when both coordinates are absent. With no coordinates and
`focused=false`, the extension resolves its latest current pointer position.

The same host can test a locator against the live page. The answer holds the match count across all frames and
the first matched elements. `using` is one of `Xpath` (the default), `CssSelector`, `LinkText`, `PartialLinkText`
and `TagName`. See [Peek and Observe](docs/events/peek-and-observe.md#test-a-locator).

```bash
# Test a locator against the live browser
curl -X POST "http://localhost:9956/api/v4/g4/recorders/chromium/recorder/locator" \
    -H "Content-Type: application/json" \
    -d "{ \"using\": \"Xpath\", \"value\": \"//button[normalize-space()='Save']\" }"
```

### Launching and Stopping a Browser

`StartRecorder` takes a W3C-style driver-parameters object; only the Chromium binary and optional arguments are used:

```json
{
    "capabilities": {
        "alwaysMatch": {
            "goog:chromeOptions": {
                "binary": "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe",
                "args": ["--disable-gpu"]
            }
        }
    }
}
```

Each launch gets its own dedicated user-data directory, so it never collides with an already-running browser. Keep the returned process id to stop it later with `StopRecorder(processId)`.

### Health Check

```bash
curl http://localhost:9956/api/v4/g4/recorders/chromium/ping
# Output: Pong
```

---

## SAP Recorder — SAP GUI Recorder

SAP Recorder listens on **`http://localhost:9957`**. It attaches to SAP Logon through SAP GUI Scripting, the same way the
G4 SAP driver does, and records only while at least one hub client is connected.

> **Limits:** a SAP recording is not a complete record of everything the user did. See
> [SAP Requirements and Limits](#sap-requirements-and-limits).

### How the SAP Recorder Works

1. A client connects to the hub, and optionally calls `StartRecorder` with its values (see
   [Starting the SAP Recorder](#starting-the-sap-recorder)). The recorder installs global mouse and keyboard hooks and
   subscribes to the `Change` event of every open SAP session in scope.
2. To receive `Change`, the recorder sets each session's `Record` property to `true`, keeping its previous value.
3. Input aimed at SAP GUI (a click on a SAP window, or a key while a SAP window has the foreground) is resolved to the
   SAP control and sent as a `user32` event. Input elsewhere is ignored.
4. Each SAP action that `Change` reports is sent as a `nativeSap` event.
5. When the last client disconnects, the recorder unsubscribes and restores every session's `Record` value. It never
   changes SAP GUI options, the registry, or system settings.

### SAP Recording Messages

SAP messages use the same `ReceiveRecordingEvent` name and `{ "value": ... }` envelope as the other recorders. The
value holds up to two events, one per stream, and each event has exactly the shared event shape. A stream with nothing
to report for the moment is left out, because the streams do not line up one to one: SAP reports typed text only
when the screen is submitted, long after the keystrokes.

```json
{
    "value": {
        "user32": { "chain": {}, "event": "Left Up", "machineName": "", "timestamp": 0, "type": "Mouse", "value": { "x": 0, "y": 0 } },
        "nativeSap": { "chain": {}, "event": "InvokeClick", "machineName": "", "timestamp": 0, "type": "Mouse", "value": {} }
    }
}
```

| Stream | Vocabulary | Source |
| --- | --- | --- |
| `user32` | The UIA recorder's: `Mouse` and `Keyboard`, `Left Down`, `Key Up`, the same `value` members | Global input hooks, resolved through SAP's `findByPosition` or the SAP focus |
| `nativeSap` | The Chromium recorder's style: `event` names the action | SAP's `GuiSession.Change` event |

| SAP reports | `type` | `event` | `value` |
| --- | --- | --- | --- |
| `text` set on a field | `Keyboard` | `SendKeys` | `{ "text" }`; `{ "text": "***", "isRedacted": true }` for passwords |
| `press()`, or `select()` on a menu, tab, or radio button | `Mouse` | `InvokeClick` | `{}` |
| `sendVKey(n)` | `Keyboard` | `SendSapVirtualKey` | `{ "key": n }` |
| Any other method, such as `pressToolbarButton` | `Mouse` | `InvokeSapMethod` | `{ "method", "arguments" }`, the body of the SAP driver's call route |
| Any other property, such as `selectedRows` | `Form` | `SetSapProperty` | `{ "name", "value" }`, the body of the SAP driver's property route |

SAP chains keep the shared node fields. `controlType` holds the SAP type, `className` the shell subtype (or the type),
`automationId` the SAP name, `frameworkId` is `SAPGUI`, and `properties` carries `Id`, `RelativeId`, `SubType`, and
`ContainerType`. The path runs from the window to the trigger, and the `locator` is an XPath on the absolute
scripting identifier, such as `//GuiTextField[@id='/app/con[0]/ses[0]/wnd[0]/usr/txtRSYST-BNAME']`, which the SAP
driver resolves through `findById`. Field contents never appear in node names.

Clients choose the stream by mode: User32 and coordinate modes read `user32`, and the SAP mode reads `nativeSap`.

### Starting the SAP Recorder

A client that only connects records with the recorder's environment and `appsettings.json` values. A client that calls
`StartRecorder(parameters)` sends its own values; each value is resolved on its own, from the first source that has it:

1. The request.
2. The environment variable.
3. `appsettings.json`, under `G4:Sap`.
4. The default.

| Request value | Environment variable | `appsettings.json` key | Default |
| --- | --- | --- | --- |
| `streams` | `G4_SAP_RECORDER_STREAMS` | `G4:Sap:Recorder:Streams` | both: `user32`, `nativeSap` |
| `setRecordMode` | `G4_SAP_RECORDER_SET_RECORD` | `G4:Sap:Recorder:SetRecordMode` | `true` |
| `sapLogon.path` | `G4_SAP_LOGON_PATH` | `G4:Sap:Logon:Path` | none: attach only |
| `sapLogon.arguments` | `G4_SAP_LOGON_ARGUMENTS` | `G4:Sap:Logon:Arguments` | none |
| `sapLogon.connection` | `G4_SAP_LOGON_CONNECTION` | `G4:Sap:Logon:Connection` | none |
| `scope.systemName` | `G4_SAP_SCOPE_SYSTEM` | `G4:Sap:Scope:SystemName` | any system |
| `scope.client` | `G4_SAP_SCOPE_CLIENT` | `G4:Sap:Scope:Client` | any client |
| `scope.sessions` | `G4_SAP_SCOPE_SESSIONS` | `G4:Sap:Scope:Sessions` | any session |

List values in environment variables are separated by `;`, such as `user32;nativeSap`.

```json
{
    "streams": ["nativeSap"],
    "sapLogon": { "path": "C:\\Program Files\\SAP\\FrontEnd\\SAPGUI\\saplogon.exe", "connection": "S4H - Development" },
    "scope": { "systemName": "S4H", "client": "100" }
}
```

1. `StartRecorder` returns the process id of a SAP Logon it started (zero when one was already running), and the
   resolved values with the source of each one, such as `"sapLogon.path": "request"`.
2. A running SAP Logon is never restarted. When SAP GUI is not running and a path resolved, the recorder starts it and
   waits until scripting answers; a named connection is opened when no connection with that description is open.
3. `StopRecorder(processId)` ends a SAP Logon the recorder started. Other processes are never touched.
4. With `setRecordMode: false`, the recorder never switches `Record` on; it records `nativeSap` actions only from
   sessions the user set to recording mode.
5. Sessions outside `scope` are not subscribed, input on their windows is not sent, and the status lists them. Peek
   requests are not scoped.
6. The values apply until the last client disconnects. Another client's `StartRecorder` with different values is
   refused while a recording runs; the same values are accepted.

### SAP REST API

The REST surface matches the UIA recorder's, with the SAP additions at the end.

| Route | Purpose |
| --- | --- |
| `GET /api/v4/g4/recorders/sap/recorder/observe?metricsOnly=` | Capture the virtual desktop as base64 PNG, with its metrics |
| `POST /api/v4/g4/recorders/sap/recorder/point?x=&y=` | Move the physical cursor; returns where it settled |
| `GET /api/v4/g4/recorders/sap/recorder/element?x=&y=&focused=` | Peek: at a point, at the focus, or at the current cursor |
| `POST /api/v4/g4/recorders/sap/recorder/ground?x=&y=&skipOffset=` | Move the cursor, peek there, and add the pointer offset |
| `POST /api/v4/g4/recorders/sap/recorder/focus?windowTitle=&processName=` | Bring a window to the foreground |
| `GET /api/v4/g4/recorders/sap/recorder/status` | Whether each session reports SAP actions, and why not |
| `POST /api/v4/g4/recorders/sap/recorder/logon` | Start or attach to SAP Logon; body `{ path, arguments, connection }`, resolved like `StartRecorder` |
| `DELETE /api/v4/g4/recorders/sap/recorder/logon/{processId}` | Stop a SAP Logon the recorder started |
| `GET`/`POST /api/v4/g4/recorders/sap/mcp` | MCP stream and JSON-RPC endpoint |
| `GET /api/v4/g4/recorders/sap/ping` | Health check |

```bash
curl "http://localhost:9957/api/v4/g4/recorders/sap/recorder/element?focused=true"
```

SAP routes answer `503` when SAP Logon is not running, scripting is disabled, or SAP GUI does not answer in time. The
status list is empty while no hub client is connected, because sessions are attached only while a client listens.

### SAP MCP Tools and Command Line

The MCP endpoint offers the UIA recorder's tool catalog with the same names and arguments: `g4.GetScreenshot`,
`g4.ConvertScreenshotPoint`, `g4.MovePointer`, `g4.ResolveGroundedElement`, and `g4.SetWindowFocus`. Only the grounded
chain differs: it describes SAP GUI controls.

The executable also peeks from the command line, without the host, as the UIA recorder does:

```bash
# Peek at the focused SAP control
G4.Recorders.Sap peek -f

# Peek at specific coordinates
G4.Recorders.Sap peek -x 100 -y 200
```

### SignalR Hub Usage (SAP Recorder)

**Hub URL:** `http://localhost:9957/hub/v4/g4/peek`

**Client → Server Methods:**

* `SendHeartbeat()`
* `SendPeekAt({ X, Y })`
* `SendPeekFocused()`
* `SendPeekCurrent()`
* `StartRecorder(parameters)` — applies this client's values; returns `{ processId, isLaunched, options }`
* `StopRecorder(processId)` — stops a SAP Logon `StartRecorder` started; returns `false` for other processes
* `FlushRecorder()` — waits until every event captured so far has been sent; returns `false` after 3 seconds
* `GetRecorderStatus()` — the per-session status, as the status route returns it

**Server → Client Events:**

* `ReceiveHeartbeat` — heartbeat confirmation
* `ReceivePeek` — SAP chain result
* `ReceiveRecordingEvent` — `{ user32, nativeSap }` messages while the client is connected

### SAP Requirements and Limits

1. SAP GUI Scripting must be enabled on the client and the server (`sapgui/user_scripting`).
2. A system that sets `sapgui/user_scripting_disable_recording` refuses `Record`. The status reports such sessions, and
   only the `user32` stream records them.
3. When SAP GUI warns that a script is attaching, the user sees that notification once per attach.
4. Values are sent so recordings can be replayed, and they are never written to the recorder's logs. Password text is
   always redacted: `***` in `nativeSap`, and `*` with zero key codes for typed characters in `user32`.
5. `Change` is recognized by its arguments, so the recorder needs no SAP type library. The SAP command codes follow
   SAP's documented recorder format and are verified against the SAP GUI simulator; a check against a live SAP GUI is
   still pending.

**What a SAP recording does not hold.** The `nativeSap` stream, and a G4 Hub flow built from it, hold only what SAP GUI
Scripting reports. The cases below are missing from a recording, and nothing reports them as errors. They come from
SAP's Scripting API reference and from test-tool vendors, and were not verified against a live SAP system.

1. Actions inside the graphic adapter, map, SAP chart and stage controls. SAP states that recording and playback are
   not possible for them.
2. Actions inside an HTML viewer page, apart from a form submitted to the backend, and actions inside an Office
   document shown in place.
3. Context menus of controls other than shell controls, and menus SAP GUI serves from its cache.
4. Windows dialogs for opening a file, saving a file or choosing a folder, and the SAP GUI Security dialog. They are
   not SAP GUI windows.
5. External graphics programs, such as a GANTT chart. SAP states that a script is blocked while one is open.
6. Drag and drop. SAP GUI disables it while record mode is on, so the user cannot drag during a recording.
7. Fields the system fills in. Only changes the user makes in SAP GUI are reported.

Also expect these differences while a recording is open: the F4 help always opens as a modal window, and chart
controls record with technical values that are not meant to be edited by hand.

Check a recording after working on a screen that holds one of these. The full list, with its sources and what to do
about each case, is in [SAP recording messages, Limits](docs/events/sap-message.md#limits).

### SAP Simulator Tests

The `G4.Recorders.Sap.Domain.UnitTests` project includes end-to-end tests that start the SAP GUI simulator from the
sibling [sap-driver-server](https://github.com/g4-api/sap-driver-server) repository. They are skipped unless enabled.

1. Build the simulator in `sap-driver-server`.
2. Set `G4_SAP_SIMULATOR=true`. Set `G4_SAP_SIMULATOR_PATH` when the simulator is not built next to this repository.
3. Optionally set `G4_SAP_SIMULATOR_INPUT=true` to run the test that clicks the simulator with the real mouse.
4. Run the tests.

    ```powershell
    dotnet test src\G4.Recorders.Sap.Domain.UnitTests --filter TestCategory=EndToEnd
    ```

Each setting comes from the first source that has it: a `.runsettings` test run parameter, then the environment
variable, then the `Environment` section of the test project's `appsettings.json`.

```xml
<RunSettings>
    <TestRunParameters>
        <Parameter name="G4_SAP_SIMULATOR" value="true" />
        <Parameter name="G4_SAP_SIMULATOR_PATH" value="C:\Tools\Sap.DriverServer.Simulator.exe" />
    </TestRunParameters>
</RunSettings>
```

---

## Android Recorder — Android Device Recorder

Android Recorder listens on **`http://localhost:9958`**. Like the Chromium recorder, it captures nothing by itself: a
**recorder app** on the device produces the events, and the host relays them. The host installs and configures the app
over **adb**, so the device needs no manual setup beyond USB debugging.

### How the Android Recorder Works

1. A client starts a recording (`StartRecorder`, or `POST .../recorder/device`) with Appium-style capabilities.
2. The host installs the recorder app, maps port `9958` on the device to the host with `adb reverse`, hands the app the
   hub address, switches on the app's accessibility service and starts the application under test.
3. The app's accessibility service sees every tap, text change, scroll and screen change, builds the full contract
   event (UiAutomator2 XPath locator, chain, view context) and invokes `SendRecordingEvent`.
4. The hub re-broadcasts each event as `ReceiveRecordingEvent`, the same message and envelope every recorder uses.
5. On `StopRecorder`, the host sends `CloseRecorder` so the app sends its last field and switches itself off, then
   stops the application and puts the device's accessibility settings back exactly as they were.

The event catalog, locator rules and view context are in [docs/events/android-events.md](docs/events/android-events.md).
The app has its own guide: [`src/G4.Recorders.Android.App/README.md`](src/G4.Recorders.Android.App/README.md).

### Starting and Stopping a Recording

`StartRecorder` takes the same driver parameters a G4 `AndroidDriver` flow replays with. Every value is optional:

```json
{
    "capabilities": {
        "alwaysMatch": {
            "appium:udid": "emulator-5554",
            "appium:appPackage": "com.example.app",
            "appium:appActivity": ".MainActivity",
            "appium:app": ""
        }
    }
}
```

| Capability | Effect when set | When empty |
| --- | --- | --- |
| `appium:udid` | Uses that device | Uses the only connected device |
| `appium:appPackage` | Starts and records that app | Records every app |
| `appium:appActivity` | Starts that activity | Starts the app's launcher activity |
| `appium:app` | Installs that APK from the host first | Installs nothing |

It returns the application's process id, or a negative id when no application was started. Pass it to
`StopRecorder(processId)`. Over REST:

```bash
curl -X POST http://localhost:9958/api/v4/g4/recorders/android/recorder/device \
     -H "Content-Type: application/json" \
     -d '{"capabilities":{"alwaysMatch":{"appium:appPackage":"com.android.settings"}}}'
curl -X DELETE http://localhost:9958/api/v4/g4/recorders/android/recorder/device/12345
```

### SignalR Hub Usage (Android Recorder)

**Hub URL:** `http://localhost:9958/hub/v4/g4/peek`

**Client → Server Methods:**

* `StartRecorder(driverParameters)` → returns the application process id, or a negative session id
* `StopRecorder(processId)` → returns `true` when the id belongs to a recording this host started
* `FlushRecorder()` → waits until the app has sent every event captured before the call
* `SendHeartbeat()`, `SendPeekAt({ X, Y })`, `SendPeekFocused()`, `SendPeekCurrent()`
* `RegisterRecorder()`, `SendRecordingEvent(event)`, `SendPeekResponse(response)`, `SendFlushResponse(requestId)` — used
  by the **recorder app**; consumers do not call these

**Server → Client Events:**

* `ReceiveHeartbeat`, `ReceivePeek`, `ReceiveRecordingEvent`
* `CloseRecorder`, `ReceivePeekRequest`, `ReceiveFlushRequest` — sent to the **recorder app**

### Android Requirements and Limits

1. The host needs the Android SDK platform-tools (adb), found through `ANDROID_HOME`, `ANDROID_SDK_ROOT`, the G4
   sandbox (`android/platform-tools`) or the `PATH`. The G4 sandbox does not ship adb.
2. Version 1 reaches devices through `adb reverse`, so it supports USB devices and emulators. Wi-Fi devices are not
   supported yet.
3. The recorder app is signed with the build machine's debug key. A device holding an app from another machine gets it
   reinstalled, which resets the app's settings.
4. `InvokeLongClick` and `SwitchActivity` have no replay plugin yet; the VS Code template leaves them out of the flow.
5. `GET observe` captures the device screen through adb. `point`, `ground` and `focus` answer `501 Not Implemented`.

---

## Swing Recorder — Java Swing Recorder

Swing Recorder listens on **`http://localhost:9959`** and runs on Windows, Linux and macOS. It records one Java
application at a time, with all windows of its process. The agent of the
[Swing Driver Server](https://github.com/g4-api/swing-driver-server) runs inside the application, so no screen hooks
and no administrator rights are needed.

1. A client starts a recording (`StartRecorder`, or `POST .../recorder/application`) with the `swing:options` a G4
   `SwingDriver` flow replays with: `attach` for a running application, or `app` to start one.
2. `GET .../recorder/applications` lists the running Java applications, so a person can choose.
3. The agent reports every step, and the hub broadcasts it as `ReceiveRecordingEvent`.
4. `StopRecorder(processId)`, or `DELETE .../recorder/application/{processId}`, sends the last step and leaves the
   application. An application that the recorder started ends.

A second client is refused while a recording runs. When a client goes away without a stop, the next one takes over.
[Module 8](docs/install-and-operate/08-swing-recorder.md) is a guided tour, and
[Swing events](docs/events/swing-events.md) lists the events, the locators and the limits.

---

## SignalR Client Examples

The **listening** pattern is identical for all hubs. Only the URL changes (`9955` for UIA Recorder, `9956` for Chromium Recorder, `9957` for SAP Recorder, `9958` for Android Recorder, `9959` for Swing Recorder). The Chromium-only `StartRecorder`/`StopRecorder` calls are shown alongside.

UIA and Chromium messages hold one event in `value`. A SAP message holds up to two events, `value.user32` and `value.nativeSap`, so each sample unwraps both shapes. The full field lists are in [docs/events](docs/events/contract.md).

### Python Example

Using the community client **signalrcore**.

```bash
pip install signalrcore
```

```python
from signalrcore.hub_connection_builder import HubConnectionBuilder

# Use 9955 for UIA Recorder, 9956 for Chromium Recorder or 9957 for SAP Recorder.
hub = (
    HubConnectionBuilder()
    .with_url("http://localhost:9955/hub/v4/g4/peek")
    .with_automatic_reconnect({"type": "raw", "keep_alive_interval": 10, "reconnect_interval": 5})
    .build()
)

def on_heartbeat(payload):
    print("Heartbeat:", payload)

def on_peek(payload):
    print("Peek:", payload)

def print_event(label, event):
    print(f"RecordingEvent{label}: type={event.get('type')} event={event.get('event')} value={event.get('value')}")

def on_recording_event(payload):
    message = (payload[0] if isinstance(payload, list) else payload).get("value", {})

    # A SAP message carries one event per stream; UIA and Chromium carry a single event.
    streams = [key for key in ("user32", "nativeSap") if key in message]
    if streams:
        for key in streams:
            print_event(f" [{key}]", message[key])
    else:
        print_event("", message)

hub.on("ReceiveHeartbeat", on_heartbeat)
hub.on("ReceivePeek", on_peek)
hub.on("ReceiveRecordingEvent", on_recording_event)

hub.start()

# Both recorders expose the same optional peek and heartbeat calls.
hub.send("SendHeartbeat", [])
hub.send("SendPeekFocused", [])

# Chromium Recorder only: launch a recorder browser (events start once it is recording).
# hub.send("StartRecorder", [{
#     "capabilities": {"alwaysMatch": {"goog:chromeOptions": {
#         "binary": "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe", "args": []
#     }}}
# }])

input("Press <Enter> to stop...\n")
hub.stop()
```

### JavaScript Example

Using **@microsoft/signalr** (browser or Node.js).

```bash
npm i @microsoft/signalr
```

```javascript
import * as signalR from "@microsoft/signalr";

// Use 9955 for UIA Recorder, 9956 for Chromium Recorder or 9957 for SAP Recorder.
const connection = new signalR.HubConnectionBuilder()
    .withUrl("http://localhost:9955/hub/v4/g4/peek")
    .withAutomaticReconnect()
    .build();

connection.on("ReceiveHeartbeat", (payload) => console.log("Heartbeat:", payload));
connection.on("ReceivePeek", (payload) => console.log("Peek chain:", payload?.value));
connection.on("ReceiveRecordingEvent", (payload) => {
    const message = payload?.value || {};

    // A SAP message carries one event per stream; UIA and Chromium carry a single event.
    const events = ("user32" in message || "nativeSap" in message)
        ? [message.user32, message.nativeSap].filter(Boolean)
        : [message];

    for (const event of events) {
        console.log("RecordingEvent:", event.type, event.event, event.value);
    }
});

async function main() {
    await connection.start();

    // Both recorders expose the same optional peek and heartbeat calls.
    await connection.invoke("SendHeartbeat");
    await connection.invoke("SendPeekFocused");

    // Chromium Recorder only: launch and later stop a recorder browser.
    // const processId = await connection.invoke("StartRecorder", {
    //     capabilities: { alwaysMatch: { "goog:chromeOptions": {
    //         binary: "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe", args: []
    //     } } }
    // });
    // await connection.invoke("StopRecorder", processId);
}

main().catch(console.error);
```

### C# Example

Using **Microsoft.AspNetCore.SignalR.Client**.

```bash
dotnet add package Microsoft.AspNetCore.SignalR.Client
```

```csharp
using Microsoft.AspNetCore.SignalR.Client;
using System.Text.Json;

// Use 9955 for UIA Recorder, 9956 for Chromium Recorder or 9957 for SAP Recorder.
var connection = new HubConnectionBuilder()
    .WithUrl("http://localhost:9955/hub/v4/g4/peek")
    .WithAutomaticReconnect()
    .Build();

connection.On<JsonElement>("ReceiveRecordingEvent", envelope =>
{
    var message = envelope.GetProperty("value");

    // A SAP message carries one event per stream; UIA and Chromium carry a single event.
    var isSapMessage = message.TryGetProperty("user32", out _) || message.TryGetProperty("nativeSap", out _);
    var events = isSapMessage
        ? new[] { "user32", "nativeSap" }
            .Where(stream => message.TryGetProperty(stream, out _))
            .Select(stream => message.GetProperty(stream))
        : new[] { message };

    foreach (var recordingEvent in events)
    {
        var type = recordingEvent.GetProperty("type").GetString();
        var name = recordingEvent.GetProperty("event").GetString();
        Console.WriteLine($"RecordingEvent: {type} / {name}");
    }
});

await connection.StartAsync();

// Both recorders expose the same optional peek and heartbeat calls.
await connection.InvokeAsync("SendHeartbeat");
await connection.InvokeAsync("SendPeekFocused");

// Chromium Recorder only: launch and later stop a recorder browser.
// var driverParameters = new
// {
//     capabilities = new
//     {
//         alwaysMatch = new Dictionary<string, object?>
//         {
//             ["goog:chromeOptions"] = new { binary = @"C:\Program Files\Google\Chrome\Application\chrome.exe", args = Array.Empty<string>() }
//         }
//     }
// };
// var processId = await connection.InvokeAsync<int>("StartRecorder", driverParameters);
// var isStopped = await connection.InvokeAsync<bool>("StopRecorder", processId);

Console.WriteLine("Press <Enter> to exit...");
Console.ReadLine();
```

---

## G4.Recorders.ClientApp — Monitor the Hubs

**G4.Recorders.ClientApp** (`src/G4.Recorders.ClientApp`) is a .NET 10 console test harness that connects to the UIA, Chromium, and SAP hubs at once and prints every recorder event to the console. It is the quickest way to watch desktop, browser, and SAP events side by side.

```bash
cd src/G4.Recorders.ClientApp
dotnet run                # compact colored line per event
dotnet run -- --verbose   # full JSON per event
```

* **Choose sources** — toggle each hub in `appsettings.json` (`Hubs:UiaEnabled` / `Hubs:ChromiumEnabled` / `Hubs:SapEnabled`) or at the command line (`--no-uia`, `--no-chromium`, `--no-sap`, `--uia`, `--chromium`, `--sap`).
* **Start SAP** — after connecting, the client sends `StartRecorder` with its `Sap` section (`Logon`, `Recorder`, `Scope`); empty values are left for the recorder to resolve. `--sap-logon <path>` sets the SAP Logon path, and `k` stops a SAP Logon the recorder started for this client.
* **Drive Chromium** — set `Chromium:BinaryPath` in `appsettings.json`, then press `s` to launch a recorder browser and `x` to stop it.
* **Keys** — `s` start Chromium · `x` stop Chromium · `k` stop SAP Logon · `v` toggle verbose · `h` help · `q` quit.

UIA events appear as soon as you move/click/type; Chromium events appear once a recorder browser is running; SAP events appear as `SAP/user32` and `SAP/nativeSap` lines while SAP GUI is open.

---

## G4 Recorders Path Finder — Quick Start

G4 Recorders Path Finder shows the UI-Automation path (an XPath-like locator) for whatever is currently under your mouse pointer. Hover any app control; the locator appears in the text box for copy/paste into your automation or QA tools.

### Requirements

* Windows desktop.
* If you need to peek elevated apps, run Path Finder **as Administrator**.

### Launch

* Open **G4 Recorders Path Finder v1.0** by running `G4.Recorders.Uia.PathFinder.exe`.
* You’ll see a title, a locator text box, a **Start/Stop** button, and a **Faster/Slower** slider.

  ```none
  ╭── G4 Recorders — Title ───────────────────────────────╮
  │                                                       │
  │  Locator                                              │
  │  ┌─────────────────────────────────────────────────┐  │
  │  │                                                 │  │
  │  └─────────────────────────────────────────────────┘  │
  │                                                       │
  │  [ ▶ Start / ⬛ Stop]                                │
  │                                                       │
  │  Faster  ◄───────┈┈┈┈┈●┈┈┈┈────────►  Slower          │
  │                                                       │
  ╰───────────────────────────────────────────────────────╯
  ```

### Start peeking

* Click **▶ Start** (or press **Alt+S**).
* Move your mouse over the target application.
* The locator appears and updates in the text box.

### Adjust update speed

* Use the **Faster ←→ Slower** slider to change refresh rate.
* Faster ≈ \~500 ms; Slower ≈ \~3000 ms.
* Faster feels live; slower reduces CPU and makes copying easier.

### Copy the locator

* Select the locator in the text box and press **Ctrl+C**.
* Paste into your test or automation scripts.
* If the text changes while selecting, press **⬛ Stop** first, then copy.

### Stop peeking

* Click **⬛ Stop** (or **Alt+S**) to pause tracking.

### Test a locator

* Type or paste a locator in the text box and click **Test Path**.
* The status reads **Found**, **Not Found** or **Error**, with the time the search took.
* Pick the engine in the **Test with** list. The names match the XPath engines of the UIA Driver Server.

  | Engine | Use it for |
  | --- | --- |
  | `Legacy` | The original engine. It is the default and is deprecated. |
  | `Xpath3` | Full XPath 3.1, such as `(//Button)[2]` or `contains(@Name, 'Save')`. |

* On **Error**, hover the status to read the cause, for example an XPath syntax error.
* Test on the engine your driver session uses. A few locators give other results on `Xpath3`. See [XPath engines](https://github.com/g4-api/uia-driver-server/blob/main/docs/locators.md#xpath-engines).

### Typical workflow

* Open the target app.
* Start Path Finder and hover precisely over the desired control (button, textbox, menu item).
* Adjust the slider if updates are too fast or too slow.
* Stop, copy the locator, and paste where needed.

### Tips

* Be precise: tiny mouse movements can change the target element.
* Hover the actionable sub-area (icon/text) if a widget is composite.
* Keep the Path Finder window out of the target area to avoid peeking it.
* Run as Administrator when inspecting admin-level windows.

### Troubleshooting

* **No updates**: ensure you pressed **Start**; try a slower rate; run as Administrator for elevated apps.
* **Hard to copy**: press **Stop**, then copy; or slide toward **Slower**.
* **Unexpected element**: re-hover the exact clickable region; complex controls may have nested elements.

### Keyboard & accessibility

* **Alt+S** toggles Start/Stop.
* **Ctrl+C** copies the locator from the text box.

### Exit

* Close the window (X or Alt+F4). Any active tracking stops automatically.

---

## License

MIT License. See `LICENSE` for details.

## Contributing and builds

Build tools, test commands, version numbers, Docker images and development ports are in the [build, test and release guide](../g4-github-actions/docs/build-test-release.md).
