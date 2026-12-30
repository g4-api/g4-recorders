# The Shared Recorder Contract

Every recorder serves one contract: the same tools, the same routes and the same results. A client that works with
one of them works with the others, and works through the G4 Hub by changing an address only.

The UIA and SAP recorders serve the whole contract. The Chromium, Android and Swing recorders list every operation, but
have not solved the screen and input operations on their surface yet; see
[Operations a recorder has not solved](#operations-a-recorder-has-not-solved).

## What the contract covers

| Group | Operations | Where |
| --- | --- | --- |
| Screen | Screenshot, convert a screenshot point, move the pointer, ground an element, focus a window | REST and MCP |
| Input | Click, drag, scroll, press a key chord and type text | REST and MCP |
| Recording | Start a recording, read its status, stop it and take the raw events | REST and MCP |
| Capabilities | Report the recorder family, its target surface, its coordinate space and its tools | REST |

Each recorder keeps its own routes for what only it can do, such as the overlay options of the UIA and Chromium
recorders and the SAP Logon routes of the SAP recorder.

## Target surface and coordinates

A screenshot shows the recorder's target surface. On the UIA and SAP recorders that surface is the whole virtual
desktop, and coordinates are physical desktop pixels.

A caller never computes coordinates. It picks a pixel on a screenshot image and sends the image number and the pixel
to the conversion operation. The recorder returns the pixel on its target surface, and the pointer and grounding
operations accept that value.

## REST routes

Replace `{kind}` with `uia`, `chromium`, `sap`, `android` or `swing`. The recorders listen on ports 9955 to 9959, in that order.

| Verb | Route | Purpose | Responses |
| --- | --- | --- | --- |
| GET | `/api/v4/g4/recorders/{kind}/recorder/capabilities` | Report what the recorder supports | 200 |
| POST | `/api/v4/g4/recorders/{kind}/recorder/convert?imageNumber=&x=&y=` | Convert a screenshot point | 200, 400 |
| POST | `/api/v4/g4/recorders/{kind}/recorder/click?x=&y=&button=&count=` | Click a pointer button | 200, 400, 403 |
| POST | `/api/v4/g4/recorders/{kind}/recorder/drag?fromX=&fromY=&toX=&toY=` | Drag with the left button | 200, 403 |
| POST | `/api/v4/g4/recorders/{kind}/recorder/scroll?x=&y=&notches=` | Turn the wheel | 200, 400, 403 |
| POST | `/api/v4/g4/recorders/{kind}/recorder/keys` | Press a key chord; body `{ "keys": [] }` | 200, 400, 403 |
| POST | `/api/v4/g4/recorders/{kind}/recorder/text` | Type text; body `{ "text": "" }` | 200, 400, 403 |
| POST | `/api/v4/g4/recorders/{kind}/recorder/recordings` | Start a recording | 200, 400, 409 |
| GET | `/api/v4/g4/recorders/{kind}/recorder/recordings/{id}` | Read a recording's status | 200, 404 |
| POST | `/api/v4/g4/recorders/{kind}/recorder/recordings/{id}/stop` | Stop a recording and take its events | 200, 404 |

The screenshot, pointer, grounding and focus routes are unchanged. They are listed in
[Peek and observe](events/peek-and-observe.md).

```bash
curl "http://localhost:9955/api/v4/g4/recorders/uia/recorder/capabilities"
```

## MCP tools

Every recorder serves these tools at `/api/v4/g4/recorders/{kind}/mcp`.

| Tool | Purpose |
| --- | --- |
| `g4.GetScreenshot` | Capture the target surface as an overview and native-resolution tiles |
| `g4.ConvertScreenshotPoint` | Convert a pixel picked on a screenshot image into target-surface coordinates |
| `g4.MovePointer` | Move the pointer and return where it settled |
| `g4.ResolveGroundedElement` | Move the pointer and return the element under it, in the recorder's own chain |
| `g4.SetWindowFocus` | Bring a window to the foreground |
| `g4.InvokePointerClick` | Click a pointer button at a point: left, right or middle, once or twice |
| `g4.InvokePointerDrag` | Press the left button at one point and release it at another |
| `g4.InvokePointerScroll` | Turn the wheel at a point |
| `g4.SendKeyboardKeys` | Press one key chord |
| `g4.SendKeyboardText` | Type text as key presses |
| `g4.StartRecording` | Start a recording and return its id |
| `g4.GetRecordingStatus` | Return the state and event count of a recording |
| `g4.StopRecording` | Stop a recording and return its raw events |

The tool names did not change. Only `g4.ResolveGroundedElement` differs between the recorders, because each one
describes an element with its own chain.

## Operations a recorder has not solved

A recorder lists every operation of the contract, also the ones it has not solved on its target surface yet. Calling
such an operation changes nothing and answers "not implemented":

- A REST route answers `501` with the reason in the error body.
- An MCP tool answers with a tool result that has `isError` set and the reason as text.

`GET recorder/capabilities` names these operations in `notImplementedTools`, so a client reads the list instead of
calling each one. `input` is `false` while the input tools are among them.

| Recorder | Target surface | Not solved yet |
| --- | --- | --- |
| UIA | `desktop` | none |
| SAP | `desktop` | none |
| Chromium | `browser-viewport` | Screenshot, point conversion, pointer move, grounding, window focus and the five input tools |
| Android | `device-screen` | Screenshot, point conversion, pointer move, grounding, window focus and the five input tools |
| Swing | `desktop` | Screenshot, point conversion, pointer move, grounding, window focus and the five input tools |

Recording start, status and stop work on every recorder. The Chromium, Android and Swing recorders keep their own
element routes; see [Peek and observe](events/peek-and-observe.md).

## Input on a recorder

A recorder performs pointer and keyboard input itself. A client needs no driver and no Hub to act on the surface it
observes.

- The input is real. Applications react to it, and an open recording captures it like a user's input.
- Coordinates are target-surface values, as the conversion operation returns them.
- Each call returns after the recorder handled the events of the action. `flushed` is `false` when it did not in time.
- Actions run one at a time.
- Keys and text reach the window that has the input focus. Focus the target window or click the control first.

Key names follow the G4 user32 keyboard actions: `Ctrl`, `Shift`, `LShift`, `RShift`, `Alt`, `Win`, `LWin`, `RWin`,
`Enter`, `Esc`, `Tab`, `Backspace`, `Spacebar`, `CapsLock`, `Del`, `Ins`, `Home`, `End`, `PgUp`, `PgDn`, `Up`, `Down`,
`Left`, `Right`, `PrtSc`, `Num`, `Scroll`, `F1` to `F12`, or a single letter, digit or punctuation character.

Text is typed as key presses on the keyboard layout of the focused window. When that layout has no key for a
character, nothing is typed and the call fails with the characters it could not type.

Windows delivers injected input only to windows of the same or a lower integrity level. Input reaches elevated
windows only when the recorder runs elevated.

The input tools are on by default. Set `G4:Recorder:Input:Disabled` to `true` in the recorder settings to switch them
off. The MCP endpoint then stops listing them, the capabilities report sets `input` to `false`, and the REST routes
answer `403`. The setting is read on every call, so a change needs no restart.

```bash
curl -X POST "http://localhost:9955/api/v4/g4/recorders/uia/recorder/click?x=400&y=300"
curl -X POST "http://localhost:9955/api/v4/g4/recorders/uia/recorder/keys" \
    -H "Content-Type: application/json" -d '{ "keys": ["Ctrl", "A"] }'
```

## Recordings on a recorder

A recorder can run a recording without the Hub.

1. Start a recording. The response carries the recording `id`.
2. Perform the scenario on the target surface.
3. Stop the recording with that `id`. The response carries the captured events in arrival order.

These rules apply:

- One recording can be open at a time. A second start answers `409`, or a tool error over MCP.
- A recording is live when its start returns. Actions performed after that are captured.
- Stop waits for the recorder to deliver the events it captured before the stop. `flushed` is `false` when the recorder
  did not confirm that, and the last events may be missing.
- Stopping a stopped recording returns the same result again.
- An unknown `id` answers `404`, or a tool error over MCP.
- The start body is optional. `options` carries recorder options in the recorder's own shape, for example the UIA
  overlay options.

A recorder returns raw events, not a flow. The Hub builds flows from events; see
[Turning events into a flow](events/build-a-flow.md). To get a flow in one call, record through the Hub.

```bash
curl -X POST "http://localhost:9955/api/v4/g4/recorders/uia/recorder/recordings"
```

## Through the Hub

The Hub serves the same tools for a registered recorder at `/api/v4/g4/recorders/{name}/mcp`. Screen tools
and input tools are forwarded to the recorder unchanged. The recording tools run through the Hub's recording
sessions, so stop returns a finished flow. A SAP flow is built from the `nativeSap` stream; see
[Turning events into a flow](events/build-a-flow.md).

## For recorder developers

The contract lives in `G4.Recorders.Common.Domain`, which has no Windows dependency. The Windows implementation of the
screenshot, pointer and focus operations lives in `G4.Recorders.Windows.Domain`, and only the UIA and SAP recorders
reference it. A recorder for another platform implements the same interfaces with its own means.

| Type | Role |
| --- | --- |
| `IRecorderRepository<TChain>` | The screen operations and the capabilities report |
| `IRecorderInputRepository` | The input tools: serialization, the off switch and the wait for capture |
| `IRecorderInputDevice` | The platform step that injects pointer and keyboard input |
| `IRecorderRecordingRepository` | The recording lifecycle |
| `IRecorderCursorPositionProvider` | The platform step that reads the current pointer position |
| `RecorderRepositoryAdapter` | Serves the contract over a recorder that resolves elements asynchronously |
| `NotImplementedRecorderInputRepository` | Stands in for the input tools on a recorder that has not solved them |
| `ContractRecorderMcpRepository`, `RecorderMcpControllerBase` | The MCP endpoint of a recorder that adds no tools of its own |
| `IRecorderScreenshotEncoder` | The platform step that encodes screenshot images |
| `RecorderMcpRepositoryBase` | The shared MCP endpoint logic |
| `RecorderContractControllerBase` | The shared REST routes |
| `RecorderToolCatalog` | The shared tool definitions, merged with the recorder's own |
