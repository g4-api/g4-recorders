# Build a Flow from Recording Events

[⬅ Back to the docs index](../README.md)

A recording client collects the events a recorder broadcasts and turns them into a G4 automation (a flow). This page lists the rules that mapping follows. The code is the `AutomationBuilder.cs` file in the G4 Hub (`g4-services/src/G4.Services.Domain.V4/Recordings/AutomationBuilder.cs`). The older `g4-recorders-client` has its own copy with the same plugin mapping (`g4-recorders-client/src/G4.Recorders.Client/AutomationBuilder.cs`). See [Client versus Hub](client-vs-hub.md) for the differences.

## Shape of the result

- One stage named "Recorded Actions Stage" holds the flow (`AutomationBuilder.cs`, `NewAutomation`).
- Each run of events from one recorder endpoint becomes one job named "Recorded Actions Job (<machine>)".
- When a later run returns to an earlier endpoint, its job reuses the driver of the first job as `Job(<n>)`.
- The last job of each endpoint ends with a `CloseBrowser` action.
- With one recorder, the flow uses that recorder driver. With none, it uses `NoDriver`.
- Every rule carries `context.timestamp`, copied from the event.

## Capture modes

A UIA recorder can run in three modes. Chromium, Android and Swing always record in `standard` mode (`RecordingsRepository.cs`, `ResolveRecorder`).

| Mode | Meaning | Rules use |
| --- | --- | --- |
| `standard` | Element-pattern input. | Plugins that act on the element, such as `InvokeClick`, with a locator. |
| `user32` | Physical input with element locators. | `User32` plugins with a locator. Offsets are optional (`useOffset`). |
| `coordinate` | Physical input at absolute positions. | `User32` plugins with no locator. |

The Hub accepts only these three mode names, in lower case, and only the drivers `AndroidDriver`, `ChromeDriver` and `UiaDriver`. Anything else is refused with "Recorder mode must be standard, user32, or coordinate." or "Recorder driver must be AndroidDriver, ChromeDriver or UiaDriver." (`RecordingsRepository.cs:410-415`).

## UIA events to plugins

The builder keeps release events only. Presses (`Down`), standalone modifier keys and clicks without a chain are dropped (`TestUiaEvent`).

### Keyboard

| Event | Mode | Plugin | Argument |
| --- | --- | --- | --- |
| A run of typed characters | `standard` | `SendKeys` | `{{$ --Keys:<text>}}` |
| A run of typed characters | `user32`, `coordinate` | `SendUser32Keys` | `{{$ --Keys:<text>}}` |
| A single special key, such as Enter | `standard` | `SendKeyboardKey` | `{{$ --Key:<key>}}` |
| A single special key | `user32`, `coordinate` | `SendUser32KeyboardKey` | `{{$ --Key:<key>}}` |
| A shortcut, such as Ctrl+A | any | `SendUser32KeyboardKey` | `{{$ --Key:<modifier> --Key:<key> --Sticky}}` |
| A Windows key released alone | any | `SendUser32KeyboardKey` | `{{$ --Key:LWin --Sticky}}` or `RWin` |

Details (`NewUiaRules`, `NewKeyboardRule`, `NewShortcutRule`):

- Consecutive character releases are joined into one text run. A special key, a shortcut, or a mouse event ends the run.
- The word `Space` counts as a character in a run.
- The modifiers of a shortcut come from `value.modifiers` when the recorder sends it. For older recorders the builder tracks held modifier keys across the stream.
- In `coordinate` mode, keyboard rules have no locator and act on whatever has focus.

### Mouse

The button is the first word of the event name. Only the release (`Up`) event produces a rule.

| Event | Mode | Plugin |
| --- | --- | --- |
| `Left Up` | `standard` | `InvokeClick` |
| `Left Up` | `user32`, `coordinate` | `InvokeUser32Click` |
| `Left Up` with `value.drag` | `standard`, `user32`, `coordinate` | `InvokeUser32DragAndDrop` |
| `Middle Up` | `standard` | `InvokeMiddleClick` |
| `Middle Up` | `user32`, `coordinate` | `InvokeUser32MiddleClick` |
| `Right Up` | `standard` | `InvokeContextClick` |
| `Right Up` | `user32`, `coordinate` | `InvokeUser32ContextClick` |
| Any other button word | any | `None` (a placeholder rule) |

