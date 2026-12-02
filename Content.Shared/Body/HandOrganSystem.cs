using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;

namespace Content.Shared.Body;

public sealed partial class HandOrganSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HandOrganComponent, OrganGotInsertedEvent>(OnGotInserted);
        SubscribeLocalEvent<HandOrganComponent, OrganGotRemovedEvent>(OnGotRemoved);
    }

    private void OnGotInserted(Entity<HandOrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        var ev = new RefreshHandsEvent();
        RaiseLocalEvent(args.Target, ref ev);
    }

    private void OnGotRemoved(Entity<HandOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        // prevent a recursive double-delete bug
        if (LifeStage(args.Target) >= EntityLifeStage.Terminating)
            return;

        var ev = new RefreshHandsEvent();
        RaiseLocalEvent(args.Target, ref ev);
    }

    [SubscribeLocalEvent]
    private void OnGetHands(Entity<HandOrganComponent> ent, ref BodyRelayedEvent<GetHandsEvent> args)
    {
        if (args.Args.FoundHands.TryGetValue(ent.Comp.HandID, out _))
            return;

        var data = new HandData()
        {
            Hand = ent.Comp.Data,
            MaxNumberOfHandsToReachRestrictions = ent.Comp.MaxNumberOfHandsToReach > 0 ? ent.Comp.MaxNumberOfHandsToReach : null 
        };

        args.Args.FoundHands.Add(ent.Comp.HandID, data);
    }
}
