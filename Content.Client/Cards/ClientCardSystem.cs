using System.Linq;
using System.Numerics;
using Content.Client.Gameplay;
using Content.Shared.Cards;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Rounding;
using Content.Shared.Storage.EntitySystems;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Client.State;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client.Cards;

/// <inheritdoc />
[UsedImplicitly]
public sealed partial class CardSystem : SharedCardSystem
{
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IStateManager _stateManager = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private SharedStorageSystem _storage = default!;


    public override void Initialize()
    {
        base.Initialize();

        OnCardButtonClicked += args =>
        {
            RaisePredictiveEvent(
                new CardUiActionEvent(GetNetEntity(args.user), GetNetEntity(args.cards.Owner), CardUiAction.TakeCard, args.cardInx)
            );
        };
        OnCycleClick += args =>
        {
            RaisePredictiveEvent(new CardUiActionEvent(GetNetEntity(args.user), GetNetEntity(args.cards.Owner), CardUiAction.CycleCards, args.amount));
        };
        OnFlipButtonClicked += args =>
        {
            RaisePredictiveEvent(new CardUiActionEvent(GetNetEntity(args.user), GetNetEntity(args.cards.Owner), CardUiAction.FlipCards, 0));
        };
        OnFanButtonClicked += args =>
        {
            RaisePredictiveEvent(new CardUiActionEvent(GetNetEntity(args.user), GetNetEntity(args.cards.Owner), CardUiAction.FanCards, 0));
        };
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_examineTooltipOpen is not { Visible: true }) return;
        if (!_examinedEntity.Valid || _playerManager.LocalEntity is not { } player) return;