Arguments and locators (`NewMouseRule`):

- In `coordinate` mode the argument is `{{$ --X:<x> --Y:<y>}}`, taken from `value.x` and `value.y`, and the rule has no locator.
- A drag and drop always becomes `InvokeUser32DragAndDrop`, because UI Automation has no drag pattern. Each end is an element point when the element has a usable locator, and a screen point otherwise:

    | End | Element | No usable element |
    | --- | --- | --- |
    | Start | `onElement`, with `--Alignment:TopLeft --OffsetX --OffsetY` when the grab point was measured | `--X --Y`, the press point |
    | End, start on an element | `--Target:<locator>`, with `--TargetAlignment:TopLeft --TargetOffsetX --TargetOffsetY` when the drop point was measured | `--DeltaX --DeltaY` from the press point, so the drop follows the element when the window moves |
    | End, start at a screen point | `--Target:<locator>` and its offsets | `--TargetX --TargetY`, the release point |

- In `coordinate` mode both ends are screen points: `{{$ --X:<press x> --Y:<press y> --TargetX:<release x> --TargetY:<release y>}}`, with no locator. A screen point replays correctly only on the same screen layout, so element points are preferred wherever a locator exists.
- Offsets are measured from the top-left corner, which the UIA driver applies on every version.
- In the other modes the rule gets the `chain.locator`. If it is empty, the builder falls back to `chain.fallbackLocator`.
- With `user32` mode and `useOffset` on, the builder reads `chain.mouseOffset`. If that is empty it falls back to an event-level `offset`, which current recorders do not send. A non-zero offset gives the argument `{{$ --OffsetX:<x> --OffsetY:<y> --Alignment:TopLeft}}`.

Wheel events are not mapped to scroll actions. By the filter and button rules above, `Wheel Up` passes the release test and becomes a `None` placeholder, and the other wheel events are dropped. This is read from the code and was not run.

An event of type `Assertion` or `Wait` becomes one rule named after the event, in every mode (`NewStepRule`). An
event without a name gets `Assert` for an assertion and `WaitFlow` for a wait. The argument is
`{{$ --Condition:<condition> --Operator:<operator> --Expected:<expected>}}`, leaving out the parts the event does not
carry, and a wait adds `--Timeout:<timeoutMilliseconds>` last when its timeout is a positive number. The rule gets the
chain locator, `coordinate` mode included, and `onAttribute` when the event carries `attribute`. A step between typed
characters ends the text run, so it keeps its place. A Chromium step is told apart the same way, by its type, and
also gets the shadow path, the DOM context and the locator candidates of a Chromium element rule
(`NewChromiumStepRule`). See [Recorded assertions and waits](assertions.md).

## Chromium events to plugins

Chromium events arrive with plugin names already in `event`. The builder keeps the name as the plugin and shapes the argument (`NewChromiumRule`).

| Event | Argument | Locator |
| --- | --- | --- |
| `SendKeys` | `{{$ --keys:<value.text>}}` | Yes |
| `OpenUrl` | `<value.url>` | No |
| `UpdatePage`, `UndoNavigation`, `RedoNavigation` | none | No |
| `SwitchWindow`, `CloseWindow` | `<value.index>`, or `0` | No |
| `InvokeScroll` | `{{$ --direction:<direction> --times:<notches>}}` (defaults: `Down`, `1`) | Yes |
| `InvokeDragAndDrop` | `{{$ --Target:<drop locator>}}`, plus `--TargetLocator:<type>` for a type other than XPath, or `{{$ --DeltaX:<deltaX> --DeltaY:<deltaY>}}` without a usable drop element | Yes |
| Any other name, such as `InvokeClick` | none | Yes |

Unknown event names pass through as element actions, so new extension plugins keep their locator. Events without an `event` name are skipped. The full list of names is in [Chromium events](chromium-events.md).

## Android events to plugins

