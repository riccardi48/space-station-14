using Content.Shared.Hands.Components;
using Content.Shared.Interaction.Components;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using System.Linq;

namespace Content.Shared.Hands.EntitySystems;

/// <summary>
/// This is for events that don't affect normal hand functions but do care about hands.
/// </summary>
public abstract partial class SharedHandsSystem
{
    private void InitializeEventListeners()
    {
        SubscribeLocalEvent<HandsComponent, GetStandUpTimeEvent>(OnStandupArgs);
        SubscribeLocalEvent<HandsComponent, KnockedDownRefreshEvent>(OnKnockedDownRefresh);
    }

    [SubscribeLocalEvent]
    private void OnRefreshHands(Entity<HandsComponent> ent, ref RefreshHandsEvent args)
    {
        if (_timing.ApplyingState)
            return;

        Dictionary<string, Hand> handsToAdd = new();
        Dictionary<string, Hand> handsToRemove = new();

        var ev = new GetHandsEvent(ent);
        RaiseLocalEvent(ent.Owner, ref ev);
        foreach (var entity in ent.Comp.ExternalProviders)
        {
            RaiseLocalEvent(entity, ref ev);
        }

        while (ev.FoundHands.Count(e => e.Value.MaxNumberOfHandsToReachRestrictions != null) > 0 && ev.FoundHands.All(e => e.Value.MaxNumberOfHandsToReachRestrictions <= ev.FoundHands.Count))
        {
            foreach (var (handId, data) in ev.FoundHands)
            {
                if (data.MaxNumberOfHandsToReachRestrictions < ev.FoundHands.Count)
                {
                    ev.FoundHands.Remove(handId);
                }
            }
        }

        foreach (var (handId, data) in ev.FoundHands)
        {
            if (!ent.Comp.Hands.TryGetValue(handId, out _))
            {
                handsToAdd.Add(handId, data.Hand);
                continue;
            }
        }

        foreach (var (handId, hand) in ent.Comp.Hands)
        {
            if (!ev.FoundHands.TryGetValue(handId, out _) && !ent.Comp.StartingHands.TryGetValue(handId, out _))
            {
                handsToRemove.Add(handId, hand);
                continue;
            }
        }

        foreach (var (handId, hand) in handsToRemove)
        {
            if (TryGetHeldItem(ent.AsNullable(), handId, out var held))
                RemComp<UnremoveableComponent>(held.Value);
            RemoveHand(ent.AsNullable(), handId);
        }
        foreach (var (handId, hand) in handsToAdd)
        {
            AddHand(ent.AsNullable(), handId, hand);
        }
        foreach (var (handId, data) in ev.FoundHands)
        {
            if (data.ItemInHand != null)
            {
                RemComp<UnremoveableComponent>(data.ItemInHand.Value);
                DoPickup(ent, handId, data.ItemInHand.Value, ent.Comp);
                if (data.Unremovable)
                    EnsureComp<UnremoveableComponent>(data.ItemInHand.Value);
            }
        }
    }

    /// <summary>
    /// Reduces the time it takes to stand up based on the number of hands we have available.
    /// </summary>
    private void OnStandupArgs(Entity<HandsComponent> ent, ref GetStandUpTimeEvent time)
    {
        if (!HasComp<KnockedDownComponent>(ent))
            return;

        var hands = GetEmptyHandCount(ent.Owner);

        if (hands == 0)
            return;

        time.DoAfterTime *= (float)ent.Comp.Count / (hands + ent.Comp.Count);
    }

    private void OnKnockedDownRefresh(Entity<HandsComponent> ent, ref KnockedDownRefreshEvent args)
    {
        var freeHands = CountFreeHands(ent.AsNullable());
        var totalHands = GetHandCount(ent.AsNullable());

        // Can't crawl around without any hands.
        // Entities without the HandsComponent will always have full crawling speed.
        if (totalHands == 0)
            args.SpeedModifier = 0f;
        else
            args.SpeedModifier *= (float)freeHands / totalHands;
    }

    [SubscribeLocalEvent]
    private void OnAttemptedItemDrop(Entity<PreventForcedThrowComponent> ent, ref FellDownThrowAttemptEvent args)
    {
        args.Cancelled = true;
    }
}
