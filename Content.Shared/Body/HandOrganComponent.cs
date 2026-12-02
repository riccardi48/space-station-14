using Content.Shared.Hands.Components;
using Robust.Shared.GameStates;

namespace Content.Shared.Body;

/// <summary>
/// Organs with this component provide a hand with the given ID and data to the body when inserted.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(HandOrganSystem))]
public sealed partial class HandOrganComponent : Component
{
    /// <summary>
    /// The hand ID used by <seealso cref="HandsComponent" /> on the body
    /// </summary>
    [DataField(required: true)]
    public string HandID;

    /// <summary>
    /// The data used to create the hand
    /// </summary>
    [DataField(required: true)]
    public Hand Data;

    /// <summary>
    /// The maximum number of hands that this hand can contribute to.
    /// A monkey has one usable hand but two hand organs. Each has will have this set to 1.
    /// Losing one hand would let the monkey use the other one.
    /// </summary>
    [DataField]
    public int MaxNumberOfHandsToReach;
}