Android events also arrive with plugin names in `event`, and their chains run target first, so the builder converts them with the same Chromium rules (`NewJob`, `IsLaunchable`). `InvokeClick`, `InvokeLongClick` and `SendKeys` keep their locator, `InvokeScroll` gets the same argument as above, and `SwitchActivity` and `HideSoftKeyboard` carry an empty locator, so their rules have no `onElement`. The recorder's last job ends with `CloseBrowser`, which closes the Appium session on replay. The full list of names is in [Android events](android-events.md).

## SAP events to plugins

For a SAP recorder (`SapDriver`) the Hub starts the recorder with the `nativeSap` stream only, and reads only the
`nativeSap` slot of each message. SAP events arrive with plugin names in `event`, and their chains run root first
with the SAP control flagged as the trigger. One event becomes one rule on the control's locator (`NewSapRule`).

| Event | Plugin argument | `onElement` |
| --- | --- | --- |
| `SendKeys` | `{{$ --Keys:<text>}}`, or an empty argument for an emptied field | Yes |
| `InvokeClick` | none | Yes |
| `SendSapVirtualKey` | `{{$ --Key:<key>}}` | Yes, the window |
| `InvokeSapMethod` | `{{$ --Method:<method> --Arguments:<JSON array>}}`; a method without arguments has no `--Arguments` | Yes |
| `SetSapProperty` | `{{$ --Name:<name> --Value:<JSON value>}}` | Yes |
| Any other name | none | Yes |

`Arguments` and `Value` are compact JSON, so each value keeps its type. A JSON text that holds `{{$`, or whitespace
followed by `--` and a name character, is written as Base64 with the `--Base64` switch. A value the recorder redacted
arrives as `***` and is written as it is. The recorder's last job ends with `CloseBrowser`, which closes the SAP
driver session on replay.

`SendSapVirtualKey`, `InvokeSapMethod` and `SetSapProperty` are SAP plugins of the G4 plugins package and run on the
SAP driver only. A rule is named after its SAP control; a rule on an unnamed control, such as a password field,
carries no element name.

A SAP recorder records in `standard` mode only. The `user32` stream is not read by the Hub.

Some SAP controls and windows raise no event, so their actions are missing from the flow. See [the limits of SAP recording](sap-message.md#limits).

## Swing events to plugins

Swing events arrive with plugin names in `event`, and their chains run root first with the control as the trigger. One
event becomes one rule on the control's locator (`NewSwingRule`).

| Event | Plugin argument |
| --- | --- |
| `InvokeClick`, `InvokeDoubleClick`, `InvokeContextClick` | none |
| `SendKeys` | the text, with a switch that clears the field first, or the modifiers of a key combination |
| `SendKeyboardKey` | `{{$ --Key:<key>}}` |
| `SelectSwingMenu` | `{{$ --Path:<JSON array>}}`, and `--ContextMenu` for a context menu |
| `SetSwingCell` | the column, the row or the texts that find it, and the value |
| `SetSwingProperty` | `{{$ --Name:<name> --Value:<JSON value>}}` |
| `SelectSwingFiles` | the chosen paths |
| `InvokeSwingMethod` | `{{$ --Method:<method> --Arguments:<JSON array>}}`; a method without arguments has no `--Arguments` |

A field the user emptied becomes a `ClearElementContent` rule. A password arrives as `***` and is written as it is. The
Swing actions are plugins of the G4 plugins package and run on the Swing driver only. The full list of events is in
[Swing events](swing-events.md).

## Think time

When think time is on, the builder adds a `WaitFlow` action between two rules when the gap between their timestamps is larger than the minimum. The wait is the gap, capped at the maximum, in the argument `{{$ --Timeout:<ms>}}`, with the display name "Think Time (<seconds> seconds)" (`NewTimedRules`). The Hub refuses think-time values that are negative or where the maximum is below the minimum (`RecordingsRepository.cs`).

## What is not mapped

- The `user32` stream of the SAP recorder. The Hub builds SAP flows from the `nativeSap` stream only. A client that needs the `user32` stream consumes it from the recorder's hub directly. See [SAP messages](sap-message.md).
- Pre and post scripts. The Hub refuses them with "Pre/post scripts are deferred to a later layer; disable their flags." (`RecordingsRepository.cs`).

## Next

- [Client versus Hub](client-vs-hub.md)
- [Recording event contract](contract.md)