        if (!_examineSystem.CanExamine(player, _examinedEntity))
            CloseTooltip();
    }

    protected override void OnCardsDropped(Entity<CardsComponent> ent, ref DroppedEvent args)
    {
        base.OnCardsDropped(ent, ref args);

        if (ent.Owner == _examinedEntity && args.User == _playerManager.LocalEntity)
            CloseTooltip();

        if (_stateManager.CurrentState is not GameplayStateBase screen)
            return;

        // Find stack to merge with
        var uid = screen
            .GetClickableEntities(Transform(ent).Coordinates)
            .FirstOrDefault(e => e != ent.Owner && TryComp<CardsComponent>(e, out _));

        if (
            !TryComp<CardsComponent>(uid, out var recipientCardsComp)
            || ent.Comp.Flipped != recipientCardsComp.Flipped
            || !TryMergeDecks(ent.AsNullable(), (uid, recipientCardsComp), out _)
        )
            return;

        if (Timing.IsFirstTimePredicted)
            RaisePredictiveEvent(new CardDropMergeEvent(GetNetEntity(ent.Owner), GetNetEntity(uid)));

        if (!args.User.Valid)
            return;
        if (_examineTooltipOpen == null)
            return;
    }

    [SubscribeNetworkEvent]
    private void HandleCardAnimation(CardAnimationEvent args)
    {
        PlayCardAnimation(
            GetCoordinates(args.DonorCoords),
            args.DonorRotation,
            args.DonorFlipped,
            GetCoordinates(args.RecipientCoords),
            args.CardStackId,
            args.Selected
        );
    }

    [SubscribeLocalEvent]
    private void OnAppearanceChanged(Entity<CardsComponent> ent, ref AppearanceChangeEvent args)
    {
        Appearance.TryGetData<bool>(ent.Owner, CardVisuals.IsFlipped, out var flipped, args.Component);

        // Card visuals state will only have one card in it if not fanned
        // It will have a max of MaxFanned when fanned
        if (!Appearance.TryGetData<CardListVisualState>(ent.Owner, CardVisuals.CardList, out var visualState, args.Component))
            visualState = new CardListVisualState();

        Entity<SpriteComponent?> sprite = (ent.Owner, args.Sprite);

        if (!Resolve(sprite.Owner, ref sprite.Comp))
            return;

        var xform = Transform(ent.Owner);

        // Hide in strip menu
        // TODO: This should be done in a less bad way. The strip menu system should have a method or field for setting this.
        if (HasComp<MobStateComponent>(xform.ParentUid)
            && xform.ParentUid != _playerManager.LocalSession?.AttachedEntity)
        {
            flipped = false;
        }

        var numCards = Math.Abs(visualState.Count);

        var hiddenCount = ent.Comp.Cards.Count - numCards + 1 - ent.Comp.AmountCycled;
        var maxCount = GetMaxCount(ent.Comp);
        ApplyThreshold(ent.Comp.Thresholds, ref hiddenCount, ref maxCount);

        // FIXME: ItemCounterSystem.ProcessOpaqueSprite doesn't support nullable layers.
        if (_sprite.LayerMapTryGet(sprite, CardVisualLayers.Base, out var layerIndex, logMissing: true))
        {
            var activeState = ContentHelpers.RoundToEqualLevels(hiddenCount, maxCount, ent.Comp.LayerStates.Count);
            _sprite.LayerSetRsiState(sprite, layerIndex, ent.Comp.LayerStates[activeState]);
            _sprite.LayerSetVisible(sprite, layerIndex, true);
        }

        hiddenCount = ent.Comp.AmountCycled;

        _sprite.LayerMapReserve(sprite, CardVisualLayers.BaseReverse);
        if (hiddenCount > 0)
        {
            maxCount = GetMaxCount(ent.Comp);
            ApplyThreshold(ent.Comp.Thresholds, ref hiddenCount, ref maxCount);
            if (_sprite.LayerMapTryGet(sprite, CardVisualLayers.BaseReverse, out layerIndex, logMissing: true))
            {
                var activeState = ContentHelpers.RoundToEqualLevels(hiddenCount, maxCount, ent.Comp.LayerStates.Count);
                _sprite.LayerSetRsiState(sprite, layerIndex, ent.Comp.LayerStates[activeState]);
                _sprite.LayerSetVisible(sprite, layerIndex, true);
            }
        }


        // Delete all layers which are not used here
        // Assumes that all layers will have the card before it have a layer
        // If it runs into a layer which doesn't exists it assumes no more later layers will exists
        // Might run into problems if the MaxFanned changes frequently
        for (var i = 0; i < visualState.MaxFanned; i++)
        {
            if (!_sprite.LayerMapTryGet(sprite, CardBaseLayer(i), out layerIndex, logMissing: false))
                break;

            _sprite.RemoveLayer(sprite, layerIndex);

            // Cycle though every possible layer name until there isn't one the exists and delete them.
            for (var j = 0; ; j++)
            {
                if (!_sprite.LayerMapTryGet(sprite, CardSubLayer(i, j), out layerIndex, logMissing: false))
                    break;

                _sprite.RemoveLayer(sprite, layerIndex);
            }
        }

        var radius = FanRadius(numCards);
        for (var i = 0; i < numCards; i++)
        {
            var card = visualState.CardList[visualState.Start + i * Math.Sign(visualState.Count)];
            if (!PrototypeManager.Resolve(card.CardId, out var prototype))
                continue;

            var cardLayers = CardLayers(i, prototype.Layers.Count);
            var (position, rotation) = GetCardPosRot(i, numCards, radius);

            if (flipped)
            {
                foreach (var layer in cardLayers)
                    _sprite.LayerMapReserve(sprite, layer);

                // Creates card and moves
                BuildCard(prototype, cardLayers, card.BaseState, sprite);
                foreach (var layer in cardLayers)
                    TransformLayer(layer, position, rotation, sprite);

            }
            else
            {
                _sprite.LayerMapReserve(sprite, cardLayers[0]);
                // Uses the base layer for the back side
                BuildLayer(cardLayers[0], null, card.CardBack, null, sprite);
                TransformLayer(cardLayers[0], position, rotation, sprite);
            }
            // Moves the stack texture below the left most card
            if (i == 0)
                TransformLayer(CardVisualLayers.Base, position, rotation, sprite);

            if (i == numCards - 1)
                TransformLayer(CardVisualLayers.BaseReverse, position, rotation, sprite);
        }

        if (_examineTooltipOpen is { Visible: true }
            && _examinedEntity == ent.Owner)
        {
            if (((ent.Comp.Fanned && _spriteView?.CurrentCards <= 1)
            || (!ent.Comp.Fanned && _spriteView?.CurrentCards > 1))
            && _playerManager.LocalEntity is { } player)
                OpenInspectUI(player, ent);
            else
                _spriteView?.UpdateCards(ent);
        }
    }

    /// <summary>
    /// Calculates the local position of a card on a fanned arc, given its angle from center. It is shifted downwards 3/4 of radius to center it.
    /// </summary>
    /// <param name="angle">The angle of the card along the fan, in radians, where 0 is centered.</param>
    /// <param name="radius">The radius of the fan's arc.</param>
    /// <returns>The local position offset for the card. In pixel coordinates scale.</returns>
    public static Vector2 FanPosition(float angle, float radius) =>
        new(MathF.Sin(angle) * radius, MathF.Cos(angle) * radius - radius * (3f / 4f));

    /// <summary>
    /// Calculates the radius of the fan arc based on the number of cards.
    /// </summary>
    /// <param name="count">The total number of cards in the fan.</param>
    /// <returns>The fan radius, or 0 if there is only one card, since a single card cannot be fanned.</returns>
    public static float FanRadius(int count) => count <= 1 ? 0f : MathF.Sqrt(count / 20f);

    /// <summary>
    /// Calculates the position and rotation of a card at a given index within a fanned hand,
    /// arranging cards in a semi-circle from left to right.
    /// </summary>
    /// <param name="idx">The index of the card of those to be fanned.</param>
    /// <param name="count">The total number of cards in the hand.</param>
    /// <returns>A tuple containing the card's position and rotation.</returns>
    public static (Vector2, Angle) GetCardPosRot(int idx, int count)
    {
        var radius = FanRadius(count);
        return GetCardPosRot(idx, count, radius);
    }

    /// <summary>
    /// Calculates the position and rotation of a card at a given index within a fanned hand,
    /// arranging cards in a semi-circle from left to right.
    /// </summary>
    /// <param name="idx">The index of the card of those to be fanned.</param>
    /// <param name="count">The total number of cards in the hand.</param>
    /// <param name="radius">The radius of the fan's arc.</param>
    /// <returns>A tuple containing the card's position and rotation.</returns>
    public static (Vector2, Angle) GetCardPosRot(int idx, int count, float radius)
    {
        // Semi-circle from left to right
        float angle = (idx - count / 2.0f + 0.5f) / count * MathF.PI;
        var position = FanPosition(angle, radius);
        var rotation = new Angle(-angle);
        return (position, rotation);
    }

    /// <summary>
    /// Gets the base layer name for a card index
    /// </summary>
    private static string CardBaseLayer(int index) => $"card_{index}_base";

    /// <summary>
    /// Gets a specific non base layer name for a card index
    /// </summary>
    private static string CardSubLayer(int index, int layer) => $"card_{index}_{layer}";

    /// <summary>
    /// Gets the layer names for the sprite layers used for a card.
    /// </summary>
    /// <param name="index">The index of the card of those to be fanned.</param>
    /// <returns> List of layer names</returns>
    private static List<string> CardLayers(int index, int layerCount)
    {
        List<string> list = new();
        list.Add(CardBaseLayer(index));
        for (var i = 0; i < layerCount; i++)
        {
            list.Add(CardSubLayer(index, i));
        }
        return list;
    }

    // Adds sprites to sprite layers and colours them.
    private void BuildCard(
        CardPrototype prototype,
        List<string> cardLayers,
        string baseSprite,
        Entity<SpriteComponent?> sprite
    )
    {
        BuildLayer(cardLayers[0], null, baseSprite, null, sprite);
        var i = 1;
        foreach (var card in prototype.Layers)
        {
            BuildLayer(cardLayers[i], prototype.Sprite, card.State, card.Color ?? prototype.Color, sprite);
            i++;
        }
    }

    private void BuildLayer(string layer, string? rsi, string layerState, Color? layerColor, Entity<SpriteComponent?> sprite)
    {
        if (!_sprite.LayerMapTryGet(sprite, layer, out var layerIndex, logMissing: true))
            return;

        _sprite.LayerSetVisible(sprite, layerIndex, true);
        _sprite.LayerSetColor(sprite, layerIndex, layerColor ?? Color.White);
        if (rsi == null)
            _sprite.LayerSetRsiState(sprite, layerIndex, layerState);
        else
            _sprite.LayerSetSprite(sprite, layer, new SpriteSpecifier.Rsi(new ResPath(rsi), layerState));
    }

    private void TransformLayer(string layer, Vector2 movement, Angle rotation, Entity<SpriteComponent?> sprite)
    {
        if (!_sprite.LayerMapTryGet(sprite, layer, out var layerIndex, logMissing: true))
            return;

        _sprite.LayerSetOffset(sprite, layerIndex, movement);
        _sprite.LayerSetRotation(sprite, layerIndex, rotation);
    }

    private void TransformLayer(Enum layer, Vector2 movement, Angle rotation, Entity<SpriteComponent?> sprite)
    {
        if (!_sprite.LayerMapTryGet(sprite, layer, out var layerIndex, logMissing: true))
            return;

        _sprite.LayerSetOffset(sprite, layerIndex, movement);
        _sprite.LayerSetRotation(sprite, layerIndex, rotation);
    }

    private static void ApplyThreshold(List<int> thresholds, ref int actual, ref int maxCount)
    {
        // We must stop before we run out of thresholds or layers, whichever's smaller.
        maxCount = Math.Min(thresholds.Count + 1, maxCount);
        var newActual = 0;
        foreach (var threshold in thresholds)
        {
            //If our value exceeds threshold, the next layer should be displayed.
            //Note: we must ensure actual <= MaxCount.
            if (actual < threshold || newActual >= maxCount)
                break;

            newActual++;
        }

        actual = newActual;
    }
    protected override void PlayCardAnimation(
        EntityCoordinates donorCoords,
        Angle donorRotation,
        bool donorFlipped,
        EntityCoordinates recipientCoords,
        ProtoId<CardStackPrototype> cardStackId,
        List<CardData> selected,
        bool playOnUser = false
    )
    {
        if (!Timing.IsFirstTimePredicted)
            return;

        // Spawns an invisible client side clone to apply the sprite to for the cards which are being transferred
        var ent = SpawnTempClone(donorFlipped, donorCoords, cardStackId, selected);
        if (ent == EntityUid.Invalid)
            return;

        _storage.PlayPickupAnimation(ent, donorCoords, recipientCoords, donorRotation);
    }

    private EntityUid SpawnTempClone(
        bool donorFlipped,
        EntityCoordinates donorCoords,
        ProtoId<CardStackPrototype> cardStackId,
        List<CardData> selected
    )
    {
        if (!PrototypeManager.Resolve(cardStackId, out var newStack))
            return EntityUid.Invalid;

        var ent = Spawn(newStack.Spawn, donorCoords);
        QueueDel(ent);

        if (
            !TryComp<CardsComponent>(ent, out var cardsComp)
            || !TryComp(ent, out SpriteComponent? spriteComp)
        )
        {
            return EntityUid.Invalid;
        }

        cardsComp.Cards = selected;
        cardsComp.Flipped = donorFlipped;
        _sprite.SetDrawDepth((ent, spriteComp), (int)DrawDepth.BelowMobs);

        if (TryComp<AppearanceComponent>(ent, out var appearance))
        {
            Appearance.SetData(ent, CardVisuals.CardList, GetCardListVisualState(cardsComp), appearance);
            Appearance.SetData(ent, CardVisuals.IsFlipped, cardsComp.Flipped, appearance);

            // Appearance only changes on Update
            // As this clone is deleted shortly after need to update the sprite now
            var ev = new AppearanceChangeEvent
            {
                Component = appearance,
                AppearanceData = new Dictionary<Enum, object>(),
                Sprite = spriteComp,
            };
            RaiseLocalEvent(ent, ref ev);
        }

        _sprite.SetVisible((ent, spriteComp), false);
        return ent;
    }
}
