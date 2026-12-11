using Robust.Shared.Serialization;

namespace Content.Shared.Body;

[Serializable, NetSerializable]
public enum VisualOrganKeys
{
    Body,
    Layer,
    Sprite,
    Markings,
    HiddenLayers,
    Displacement,
}
