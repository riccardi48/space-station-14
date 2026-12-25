using System.Linq;
using JetBrains.Annotations;
using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Shared.Body;

public sealed partial class OrganRelationSystem : EntitySystem
{
    [Dependency] private EntityQuery<ChildOrganComponent> _child;
    [Dependency] private EntityQuery<ParentOrganComponent> _parent;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ParentOrganComponent, ComponentShutdown>(OnParentShutdown);
        SubscribeLocalEvent<ChildOrganComponent, ComponentShutdown>(OnChildShutdown);
    }

    private void OnChildShutdown(Entity<ChildOrganComponent> ent, ref ComponentShutdown args)
    {
        // Parent shut down before the child.
        if (ent.Comp.Parent is not { } parentUid || !_parent.TryComp(parentUid.Key, out var parentComp))
            return;

        parentComp.Children.Remove(ent);
        Dirty(parentUid.Key, parentComp);
    }

    private void OnParentShutdown(Entity<ParentOrganComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Children.Count == 0)
            return;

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
        if (!_child.Resolve(child, ref child.Comp))
            return;

        if (child.Comp.Parent is not { } parent)
            return;

        child.Comp.Parent = null;
        Dirty(child, child.Comp);

        var parentComp = _parent.Comp(parent.Key);
        parentComp.Children.Remove(child);
        Dirty(parent.Key, parentComp);
    }

    /// <summary>
    /// Enumerates all parents of a child organ recursively.
    /// </summary>
    [PublicAPI]
    public IEnumerable<Entity<ChildOrganComponent?>> AllParents(Entity<ChildOrganComponent?> child)
    {
        if (!_child.Resolve(child, ref child.Comp))
            yield break;

        if (child.Comp?.Parent is not { } parent)
            yield break;

        var comp = parent.Value;

        if (!_child.Resolve(parent.Key, ref comp, false) && comp != null)
        {
            child.Comp.Parent = new KeyValuePair<EntityUid, ChildOrganComponent?>(parent.Key, null);
            yield return (child, null);
            yield break;
        }

        yield return (parent.Key, parent.Value);

        foreach (var parentParent in AllParents((parent.Key, comp)))
        {
            yield return parentParent;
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

            if (!_parent.Resolve(child, ref comp, false) && comp != null)
            {
                parent.Comp.Children[child] = null;
                yield return (child, null);
                yield break;
            }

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
            ent.Comp.Children.Select(a => GetNetEntity(a.Key)).ToHashSet()
        );
    }

    [SubscribeLocalEvent]
    private void ParentOrganHandleState(Entity<ParentOrganComponent> ent, ref ComponentHandleState args)
    {
        if (args.Current is not ParentOrganComponentState state)
            return;

        Dictionary<EntityUid, ParentOrganComponent?> newChildren = state.Children.ToDictionary(k => GetEntity(k), _ => (ParentOrganComponent?)null);

        foreach (var (child, comp) in ent.Comp.Children)
        {
            if (comp != null && newChildren.TryGetValue(child, out var newComp))
                newComp = comp;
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

        var parent = GetEntity(state.Parent);

        if (parent != null && ent.Comp.Parent?.Key == parent)
            return;

        ent.Comp.Parent = parent == null ? null : new KeyValuePair<EntityUid, ChildOrganComponent?>(parent.Value, null);
    }
}
