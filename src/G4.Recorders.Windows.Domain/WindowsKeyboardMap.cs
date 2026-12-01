using System;
using System.Collections.Generic;

namespace G4.Recorders.Windows.Domain
{
    /// <summary>
    /// Maps the key names of the recorder's input tools to Windows virtual keys.
    /// </summary>
    /// <remarks>
    /// Compute-only: the map reads no keyboard state and calls no operating-system API, so it can be tested
    /// anywhere. The names are the vocabulary the G4 UIA driver uses for its user32 keyboard actions, so a key
    /// named in a recorded flow and a key sent through the recorder mean the same thing. Letters and digits map
    /// to their layout-independent virtual keys, which keeps a chord such as <c>Ctrl</c> + <c>A</c> working on a
    /// layout that has no Latin letters. Punctuation depends on the layout and is resolved by the input device.
    /// </remarks>
    public static class WindowsKeyboardMap
    {
        #region *** Constants    ***
        // Maps every named key to its virtual key and whether Windows expects the extended-key flag for it.
        // The extended flag separates, for example, the arrow keys from the same keys on the numeric pad.
        private static readonly Dictionary<string, WindowsKey> NamedKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            [" "] = new WindowsKey(VirtualKey: 0x20, Extended: false),
            ["Alt"] = new WindowsKey(VirtualKey: 0xA4, Extended: false),
            ["Backspace"] = new WindowsKey(VirtualKey: 0x08, Extended: false),
            ["CapsLock"] = new WindowsKey(VirtualKey: 0x14, Extended: false),
            ["Center"] = new WindowsKey(VirtualKey: 0x0C, Extended: false),
            ["Ctrl"] = new WindowsKey(VirtualKey: 0xA2, Extended: false),
            ["Del"] = new WindowsKey(VirtualKey: 0x2E, Extended: true),
            ["Down"] = new WindowsKey(VirtualKey: 0x28, Extended: true),
            ["End"] = new WindowsKey(VirtualKey: 0x23, Extended: true),
            ["Enter"] = new WindowsKey(VirtualKey: 0x0D, Extended: false),
            ["Esc"] = new WindowsKey(VirtualKey: 0x1B, Extended: false),
            ["F1"] = new WindowsKey(VirtualKey: 0x70, Extended: false),
            ["F2"] = new WindowsKey(VirtualKey: 0x71, Extended: false),
            ["F3"] = new WindowsKey(VirtualKey: 0x72, Extended: false),
            ["F4"] = new WindowsKey(VirtualKey: 0x73, Extended: false),
            ["F5"] = new WindowsKey(VirtualKey: 0x74, Extended: false),
            ["F6"] = new WindowsKey(VirtualKey: 0x75, Extended: false),
            ["F7"] = new WindowsKey(VirtualKey: 0x76, Extended: false),
            ["F8"] = new WindowsKey(VirtualKey: 0x77, Extended: false),
            ["F9"] = new WindowsKey(VirtualKey: 0x78, Extended: false),
            ["F10"] = new WindowsKey(VirtualKey: 0x79, Extended: false),
            ["F11"] = new WindowsKey(VirtualKey: 0x7A, Extended: false),
            ["F12"] = new WindowsKey(VirtualKey: 0x7B, Extended: false),
            ["Home"] = new WindowsKey(VirtualKey: 0x24, Extended: true),
            ["Ins"] = new WindowsKey(VirtualKey: 0x2D, Extended: true),
            ["Left"] = new WindowsKey(VirtualKey: 0x25, Extended: true),
            ["LShift"] = new WindowsKey(VirtualKey: 0xA0, Extended: false),
            ["LWin"] = new WindowsKey(VirtualKey: 0x5B, Extended: true),
            ["Num"] = new WindowsKey(VirtualKey: 0x90, Extended: true),
            ["PgDn"] = new WindowsKey(VirtualKey: 0x22, Extended: true),
            ["PgUp"] = new WindowsKey(VirtualKey: 0x21, Extended: true),
            ["PrtSc"] = new WindowsKey(VirtualKey: 0x2C, Extended: true),
            ["Right"] = new WindowsKey(VirtualKey: 0x27, Extended: true),
            ["RShift"] = new WindowsKey(VirtualKey: 0xA1, Extended: false),
            ["RWin"] = new WindowsKey(VirtualKey: 0x5C, Extended: true),
            ["Scroll"] = new WindowsKey(VirtualKey: 0x91, Extended: false),
            ["Shift"] = new WindowsKey(VirtualKey: 0xA0, Extended: false),
            ["Spacebar"] = new WindowsKey(VirtualKey: 0x20, Extended: false),
            ["Tab"] = new WindowsKey(VirtualKey: 0x09, Extended: false),
            ["Up"] = new WindowsKey(VirtualKey: 0x26, Extended: true),
            ["Win"] = new WindowsKey(VirtualKey: 0x5B, Extended: true)
        };
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Resolves a key name that does not depend on the keyboard layout: a named key, a letter, or a digit.
        /// </summary>
        /// <param name="name">The key name, compared without regard to case, for example <c>Ctrl</c>, <c>F5</c>, or <c>a</c>.</param>
        /// <param name="key">The virtual key and its extended flag; the default value when the name is not resolved.</param>
        /// <returns>
        /// <c>true</c> when the name is a named key, a Latin letter, or a digit; <c>false</c> for anything else,
        /// including punctuation, which the layout decides.
        /// </returns>
        public static bool TryResolveKey(string name, out WindowsKey key)
        {
            // An absent name resolves to nothing.
            key = default;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            // Prefer the named keys; a single space is one of them.
            if (NamedKeys.TryGetValue(name, out key))
            {
                return true;
            }

            // Map a single Latin letter or digit to its own virtual key, which every layout shares.
            var character = name.Length == 1
                ? char.ToUpperInvariant(name[0])
                : '\0';
            var isAlphanumeric = character is (>= 'A' and <= 'Z') or (>= '0' and <= '9');
            if (isAlphanumeric)
            {
                key = new WindowsKey(VirtualKey: character, Extended: false);
            }

            return isAlphanumeric;
        }
        #endregion
    }

    /// <summary>
    /// Describes one key as Windows input injection needs it.
    /// </summary>
    /// <param name="VirtualKey">The Windows virtual-key code.</param>
    /// <param name="Extended">Whether the key press carries the extended-key flag.</param>
    public readonly record struct WindowsKey(ushort VirtualKey, bool Extended);
}
