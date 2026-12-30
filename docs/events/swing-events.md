# Swing Recorder Events

[⬅ Back to the docs index](../README.md)

This page is the event catalog of the Swing recorder. An agent inside the Java application names each step, and the host broadcasts it as `ReceiveRecordingEvent` in the [shared contract](contract.md).

## How events are made

The agent listens to the mouse, the keyboard and the windows of the application, and describes the control before the application reacts. It decides which steps belong together: a menu choice is one step, not three clicks. The application never waits for the recorder.

One recording covers one Java process with all of its windows.

## Captured events

Every event is named after the G4 plugin that repeats it.

| `event` | Trigger | `type` | `value` |
| --- | --- | --- | --- |
| `InvokeClick` | a click on a control, a cell, a node, an entry or a tab | Mouse | `{}` |
| `InvokeDoubleClick` | a double click | Mouse | `{}` |
| `InvokeContextClick` | a right click that opens no Swing menu | Mouse | `{}` |
| `SelectSwingMenu` | a choice in a menu bar or a context menu, also with its shortcut | Mouse | `{ "path", "isContextMenu" }` |
| `SendKeys` | the text of one field, sent once when you leave the field | Keyboard | `{ "text", "clear" }`, or `{ "text": "***", "clear": true, "isRedacted": true }` for a password |
| `SendKeys` | a key together with Control, Alt, Shift or Meta | Keyboard | `{ "text", "modifiers" }` |
| `SendKeyboardKey` | Enter, Escape and the function keys | Keyboard | `{ "key" }` |
| `SetSwingCell` | an edited table cell | Form | `{ "column", "where", "value" }`, or `row` instead of `where`. In a cell with a password field, `value` is `***` and `isRedacted` is `true` |
| `SetSwingProperty` | a slider, a spinner or a divider | Form | `{ "name", "value" }` |
| `SelectSwingFiles` | the files chosen in a Swing file chooser | Form | `{ "paths" }` |
| `InvokeSwingMethod` | opening or closing a tree folder, and closing a window | Form | `{ "method", "arguments" }` |

How the agent decides when an event is finished:

- **Text.** One field is one event, with the text at the end. Looking at another window in between does not split it. `clear` tells whether the field held a text before.
- **Clicks.** A click waits for the double-click time of the system, so a double click is one event.
- **Flush and stop.** Both send what still waits, such as the text of a field you have not left. After a flush, going on in the same field sends its whole text again with `clear`.

## Chains and nodes

Chains run from the window to the trigger, like UIA and SAP: the last node is the trigger and the first one is `chain.topWindow`.

| Contract field | Source in Swing |
| --- | --- |
| `chain.locator` | An XPath for the Swing Driver Server. See [Locators](#locators). |
| `chain.point` | The center of the trigger, in the screen units of Java. |
| `chain.trigger` | The name of the event. |
| `automationId` | The name the developer gave the control. |
| `className` | The Java class, such as `javax.swing.JTextField`. |
| `controlType` | The Swing type, such as `JTextField`, `Cell` or `Node`. |
| `frameworkId` | `Swing`. |
| `name` | The text of the control, else its label, else its tooltip, else its developer name. What you typed into a field is never the name. |
| `processId` | The Java process. |
| `properties` | `id`, `name`, `label`, `text`, `tooltip`, `enabled`, `editable`, `selected`, `index` and `column`, as far as the control has them. The trigger also has `locators`, all locators the agent found. The text of a field is left out. |

`controlTypeId`, `patterns` and `runtimeId` have no Swing equivalent and stay empty.

## Locators

The agent tests every locator while you work, and only sends the ones that match exactly one control. The best one is `chain.locator`:

1. The name from the developer: `//JTextField[@name='user']`.
2. The text or the label: `//JButton[@text='Save']`.
3. The tooltip.
4. One of the above inside a parent that has a name.
5. The position, which always exists.

Cells, nodes and entries are named by their texts, so a flow finds them after sorting. In a table or list with more than 1,000 entries they are named by position, and only visible entries are found.

## Limits

- Drag and drop, the mouse wheel and scroll bars are not recorded.
- A dialog of the operating system, such as a Windows file dialog, is not part of Java. Record that part with the UIA recorder.
- A JavaFX panel inside a Swing window is one closed control.
- A second Java process, such as the program behind a launcher, needs its own recording.

## Next

- [Module 8: The Swing recorder](../install-and-operate/08-swing-recorder.md)
- [Recording event contract](contract.md)
