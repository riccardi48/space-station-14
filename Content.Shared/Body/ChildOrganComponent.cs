using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Body;

/// <summary>
/// An organ that can be a child to a parent organ within a body.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(OrganRelationSystem))]
public sealed partial class ChildOrganComponent : Component
{
    /// <summary>
    /// The current organ that's a parent to this one, if any
    /// </summary>
    [DataField]
    public KeyValuePair<EntityUid, ChildOrganComponent?>? Parent;
}

[Serializable, NetSerializable]
public sealed class ChildOrganComponentState(
        NetEntity? parent
    )
    : ComponentState
{
    public readonly NetEntity? Parent = parent;
}
