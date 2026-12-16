# Target Frame, Recorded Assertions and Waits

[⬅ Back to the docs index](../README.md)

While a client records, the UIA and Chromium recorders draw a frame around the element they target. When the pointer
rests on an element, a small chip appears above it. It names the element and has two parts: `Assert` and `Wait`. Each
part opens the same builder. `Assert` records an assertion step, and `Wait` records a wait step that holds replay until
a condition is met. The recorder broadcasts each step as a new event on the usual `ReceiveRecordingEvent` stream.

This page describes the UIA recorder first. The Chromium recorder works the same way, and
[Chromium recorder](#chromium-recorder) lists what differs.

The recorder is a neutral third party. The conditions and operators come from a configuration file that ships with
the recorder, never from a client or a cache, and assertions and waits share them. Any client can consume the events
and map them to its own vocabulary. The shipped file mirrors G4.

## How it works

1. A client connects to the hub at `/hub/v4/g4/peek`, which starts capture.
2. The recorder frames the targeted element. The frame is click-through, never takes focus, and follows the pointer.
3. After the same element stays targeted for the configured wait, with no button held and no key pressed, the chip
   appears at a corner of the frame. It flips below the element when there is no room above. A part shows only when
   its feature is on.
4. Clicking a part opens the builder in that part's mode. It takes keyboard focus and shows the element, a condition
   beside its operator, and an expected value prefilled from the live element.
5. A switch in the title bar changes between `Assert` and `Wait` without closing the builder. The condition, the
   operator and the expected value stay.
6. In wait mode the condition row reads `Wait until`, and a `Timeout (ms)` row is prefilled with the configured
   timeout. The timeout is a whole number of 1 or more, with no upper limit.
7. A live check line under the inputs says whether the step would pass against the element right now. See
   [Live check](#live-check).
8. `Add` or Enter sends the step and closes the builder. `Add another` sends it and keeps the builder open in the same
   mode. Esc or the close box only close it. Focus returns to the window that had it.
9. The recorder broadcasts the step behind every click and key captured before it, so the step order holds and
   `FlushRecorder` counts it.

The chip hides when the pointer leaves the element and the chip, on a click elsewhere, and on a key press. After a
dismissal, a cancel or an add, the chip stays away from that element until the pointer leaves it.

Clicks and keys on the chip and the builder are never recorded, including the release of a press that started there.
Hover resolution ignores the recorder's own windows, so they never become a recorded target.

## Look

The chip and the builder use the G4 dark theme, the colors of the G4 designer.

1. The chip sits on the top edge of the frame. It starts with the element caption in dimmed monospace text, for
   example `Text "Order received"`, which is not a button. The `Assert` part carries a check list icon and the `Wait`
   part a stopwatch icon. The parts look and behave like the builder buttons, and the part under the pointer gets a
   border in the frame color.
2. The builder is a borderless dark window with square corners and a soft shadow. Its title bar holds the switch
   between `Assert` and `Wait`, with the same two icons, and a close button. The selected part is filled in electric
   blue. Drag the title bar to move the window.
3. Under the title bar the element caption is repeated after a small blue mark. The condition and its operator share
   one row, and every other input takes a row of its own under its caption.
4. Text is white and captions are dimmed. Electric blue is the accent only: the border of the input or button under
   the pointer or with focus, the selected switch part and the filled `Add` button. Borders at rest are a soft gray.
   A disabled button is dimmed.
5. The live check line replaces the current value box. It shows the verdict in bold and the current value after it in
   dimmed monospace text on one line. A long value is cut, and the whole value is the tooltip of the line.
6. The footer names the keys, `Enter` to add and `Esc` to close, and holds `Add another` and `Add`. There is no
   `Cancel` button.
7. The timeout field steps by 1000 with its arrow buttons, the Up and Down keys or the mouse wheel. It accepts typed
   digits only.
8. When the builder grows or shrinks, for example in wait mode, it is placed against its element again unless you
   moved it.

When Windows High Contrast is on, the chip and the builder use the High Contrast colors instead, read again each time
they open, and the builder gets a one-pixel border. The live check then has no color of its own, so its wording alone
tells a pass from a fail.

## Live check

The live check judges the step the builder describes against the live value of the element. It updates when the
condition, the operator, the attribute or the expected value changes.

| Line | Meaning |
| --- | --- |
| `Passes now` in green | An assertion holds against the current value. |
| `Fails now` in red | An assertion does not hold against the current value. |
| `Met now` in green | A wait already holds against the current value. |
| `Not met yet` in dimmed text | A wait does not hold yet, which is the usual state before the wait is over. |
| `Invalid pattern` in red | The expected value of `Match` or `NotMatch` is not a regular expression. |
| The value text alone | The step cannot be judged: a count, a password field, a missing value, or a number operator on text that is no number. |

1. The verdict is told by its wording and its color only. No tick or other mark is drawn.
2. Text operators compare exactly, and number operators compare both sides as numbers.
3. A condition without an expected value is judged by its source, which reads `true` when the condition holds.
   `Exists` passes and `Not exists` fails, because the builder is open on a live element.
4. The check is a hint. Replay evaluates the step with the G4 engine. The UIA builder uses the same regular
   expression engine as replay; the Chromium builder uses the browser's, so a rare pattern can differ.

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
| `Assertions:Enabled` | `true` | Offers the `Assert` part. |
| `Assertions:EventName` | `Assert` | The event name of a recorded assertion. |
| `Assertions:WaitMilliseconds` | `1500` | The rest before the chip appears, from 250 to 60000. Both parts share it. |
| `Assertions:Operators` | none | The operators, in display order. Waits use them too. |
| `Assertions:Conditions` | none | The conditions, in display order. Waits use them too. |
| `Waits:Enabled` | `true` | Offers the `Wait` part. |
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

## Chromium recorder

The Chromium recorder offers the same frame, chip and builder, and sends the same `Assertion` and `Wait` events. The
recorder extension draws them inside the page, and the recorder host owns the settings.

### What differs

1. The overlay is part of the page. Each frame draws the overlay of its own elements, inside a closed shadow root that
   page styles and page scripts cannot reach. It works under a strict content security policy.
2. The overlay shows only while a client is connected to the recorder hub. A browser that merely stays connected to the
   recorder frames nothing.
3. The recorder host reads `assertions.json` next to its `appsettings.json` and sends the settings to the extension
   when it connects and after every change. The extension's options page has no overlay settings.
4. `Frame:ExcludeFromCapture` has no effect, because a page cannot hide its own content from a screenshot.
5. The step chain is the chain of every Chromium element event: ranked locators, the shadow path of an element inside
   a shadow root, and the DOM context when it is on. See [Chromium recorder events](chromium-events.md#locators).
6. A step on an element in another frame follows a `SwitchFrame` event, like a click there.
7. A password field and any element inside a `data-sensitive` element never get an Expected prefill or an `actual`
   value.
8. While the target is inside a modal `dialog`, the overlay is placed inside that dialog, because the dialog makes
   the rest of the page inert.
9. `Add another` returns the keyboard focus to the condition list.
10. Enter adds from every input except the expected value, which is a multi-line box: Enter starts a new line there
    and Ctrl+Enter adds.
11. The chip caption is the tag with the element id or its accessible name, for example `p #order-status`.

### Sources and shipped vocabulary

The sources are `Text`, `TextLength`, `IsEnabled`, `IsDisabled`, `IsSelected`, `IsNotSelected`, `IsVisible` and
`IsNotVisible`. `Text` is the rendered text of the element, as the WebDriver text command returns it, so it is empty
for an input. Assert a typed value with `ElementAttribute` and the `value` attribute, which reads the live value. The
builder suggests the attribute names of the element.

The shipped file lists only conditions whose recorded steps passed a replay against ChromeDriver.

| Condition | Label | Source | Operators |
| --- | --- | --- | --- |
| `ElementText` | Text | `Text` | `Equal`, `NotEqual`, `Match`, `NotMatch` |
| `ElementTextLength` | Text length | `TextLength` | `Equal`, `NotEqual`, `Greater`, `GreaterEqual`, `Lower`, `LowerEqual` |
| `ElementAttribute` | Attribute | the named attribute | `Equal`, `NotEqual`, `Match`, `NotMatch` |
| `ElementExists` | Exists | none | none |
| `ElementNotExists` | Not exists | none | none |
| `ElementCount` | Count | none | `Equal`, `NotEqual`, `Greater`, `GreaterEqual`, `Lower`, `LowerEqual` |
| `ElementVisible` | Visible | `IsVisible` | none |
| `ElementNotVisible` | Not visible | `IsNotVisible` | none |
| `ElementEnabled` | Enabled | `IsEnabled` | none |
| `ElementDisabled` | Disabled | `IsDisabled` | none |
| `ElementSelected` | Selected | `IsSelected` | none |
| `ElementNotSelected` | Not selected | `IsNotSelected` | none |

A state source reads `true` when its condition holds, so the current value of `Disabled` on a disabled button is
`true`.

### Runtime options and routes

The options contract is the one in [Runtime options](#runtime-options).

| Channel | Call |
| --- | --- |
| Hub method | `SetRecorderOptions(options)` on `/hub/v4/g4/peek` returns the options in effect. |
| REST | `GET` and `PUT` `/api/v4/g4/recorders/chromium/recorder/options`. |
| REST | `GET /api/v4/g4/recorders/chromium/recorder/assertions` returns the vocabulary in effect. |
| REST | `GET /api/v4/g4/recorders/chromium/recorder/waits` returns the wait settings in effect. |

The override is dropped when the last client disconnects. The recorder extension does not count as a client.

### How G4 replays a Chromium step

The G4 Hub builds the rule as in [How G4 replays it](#how-g4-replays-it) and then adds what every Chromium element
rule carries.

1. A step inside a shadow root targets its shadow path, with `locator` set to `CssSelector`.
2. `capabilities` holds the element name, the DOM context and the ranked locator candidates.

### Try it

The recorder host serves a lab page at `/recorder-assert-lab.html` with a text that changes, fields, states, shadow
roots, a frame and a modal dialog. The page has a strict content security policy.

### Chromium limits

1. The builder of an element in a small frame is clipped to that frame. The builder scrolls, and the title bar moves
   it inside the frame.
2. A page that keeps the keyboard focus inside its own popup can take the focus back from the builder.
3. In a replay test, a `Not exists` wait returned about 15 seconds after the element left the page, the default
   element search timeout of a flow.
4. Known limits 1 to 3 below apply to the Chromium recorder as well.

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
