using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Represents the screen side of the recorder contract every recorder family implements: observe, point, ground,
    /// and focus on the recorder's target surface, plus a report of what the recorder supports.
    /// </summary>
    /// <remarks>
    /// One contract serves REST, the recorder's own MCP endpoint, and the Hub's recorder leg, so a client can switch
    /// between a recorder and the Hub by changing an address only. The chain type is the one family-specific part:
    /// each family describes an element with its own node model.
    /// </remarks>
    /// <typeparam name="TChain">The family's element chain model, returned by the grounding and peek operations.</typeparam>
    public interface IRecorderRepository<out TChain> : IRecorderPrimitivesRepository
    {
        #region *** Methods      ***
        /// <summary>
        /// Reports what this recorder supports.
        /// </summary>
        /// <returns>The recorder family, its target surface and coordinate space, and its tools.</returns>
        RecorderCapabilitiesModel GetCapabilities();

        /// <summary>
        /// Resolves the element that currently has the input focus.
        /// </summary>
        /// <returns>The focused element's chain; an empty chain when nothing is focused.</returns>
        TChain GetElementChain();

        /// <summary>
        /// Resolves the element at the given target-surface coordinates without moving the pointer.
        /// </summary>
        /// <param name="x">The horizontal coordinate on the target surface.</param>
        /// <param name="y">The vertical coordinate on the target surface.</param>
        /// <returns>The chain of the element at that point; an empty chain when there is none.</returns>
        TChain GetElementChain(int x, int y);

        /// <summary>
        /// Moves the pointer to the given coordinates and resolves the element under where it settled.
        /// </summary>
        /// <param name="x">The horizontal coordinate on the target surface.</param>
        /// <param name="y">The vertical coordinate on the target surface.</param>
        /// <param name="skipOffset">
        /// When <c>true</c>, the pointer's offset inside the element is not computed and stays null on the chain.
        /// </param>
        /// <returns>The grounded element's chain, with the pointer offset unless it was skipped.</returns>
        TChain ResolveGroundedElement(int x, int y, bool skipOffset);
        #endregion
    }
}
