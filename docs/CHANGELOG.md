# Changelog

All notable user-visible changes to the G4 recorders are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## 2026.12.30.3

### Fixed

- The recorders start on Windows when their output goes to a file or a pipe instead of a console window. They stopped
  with `The handle is invalid` before.
- Error answers of the UIA, Chromium, SAP and Android recorders are valid JSON. They ended with an extra nameless
  object before, so a client could not read the reason.

## 2026.12.30.2

### Added

- The Swing recorder (`G4.Recorders.Swing`, port 9959) records Java Swing applications on Windows, Linux and macOS. It
  attaches to a running application or starts one, records all windows of that process, and names every step after the
  G4 plugin that repeats it. See [Module 8](install-and-operate/08-swing-recorder.md) and
  [Swing events](events/swing-events.md).

## 2026.12.29.1

### Changed

- Path Finder uses the `G4.Xpath.Uia` package, the new name of `Uia.Xpath`. Locators return the same results.

## 2026.12.24.24

### Added

- Path Finder tests a locator with either XPath engine of the UIA Driver Server. A **Test with** list selects
  `Legacy`, the default, or `Xpath3`, which reads full XPath 3.1 through the
  [Uia.Xpath](https://github.com/g4-api/uia-xpath) library. See [Test a locator](../README.md#test-a-locator).
- On a failed test, the **Error** status of Path Finder shows the cause as a tooltip.
- The Path Finder release includes the SaxonCS-HE license and a third-party notice in the `licenses` folder.

### Deprecated

- The `Legacy` engine of Path Finder, together with the engine of the same name in the UIA Driver Server. It stays
  the default in this release.

## 2026.12.16.23

### Added

- The Chromium recorder draws the target frame and offers the `Assert` and `Wait` chip and builder of the UIA
  recorder, inside the page. An added step is broadcast as an `Assertion` or `Wait` event with the chain of a
  Chromium element event. See [Recorded assertions and waits](events/assertions.md#chromium-recorder).
- The Chromium recorder reads its own `assertions.json`, with twelve conditions that passed a replay on ChromeDriver:
  the six of the UIA recorder and the visible, enabled and selected states with their opposites.
- The Chromium recorder serves the `SetRecorderOptions` hub method and the `options`, `assertions` and `waits` routes
  under `/api/v4/g4/recorders/chromium/recorder`.
- The Chromium recorder serves a lab page for the overlay at `/recorder-assert-lab.html`.

### Changed

- The chip and the builder of the UIA and Chromium recorders have a new look. The chip names the element and its
  parts read `Assert` and `Wait` with an icon each, without the plus sign. The builder switches between the two modes
  in its title bar, puts the condition and the operator on one row, and has no `Cancel` button: Esc and the close box
  close it. See [Recorded assertions and waits](events/assertions.md#look).
- A live check line replaces the current value box of the builder. It reads `Passes now` or `Fails now` for an
  assertion and `Met now` or `Not met yet` for a wait, with the current value beside it. See [Live check](events/assertions.md#live-check).
- The overlay settings reader and provider moved from the UIA recorder to the shared recorder project. The UIA
  recorder behaves as before.

## 2026.12.03.22

### Changed

- The recorders use the engine packages `G4.Converters` and `G4.Extensions` 2026.12.3.114.

## 2026.12.02.21

### Changed

- The UIA recorder's chip and builder use white text, and electric blue only as the hover and focus accent and the
  filled `Add` button; borders at rest are gray. Every input starts its text at the same inset, and the lists and the
  timeout field share the same caret icons.
- Selected text in the builder inputs is white on dim electric blue instead of the Windows highlight colors, which
  clashed with the dark theme. High Contrast keeps the system colors.
- The builder is a borderless window with square corners and its own title bar, whose close button keeps the same
  distance from the top, the bottom and the right edge. Drag the title bar to move the window.
- The chip parts look and behave like the builder buttons: regular text, a closed border that takes the frame color
  under the pointer, and a click only when the press and the release fall on the same part. See
  [Recorded assertions and waits](events/assertions.md#look).
- The builder shows the current value in a read-only, monospace box four lines high that never wraps lines. A long or
  multi-line value scrolls instead of growing the window, with a scrollbar only in the direction it overflows.

## 2026.12.02.20

### Changed

- The README states that only the Chromium recorder runs inside the Docker sandbox.
- The UIA recorder's chip and builder use the G4 dark theme: dark inputs and buttons with blue borders, a filled `Add`
  button, a dark title bar, and a chip part that fills blue under the pointer. Windows High Contrast keeps its own
  colors. See [Recorded assertions and waits](events/assertions.md#look).
- The default frame and chip color is `#00B4FF`, the G4 electric blue. It was `#FF6A00`.

## 2026.12.01.19

### Added

- Every recorder serves one shared recorder contract over REST and MCP. The UIA and SAP recorders serve all of it.
  The Chromium and Android recorders gain the contract routes and an MCP endpoint at
  `/api/v4/g4/recorders/chromium/mcp` and `/api/v4/g4/recorders/android/mcp`; they list every tool and answer "not
  implemented" (`501` over REST, a tool error over MCP) for the screen and input tools they have not solved yet. See
  [The shared recorder contract](recorder-contract.md).
- A recorder can run a recording on its own: `g4.StartRecording`, `g4.GetRecordingStatus` and `g4.StopRecording` over
  MCP, and `POST recorder/recordings`, `GET recorder/recordings/{id}` and `POST recorder/recordings/{id}/stop` over
  REST. Stop returns the raw events; one recording can be open at a time.
- A recorder performs input on its own, without a driver or the Hub: `g4.InvokePointerClick`,
  `g4.InvokePointerDrag`, `g4.InvokePointerScroll`, `g4.SendKeyboardKeys` and `g4.SendKeyboardText` over MCP, and
  `POST recorder/click`, `recorder/drag`, `recorder/scroll`, `recorder/keys` and `recorder/text` over REST. The input
  is real, so an open recording captures it. Each call returns after the recorder handled its events.
- `G4:Recorder:Input:Disabled` switches the input tools off. They are on by default.
- `GET recorder/capabilities` reports the recorder family, its target surface, its coordinate space, its tools and,
  in `notImplementedTools`, the listed tools it has not solved yet.
- The UIA and SAP recorders read the pointer position through one shared provider. The SAP recorder now reads the
  physical position, as the UIA recorder does, so both agree on a scaled display.
- `POST recorder/convert` converts a screenshot point over REST, as `g4.ConvertScreenshotPoint` does over MCP.
- A tool result can carry `isError` for an expected failure, such as an unknown recording id.
- The G4 Hub builds flows from the SAP recorder's `nativeSap` stream. See
  [Turning events into a flow](events/build-a-flow.md).
- The limits of SAP recording are documented: the controls and windows SAP GUI Scripting does not report, and what
  changes while a recording is open. See [SAP recording messages](events/sap-message.md#limits).
- A SAP recording is live when its start returns. The SAP recorder attached to SAP GUI up to one second after a
  client connected, so SAP actions performed right after the start were missing from the recording. `StartRecorder`
  and a new connection now wait for the recorder to attach, for at most three seconds.

- The UIA recorder draws a click-through frame around the element it targets while a client records. The target is
  the element under the pointer, the focused element, or whichever changed last (`Hover`, `Focused`, `Both`).
- The UIA recorder offers a `+ Assert` chip after the pointer rests on an element. The chip opens a builder that
  records an assertion, broadcast as an `Assertion` event with `condition`, `operator`, `expected`, `attribute` and
  `actual`. Password fields get no prefill and no `actual` value. See
  [Recorded assertions](events/assertions.md).
- `assertions.json` holds the assertion vocabulary and the overlay defaults. It ships with the conditions that pass a
  replay against the UIA driver: `ElementText`, `ElementTextLength`, `ElementAttribute`, `ElementExists`,
  `ElementNotExists` and `ElementCount`, with all eight operators.
- A client can override the target, the frame switch, the assertion switch and the wait through the
  `SetRecorderOptions` hub method or `GET`/`PUT recorder/options`. `GET recorder/assertions` returns the vocabulary.
- The chip has a second part, `+ Wait`, which opens the same builder in wait mode with a `Timeout (ms)` row. A wait
  is broadcast as a `Wait` event, named `WaitFlow` by default, with the assertion fields and `timeoutMilliseconds`.
  The timeout has no upper limit. See [Recorded assertions and waits](events/assertions.md).
- `assertions.json` has a `Waits` section (`Enabled`, `EventName`, `TimeoutMilliseconds`, default 10000) and the
  `ElementNotExists` condition, labeled `Not exists`, which a replay confirmed for `Assert` and `WaitFlow`. The runtime
  options take `waits.enabled` and `waits.timeoutMilliseconds`, a timeout of zero or less is rejected, and
  `GET recorder/waits` returns the wait settings.

### Changed

- The screenshot, pointer and focus code of the UIA and SAP recorders moved into one Windows project,
  `G4.Recorders.Windows.Domain`. `G4.Recorders.Common.Domain` holds the contract and has no Windows dependency.
- The tool definitions every recorder shares are embedded once in `G4.Recorders.Common.Domain`. Their descriptions
  say "target surface" where they said "virtual desktop". Tool names, arguments and results did not change.

## 2026.11.26.18

### Added

- The Chromium recorder records a middle click (`auxclick` with button 1) as `InvokeMiddleClick`, with its locators
  and DOM context, behind a new **Middle Click** event switch that is on by default. Other `auxclick` buttons are
  ignored: the right button is recorded through `contextmenu`.
- The release pipeline runs the Android, SAP and UIA domain tests and the Chromium locator lab on Windows before it
  creates a release, and stops on a failure. The Android app's Kotlin tests keep running in its build job.
- The Android recorder: a host on port 9958 (`G4.Recorders.Android`) and a recorder app (`G4.Recorders.Android.App`) whose accessibility service sends taps, long presses, field text, scrolls, keyboard closes, activity switches and the Back key (`UndoNavigation`) in the shared contract, with UiAutomator2 XPath locators and a view context snapshot. The host prepares and restores the device over adb, and release assets ship for Windows, Linux and macOS.
- The monitor app (`G4.Recorders.ClientApp`) can watch the Android hub (`Hubs:AndroidEnabled`, `--android`).
- Chromium element events carry a Base64 DOM context of the markup around the target on the trigger node (`domContext`, `domContextLength`), with settings in the extension options.
- Chromium element events carry ranked, verified locators on the trigger node (`locators`, `locatorStrength`, `locatorId`, `shadowPath`, `originalLocator`). The recorder keeps testing them while recording and corrects a delivered event through the `ReceiveLocatorAmendment` broadcast.
- The Chromium recorder host can test any locator against the live browser (`POST recorder/locator`).
- A Chromium target inside a shadow root carries a CSS shadow path (`host >>> inner`) as its first locator, with the `ShadowPath` strategy. Open and closed shadow roots are recorded, including typed text inside a closed root.
- A locator lab page (`recorder-locator-lab.html`) and its automated test (`src/G4.Recorders.Chromium.Extension.Tests`).
- The Chromium recorder records drag and drop as `InvokeDragAndDrop`, for HTML drags and pointer drags, with the drop element's chain in `value.target.chain`, the distance from the dragged element's center, a `dragAndDrop` switch and a `dragThresholdPixels` setting. A drag lab page (`recorder-drag-lab.html`) holds one case for each kind of drag.
- The UIA recorder adds `drag` to a `Left Up` that moved past the drag threshold: the press point, the drop element's chain, and both points measured from the element corners. A press over nothing UI Automation resolved keeps its drag, which replays between screen points.
- The SAP recorder host, runtime and release flow (40f3e8a).
- A screenshot point conversion tool, and an updated `GetScreenshot` (d865e0b).
- OS-level recorder primitives and screenshot support (0254573).
- An MCP JSON-RPC endpoint (d188199).
- An SSE endpoint on the MCP controller for real-time updates (c03e6fd).
- Structured output schemas and image blocks in MCP results (8792e11).
- UIA identity attributes can be set in the settings (fc6028d).

### Changed

- The recorders use `G4.Converters` and `G4.Extensions` 2026.11.25.113. They were at 2026.10.15.82.
- A push that changes only changelogs or workflow files no longer starts a release.
- The Android and recipe docs say that `InvokeLongClick` and `SwitchActivity` now replay, and describe how a recorded
  scroll replays.
- The Android and SAP event pages state that drag and drop is not recorded yet, with links to the feature requests [#34](https://github.com/g4-api/g4-recorders/issues/34) and [#35](https://github.com/g4-api/g4-recorders/issues/35).
- UIA drag and drop maps to `InvokeUser32DragAndDrop` in every mode, `coordinate` included, with element points where a locator exists and screen points otherwise ([#37](https://github.com/g4-api/g4-recorders/issues/37)).
- The `chain.locator` of a Chromium element event is the best user-facing XPath (label, role and name, placeholder, test hook) instead of the absolute path. The absolute path stays in the locator list as the last resort.
- A Chromium click on the inner node of a button, link or field is recorded against that control.
- Chromium paths address SVG elements through `local-name()`, and a target inside a shadow root is recorded as its host with a `shadowPath`.
- Keyboard targeting and queue flushing were refined (d63b631).
- Screenshot metadata and DPI handling were clarified (42deaa2).
- UIA property selection and its schema were simplified (4cdf137).
- UIA locator logic was improved (53d106e).
- The Peek tool was removed from the MCP UIA recorder tools (4a52772).
- The Peek methods were renamed to `GetElementChain` (3962268).
- The peek API is the same for the UIA and Chromium recorders (9e54daa).
- `PingController` returns a detailed JSON payload (5acf53a).
- Regular expressions have a 30 second timeout (0c51610).
