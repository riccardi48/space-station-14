using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Body;

/// <summary>
/// An organ that can be a parent to other organs.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(OrganRelationSystem))]
public sealed partial class ParentOrganComponent : Component
{
    /// <summary>
    /// The current set of child organs parented to this one.
    /// </summary>
    [DataField]
    public Dictionary<EntityUid, ParentOrganComponent?> Children = new();
}

[Serializable, NetSerializable]
public sealed class ParentOrganComponentState(
        HashSet<NetEntity> children
    )
    : ComponentState
{
    public readonly HashSet<NetEntity> Children = children;
}
