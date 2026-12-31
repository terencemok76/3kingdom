using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    // Movement is not terminal for the player. Keep reminder state out of AI/action eligibility.
    private readonly HashSet<BattlePieceMarker> _orderedThisTurn = new();
    private bool _patrolDirty;
    private ColorRect? _turnReview;

    private bool IsManualBattleTurn() => !_isBattleFinished && !IsCurrentTurnManagedByAi() &&
        !_isResolvingCampaignAiTurn && (!IsStandaloneBattleAiTest || _isFieldAiRoundStarted);

    private bool BattleOverlayOpen(InputEvent? input = null) => _battleOptionOverlay?.Visible == true ||
        DebugPanelOwnsInput(input) || _battleResultOverlay?.Visible == true ||
        _campaignSaveLoadOverlay?.Visible == true ||
        GetViewport().GetEmbeddedSubwindows().Any(w => w.Visible);

    private bool CanPatrol() => IsManualBattleTurn() && !IsTurnBannerInputLocked() &&
        !BattleOverlayOpen() && _turnReview == null && !_rightHeld && !_isDraggingCommandMenu &&
        !_isDraggingTileInfoPanel && !_isResizingTileInfoPanel &&
        !_isDraggingBattleLog && !_isResizingBattleLog && !GetViewport().GuiIsDragging();

    private List<(BattleGridKey Grid, BattleOccupantInfo Occupant)> IdleUnits() =>
        GetActingBattlePieces().Where(entry =>
        {
            var unit = entry.Occupant;
            return unit.Marker is { } marker && unit.HitPoints > 0 && IsPlayerControllableCurrentTurnPiece(unit) &&
                !HasUnitActed(unit) && !_orderedThisTurn.Contains(marker) &&
                !_strategyUsedByMarkerThisTurn.Contains(marker) && !_supplyUsedByMarkerThisTurn.Contains(marker) &&
                !_chargeUsedByMarkerThisTurn.Contains(marker);
        }).OrderBy(e => e.Grid.Y).ThenBy(e => e.Grid.X).ThenBy(e => e.Grid.Level).ToList();

    private void RefreshPatrolButton()
    {
        _patrolDirty = false;
        if (!IsManualBattleTurn() || _drillAction == null || _aiRoundStatusLabel == null) return;
        var count = IdleUnits().Count;
        _drillAction.Visible = true;
        _drillAction.Text = BattleFormat("ui.battle.patrol_idle", "Idle {0}", count);
        _drillAction.Disabled = count == 0 || IsTurnBannerInputLocked();
        _drillAction.TooltipText = BattleText("ui.battle.patrol_help", "Cycle your units without a move or order. N next, P previous, Ctrl + Enter end turn.");
        _aiRoundStatusLabel.Text = count > 0 ? BattleText("ui.battle.patrol_keys", "N Next · P Previous") : "";
    }

    private bool HandlePatrolKey(InputEventKey key)
    {
        if (!key.Pressed || key.Echo || key.AltPressed || key.MetaPressed || key.ShiftPressed ||
            GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit || !CanPatrol()) return false;
        if (key.CtrlPressed)
        {
            if (key.Keycode != Key.Enter || _endTurnButton?.Disabled != false ||
                _commandMode is not (BattleCommandMode.None or BattleCommandMode.AwaitingCommand)) return false;
            OnEndTurnButtonPressed();
            return true;
        }
        if (key.Keycode == Key.Escape) return BackFromBattleCommand();
        if (key.Keycode == Key.C && _selectedUnitGrid is { } grid)
        {
            FocusCameraOnBattleGrid(grid);
            if (_commandMenu?.Visible == true) ShowUnitMenu(grid);
            return true;
        }
        if (key.Keycode is not (Key.N or Key.P)) return false;
        CycleIdleUnit(key.Keycode == Key.N ? 1 : -1);
        return true;
    }

    private void CycleIdleUnit(int direction)
    {
        if (!CanPatrol()) return;
        if (_commandMode is not (BattleCommandMode.None or BattleCommandMode.AwaitingCommand))
        {
            AppendBattleLog(GetCurrentTurnSideName(), "Turn", BattleText("ui.battle.patrol_cancel", "Press Esc to cancel targeting before cycling units."));
            RefreshBattleLogPanel();
            return;
        }
        var units = IdleUnits();
        if (units.Count == 0) return;
        var index = units.FindIndex(e => e.Occupant.Marker == _selectedUnit?.Marker);
        if (index < 0) index = direction > 0 ? -1 : 0;
        var next = units[(index + direction + units.Count) % units.Count];
        FocusIdleUnit(next.Grid, next.Occupant);
    }

    private void FocusIdleUnit(BattleGridKey grid, BattleOccupantInfo unit)
    {
        CancelCommandAction(clearSelection: true);
        _selectedGrid = grid.Grid;
        _selectedGridKey = grid;
        _selectedUnitGrid = grid;
        _selectedUnit = unit;
        _commandMode = BattleCommandMode.AwaitingCommand;
        FocusCameraOnBattleGrid(grid);
        ShowCommandMenu(new Vector2(24, 230));
        RefreshCoordinateLabel();
        RefreshInfoPanel();
        RefreshHighlights();
    }

    private void CloseTurnReview()
    {
        _turnReview?.Hide();
        _turnReview?.QueueFree();
        _turnReview = null;
    }

    private void ShowTurnReview(List<(BattleGridKey Grid, BattleOccupantInfo Occupant)> idle)
    {
        _turnReview = new ColorRect
        {
            Name = "TurnReview", ZIndex = 195, Color = new Color("090807a6"), MouseFilter = Control.MouseFilterEnum.Stop
        };
        GetNode<CanvasLayer>("UiLayer").AddChild(_turnReview);
        _turnReview.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var center = new CenterContainer();
        _turnReview.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer();
        var style = new StyleBoxFlat { BgColor = new Color("1c1915"), BorderColor = new Color("b79355"),
            ContentMarginLeft = 26, ContentMarginRight = 26, ContentMarginTop = 22, ContentMarginBottom = 22 };
        style.SetCornerRadiusAll(10);
        style.SetBorderWidthAll(2);
        panel.AddThemeStyleboxOverride("panel", style);
        center.AddChild(panel);
        var body = new VBoxContainer { CustomMinimumSize = new Vector2(660, 0) };
        body.AddThemeConstantOverride("separation", 16);
        panel.AddChild(body);
        void LabelLine(string text, int size, string color)
        {
            var line = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
            line.AddThemeFontSizeOverride("font_size", size);
            line.AddThemeColorOverride("font_color", new Color(color));
            body.AddChild(line);
        }
        LabelLine(BattleFormat("ui.battle.patrol_title", "{0} units have not acted", idle.Count), 28, "f4d495");
        LabelLine(BattleText("ui.battle.patrol_hint", "Select a unit to give orders, or end the turn to skip these units."), 19, "e3daca");
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, Math.Min(6, idle.Count) * 52),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(list);
        Button AddButton(Container parent, string text, string color, Action pressed)
        {
            var button = new Button { Text = text, CustomMinimumSize = new Vector2(0, 48),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
            ApplyBattleHudButtonStyle(button, new Color(color), new Color("ac8852"));
            button.AddThemeFontSizeOverride("font_size", 19);
            button.Pressed += pressed;
            parent.AddChild(button);
            return button;
        }
        foreach (var (grid, unit) in idle)
        {
            var stats = BattleFormat("ui.battle.patrol_stats", "Energy {0}   Move {1}", unit.Energy, GetAvailableMoveRange(unit));
            var row = AddButton(list, $"   {FormatLogUnit(unit)}    {grid}      {stats}", "302923", () =>
            {
                CloseTurnReview();
                if (!CanPatrol()) return;
                var current = IdleUnits().FirstOrDefault(e => e.Occupant.Marker == unit.Marker);
                if (current.Occupant != null) FocusIdleUnit(current.Grid, current.Occupant);
            });
            row.Alignment = HorizontalAlignment.Left;
            row.TooltipText = FormatBattleStatus(unit);
        }
        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 12);
        body.AddChild(actions);
        AddButton(actions, BattleText("ui.battle.patrol_resume", "Back  Esc"), "3a332c", CloseTurnReview);
        AddButton(actions, BattleText("ui.battle.patrol_next", "Next unit  N"), "154742", ReviewNextUnit);
        AddButton(actions, BattleText("ui.battle.patrol_finish", "End turn anyway"), "742e22", () =>
        {
            CloseTurnReview();
            if (CanPatrol()) FinishBattleSide();
        });
    }

    private void ReviewNextUnit()
    {
        CloseTurnReview();
        if (!CanPatrol()) return;
        CancelCommandAction(clearSelection: false);
        CycleIdleUnit(1);
    }
}
