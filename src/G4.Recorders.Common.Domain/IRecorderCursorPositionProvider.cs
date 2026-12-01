using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Reads the current pointer position on the recorder's target surface.
    /// </summary>
    /// <remarks>
    /// One contract for every recorder, so a recorder for another platform supplies its own reader and the code that
    /// resolves the element under the pointer stays the same.
    /// </remarks>
    public interface IRecorderCursorPositionProvider
    {
        #region *** Methods      ***
        /// <summary>
        /// Gets the current pointer position, in target-surface coordinates, when the platform makes it available.
        /// </summary>
        /// <param name="point">Receives the current position on success, and a zeroed point otherwise.</param>
        /// <returns><c>true</c> when the position was read; otherwise, <c>false</c>.</returns>
        bool GetCurrent(out RecorderPointModel point);
        #endregion
    }
}
