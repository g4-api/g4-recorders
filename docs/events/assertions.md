# Target Frame, Recorded Assertions and Waits

[⬅ Back to the docs index](../README.md)

While a client records, the UIA recorder draws a frame around the element it targets. When the pointer rests on
an element, a small chip appears above it with two parts: `+ Assert` and `+ Wait`. Each part opens the same builder.
`+ Assert` records an assertion step, and `+ Wait` records a wait step that holds replay until a condition is met. The
recorder broadcasts each step as a new event on the usual `ReceiveRecordingEvent` stream.

The recorder is a neutral third party. The conditions and operators come from a configuration file that ships with
the recorder, never from a client or a cache, and assertions and waits share them. Any client can consume the events
and map them to its own vocabulary. The shipped file mirrors G4.

## How it works

1. A client connects to the hub at `/hub/v4/g4/peek`, which starts capture.
2. The recorder frames the targeted element. The frame is click-through, never takes focus, and follows the pointer.
3. After the same element stays targeted for the configured wait, with no button held and no key pressed, the chip
   appears at a corner of the frame. It flips below the element when there is no room above. A part shows only when
   its feature is on.
4. Clicking a part opens the builder in that part's mode. It takes keyboard focus and shows the element, a condition,
   an operator, an expected value prefilled from the live element, and the current value.
5. In wait mode the builder is titled `Add wait`, the condition row reads `Wait until`, and a `Timeout (ms)` row is
   prefilled with the configured timeout. The timeout is a whole number of 1 or more, with no upper limit.
6. `Add` sends the step and closes the builder. `Add another` sends it and keeps the builder open in the same mode.
   `Cancel`, Esc or the close box only close it. Focus returns to the window that had it.
7. The recorder broadcasts the step behind every click and key captured before it, so the step order holds and
   `FlushRecorder` counts it.

The chip hides when the pointer leaves the element and the chip, on a click elsewhere, and on a key press. After a
dismissal, a cancel or an add, the chip stays away from that element until the pointer leaves it.

Clicks and keys on the chip and the builder are never recorded, including the release of a press that started there.
Hover resolution ignores the recorder's own windows, so they never become a recorded target.

## Look

The chip and the builder use the G4 dark theme, the colors of the G4 designer.

1. The chip parts sit on the top edge of the frame and look and behave like the builder buttons: a dark surface, a
   gray border on all four sides and regular text. The part under the pointer gets a border in the frame color, so it
   is clear which builder a click opens, and it darkens while pressed.
2. The builder is a borderless dark window with square corners and a soft shadow. Its own title bar holds the title
   and a close button, with the same space above, below and to the right of the button. Drag the title bar to move
   the window.
3. All text is white. Electric blue is the accent only: the border of the input or button under the pointer or with
   focus, and the filled `Add` button. Borders at rest are gray. A disabled button is dimmed. Selected text in an
   input is white on dim electric blue, whatever the Windows highlight color is.
4. Every input starts its text at the same distance from its left border. The lists and the timeout field use the same
   caret icons.
5. The current value is a read-only box four lines high, in a monospace font, with no line wrapping. A long or
   multi-line value scrolls: a scrollbar shows only in the direction the value overflows. A missing, empty or password
   value shows a dimmed message instead. You can select and copy the value with the mouse; the box is not in the Tab
   order.
6. The timeout field steps by 1000 with its arrow buttons, the Up and Down keys or the mouse wheel. It accepts typed
   digits only.

When Windows High Contrast is on, the chip and the builder use the High Contrast colors instead, read again each time
they open, and the builder gets a one-pixel border.

## Configuration file

The recorder reads `assertions.json` next to `appsettings.json`. The file is part of the same configuration tree, so
environment variables and command-line arguments override it, for example `G4__Frame__ExcludeFromCapture=false`.
The recorder reloads the file when it changes.

```json
{
    "G4": {
        "Target": "Hover",
        "Frame": {
            "Enabled": true,
            "Color": "#00B4FF",
            "Thickness": 2,
            "ExcludeFromCapture": true
        },
        "Assertions": {
            "Enabled": true,
            "EventName": "Assert",
            "WaitMilliseconds": 1500,
            "Operators": [
                { "Value": "Equal", "Label": "equals" }
            ],
            "Conditions": [
                { "Value": "ElementText", "Label": "Text", "Source": "Text", "Operators": [ "Equal" ] },
                { "Value": "ElementExists", "Label": "Exists", "RequiresExpected": false, "Operators": [] }
            ]
        },
        "Waits": {
            "Enabled": true,
            "EventName": "WaitFlow",
            "TimeoutMilliseconds": 10000
        }
    }
}
```

