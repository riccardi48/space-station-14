using Content.Shared.Body.Systems;
using Content.Shared._Offbrand.Wounds;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.Traits.Assorted;
using System.Linq;

namespace Content.Shared.DamageOverlay;

/// <summary>
/// A system that updates the damage overlay when a player's damage changes.
/// </summary>
public abstract partial class SharedDamageOverlaySystem : EntitySystem
{
    [Dependency] private MobThresholdSystem _mobThresholdSystem = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private HealthSeveritySystem _severity = default!;
    [Dependency] private PerfusionSystem _perfusion = default!; // Offbrand
    [Dependency] private PainSystem _pain = default!; // Offbrand

    [Dependency] private EntityQuery<InjurableComponent> _injurableQuery = default!;
    [Dependency] private EntityQuery<DamageableComponent> _damageableQuery = default!;
    [Dependency] private EntityQuery<MobStateComponent> _mobStateQuery = default!;
    [Dependency] private EntityQuery<MobThresholdsComponent> _thresholdsQuery = default!;


    [SubscribeLocalEvent]
    protected virtual void OnStartup(Entity<DamageOverlayComponent> entity, ref ComponentStartup args)
    {
        EnsureOverlay(entity);
        UpdateOverlays(entity);
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<DamageOverlayComponent> entity, ref MobStateChangedEvent args)
    {
        UpdateOverlays(entity, args.Component);
    }

    [SubscribeLocalEvent]
    private void OnThresholdCheck(Entity<DamageOverlayComponent> entity, ref MobThresholdChecked args)
    {
        UpdateOverlays(entity, args.MobState, args.Damageable, args.Threshold);
    }

    protected void ClearOverlay(Entity<DamageOverlayComponent> entity)
    {
        entity.Comp.CurrentState = MobState.Alive;
        entity.Comp.CritLevel = 0f;
        entity.Comp.PainLevel = 0f;
        entity.Comp.OxygenLevel = 0f;
        entity.Comp.AlwaysRenderAll = false; // Offbrand

        DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.CurrentState));
        DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.PainLevel));
        DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.OxygenLevel));
        DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.CritLevel));
    }

    protected void UpdateOverlays(Entity<DamageOverlayComponent> entity,
        MobStateComponent? mobState = null,
        DamageableComponent? damageable = null,
        MobThresholdsComponent? thresholds = null,
        InjurableComponent? injurable = null)
    {
        // Begin Offbrand Changes
        TryUpdateSimpleOverlays(entity, mobState, damageable, thresholds, injurable);
        TryUpdateWoundableOverlays(entity);
    }

    private void OnPotentiallyUpdateDamageOverlay(Entity<DamageOverlayComponent> entity, ref PotentiallyUpdateDamageOverlayEvent args)
    {
        UpdateOverlays(entity, null);
    }

    private void TryUpdateWoundableOverlays(Entity<DamageOverlayComponent> entity)
    {
        if (!TryComp<PainComponent>(entity, out var pain) ||
            !TryComp<ShockThresholdsComponent>(entity, out var shockThresholds) ||
            !TryComp<BrainDamageThresholdsComponent>(entity, out var brainThresholds) ||
            !TryComp<PerfusionComponent>(entity, out var perfusion))
            return;

        entity.Comp.AlwaysRenderAll = true;
        var maxBrain = brainThresholds.DamageStateThresholds.Keys.Max();
        var maxShock = shockThresholds.Thresholds.Keys.Max();

        switch (brainThresholds.CurrentState)
        {
            case MobState.Alive or MobState.Critical:
            {
                entity.Comp.CritLevel = FixedPoint2.Clamp(brainThresholds.DisplayDamage / maxBrain, 0, 1).Float();
                entity.Comp.PainLevel = FixedPoint2.Clamp(_pain.GetShock((entity, pain)) / maxShock, 0, 1).Float();
                entity.Comp.OxygenLevel = FixedPoint2.Clamp(1 - _perfusion.Spo2((entity, perfusion)), 0, 1).Float();
                break;
            }
            case MobState.Dead:
            {
                entity.Comp.CritLevel = 0;
                entity.Comp.PainLevel = 0;
                entity.Comp.OxygenLevel = 0;
                break;
            }
        }

    }

    private void TryUpdateSimpleOverlays(Entity<DamageOverlayComponent> entity,
        MobStateComponent? mobState = null,
        DamageableComponent? damageable = null,
        MobThresholdsComponent? thresholds = null,
        InjurableComponent? injurable = null)
    {
        // End Offbrand Changes
        if (mobState == null && !_mobStateQuery.TryComp(entity, out mobState) ||
            thresholds == null && !_thresholdsQuery.TryComp(entity, out thresholds) ||
            damageable == null && !_damageableQuery.TryComp(entity, out damageable) ||
            injurable == null && !_injurableQuery.TryComp(entity, out injurable))
            return;

        if (!_mobThresholdSystem.TryGetIncapThreshold(entity, out var foundThreshold, thresholds))
            return; //this entity cannot die or crit!!

        if (!thresholds.ShowOverlays)
        {
            ClearOverlay(entity);
            return; //this entity intentionally has no overlays
        }

        entity.Comp.CurrentState = mobState.CurrentState;

        switch (mobState.CurrentState)
        {
            case MobState.Alive:
            {
                entity.Comp.PainLevel = _severity.GetPainPercent((entity.Owner, entity.Comp, injurable, thresholds, damageable));

                entity.Comp.OxygenLevel = _severity.GetAsphyxiationPercent((entity.Owner, thresholds, damageable));

                entity.Comp.CritLevel = 0;

                DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.PainLevel));
                DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.OxygenLevel));
                DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.CritLevel));

                break;
            }
            case MobState.Critical:
            {
                entity.Comp.CritLevel = _severity.GetDamagePercent((entity.Owner, mobState, thresholds, damageable), MobState.Critical, severityWithinBand: false);

                entity.Comp.PainLevel = 0;

                DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.PainLevel));
                DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.CritLevel));

                break;
            }
            case MobState.Dead:
            {
                entity.Comp.PainLevel = 0;
                entity.Comp.CritLevel = 0;

                DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.PainLevel));
                DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.CritLevel));

                break;
            }
        }

        DirtyField(entity, entity.Comp, nameof(DamageOverlayComponent.CurrentState));
    }

    protected virtual void EnsureOverlay(Entity<DamageOverlayComponent> entity) { }
}
