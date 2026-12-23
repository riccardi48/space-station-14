using Content.Shared.Damage.Components;

namespace Content.Shared.Damage.Systems;

/// <summary>
/// Raised on a body to get a by-weight dictionary of woundable organs
/// </summary>
[ByRefEvent]
public readonly record struct WoundableOrganWeightsEvent(Dictionary<EntityUid, float> Weights);
