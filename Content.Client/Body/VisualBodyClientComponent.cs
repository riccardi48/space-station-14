using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Client.Body;

/// <summary>
/// This is a client only data tracker.
/// It should never be saved or added via YAML.
/// </summary>
[RegisterComponent, Serializable]
public sealed partial class VisualBodyClientComponent : Component
{
    public NetEntity? Body = null;
    public HumanoidVisualLayers? Layer = null;
    public PrototypeLayerData? Sprite = null;
    public Color? Color = null;
    public List<Marking> Markings = new();
    public List<Marking> CensorMarkings = new();
    public HashSet<HumanoidVisualLayers> HiddenLayers = new();
    public Dictionary<EntityUid, List<Marking>> AppliedMarkingsByTarget = new();
    public DisplacementData? Displacement = null;
    public Dictionary<HumanoidVisualLayers, ProtoId<DisplacementDataPrototype>> MarkingsDisplacement = new();
}
