using Content.Shared.Humanoid.Markings;
using Robust.Shared.Serialization;

namespace Content.Shared.Humanoid
{
    [Serializable, NetSerializable]
    public enum HumanoidVisualLayers : byte
    {
        Special, // for the cat ears
        Tail,
        TailOverlay, // markings that go ontop of tails
        Hair,
        FacialHair,
        UndergarmentTop,
        UndergarmentBottom,
        Chest,
        Head,
        Snout,
        SnoutCover, // things layered over snouts (i.e. noses)
        HeadSide, // side parts (i.e., frills)
        HeadTop,  // top parts (i.e., ears)
        Eyes,
        Eyelids,
        OverEyes,
        RArm,
        LArm,
        RHand,
        LHand,
        RLeg,
        LLeg,
        RFoot,
        LFoot,
        Overlay,
        Handcuffs,
        StencilMask,
        Ensnare,
        Fire,

    }

    [Serializable, NetSerializable]
    public sealed class HumanoidVisualLayersWrapper : ICloneable, IEquatable<HumanoidVisualLayersWrapper>
    {
        public readonly HumanoidVisualLayers[] Layers;

        public HumanoidVisualLayersWrapper(HumanoidVisualLayers[] layers)
        {
            Layers = layers;
        }

        public object Clone()
        {
            return new HumanoidVisualLayersWrapper((HumanoidVisualLayers[]) Layers.Clone());
        }

        public bool Equals(HumanoidVisualLayersWrapper? other)
        {
            return other != null && Layers.AsSpan().SequenceEqual(other.Layers);
        }

        public override bool Equals(object? obj) => obj is HumanoidVisualLayersWrapper other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            foreach (var layer in Layers)
                hash.Add(layer);
            return hash.ToHashCode();
        }
    }
}
