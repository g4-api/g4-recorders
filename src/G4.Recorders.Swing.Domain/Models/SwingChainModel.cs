using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Swing.Domain.Models;

/// <summary>
/// Represents the element chain of a Swing event, from the window down to the trigger.
/// </summary>
/// <remarks>
/// The class adds no members. The chain runs window first, the orientation of the UIA and SAP recorders.
/// </remarks>
public class SwingChainModel : ChainModel<SwingChainNodeModel>
{
}
