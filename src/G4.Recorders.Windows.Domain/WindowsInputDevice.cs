using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace G4.Recorders.Windows.Domain
{
    /// <summary>
    /// Injects pointer and keyboard input into a Windows desktop for the recorder's input tools.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The input goes through the operating system's own input stream, so applications and the recorder's capture
    /// hooks see it as they see a user's input. Coordinates are physical desktop pixels, the space the recorder's
    /// screenshots and pointer tools use. Keys are sent as real key presses with their scan codes, never as
    /// unicode packets, because the recorder resolves a key from its virtual key and scan code.
    /// </para>
    /// <para>
    /// Stateless. Each action paces its presses with short pauses and always releases what it pressed, also when a
    /// later step of the action fails. Windows delivers injected input only to windows of equal or lower
    /// integrity, so input reaches elevated windows only when the recorder itself runs elevated.
    /// </para>
    /// </remarks>
    public sealed class WindowsInputDevice : IRecorderInputDevice
    {
        #region *** Constants    ***
        // Marks an INPUT record as mouse input.
        private const uint InputMouse = 0;

        // Marks an INPUT record as keyboard input.
        private const uint InputKeyboard = 1;

        // Flags a key event as a key release.
        private const uint KeyUp = 0x0002;

        // Flags a key event as an extended key, such as an arrow key.
        private const uint KeyExtended = 0x0001;

        // Flags a mouse event as a move.
        private const uint MouseMove = 0x0001;

        // Flags a mouse move as absolute, in normalized coordinates.
        private const uint MouseAbsolute = 0x8000;

        // Maps normalized absolute coordinates to the whole virtual desktop instead of the primary monitor.
        private const uint MouseVirtualDesktop = 0x4000;

        // Flags a mouse event as a wheel turn; the notch amount travels in the mouse data.
        private const uint MouseWheel = 0x0800;

        // Specifies the wheel amount of one notch.
        private const int WheelDelta = 120;

        // Selects the virtual-key to scan-code translation that also returns extended scan codes.
        private const uint MapVirtualKeyToScanCode = 4;

        // Marks a character the layout types with the Shift key held.
        private const int ShiftState = 1;

        // Marks a character the layout types with the Ctrl key held.
        private const int ControlState = 2;

        // Marks a character the layout types with the Alt key held.
        private const int AltState = 4;

        // Names the system metric that holds the left edge of the virtual desktop.
        private const int MetricVirtualLeft = 76;

        // Names the system metric that holds the top edge of the virtual desktop.
        private const int MetricVirtualTop = 77;

        // Names the system metric that holds the width of the virtual desktop.
        private const int MetricVirtualWidth = 78;

        // Names the system metric that holds the height of the virtual desktop.
        private const int MetricVirtualHeight = 79;

        // Lets the pointer settle after a move, so hover state exists before the button goes down.
        private const int SettleMilliseconds = 80;

        // Holds a button or key down long enough for an application to register the press.
        private const int PressMilliseconds = 40;

        // Separates the two clicks of a double click; well inside the system double-click time.
        private const int DoubleClickGapMilliseconds = 70;

        // Separates the pointer steps of a drag, so the application sees a movement and not a jump.
        private const int DragStepMilliseconds = 15;

        // Splits a drag into this many pointer steps.
        private const int DragSteps = 12;

        // Maps each button name to its press and release flags.
        private static readonly Dictionary<string, (uint Down, uint Up)> Buttons = new(StringComparer.Ordinal)
        {
            [RecorderPointerButtons.Left] = (Down: 0x0002, Up: 0x0004),
            [RecorderPointerButtons.Middle] = (Down: 0x0020, Up: 0x0040),
            [RecorderPointerButtons.Right] = (Down: 0x0008, Up: 0x0010)
        };
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public RecorderPointModel InvokeClick(RecorderPointModel point, string button, int count)
        {
            // Validate everything before the pointer moves, so a bad call changes nothing on screen.
            AssertArguments(point, button, count);

            // Settle the pointer first, so the control under it is hovered before the press.
            SetPointer(x: point.XPos, y: point.YPos);
            var (down, up) = Buttons[button];

            // Press and release once per click; a double click is two clicks inside the double-click time.
            for (var index = 0; index < count; index++)
            {
                if (index > 0)
                {
                    Thread.Sleep(millisecondsTimeout: DoubleClickGapMilliseconds);
                }

                SendMouse(flags: down, data: 0);
                Thread.Sleep(millisecondsTimeout: PressMilliseconds);
                SendMouse(flags: up, data: 0);
            }

            return GetPointer(fallback: point);

            // Rejects a missing point, an unknown button, and a press count other than one or two. Reads its
            // arguments only and reports each problem against the argument that carries it.
            static void AssertArguments(RecorderPointModel point, string button, int count)
            {
                // Require the point before reading its coordinates.
                ArgumentNullException.ThrowIfNull(argument: point);

                // Accept only the buttons this device can press.
                if (button == null || !Buttons.ContainsKey(button))
                {
                    var message = $"Button '{button}' is not valid. Use left, right, or middle.";
                    throw new ArgumentException(message, nameof(button));
                }

                // Accept a single or a double click; more presses are separate calls.
                if (count is < 1 or > 2)
                {
                    var message = $"Count {count} is not valid. Use 1 for a click or 2 for a double click.";
                    throw new ArgumentException(message, nameof(count));
                }
            }
        }

        /// <inheritdoc />
        public RecorderPointModel InvokeDrag(RecorderPointModel from, RecorderPointModel to)
        {
            // Require both ends before the button goes down.
            ArgumentNullException.ThrowIfNull(argument: from);
            ArgumentNullException.ThrowIfNull(argument: to);

            // Press at the start point after the pointer settled there.
            SetPointer(x: from.XPos, y: from.YPos);
            var (down, up) = Buttons[RecorderPointerButtons.Left];
            SendMouse(flags: down, data: 0);

            try
            {
                // Hold briefly, then move in steps so the application recognizes a drag rather than a jump.
                Thread.Sleep(millisecondsTimeout: PressMilliseconds * 3);
                for (var step = 1; step <= DragSteps; step++)
                {
                    var x = from.XPos + ((to.XPos - from.XPos) * step / DragSteps);
                    var y = from.YPos + ((to.YPos - from.YPos) * step / DragSteps);

                    SendPointerMove(x, y);
                    Thread.Sleep(millisecondsTimeout: DragStepMilliseconds);
                }

                // Land exactly on the end point and let the drop target react before the release.
                SetPointer(x: to.XPos, y: to.YPos);
            }
            finally
            {
                // Release the button whatever happened, so a failed drag never leaves it held down.
                SendMouse(flags: up, data: 0);
            }

            return GetPointer(fallback: to);
        }

        /// <inheritdoc />
        public RecorderPointModel InvokeScroll(RecorderPointModel point, int notches)
        {
            // Require the point, and reject a scroll that moves nothing.
            ArgumentNullException.ThrowIfNull(argument: point);
            if (notches == 0)
            {
                var message = "Notches must not be zero. Use a positive value to scroll up and a negative value to scroll down.";
                throw new ArgumentException(message, nameof(notches));
            }

            // Scroll the window under the pointer, one notch per event as a real wheel does.
            SetPointer(x: point.XPos, y: point.YPos);
            var direction = Math.Sign(notches) * WheelDelta;
            for (var index = 0; index < Math.Abs(notches); index++)
            {
                SendMouse(flags: MouseWheel, data: direction);
                Thread.Sleep(millisecondsTimeout: PressMilliseconds);
            }

            return GetPointer(fallback: point);
        }

        /// <inheritdoc />
        public void SendKeys(IReadOnlyList<string> keys)
        {
            // Resolve the whole chord before pressing anything, so an unknown key presses nothing.
            if (keys == null || keys.Count == 0)
            {
                throw new ArgumentException("Keys must name at least one key.", nameof(keys));
            }

            var layout = GetForegroundLayout();
            var chord = keys.Select(name => ResolveKey(name, layout)).ToArray();

            SendChord(chord, layout);
        }

        /// <inheritdoc />
        public void SendText(string text)
        {
            // Reject an empty text; typing nothing is a caller mistake, not a success.
            if (string.IsNullOrEmpty(text))
            {
                throw new ArgumentException("Text must not be empty.", nameof(text));
            }

            // Plan every character before typing, so a text is typed completely or not at all.
            var layout = GetForegroundLayout();
            var chords = new List<WindowsKey[]>();
            var unsupported = new List<char>();

            for (var index = 0; index < text.Length; index++)
            {
                // Read a Windows line break as one Enter.
                var character = text[index];
                var isLineBreakPair = character == '\r' && index + 1 < text.Length && text[index + 1] == '\n';
                if (isLineBreakPair)
                {
                    continue;
                }

                if (TryResolveCharacter(character, layout, out var chord))
                {
                    chords.Add(chord);
                }
                else
                {
                    unsupported.Add(character);
                }
            }

            // Name every character the layout cannot type, so the caller can change the text or the layout.
            if (unsupported.Count > 0)
            {
                var characters = string.Join(", ", unsupported.Distinct().Select(character => $"'{character}' (U+{(int)character:X4})"));
                var message = $"The active keyboard layout cannot type: {characters}. Nothing was typed.";
                throw new ArgumentException(message, nameof(text));
            }

            // Type one character at a time, as a chord of its modifiers and its key.
            foreach (var chord in chords)
            {
                SendChord(chord, layout);
            }
        }

        // Reads the keyboard layout of the window that currently receives input, which is the layout that
        // decides what a key press types there.
        private static IntPtr GetForegroundLayout()
        {
            var threadId = GetWindowThreadProcessId(windowHandle: GetForegroundWindow(), processId: out _);

            return GetKeyboardLayout(threadId);
        }

        // Reads where the pointer is; falls back to the requested point when the read fails.
        private static RecorderPointModel GetPointer(RecorderPointModel fallback)
        {
            return GetPhysicalCursorPos(out var point)
                ? new RecorderPointModel { XPos = point.X, YPos = point.Y }
                : new RecorderPointModel { XPos = fallback.XPos, YPos = fallback.YPos };
        }

        // Resolves one key name of a chord: a layout-independent key from the map, or a single punctuation
        // character through the layout. Throws ArgumentException for a name that is neither.
        private static WindowsKey ResolveKey(string name, IntPtr layout)
        {
            // Prefer the shared vocabulary: named keys, letters, and digits.
            if (WindowsKeyboardMap.TryResolveKey(name, out var key))
            {
                return key;
            }

            // Ask the layout for a single character; its own modifiers are ignored, because a chord lists them.
            var scan = name?.Length == 1
                ? VkKeyScanEx(character: name[0], layout)
                : (short)-1;
            if (scan != -1)
            {
                return new WindowsKey(VirtualKey: (ushort)(scan & 0xFF), Extended: false);
            }

            var message = $"Key '{name}' is not valid. Use a key name such as Ctrl, Shift, Alt, Enter, Tab, F5, or a single character.";
            throw new ArgumentException(message, nameof(name));
        }

        // Presses every key of a chord in order and releases them in reverse. The releases run even when a press
        // fails, so no key is left held down.
        private static void SendChord(WindowsKey[] chord, IntPtr layout)
        {
            var pressed = 0;
            try
            {
                foreach (var key in chord)
                {
                    SendKey(key, layout, isRelease: false);
                    pressed++;
                }

                Thread.Sleep(millisecondsTimeout: PressMilliseconds);
            }
            finally
            {
                for (var index = pressed - 1; index >= 0; index--)
                {
                    SendKey(key: chord[index], layout, isRelease: true);
                }
            }
        }

        // Hands one input record to Windows. Windows reports how many records it accepted; zero means the input
        // was blocked, for example by another process that holds the input stream, and the action cannot go on.
        private static void Send(Input input)
        {
            var accepted = SendInput(count: 1, inputs: [input], size: Marshal.SizeOf<Input>());
            if (accepted == 0)
            {
                var message = $"Windows did not accept the input (error {Marshal.GetLastWin32Error()}). The input may be blocked.";
                throw new InvalidOperationException(message);
            }
        }

        // Sends one key press or release with the scan code the layout assigns to the virtual key.
        private static void SendKey(WindowsKey key, IntPtr layout, bool isRelease)
        {
            var flags = (key.Extended ? KeyExtended : 0) | (isRelease ? KeyUp : 0);
            var input = new Input
            {
                Type = InputKeyboard,
                Data = new InputData
                {
                    Keyboard = new KeyboardInput
                    {
                        Flags = flags,
                        ScanCode = (ushort)MapVirtualKeyEx(code: key.VirtualKey, mapType: MapVirtualKeyToScanCode, layout),
                        VirtualKey = key.VirtualKey
                    }
                }
            };

            Send(input);
        }

        // Sends one mouse event at the current pointer position.
        private static void SendMouse(uint flags, int data)
        {
            var input = new Input
            {
                Type = InputMouse,
                Data = new InputData
                {
                    Mouse = new MouseInput { Flags = flags, MouseData = data }
                }
            };

            Send(input);
        }

        // Moves the pointer through the input stream, so applications and hooks see a movement. Windows takes
        // an absolute move in coordinates normalized over the virtual desktop.
        private static void SendPointerMove(int x, int y)
        {
            // Read the virtual desktop bounds the normalization is relative to.
            var left = GetSystemMetrics(MetricVirtualLeft);
            var top = GetSystemMetrics(MetricVirtualTop);
            var width = Math.Max(2, GetSystemMetrics(MetricVirtualWidth));
            var height = Math.Max(2, GetSystemMetrics(MetricVirtualHeight));

            var input = new Input
            {
                Type = InputMouse,
                Data = new InputData
                {
                    Mouse = new MouseInput
                    {
                        Flags = MouseMove | MouseAbsolute | MouseVirtualDesktop,
                        X = (int)Math.Round((x - left) * 65535.0 / (width - 1)),
                        Y = (int)Math.Round((y - top) * 65535.0 / (height - 1))
                    }
                }
            };

            Send(input);
        }

        // Places the pointer exactly, announces the move through the input stream, and lets it settle.
        private static void SetPointer(int x, int y)
        {
            SendPointerMove(x, y);
            WindowsDesktop.SetCursorPosition(x, y);
            Thread.Sleep(millisecondsTimeout: SettleMilliseconds);
        }

        // Plans the key presses that type one character on the given layout: its modifiers, then its key.
        // Returns false when the layout has no key for the character. A line feed and a carriage return type
        // Enter, and a tab types Tab.
        private static bool TryResolveCharacter(char character, IntPtr layout, out WindowsKey[] chord)
        {
            // Map the control characters a text can carry to their keys.
            chord = null;
            var controlKey = character switch
            {
                '\n' or '\r' => "Enter",
                '\t' => "Tab",
                _ => null
            };

            if (controlKey != null)
            {
                WindowsKeyboardMap.TryResolveKey(controlKey, out var key);
                chord = [key];

                return true;
            }

            // Ask the layout which key and modifiers type the character.
            var scan = VkKeyScanEx(character, layout);
            if (scan == -1)
            {
                return false;
            }

            // Hold the modifiers the layout needs, then press the key.
            var state = (scan >> 8) & 0xFF;
            var keys = new List<WindowsKey>();
            if ((state & ShiftState) != 0)
            {
                keys.Add(new WindowsKey(VirtualKey: 0xA0, Extended: false));
            }

            if ((state & ControlState) != 0)
            {
                keys.Add(new WindowsKey(VirtualKey: 0xA2, Extended: false));
            }

            if ((state & AltState) != 0)
            {
                keys.Add(new WindowsKey(VirtualKey: 0xA5, Extended: true));
            }

            keys.Add(new WindowsKey(VirtualKey: (ushort)(scan & 0xFF), Extended: false));
            chord = [.. keys];

            return true;
        }

        // Imports the Windows foreground-window query used to find the layout that decides typed characters.
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        // Imports the Windows keyboard-layout query for a thread.
        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint threadId);

        // Imports the Windows physical-cursor query used to report where the pointer settled.
        [DllImport("user32.dll")]
        private static extern bool GetPhysicalCursorPos(out NativePoint point);

        // Imports the Windows system-metrics query used for the virtual desktop bounds.
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        // Imports the Windows query that maps a window to the thread that owns it.
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr windowHandle, out uint processId);

        // Imports the Windows translation from a virtual key to the scan code a layout assigns to it.
        [DllImport("user32.dll")]
        private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);

        // Imports the Windows input-injection API every action of this device goes through.
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, Input[] inputs, int size);

        // Imports the Windows translation from a character to the key and modifiers a layout types it with.
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern short VkKeyScanEx(char character, IntPtr layout);
        #endregion

        #region *** Nested Types ***
        // Mirrors the Win32 INPUT record: a type tag followed by a union of mouse and keyboard data.
        [StructLayout(LayoutKind.Sequential)]
        private struct Input
        {
            // Selects which member of the union is valid: mouse or keyboard.
            internal uint Type;

            // Holds the mouse or keyboard data of the record.
            internal InputData Data;
        }

        // Mirrors the union inside the Win32 INPUT record; both members share the same memory.
        [StructLayout(LayoutKind.Explicit)]
        private struct InputData
        {
            // Holds the data of a mouse event.
            [FieldOffset(0)]
            internal MouseInput Mouse;

            // Holds the data of a keyboard event.
            [FieldOffset(0)]
            internal KeyboardInput Keyboard;
        }

        // Mirrors the Win32 KEYBDINPUT record.
        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput
        {
            // Carries the virtual-key code of the key.
            internal ushort VirtualKey;

            // Carries the hardware scan code of the key.
            internal ushort ScanCode;

            // Carries the key flags: release and extended key.
            internal uint Flags;

            // Carries the event time; zero lets Windows stamp it.
            internal uint Time;

            // Carries application-defined data; unused.
            internal IntPtr ExtraInfo;
        }

        // Mirrors the Win32 MOUSEINPUT record.
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            // Carries the horizontal position of an absolute move, normalized over the virtual desktop.
            internal int X;

            // Carries the vertical position of an absolute move, normalized over the virtual desktop.
            internal int Y;

            // Carries the wheel amount of a wheel event.
            internal int MouseData;

            // Carries the mouse flags: move, button, wheel.
            internal uint Flags;

            // Carries the event time; zero lets Windows stamp it.
            internal uint Time;

            // Carries application-defined data; unused.
            internal IntPtr ExtraInfo;
        }

        // Mirrors the Win32 POINT record returned by the cursor query.
        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            // Carries the physical horizontal desktop coordinate.
            internal int X;

            // Carries the physical vertical desktop coordinate.
            internal int Y;
        }
        #endregion
    }
}
