# Target Frame and Recorded Assertions

[⬅ Back to the docs index](../README.md)

While a client records, the UIA recorder draws a frame around the element it targets. When the pointer rests on
an element, a small `+ Assert` chip appears above it. The chip opens a builder that records an assertion step, which
the recorder broadcasts as a new event on the usual `ReceiveRecordingEvent` stream.

The recorder is a neutral third party. The assertion conditions and operators come from a configuration file that
ships with the recorder, never from a client or a cache. Any client can consume the events and map them to its own
vocabulary. The shipped file mirrors G4.

## How it works

1. A client connects to the hub at `/hub/v4/g4/peek`, which starts capture.
2. The recorder frames the targeted element. The frame is click-through, never takes focus, and follows the pointer.
3. After the same element stays targeted for the configured wait, with no button held and no key pressed, the
   `+ Assert` chip appears at a corner of the frame. It flips below the element when there is no room above.
4. Clicking the chip opens the builder. It takes keyboard focus and shows the element, a condition, an operator, an
   expected value prefilled from the live element, and the current value.
5. `Add` sends the assertion and closes the builder. `Add another` sends it and keeps the builder open. `Cancel`, Esc
   or the close box only close it. Focus returns to the window that had it.
6. The recorder broadcasts the assertion behind every click and key captured before it, so the step order holds and
   `FlushRecorder` counts it.

The chip hides when the pointer leaves the element and the chip, on a click elsewhere, and on a key press. After a
dismissal, a cancel or an add, the chip stays away from that element until the pointer leaves it.

Clicks and keys on the chip and the builder are never recorded, including the release of a press that started there.
Hover resolution ignores the recorder's own windows, so they never become a recorded target.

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
            "Color": "#FF6A00",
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
        }
    }
}
```

| Setting | Default | Meaning |
| --- | --- | --- |
| `Target` | `Hover` | `Hover` follows the pointer, `Focused` follows keyboard focus, and `Both` follows whichever changed last. |
| `Frame:Enabled` | `true` | Draws the frame. |
| `Frame:Color` | `#FF6A00` | The frame and chip color, as an HTML color. |
| `Frame:Thickness` | `2` | The frame line in physical pixels, from 1 to 20. |
| `Frame:ExcludeFromCapture` | `true` | Hides the frame, the chip and the builder from screenshots and screen recordings. |
| `Assertions:Enabled` | `true` | Offers the chip. |
| `Assertions:EventName` | `Assert` | The event name of a recorded assertion. |
| `Assertions:WaitMilliseconds` | `1500` | The rest before the chip appears, from 250 to 60000. |
| `Assertions:Operators` | none | The operators, in display order. |
| `Assertions:Conditions` | none | The conditions, in display order. |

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

The recorder never stops for a bad file. Every unusable value falls back to its default with a logged warning. A
missing or broken file, or one without conditions, turns assertions off and keeps the frame.

## Shipped vocabulary

The shipped file lists only conditions whose recorded assertions passed a replay against the UIA driver.

| Condition | Label | Source | Operators |
| --- | --- | --- | --- |
| `ElementText` | Text | `Text` | `Equal`, `NotEqual`, `Match`, `NotMatch` |
| `ElementTextLength` | Text length | `TextLength` | `Equal`, `NotEqual`, `Greater`, `GreaterEqual`, `Lower`, `LowerEqual` |
| `ElementAttribute` | Attribute | the named attribute | `Equal`, `NotEqual`, `Match`, `NotMatch` |
| `ElementExists` | Exists | none | none |
| `ElementCount` | Count | none | `Equal`, `NotEqual`, `Greater`, `GreaterEqual`, `Lower`, `LowerEqual` |

## The assertion event

```json
{
    "value": {
        "type": "Assertion",
        "event": "Assert",
        "chain": { "locator": "/Desktop/Window[@Name='App']/Text[@AutomationId='StatusLabel']" },
        "timestamp": 1757618366611,
        "value": {
            "condition": "ElementText",
            "operator": "Equal",
            "expected": "Saved",
            "actual": "Saved"
        }
    }
}
```

| Field | Meaning |
| --- | --- |
| `type` | Always `Assertion`. Clients detect assertions by this field, so the event name is free. |
| `event` | The configured `EventName`. |
| `chain` | The chain of the element the builder was opened on, in the same shape as every UIA event, without `mouseOffset`. |
| `timestamp` | The moment the user pressed `Add`. |
| `value.condition` | The condition value. |
| `value.operator` | The operator value, left out when the condition takes none. |
| `value.expected` | The expected value, left out when the condition takes none. An empty text is kept. |
| `value.attribute` | The attribute name, sent only for a condition that requires one. |
| `value.actual` | The live value read when the builder opened. It is left out for password fields. |

A password field never gets an Expected prefill or an `actual` value.

## Runtime options

A connected client may override part of the file. The override is process-wide, each request replaces the previous
one, and it is dropped when the last client disconnects.

```json
{
    "target": "Focused",
    "frame": { "enabled": true },
    "assertions": { "enabled": true, "waitMilliseconds": 900 }
}
```

| Channel | Call |
| --- | --- |
| Hub method | `SetRecorderOptions(options)` returns the options in effect. An unknown target fails the call. |
| REST | `GET` and `PUT` `/api/v4/g4/recorders/uia/recorder/options`. An unknown target returns `400`. |
| REST | `GET /api/v4/g4/recorders/uia/recorder/assertions` returns the vocabulary in effect. |

Every field is optional, and a missing field keeps the file value. The vocabulary, the colors and the capture
exclusion are not part of the override.

## How G4 replays it

The G4 Hub maps an `Assertion` event to one `Assert` rule.

```json
{
    "argument": "{{$ --Condition:ElementText --Operator:Equal --Expected:Saved}}",
    "onElement": "/Desktop/Window[@Name='App']/Text[@AutomationId='StatusLabel']",
    "pluginName": "Assert"
}
```

1. `pluginName` is the event name.
2. The argument leaves out the parts the event does not carry.
3. `onElement` is the chain locator in every capture mode, `coordinate` included.
4. `onAttribute` is set when the event carries `attribute`.

A client that does not want assertions in its flow removes them by name, for example with the VS Code extension's
excluded events.

## Known limits

1. An element that disappears when its window loses focus, such as an open menu, cannot be asserted while it is
   open, because the builder takes focus.
2. An assertion added while the Hub has the recorder suspended is dropped, because the recorder does not know it is
   suspended.
3. The G4 argument parser ends a value at whitespace followed by `--` and a word character, and it trims trailing
   whitespace. An expected value such as `a --b` is cut until the `Assert` plugin accepts a Base64 expected value.
4. The UIA driver does not report the enabled, selected, focused or visible state, so `ElementEnabled`,
   `ElementDisabled`, `ElementSelected`, `ElementNotSelected`, `ElementActive`, `ElementNotActive` and
   `ElementVisible` are not shipped. Assert the enabled state with `ElementAttribute` and the `IsEnabled` attribute.
5. The UIA driver returns attribute values with XML escapes, such as `&amp;` for `&`. An attribute value that holds
   `&`, `<`, `>`, a quote or a line break needs the escaped form as its expected value.

## Next

- [Recording event contract](contract.md)
- [Build a flow from events](build-a-flow.md)
