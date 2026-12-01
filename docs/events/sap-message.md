# SAP Recording Messages

[⬅ Back to the docs index](../README.md)

The SAP recorder sends the same `ReceiveRecordingEvent` message as the other recorders, in the same `value` envelope. The value holds up to two events, one for each stream. This page lists the message shape, the stream rules and the mapping from SAP commands to events.

## Message

`SapRecordingMessageModel` (`src/G4.Recorders.Sap.Domain/Models/SapRecordingMessageModel.cs`) has two members: `user32` and `nativeSap`. Each is a normal event with the [shared event shape](contract.md). A stream with nothing to report is left out of the message, because the streams do not line up one to one. SAP reports typed text only when the screen is submitted, long after the keystrokes.

```json
{
    "value": {
        "user32": {
            "chain": {},
            "event": "Left Up",
            "machineName": "WORKSTATION",
            "timestamp": 1757618366611,
            "type": "Mouse",
            "value": { "x": 0, "y": 0 }
        },
        "nativeSap": {
            "chain": {},
            "event": "InvokeClick",
            "machineName": "WORKSTATION",
            "timestamp": 1757618366611,
            "type": "Mouse",
            "value": {}
        }
    }
}
```

The broadcast happens in `SapRecordingBroadcaster.cs:29`. The stream names are in `SapRecordingStreams.cs:12,17`.

## Streams

| Stream | Vocabulary | Source |
| --- | --- | --- |
| `user32` | The UIA recorder names: `Mouse` and `Keyboard`, `Left Down`, `Key Up`, with the same `value` members. | Global input hooks, resolved through SAP `findByPosition` or the SAP focus. |
| `nativeSap` | The Chromium style: `event` names the action. | The SAP `GuiSession.Change` event. |

A client picks the stream by mode. User32 and coordinate modes read `user32`. The SAP mode reads `nativeSap`. The recorder client app checks for these two property names to tell a SAP message from other messages (`G4.Recorders.ClientApp/Program.cs:458-461`).

## nativeSap events

`SapActionMapper.cs` turns each command of a SAP `Change` event into one event. Unknown command kinds are skipped.

| SAP reports | `type` | `event` | `value` |
| --- | --- | --- | --- |
| `text` set on a field | `Keyboard` | `SendKeys` | `{ "text" }`. On a password field: `{ "text": "***", "isRedacted": true }`. |
| `press()`, or `select()` on a menu, tab or radio button | `Mouse` | `InvokeClick` | `{}` |
| `sendVKey(n)` | `Keyboard` | `SendSapVirtualKey` | `{ "key": n }` |
| Any other method, such as `pressToolbarButton` | `Mouse` | `InvokeSapMethod` | `{ "method", "arguments" }` |
| Any other property, such as `selectedRows` | `Form` | `SetSapProperty` | `{ "name", "value" }` |

Values on password fields are redacted. The mapper never reads SAP GUI and never logs values (`SapActionMapper.cs:10-30,120-190`).

## SAP chains

SAP chains keep the shared node fields:

- `controlType` holds the SAP type.
- `className` holds the shell subtype, or the type.
- `automationId` holds the SAP name.
- `frameworkId` is `SAPGUI`.
- `properties` carries `Id`, `RelativeId`, `SubType` and `ContainerType`.
- The `path` runs from the window to the trigger.
- The `locator` is an XPath on the absolute scripting identifier, such as `//GuiTextField[@id='/app/con[0]/ses[0]/wnd[0]/usr/txtRSYST-BNAME']`.

Field contents never appear in node names.

## Start parameters

A client starts the SAP recorder with the hub method `StartRecorder` (`SapRecorderHub.cs:105`). The argument is `SapRecorderParametersModel`.

| Field | Type | Meaning |
| --- | --- | --- |
| `sapLogon` | object | `{ "path", "arguments", "connection" }`. How to start SAP Logon. |
| `scope` | object | `{ "systemName", "client", "sessions" }`. Which SAP sessions to record. |
| `setRecordMode` | boolean | Whether to turn on SAP record mode. |
| `streams` | array | The streams to send: `user32`, `nativeSap`, or both. |

