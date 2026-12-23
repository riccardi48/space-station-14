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

    public override void Initialize()
    {
        base.Initialize();

        // SubscribeLocalEvent<WoundableComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<WoundableComponent, RefreshWoundsEvent>(OnRefreshWounds);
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
}
