using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Swing.Domain.Models;

/// <summary>
/// Represents one recording event of the Swing recorder.
/// </summary>
/// <remarks>
/// The class adds no members: it binds the shared <see cref="RecorderEventModel{T}"/> to the Swing chain, so clients
/// read exactly the contract that every other recorder broadcasts.
/// </remarks>
public class SwingEventModel : RecorderEventModel<SwingChainModel>
{
}
