using G4.Recorders.Common.Domain.Models;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Represents the input side of the recorder contract: click, drag, scroll, press keys, and type text on the
    /// recorder's target surface.
    /// </summary>
    /// <remarks>
    /// The recorder performs the input itself, so a client needs neither a driver nor the Hub to act on the
    /// surface it observes. The input is real, so the recorder's own capture records it. Actions run one at a
    /// time and each returns after the recorder handled the events it caused. Coordinates are the target-surface
    /// values the screenshot-point conversion returns.
    /// </remarks>
    public interface IRecorderInputRepository
    {
        #region *** Properties   ***
        /// <summary>
        /// Gets a value indicating whether the input tools are served.
        /// </summary>
        /// <remarks>
        /// <c>true</c> unless the recorder's settings switch the input tools off. Every action fails with
        /// <see cref="InvalidOperationException"/> while this is <c>false</c>.
        /// </remarks>
        bool Enabled { get; }
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Clicks one pointer button at a point.
        /// </summary>
        /// <param name="click">The point, the button, and the number of presses.</param>
        /// <param name="cancellationToken">Stops the wait for the recorder's capture; the click itself completes.</param>
        /// <returns>The outcome, with the point the pointer settled at.</returns>
        /// <exception cref="ArgumentException">Thrown when the button or the count is not valid.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the input tools are switched off.</exception>
        Task<RecorderInputResultModel> InvokePointerClickAsync(RecorderPointerClickModel click, CancellationToken cancellationToken);

        /// <summary>
        /// Drags with the primary button from one point to another.
        /// </summary>
        /// <param name="from">The point where the button is pressed.</param>
        /// <param name="to">The point where the button is released.</param>
        /// <param name="cancellationToken">Stops the wait for the recorder's capture; the drag itself completes.</param>
        /// <returns>The outcome, with the point the pointer settled at.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the input tools are switched off.</exception>
        Task<RecorderInputResultModel> InvokePointerDragAsync(RecorderPointModel from, RecorderPointModel to, CancellationToken cancellationToken);

        /// <summary>
        /// Turns the wheel at a point.
        /// </summary>
        /// <param name="point">The point to scroll at.</param>
        /// <param name="notches">The wheel notches: positive scrolls up, negative scrolls down.</param>
        /// <param name="cancellationToken">Stops the wait for the recorder's capture; the scroll itself completes.</param>
        /// <returns>The outcome, with the point the pointer settled at.</returns>
        /// <exception cref="ArgumentException">Thrown when the notch count is zero.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the input tools are switched off.</exception>
        Task<RecorderInputResultModel> InvokePointerScrollAsync(RecorderPointModel point, int notches, CancellationToken cancellationToken);

        /// <summary>
        /// Presses one keyboard chord.
        /// </summary>
        /// <param name="keys">The key names of the chord, in press order.</param>
        /// <param name="cancellationToken">Stops the wait for the recorder's capture; the chord itself completes.</param>
        /// <returns>The outcome.</returns>
        /// <exception cref="ArgumentException">Thrown when the chord is empty or names an unknown key.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the input tools are switched off.</exception>
        Task<RecorderInputResultModel> SendKeyboardKeysAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken);

        /// <summary>
        /// Types text as key presses on the active keyboard layout.
        /// </summary>
        /// <param name="text">The text to type.</param>
        /// <param name="cancellationToken">Stops the wait for the recorder's capture; the typing itself completes.</param>
        /// <returns>The outcome.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when the text is empty or holds a character the active layout cannot type; nothing is typed.
        /// </exception>
        /// <exception cref="InvalidOperationException">Thrown when the input tools are switched off.</exception>
        Task<RecorderInputResultModel> SendKeyboardTextAsync(string text, CancellationToken cancellationToken);
        #endregion
    }
}
