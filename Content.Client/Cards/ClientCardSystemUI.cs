using System.Linq;
using System.Numerics;
using Content.Client.Examine;
using Content.Client.Gameplay;
using Content.Shared.Cards;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Rounding;
using Content.Shared.Storage.EntitySystems;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using static Robust.Client.UserInterface.Controls.BoxContainer;

namespace Content.Client.Cards;

public sealed partial class CardSystem
{
    private EntityUid _examinedEntity;
    private Popup? _examineTooltipOpen;
    private ScreenCoordinates _popupPos;
    [Dependency] private ExamineSystem _examineSystem = default!;
    [Dependency] private IUserInterfaceManager _userInterfaceManager = default!;
    [Dependency] private IEyeManager _eyeManager = default!;

    private void CloseTooltip()
    {
        if (_examineTooltipOpen != null)
        {
            _examineTooltipOpen.Dispose();
            _examineTooltipOpen = null;
        }
    }
    public void OpenTooltip(EntityUid player, EntityUid target, bool centeredOnCursor = true, bool openAtOldTooltip = true)
    {
        // Close any examine tooltip that might already be opened
        // Before we do that, save its position. We'll prioritize opening any new popups there if
        // openAtOldTooltip is true.
        ScreenCoordinates? oldTooltipPos = _examineTooltipOpen != null ? _popupPos : null;
        CloseTooltip();

        // cache entity for Update function
        _examinedEntity = target;

        const float minWidth = 300;

        if (openAtOldTooltip && oldTooltipPos != null)
        {
            _popupPos = oldTooltipPos.Value;
        }
        else if (centeredOnCursor)
        {
            _popupPos = _userInterfaceManager.MousePositionScaled;
        }
        else
        {
            _popupPos = _eyeManager.CoordinatesToScreen(Transform(target).Coordinates);
            _popupPos = _userInterfaceManager.ScreenToUIPosition(_popupPos);
        }

        // Actually open the tooltip.
        _examineTooltipOpen = new Popup { MaxWidth = 400 };
        _userInterfaceManager.ModalRoot.AddChild(_examineTooltipOpen);
        var panel = new PanelContainer() { Name = "ExaminePopupPanel" };
        panel.AddStyleClass(ExamineSystem.StyleClassEntityTooltip);
        panel.ModulateSelfOverride = Color.LightGray.WithAlpha(0.90f);
        _examineTooltipOpen.AddChild(panel);

        var vBox = new BoxContainer
        {
            Name = "ExaminePopupVbox",
            Orientation = LayoutOrientation.Vertical,
            MaxWidth = _examineTooltipOpen.MaxWidth
        };
        panel.AddChild(vBox);

        var hBox = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            SeparationOverride = 5,
            Margin = new Thickness(6, 0, 6, 0)
        };

        vBox.AddChild(hBox);

        if (HasComp<SpriteComponent>(target))
        {
            var spriteView = new SpriteView
            {
                OverrideDirection = Direction.South,
                SetSize = new Vector2(32, 32)
            };
            spriteView.SetEntity(target);
            hBox.AddChild(spriteView);
        }

        var itemName = FormattedMessage.EscapeText(Identity.Name(target, EntityManager, player));
        var labelMessage = FormattedMessage.FromMarkupPermissive($"[bold]{itemName}[/bold]");
        var label = new RichTextLabel();
        label.SetMessage(labelMessage);
        hBox.AddChild(label);

        panel.Measure(Vector2Helpers.Infinity);
        var size = Vector2.Max(new Vector2(minWidth, 0), panel.DesiredSize);

        _examineTooltipOpen.Open(UIBox2.FromDimensions(_popupPos.Position, size));
    }

    private void AddControlToTooltip(Control control)
    {
        var vBox = _examineTooltipOpen?.GetChild(0).GetChild(0);
        if (vBox == null)
        {
            return;
        }
        vBox.AddChild(control);
    }
}
