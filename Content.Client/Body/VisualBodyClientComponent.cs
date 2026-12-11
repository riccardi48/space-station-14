using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;

namespace Content.Client.Body;

/// <summary>
/// This is a client only data tracker.
/// It should never be saved or added via YAML.
/// </summary>
[RegisterComponent]
public sealed partial class VisualBodyClientComponent : Component
{
    public NetEntity? Body = null;
    public Enum? Layer = null;
    public PrototypeLayerData? Sprite = null;
    public Sex? Sex = null;
    public Color? Color = null;
    public Dictionary<HumanoidVisualLayers, List<Marking>> Markings = new();
    public List<Marking> CensorMarkings = new();
    public List<Enum> HiddenLayers = new();
    public Dictionary<EntityUid, List<Marking>> AppliedMarkingsByTarget = new();
    public DisplacementData? Displacement = null;
    public Dictionary<HumanoidVisualLayers, DisplacementData> MarkingsDisplacement = new();
}
