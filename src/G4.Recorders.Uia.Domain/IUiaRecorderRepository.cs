using G4.Recorders.Common.Domain;

using G4.Recorders.Uia.Domain.Models;

namespace G4.Recorders.Uia.Domain
{
    /// <summary>
    /// Represents the UIA recorder's side of the shared recorder contract: every operation of
    /// <see cref="IRecorderRepository{TChain}"/>, with elements described as UI Automation ancestor chains.
    /// </summary>
    /// <remarks>
    /// Adds no members. It names the UIA family for dependency injection and keeps the chain type concrete for the
    /// recorder's own code, while the shared MCP repository and the REST routes read it through the common contract.
    /// </remarks>
    public interface IUiaRecorderRepository : IRecorderRepository<UiaChainModel>
    {
    }
}
