using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Swing.Domain.Models;

/// <summary>
/// Represents one control, or one item of a control, of a Swing chain.
/// </summary>
/// <remarks>
/// The class adds no members. The control lives in the Java application, so the ignored element slot is a plain
/// <see cref="object"/>, as on the Chromium and Android recorders.
/// </remarks>
public class SwingChainNodeModel : RecorderNodeModel<object>
{
}
