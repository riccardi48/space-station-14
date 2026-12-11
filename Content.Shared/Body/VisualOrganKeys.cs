using Robust.Shared.Serialization;

namespace Content.Shared.Body;

[Serializable, NetSerializable]
public enum VisualOrganKeys
{
    Body,
    Layer,
    Sprite,
    Displacement,
    Markings,
    CensorMarkings,
    HiddenLayers,
    MarkingsDisplacement,
    ForceUpdate,
}
