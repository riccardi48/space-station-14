using Content.Shared.Hands.Components;
using Content.Shared.Inventory.Events;
using Robust.Shared.Timing;

namespace Content.Shared.Hands.EntitySystems;

public sealed partial class ExtraHandsEquipmentSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnEquipped(Entity<ExtraHandsEquipmentComponent> ent, ref GotEquippedEvent args)
    {
        if (_timing.ApplyingState)
            return; // The changes are already networked as part of the same game state.

        if (!TryComp<HandsComponent>(args.EquipTarget, out var handsComp))
            return;

        handsComp.ExternalProviders.Add(ent.Owner);

        var ev = new RefreshHandsEvent();
        RaiseLocalEvent(args.EquipTarget, ref ev);
    }

    [SubscribeLocalEvent]
    private void OnUnequipped(Entity<ExtraHandsEquipmentComponent> ent, ref GotUnequippedEvent args)
    {
        if (_timing.ApplyingState)
            return; // The changes are already networked as part of the same game state.

        if (!TryComp<HandsComponent>(args.EquipTarget, out var handsComp))
            return;

        handsComp.ExternalProviders.Remove(ent.Owner);

        var ev = new RefreshHandsEvent();
        RaiseLocalEvent(args.EquipTarget, ref ev);
    }

    [SubscribeLocalEvent]
    private void OnGetHands(Entity<ExtraHandsEquipmentComponent> ent, ref GetHandsEvent args)
    {
        foreach (var (handName, hand) in ent.Comp.Hands)
        {
            // add the NetEntity id to the container name to prevent multiple items with this component from conflicting
            var handId = $"{GetNetEntity(ent.Owner).Id}-{handName}";
            if (args.FoundHands.TryGetValue(handId, out _))
                return;

            var data = new HandData()
            {
                Hand = hand,
            };

            args.FoundHands.Add(handId, data);
        }
    }
}
