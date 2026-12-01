using G4.Recorders.Common.Domain;

using G4.Recorders.Sap.Domain.Models;

namespace G4.Recorders.Sap.Domain
{
    /// <summary>
    /// Represents the SAP recorder's side of the shared recorder contract: every operation of
    /// <see cref="IRecorderRepository{TChain}"/>, with elements described as SAP GUI control chains.
    /// </summary>
    /// <remarks>
    /// Adds no members. The focused control is read from the foreground SAP window, or from the first session's
    /// active window when the foreground window is not a SAP window. The desktop primitives work as on the UIA
    /// recorder, so the SAP recorder exposes the same REST, MCP, and command-line operations.
    /// </remarks>
    public interface ISapRecorderRepository : IRecorderRepository<SapChainModel>
    {
    }
}
