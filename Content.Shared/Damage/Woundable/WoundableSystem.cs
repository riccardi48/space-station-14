using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Random.Helpers;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Timing;
using Robust.Shared.Random;
using Content.Shared.Body;
using Content.Shared.Examine;
using Robust.Shared.Prototypes;
using System.Linq;
using Content.Shared.IdentityManagement;

namespace Content.Shared.Damage.Systems;

public sealed partial class WoundableSystem : DamageModelSystemBase<WoundableComponent>
{
    public static readonly ProtoId<DamageModelPrototype> ModelId = "Woundable";

    /// <inheritdoc/>
    public override ProtoId<DamageModelPrototype> SystemModel => ModelId;

    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private WoundableOrganSystem _woundableOrgan = default!;
    [Dependency] private IRobustRandom _random = default!;

    private static readonly LocId WoundCountModifier = "wound-count-modifier";
    private static readonly LocId WoundCountModifierExterior = "wound-count-modifier-exterior";
    private static readonly LocId WoundCountNone = "wound-count-none";

    public override void Initialize()
    {
        base.Initialize();

        // SubscribeLocalEvent<WoundableComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<WoundableComponent, RefreshWoundsEvent>(OnRefreshWounds);
        SubscribeLocalEvent<WoundableOrganComponent, ExaminedEvent>(OnBeingExamined);
        SubscribeLocalEvent<ExternalWoundableOrganComponent, BodyRelayedEvent<WoundableOrganWeightsEvent>>(OnGetWeights);
    }

    protected override void OnDamageDealt(Entity<WoundableComponent> ent, ref DamageDealtEvent args)
    {
        if (_timing.ApplyingState || !TryComp<DamageableComponent>(ent, out _))
            return;

        if (args.Damage.AnyPositive())
        {
            var organs = GetWoundableOrgans(ent);
            var target = _random.Pick(organs);

            var organEvt = args with { Damage = DamageSpecifier.GetPositive(args.Damage) };
            RaiseLocalEvent(target, ref organEvt);
        }

        if (args.Damage.AnyNegative())
            HealWounds(ent, DamageSpecifier.GetNegative(args.Damage), false, false);

        _woundableOrgan.RefreshWounds(ent, args.InterruptsDoAfters, args.Origin);
    }

    // I don't think this is needed.
    /*
    private void OnShutdown(Entity<WoundableComponent> ent, ref ComponentShutdown args)
    {
        if (!_statusEffects.TryEffectsWithComp<WoundComponent>(ent, out var wounds))
            return;

        foreach (var wound in wounds)
        {
            QueueDel(wound);
        }
    }
    */

    public void HealWounds(Entity<WoundableComponent> ent, DamageSpecifier incoming, bool passive, bool refresh)
    {
        var evt = new HealWoundsEvent(incoming, passive);
        RaiseLocalEvent(ent, ref evt);

        if (refresh)
            _woundableOrgan.RefreshWounds(ent, false, null);
    }

    private void OnRefreshWounds(Entity<WoundableComponent> ent, ref RefreshWoundsEvent args)
    {
        var damageable = Comp<DamageableComponent>(ent);

        var evt = new WoundGetDamageEvent(new(), null);
        RaiseLocalEvent(ent, ref evt);

        var dict = damageable.Damage.DamageDict;

        var damageDone = new DamageSpecifier();
        foreach (var (type, newValue) in evt.Accumulator.DamageDict)
        {
            var oldValue = dict.GetValueOrDefault(type, FixedPoint2.Zero);

            damageDone.DamageDict[type] = newValue - oldValue;
        }

        damageable.Damage = evt.Accumulator;
        // This is here to update visuals, can be switched once visuals done.
        _damageable.OnEntityDamageChanged((ent, damageable), damageDone, args.InterruptsDoAfters, args.Origin);
    }

    // For wound bleeding, going to be left out for now
    /*
    public void ClampWounds(Entity<WoundableComponent> ent, float probability)
    {
        var evt = new ClampWoundsEvent(probability);
        RaiseLocalEvent(ent, ref evt);
    }
    */

    private void OnGetWeights(Entity<ExternalWoundableOrganComponent> ent, ref BodyRelayedEvent<WoundableOrganWeightsEvent> args)
    {
        args.Args.Weights[ent.Owner] = ent.Comp.Weight;
    }

    public Dictionary<EntityUid, float> GetWoundableOrgans(EntityUid body)
    {
        var organs = new WoundableOrganWeightsEvent(new());
        RaiseLocalEvent(body, ref organs);
        return organs.Weights;
    }

    private void OnBeingExamined(Entity<WoundableOrganComponent> organ, ref ExaminedEvent args)
    {
        if (!_statusEffects.TryEffectsWithComp<WoundDescriptionComponent>(organ, out var wounds))
            wounds = new();

        var counts = new Dictionary<(LocId, LocId?, LocId?), int>();

        foreach (var describable in wounds)
        {
            var wound = Comp<WoundComponent>(describable);
            var damage = wound.Damage.GetTotal();

            if (describable.Comp1.Descriptions.HighestMatch(damage) is not { } message)
                continue;

            var text = message;
            LocId? bleedingMessage = null;
            LocId? tendedMessage = null;

            /*
            if (TryComp<BleedingWoundComponent>(describable, out var bleeding) && _woundableOrgan.BleedLevel((describable.Owner, bleeding)) > 0f)
                bleedingMessage = describable.Comp1.BleedingModifier;

            if (TryComp<TendableWoundComponent>(describable, out var tendable) && tendable.Tended)
                tendedMessage = describable.Comp1.TendedModifier;
            */

            var triple = (text, bleedingMessage, tendedMessage);

            if (counts.TryGetValue(triple, out var count))
                counts[triple] = count + 1;
            else
                counts[triple] = 1;
        }

        var organComp = Comp<OrganComponent>(organ);
        foreach (var (triple, count) in counts.OrderBy(it => it.Key.Item1))
        {
            var text = Loc.GetString(triple.Item1, ("count", count));
            if (triple.Item2 is { } bleedingMessage)
                text = Loc.GetString(bleedingMessage, ("wound", text));
            if (triple.Item3 is { } tendedMessage)
                text = Loc.GetString(tendedMessage, ("wound", text));

            if (organComp.Body is { } body)
                args.PushMarkup(Loc.GetString(WoundCountModifier, ("wound", text), ("count", count), ("target", Identity.Entity(body, EntityManager)), ("organ", organ)));
            else
                args.PushMarkup(Loc.GetString(WoundCountModifierExterior, ("wound", text), ("count", count), ("organ", organ)));
        }

        if (counts.Count == 0 && organComp.Body is { } organBody)
        {
            args.PushMarkup(Loc.GetString(WoundCountNone, ("target", Identity.Entity(organBody, EntityManager)), ("organ", organ)));
        }
    }
}
