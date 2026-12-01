using G4.Recorders.Common.Domain.Models;

using System;
using System.Collections.Generic;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Represents the platform-owned step that injects pointer and keyboard input into the recorder's target surface.
    /// </summary>
    /// <remarks>
    /// Injecting input is platform work, so each platform supplies its own device and the shared recorder contract
    /// stays free of any one operating system. A device only injects: it validates its arguments, performs the
    /// action, and returns. Serializing actions, honoring the off switch, and waiting for the recorder's capture
    /// belong to <see cref="IRecorderInputRepository"/>.
    /// </remarks>
    public interface IRecorderInputDevice
    {
        #region *** Methods      ***
        /// <summary>
        /// Clicks one pointer button at a point.
        /// </summary>
        /// <param name="point">The point to click, in target-surface coordinates.</param>
        /// <param name="button">The button, one of the <see cref="RecorderPointerButtons"/> values.</param>
        /// <param name="count">The number of presses: 1 for a click, 2 for a double click.</param>
        /// <returns>Where the pointer settled.</returns>
        /// <exception cref="ArgumentException">Thrown when the button is unknown or the count is not 1 or 2.</exception>
        RecorderPointModel InvokeClick(RecorderPointModel point, string button, int count);

        /// <summary>
        /// Drags with the primary button from one point to another.
        /// </summary>
        /// <param name="from">The point where the button is pressed, in target-surface coordinates.</param>
        /// <param name="to">The point where the button is released, in target-surface coordinates.</param>
        /// <returns>Where the pointer settled.</returns>
        RecorderPointModel InvokeDrag(RecorderPointModel from, RecorderPointModel to);

        /// <summary>
        /// Turns the wheel at a point.
        /// </summary>
        /// <param name="point">The point to scroll at, in target-surface coordinates.</param>
        /// <param name="notches">The wheel notches: positive scrolls up, negative scrolls down.</param>
        /// <returns>Where the pointer settled.</returns>
        /// <exception cref="ArgumentException">Thrown when the notch count is zero.</exception>
        RecorderPointModel InvokeScroll(RecorderPointModel point, int notches);

        /// <summary>
        /// Presses one keyboard chord: every key down in order, then every key up in reverse.
        /// </summary>
        /// <param name="keys">The key names of the chord, for example <c>Ctrl</c> then <c>A</c>.</param>
        /// <exception cref="ArgumentException">Thrown when the chord is empty or names an unknown key.</exception>
        void SendKeys(IReadOnlyList<string> keys);

        /// <summary>
        /// Types text as key presses on the active keyboard layout.
        /// </summary>
        /// <remarks>
        /// Nothing is typed when any character has no key on the active layout, so a text is typed completely
        /// or not at all.
        /// </remarks>
        /// <param name="text">The text to type.</param>
        /// <exception cref="ArgumentException">
        /// Thrown when the text is empty or holds a character the active layout cannot type.
        /// </exception>
        void SendText(string text);
        #endregion
    }
}