| Setting | Default | Meaning |
| --- | --- | --- |
| `Target` | `Hover` | `Hover` follows the pointer, `Focused` follows keyboard focus, and `Both` follows whichever changed last. |
| `Frame:Enabled` | `true` | Draws the frame. |
| `Frame:Color` | `#00B4FF` | The frame color, as an HTML color. The chip uses it for the border of the part under the pointer. |
| `Frame:Thickness` | `2` | The frame line in physical pixels, from 1 to 20. |
| `Frame:ExcludeFromCapture` | `true` | Hides the frame, the chip and the builder from screenshots and screen recordings. |
| `Assertions:Enabled` | `true` | Offers the `+ Assert` part. |
| `Assertions:EventName` | `Assert` | The event name of a recorded assertion. |
| `Assertions:WaitMilliseconds` | `1500` | The rest before the chip appears, from 250 to 60000. Both parts share it. |
| `Assertions:Operators` | none | The operators, in display order. Waits use them too. |
| `Assertions:Conditions` | none | The conditions, in display order. Waits use them too. |
| `Waits:Enabled` | `true` | Offers the `+ Wait` part. |
| `Waits:EventName` | `WaitFlow` | The event name of a recorded wait. |
| `Waits:TimeoutMilliseconds` | `10000` | The timeout the builder suggests for a new wait. It has no upper limit. |

Each operator and condition has a `Value`, sent on the wire unchanged, and a `Label`, shown in the builder. A
condition also takes these fields.

| Field | Default | Meaning |
| --- | --- | --- |
| `Source` | none | The element property that supplies the live value and the Expected prefill. |
| `Operators` | every operator | The operator values the condition accepts. An empty list means the condition takes no operator. |
| `RequiresExpected` | `true` | Whether the condition takes an expected value. |
| `RequiresAttribute` | `false` | Whether the user names an element attribute, whose live value is then read. |

The sources are `Text`, `TextLength`, `Name`, `Value`, `IsEnabled`, `IsSelected`, `ToggleState`, `ControlType`,
`AutomationId`, `ClassName` and `HelpText`. `Text` reads the element the way the UIA driver does: the value pattern,
then the text patterns, then the accessible name.

The recorder never stops for a bad file. Every unusable value falls back to its default with a logged warning, and
a wait timeout of zero or less falls back to 10000. A missing or broken file, or one without conditions, turns
assertions and waits off with one warning and keeps the frame.

## Shipped vocabulary

The shipped file lists only conditions whose recorded steps passed a replay against the UIA driver.

| Condition | Label | Source | Operators |
| --- | --- | --- | --- |
| `ElementText` | Text | `Text` | `Equal`, `NotEqual`, `Match`, `NotMatch` |
| `ElementTextLength` | Text length | `TextLength` | `Equal`, `NotEqual`, `Greater`, `GreaterEqual`, `Lower`, `LowerEqual` |
| `ElementAttribute` | Attribute | the named attribute | `Equal`, `NotEqual`, `Match`, `NotMatch` |
| `ElementExists` | Exists | none | none |
| `ElementNotExists` | Not exists | none | none |
| `ElementCount` | Count | none | `Equal`, `NotEqual`, `Greater`, `GreaterEqual`, `Lower`, `LowerEqual` |

`Not exists` is the usual wait for a busy indicator or a closing dialog: the wait ends when the element is gone.

## The assertion and wait events

```json
{
    "value": {
        "type": "Wait",
        "event": "WaitFlow",
        "chain": { "locator": "/Desktop/Window[@Name='App']/Text[@AutomationId='StatusLabel']" },
        "timestamp": 1757618366611,
        "value": {
            "condition": "ElementText",
            "operator": "Equal",
            "expected": "Loaded",
            "actual": "Loading",
            "timeoutMilliseconds": 900000
        }
    }
}
```