An invalid stream name comes back as a hub error. A second client that asks for different values while a recording runs is refused with the message "A recording is already running with different values. Stop the other client, or start with the same values." (`SapRecorderHub.cs:121-124`).

The hub also offers `GetRecorderStatus`, `StopRecorder` and `FlushRecorder` (`SapRecorderHub.cs:88-142`).

## Limits

A SAP recording holds what SAP GUI Scripting reports. What SAP GUI Scripting cannot see or does not report is missing from the `nativeSap` stream, and from a flow built from it. The statements below come from the [SAP GUI Scripting API](https://help.sap.com/doc/9215986e54174174854b0af6bb14305a/800.08/en-US/sap_gui_scripting_api.pdf) reference unless another source is named. SAP lists further limits in SAP Notes 587202 and 480149. None of the limits was verified against a live SAP system for this page.

### Controls that are not recorded

SAP states for these controls that "only basic members from GuiShell are available. Recording and playback is not possible." The control is part of the SAP tree, with a position and a size, but an action inside it raises no event.

| Control | SAP's name |
| --- | --- |
| Graphic adapter | `GuiGraphAdapt` |
| Map | `GuiMap` |
| SAP chart | `GuiSapChart` |
| Stage | `GuiStage` |

### Content that is only partly reachable

| Content | What is reported | What is not |
| --- | --- | --- |
| HTML viewer (`GuiHTMLViewer`) | A form submitted to the backend (`SapEvent`) and a backend context menu | Clicks, typing and navigation inside the page, and the browser's own context menu |
| Office documents in place (`GuiOfficeIntegration`) | Document-level events, such as closing a document | Actions inside Word, Excel or PowerPoint |
| Context menus | Menus of shell controls (`GuiShell`) | Menus of other controls, and menus SAP GUI serves from its cache |

### Windows that are not SAP GUI

| Window | Effect |
| --- | --- |
| Windows dialogs for opening a file, saving a file or choosing a folder | Not recorded and not replayed, because Windows shows them, not SAP GUI. SAP GUI can show its own dialogs instead; see SAP Note 1974590. Source: SAP Community, citing SAP Note 587202. |
| The SAP GUI Security dialog | Not recorded. Source: OpenText UFT documentation. |
| External graphics programs, such as a GANTT chart | Not supported. SAP states that a script is blocked while such a program is open. |

### What changes while a recording is open

The recorder turns on SAP record mode unless `setRecordMode` is `false`. SAP GUI behaves differently in that mode.

- Drag and drop is disabled in SAP GUI. The user cannot drag while the recording is open, so no stream can record a drag. There is a feature request for drag and drop: [#35](https://github.com/g4-api/g4-recorders/issues/35).
- The F4 help is always shown as a modal window.
- Only changes made in SAP GUI are reported. A field the system fills in, for example from a SAP parameter, a variant or held data, is not reported unless the user changes it.
- Values on password fields are replaced with `***` by the recorder.
- A SAP system can switch recording off. SAP GUI then raises no events, and the recorder reports the session as not recording in `GetRecorderStatus`.

### Controls that record with technical values

`GuiChart`, `GuiBarChart` and `GuiNetChart` are recorded and replayed. SAP states that they "should only be used for recording and playback, as most of the parameters cannot be determined in any other way", so the values of such rules are not meant to be edited by hand.

### What to do about a limit

- Check the recorded flow after recording a screen that holds one of these controls. A missing step is not reported as an error.
- For a Windows dialog or an external program, record that part with the UIA recorder.
- The Hub builds SAP flows from the `nativeSap` stream only, so it has no fallback for these cases yet. See [Build a flow from events](build-a-flow.md).

## Next

- [Recording event contract](contract.md)
- [Build a flow from events](build-a-flow.md)
