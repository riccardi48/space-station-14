using System.Linq;
using Content.Client.DisplacementMap;
using Content.Shared.Body;
using Content.Shared.CCVar;
using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Content.Shared.Materials.OreSilo;

namespace Content.Client.Body;

public sealed partial class VisualOrganVisualizer : VisualizerSystem<VisualOrganComponent>
{
    [Dependency] private DisplacementMapSystem _displacement = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<VisualOrganComponent> ent, ref ComponentInit args)
    {
        if (!TryInitLayers(ent))
        {
            Log.Error($"Failed to setup organ layers on {ent}.");
            return;
        }
    }

    /// <summary>
    /// This sets up the initial layers on an organ using <see cref="VisualOrganComponent.Layer"> and
    /// <see cref="HumanoidVisualLayersExtension.Sublayers">.
    /// </summary>
    /// <param name="ent"> The organ without setup layers </param>
    /// <returns> false if sprite comp not present or <see cref="VisualOrganComponent.Layer"> is not a <see cref="HumanoidVisualLayers">. </returns>
    private bool TryInitLayers(Entity<VisualOrganComponent> ent)
    {
        if (ent.Comp.Layer is not HumanoidVisualLayers layer)
            return false;

        if (!TryComp<SpriteComponent>(ent.Owner, out var sprite))
            return false;

        if (!SpriteSystem.LayerMapTryGet((ent.Owner, sprite), ent.Comp.Layer, out var baseIndex, false))
        {
            if (!SpriteSystem.TryGetLayer((ent.Owner, sprite), 0, out _, false))
                SpriteSystem.AddBlankLayer((ent.Owner, sprite), index: 0);
            SpriteSystem.LayerMapSet((ent.Owner, sprite), ent.Comp.Layer, 0);
        }

        var layerIndex = baseIndex;

        foreach (var subLayer in HumanoidVisualLayersExtension.Sublayers(layer))
        {
            if (SpriteSystem.LayerMapTryGet((ent.Owner, sprite), subLayer, out var index, false))
            {
                layerIndex = index;
                continue;
            }
            layerIndex++;
            SpriteSystem.AddBlankLayer((ent.Owner, sprite), index: layerIndex);
            SpriteSystem.LayerMapSet((ent.Owner, sprite), subLayer, layerIndex);
        }
        return true;
    }

    // no Entity<T> for you I guess
    protected override void OnAppearanceChange(EntityUid uid, VisualOrganComponent visuals, ref AppearanceChangeEvent args)
    {
        var clientComp = EnsureComp<VisualBodyClientComponent>(uid);
        var change = false;

        args.TryGetData<string>(VisualOrganKeys.Displacement, out var displacement);

        DisplacementDataPrototype? displacementProto = null;
        if (displacement != null)
            ProtoMan.Resolve(displacement, out displacementProto);

        if (clientComp.Displacement != displacementProto?.Displacement)
        {
            change = true;
            clientComp.Displacement = displacementProto?.Displacement;
        }

        args.TryGetData<Enum>(VisualOrganKeys.Layer, out var layer);
        if (layer is HumanoidVisualLayers
            && clientComp.Layer != layer)
        {
            change = true;
            clientComp.Layer = layer;
        }

        args.TryGetData<NetEntity?>(VisualOrganKeys.Body, out var body);
        if (clientComp.Body != body)
        {
            change = true;
            clientComp.Body = body;
        }

        args.TryGetData<PrototypeLayerData>(VisualOrganKeys.Sprite, out var sprite);
        if (clientComp.Sprite != sprite)
        {
            change = true;
            clientComp.Sprite = sprite;
        }

        args.TryGetData<bool>(VisualOrganKeys.ForceUpdate, out var forceUpdate);
        if (forceUpdate)
        {
            change = true;
            AppearanceSystem.SetData(uid, VisualOrganKeys.ForceUpdate, false);
        }

        if (!change || clientComp.Layer == null || clientComp.Sprite == null)
            return;

        var bodyEnt = GetEntity(clientComp.Body);

        if (bodyEnt != null)
        {
            ApplyVisual(bodyEnt.Value, clientComp.Layer, clientComp.Sprite, clientComp.Displacement);
        }
    }

    private void ApplyVisual(Entity<SpriteComponent?> target, Enum layer, PrototypeLayerData data, DisplacementData? displacement)
    {
        if (!Resolve(target.Owner, ref target.Comp, false))
            return;

        if (!SpriteSystem.LayerMapTryGet(target, layer, out var index, true))
            return;

        SpriteSystem.LayerSetData(target, index, data);

        var targetSprite = new Entity<SpriteComponent>(target, target.Comp);

        if (displacement != null)
        {
            _displacement.TryAddDisplacement(displacement,
                targetSprite,
                index,
                layer,
                out _);
        }

        if (displacement == null)
        {
            _displacement.EnsureDisplacementIsNotOnSprite((target, Comp<SpriteComponent>(target)), layer);
        }
    }

    public void RemoveVisual(Entity<SpriteComponent?> target, Enum layer)
    {
        if (!Resolve(target.Owner, ref target.Comp, false))
            return;

        if (!SpriteSystem.LayerMapTryGet(target, layer, out var index, true))
            return;

        var targetSprite = new Entity<SpriteComponent>(target, target.Comp);

        SpriteSystem.LayerSetRsiState(target, index, RSI.StateId.Invalid);

        _displacement.EnsureDisplacementIsNotOnSprite((targetSprite, Comp<SpriteComponent>(target)), layer);
    }
}
