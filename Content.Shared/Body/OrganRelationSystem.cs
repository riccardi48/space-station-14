using System.Linq;
using JetBrains.Annotations;
using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Shared.Body;

public sealed partial class OrganRelationSystem : EntitySystem
{
    [Dependency] private EntityQuery<ChildOrganComponent> _child;
    [Dependency] private EntityQuery<ParentOrganComponent> _parent;

    [SubscribeLocalEvent]
    private void OnChildShutdown(Entity<ChildOrganComponent> ent, ref ComponentShutdown args)
    {
        // Parent shut down before the child.
        if (ent.Comp.Parent is not { } parent || !_parent.TryComp(parent.Key, out var parentComp))
            return;

        parentComp.Children.Remove(ent.Owner);
        Dirty(parent.Key, parentComp);
    }

    [SubscribeLocalEvent]
    private void OnParentShutdown(Entity<ParentOrganComponent> ent, ref ComponentShutdown args)
    {
        foreach (var childUid in ent.Comp.Children.Keys)
        {
            // Child shut down before the parent.
            if (!_child.TryComp(childUid, out var childComp))
                continue;

            childComp.Parent = null;
            Dirty(childUid, childComp);
        }
    }

    /// <summary>
    /// Associates a parent organ and a child organ.
    /// </summary>
    [PublicAPI]
    public void Relate(Entity<ParentOrganComponent?> parent, Entity<ChildOrganComponent?> child)
    {
        if (!_parent.Resolve(parent, ref parent.Comp) || !_child.Resolve(child, ref child.Comp))
            return;

        DebugTools.Assert(child.Comp.Parent == null);

        parent.Comp.Children.Add(child.Owner, _parent.CompOrNull(child));
        Dirty(parent, parent.Comp);

        child.Comp.Parent = new KeyValuePair<EntityUid, ChildOrganComponent?>(parent, _child.CompOrNull(parent));
        Dirty(child, child.Comp);
    }

    /// <summary>
    /// Breaks the relationship between a child orphan and its parent.
    /// </summary>
    [PublicAPI]
    public void Orphan(Entity<ChildOrganComponent?> child)
    {
        if (!_child.Resolve(child, ref child.Comp) || child.Comp.Parent is not { } parent)
            return;

        child.Comp.Parent = null;
        Dirty(child, child.Comp);

        var parentComp = _parent.Comp(parent.Key);
        parentComp.Children.Remove(child.Owner);
        Dirty(parent.Key, parentComp);
    }

    /// <summary>
    /// Enumerates all parents of a child organ recursively.
    /// </summary>
    [PublicAPI]
    public IEnumerable<Entity<ChildOrganComponent?>> AllParents(Entity<ChildOrganComponent?> child)
    {
        if (!_child.Resolve(child, ref child.Comp, false))
            yield break;

        var current = child.Comp;
        while (current?.Parent is { } parent)
        {
            current = parent.Value;
            _child.Resolve(parent.Key, ref current, false);
            yield return (parent.Key, current);
        }
    }

    /// <summary>
    /// Enumerates all children of a parent organ recursively.
    /// </summary>
    [PublicAPI]
    public IEnumerable<Entity<ParentOrganComponent?>> AllChildren(Entity<ParentOrganComponent?> parent)
    {
        if (!_parent.Resolve(parent, ref parent.Comp, false))
            yield break;

        foreach (var child in parent.Comp.Children.Keys)
        {
            var comp = parent.Comp.Children[child];
            _parent.Resolve(child, ref comp, false);

            yield return (child, comp);

            foreach (var childChild in AllChildren((child, comp)))
            {
                yield return childChild;
            }
        }
    }

    [SubscribeLocalEvent]
    private void ParentOrganGetState(Entity<ParentOrganComponent> ent, ref ComponentGetState args)
    {
        args.State = new ParentOrganComponentState(
            ent.Comp.Children.Keys.Select(uid => GetNetEntity(uid)).ToHashSet()
        );
    }

    [SubscribeLocalEvent]
    private void ParentOrganHandleState(Entity<ParentOrganComponent> ent, ref ComponentHandleState args)
    {
        if (args.Current is not ParentOrganComponentState state)
            return;

        Dictionary<EntityUid, ParentOrganComponent?> newChildren = new();
        foreach (var netChild in state.Children)
        {
            var child = GetEntity(netChild);
            if (!child.IsValid())
                continue;

            newChildren[child] = ent.Comp.Children.GetValueOrDefault(child);
        }

        ent.Comp.Children = newChildren;
    }

    [SubscribeLocalEvent]
    private void ChildOrganGetState(Entity<ChildOrganComponent> ent, ref ComponentGetState args)
    {
        args.State = new ChildOrganComponentState(
            GetNetEntity(ent.Comp.Parent?.Key)
        );
    }

    [SubscribeLocalEvent]
    private void ChildOrganHandleState(Entity<ChildOrganComponent> ent, ref ComponentHandleState args)
    {
        if (args.Current is not ChildOrganComponentState state)
            return;

        if (GetEntity(state.Parent) is not { } parent || !parent.IsValid())
        {
            ent.Comp.Parent = null;
            return;
        }

        if (ent.Comp.Parent?.Key == parent)
            return;

        ent.Comp.Parent = new KeyValuePair<EntityUid, ChildOrganComponent?>(parent, null);
    }
}
