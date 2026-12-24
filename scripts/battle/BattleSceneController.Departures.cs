using Godot;
using System.Collections.Generic;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private enum UnitExit { Rout, DuelLoss, Captured, Retreat, Arrival }
    private readonly List<Control> _exitCards = new();
    private string _lastExit = "";

    private void ShowUnitExit(BattleOccupantInfo unit, BattleGridKey grid, UnitExit reason)
    {
        var officer = IsGeneralCountedPiece(unit.Category, unit.OfficerName);
        var name = officer ? FormatOfficerName(unit.OfficerName) : FormatTroopType(unit.TroopType);
        var side = FormatTeamName(unit.TeamName);
        var (title, color) = reason switch
        {
            UnitExit.Arrival => (BattleText("ui.battle.exit_arrive", "Arrived"), "98edbc"),
            UnitExit.Retreat => (BattleText("ui.battle.exit_retreat", "Withdrew"), "93d6fc"),
            UnitExit.Captured => (BattleText("ui.battle.exit_capture", "Officer captured"), "ffd578"),
            UnitExit.DuelLoss => (BattleText("ui.battle.exit_duel", "Duel lost"), "ffae86"),
            _ when unit.Category == CategorySiegeEngine || unit.TroopType == TroopSupplyCart =>
                (BattleText("ui.battle.exit_wreck", "Equipment destroyed"), "ffae86"),
            _ => (BattleText("ui.battle.exit_rout", "Unit routed"), "ff957d")
        };
        var detail = $"{side} · {name}";
        if (officer) detail += $" · {FormatTroopType(unit.TroopType)}";
        var leaving = reason is UnitExit.Arrival or UnitExit.Retreat;
        if (!leaving)
            AppendBattleLog(unit, reason == UnitExit.Captured ? "Capture" : "Destroy",
                reason == UnitExit.Captured ? detail : $"{title} · {detail}");
        if (!IsVisibleToCurrentTurnSide(unit) || _retreatNotice == null) return;

        _lastExit = $"{title} · {side} · {name}";
        var tint = new Color(color);
        PlayExitMark(grid, leaving, tint);
        var card = (Control)_retreatNotice.Duplicate();
        _retreatNotice.GetParent().AddChild(card);
        card.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        card.Size = new Vector2(410, 100);
        card.MouseFilter = Control.MouseFilterEnum.Ignore;
        var margin = card.GetNode<MarginContainer>("Margin");
        margin.MouseFilter = Control.MouseFilterEnum.Ignore;
        var label = margin.GetNode<Label>("Label");
        label.HorizontalAlignment = HorizontalAlignment.Left;
        label.VerticalAlignment = VerticalAlignment.Bottom;
        label.AddThemeFontSizeOverride("font_size", 17);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        label.Text = detail;
        var portrait = officer ? GetOfficerPortraitTexture(unit) : null;
        if (portrait != null)
        {
            margin.AddThemeConstantOverride("margin_left", 104);
            card.AddChild(new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                Texture = portrait, Position = new Vector2(18, 13), Size = new Vector2(74, 74),
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                MouseFilter = Control.MouseFilterEnum.Ignore
            });
        }
        var heading = new Label { Text = title, VerticalAlignment = VerticalAlignment.Top };
        heading.AddThemeFontSizeOverride("font_size", 24);
        heading.AddThemeColorOverride("font_color", tint);
        var stack = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        stack.AddThemeConstantOverride("separation", 0);
        margin.AddThemeConstantOverride("margin_top", 12);
        margin.AddThemeConstantOverride("margin_bottom", 12);
        margin.AddChild(stack);
        stack.AddChild(heading);
        label.Reparent(stack, false);
        if (_exitCards.Count >= 3)
        {
            _exitCards[0].QueueFree();
            _exitCards.RemoveAt(0);
        }
        _exitCards.Add(card);
        ArrangeExitCards();
        card.Visible = true;
        card.Position += Vector2.Left * 44;
        card.Modulate = Colors.Transparent;
        var tween = card.CreateTween();
        tween.TweenProperty(card, "position:x", 30f, 0.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(card, "modulate", Colors.White, 0.16);
        tween.TweenInterval(2.05);
        tween.TweenProperty(card, "modulate:a", 0f, 0.28);
        tween.TweenCallback(Callable.From(() =>
        {
            _exitCards.Remove(card);
            card.QueueFree();
            ArrangeExitCards();
        }));
    }

    private void ArrangeExitCards()
    {
        var top = _topBar?.Visible == true ? _topBar.GetGlobalRect().End.Y + 12 : 18;
        if (_officerSpeechOverlay?.Visible == true)
            top = Mathf.Max(top, _officerSpeechOverlay.GetGlobalRect().End.Y + 6);
        for (var i = 0; i < _exitCards.Count; i++)
            _exitCards[i].Position = new Vector2(30, top + 104 * i);
    }

    private void PlayExitMark(BattleGridKey grid, bool leaving, Color tint)
    {
        if (_battleDepthLayer == null) return;
        var mark = new Node2D { Position = GetMarkerPosition(grid), ZIndex = 523 };
        _battleDepthLayer.AddChild(mark);
        var t = 0f;
        mark.Draw += () =>
        {
            var rise = 1 - (1 - t) * (1 - t);
            if (leaving)
            {
                for (int i = 0; i < 3; i++)
                {
                    var tip = Vector2.Up * (8 + 30 * rise + i * 10);
                    mark.DrawPolyline(new[] { tip + new Vector2(-13, 6), tip, tip + new Vector2(13, 6) },
                        new Color(tint, 1 - i * 0.22f), 4, true);
                }
                return;
            }
            for (var i = 0; i < 10; i++)
            {
                var offset = Vector2.Right.Rotated(i * 2.4f) * new Vector2(44, 16) * rise;
                offset.Y -= (i % 3 + 1) * 5 * rise;
                mark.DrawCircle(offset, 5 + rise * 7, new Color(0.85f, 0.72f, 0.54f, 0.46f));
            }
            var pole = Vector2.Up.Rotated(1.42f * t * t) * 44;
            mark.DrawLine(Vector2.Zero, pole, new Color("513826"), 4, true);
            mark.DrawColoredPolygon(new[] { pole, pole * 0.55f, pole * 0.76f + pole.Rotated(-Mathf.Pi / 2) * 0.61f }, tint);
        };
        var animation = mark.CreateTween();
        animation.TweenMethod(Callable.From<float>(v => { t = v; mark.QueueRedraw(); }), 0f, 1f, 0.72);
        animation.Parallel().TweenProperty(mark, "modulate:a", 0f, 0.32).SetDelay(0.4);
        animation.TweenCallback(Callable.From(mark.QueueFree));
    }
}