| Field | Meaning |
| --- | --- |
| `type` | `Assertion` or `Wait`. Clients detect steps by this field, so the event names are free. |
| `event` | The configured `EventName` of the step type. |
| `chain` | The chain of the element the builder was opened on, in the same shape as every UIA event, without `mouseOffset`. |
| `timestamp` | The moment the user pressed `Add`. |
| `value.condition` | The condition value. |
| `value.operator` | The operator value, left out when the condition takes none. |
| `value.expected` | The expected value, left out when the condition takes none. An empty text is kept. |
| `value.attribute` | The attribute name, sent only for a condition that requires one. |
| `value.actual` | The live value read when the builder opened. It is left out for password fields. |
| `value.timeoutMilliseconds` | The wait timeout. Sent for a wait only. |

A password field never gets an Expected prefill or an `actual` value.

## Runtime options

A connected client may override part of the file. The override is process-wide, each request replaces the previous
one, and it is dropped when the last client disconnects.

```json
{
    "target": "Focused",
    "frame": { "enabled": true },
    "assertions": { "enabled": true, "waitMilliseconds": 900 },
    "waits": { "enabled": true, "timeoutMilliseconds": 900000 }
}
```

| Channel | Call |
| --- | --- |
| Hub method | `SetRecorderOptions(options)` returns the options in effect. An unknown target or a wait timeout of zero or less fails the call. |
| REST | `GET` and `PUT` `/api/v4/g4/recorders/uia/recorder/options`. An unknown target or a wait timeout of zero or less returns `400`. |
| REST | `GET /api/v4/g4/recorders/uia/recorder/assertions` returns the vocabulary in effect. |
| REST | `GET /api/v4/g4/recorders/uia/recorder/waits` returns the wait settings in effect. |

Every field is optional, and a missing field keeps the file value. The vocabulary, the event names, the colors and
the capture exclusion are not part of the override.

## How G4 replays it

The G4 Hub maps an `Assertion` event to one `Assert` rule and a `Wait` event to one `WaitFlow` rule.

```json
{
    "argument": "{{$ --Condition:ElementText --Operator:Equal --Expected:Loaded --Timeout:900000}}",
    "onElement": "/Desktop/Window[@Name='App']/Text[@AutomationId='StatusLabel']",
    "pluginName": "WaitFlow"
}
```

1. `pluginName` is the event name. An event without a name gets `Assert` or `WaitFlow`, by its type.
2. The argument leaves out the parts the event does not carry.
3. A wait adds `--Timeout` last. Without a timeout, `WaitFlow` uses the flow's search timeout.
4. `onElement` is the chain locator in every capture mode, `coordinate` included.
5. `onAttribute` is set when the event carries `attribute`.

`WaitFlow` checks the condition every 100 milliseconds. It ends as soon as the condition is met. When the timeout
ends first, the response carries one timeout exception.

The Hub still inserts its think-time waits between steps. The time spent in the builder counts as think time, so a
long builder session adds a fixed wait, up to the configured maximum, before the step.

A client that does not want assertions in its flow removes them by name, for example with the VS Code extension's
excluded events. Waits are better turned off at the recorder with `Waits:Enabled` or `waits.enabled`, because the G4
think-time pauses are `WaitFlow` rules too, and removing that name removes both.

## Known limits

1. An element that disappears when its window loses focus, such as an open menu, cannot be asserted or waited for
   while it is open, because the builder takes focus.
2. A step added while the Hub has the recorder suspended is dropped, because the recorder does not know it is
   suspended.
3. The G4 argument parser ends a value at whitespace followed by `--` and a word character, and it trims trailing
   whitespace. An expected value such as `a --b` is cut until `Assert` and `WaitFlow` accept a Base64 expected
   value, tracked in [g4-plugins issue 146](https://github.com/g4-api/g4-plugins/issues/146).
4. The UIA driver does not report the enabled, selected, focused or visible state, so `ElementEnabled`,
   `ElementDisabled`, `ElementSelected`, `ElementNotSelected`, `ElementActive`, `ElementNotActive` and
   `ElementVisible` are not shipped. Assert or wait for the enabled state with `ElementAttribute` and the `IsEnabled`
   attribute.
5. The UIA driver returns attribute values with XML escapes, such as `&amp;` for `&`. An attribute value that holds
   `&`, `<`, `>`, a quote or a line break needs the escaped form as its expected value.

## Next

- [Recording event contract](contract.md)
- [Build a flow from events](build-a-flow.md)
