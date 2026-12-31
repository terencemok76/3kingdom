using Godot;
using System.Linq;
using System;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private bool IsStandaloneBattleAiTest => _activeCampaign == null;
    private Button? _drillBack;

    private void SetupDrillBack()
    {
        if (!IsStandaloneBattleAiTest || _battleOptionButton == null) return;
        _drillBack = new Button
        {
            Name = "DrillBack", Text = BattleText("ui.back", "Back"),
            CustomMinimumSize = new Vector2(72, 36),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.None
        };
        var row = _battleOptionButton.GetParent();
        row.AddChild(_drillBack);
        row.MoveChild(_drillBack, _battleOptionButton.GetIndex());
        _drillBack.Pressed += ReturnFromDrill;
    }

    private void ReturnFromDrill()
    {
        if (!IsStandaloneBattleAiTest || _drillBack?.Disabled != false) return;
        _drillBack.Disabled = true;
        // Finish dispatching header input before removing the current scene.
        Callable.From(() =>
        {
            GameBootstrap.ReturnToDrills = true;
            var error = GetTree().ChangeSceneToFile(GameplayScenePath);
            if (error == Error.Ok) return;
            GameBootstrap.ReturnToDrills = false;
            _drillBack.Disabled = false;
            GD.PushError($"Cannot return to drills: {error}");
        }).CallDeferred();
    }
    private bool IsBattleDebugAvailable => IsStandaloneBattleAiTest || _activeCampaign != null;
    private bool IsDebugAiStepMode => _isFieldAiRoundStarted && IsBattleDebugAvailable;

    private void ConfigureFieldAiTestControls()
    {
        var debugAvailable = IsBattleDebugAvailable;
        var isAiSide = IsCurrentTurnAiControlled();
        var allActed = HaveAllActingBattlePiecesActed();
        var turnActionsLocked = IsTurnBannerInputLocked() || _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn;

        if (_battleOptionDebugButton != null)
        {
            _battleOptionDebugButton.Visible = debugAvailable;
            _battleOptionDebugButton.Disabled = !debugAvailable;
            _battleOptionDebugButton.Text = BattleText("ui.battle.debug", "Debug");
        }
        if (!debugAvailable && _battleDebugOverlay != null)
        {
            _battleDebugOverlay.Visible = false;
        }

        if (_enableAiButton != null)
        {
            _enableAiButton.Visible = debugAvailable;
            _enableAiButton.Disabled = !debugAvailable || _isBattleFinished || turnActionsLocked || isAiSide;
            _enableAiButton.Text = BattleText("ui.battle.enable_ai", "Enable AI");
        }

        if (_disableAiButton != null)
        {
            _disableAiButton.Visible = debugAvailable;
            _disableAiButton.Disabled = !debugAvailable || _isBattleFinished || turnActionsLocked || !isAiSide;
            _disableAiButton.Text = BattleText("ui.battle.disable_ai", "Disable AI");
        }

        if (_startRoundButton != null)
        {
            _startRoundButton.Visible = debugAvailable;
            _startRoundButton.Disabled = !debugAvailable || _isBattleFinished || turnActionsLocked || _isFieldAiRoundStarted;
            _startRoundButton.Text = BattleText("ui.battle.start_round", "Start Round");
        }

        if (_nextAiButton != null)
        {
            _nextAiButton.Visible = debugAvailable;
            _nextAiButton.Disabled = !debugAvailable || !_isFieldAiRoundStarted || !isAiSide || allActed || _isBattleFinished || turnActionsLocked;
            _nextAiButton.Text = BattleText("ui.battle.next_ai", "Next");
            _nextAiButton.TooltipText = !_isFieldAiRoundStarted
                ? BattleText("ui.battle.next_ai_start_round_hint", "Start the round first.")
                : !isAiSide
                    ? BattleText("ui.battle.next_ai_enable_hint", "Enable AI for the current side, then click Next.")
                    : string.Empty;
        }

        if (_attackerOneDayFoodButton != null)
        {
            _attackerOneDayFoodButton.Visible = debugAvailable;
            _attackerOneDayFoodButton.Disabled = !debugAvailable || _isBattleFinished;
            _attackerOneDayFoodButton.Text = BattleText("ui.battle.test_attacker_food_1_day", "Attacker Food: 1d");
        }

        if (_defenderOneDayFoodButton != null)
        {
            _defenderOneDayFoodButton.Visible = debugAvailable;
            _defenderOneDayFoodButton.Disabled = !debugAvailable || _isBattleFinished;
            _defenderOneDayFoodButton.Text = BattleText("ui.battle.test_defender_food_1_day", "Defender Food: 1d");
        }

        if (_monthlyBattleLimitOneDayButton != null)
        {
            _monthlyBattleLimitOneDayButton.Visible = debugAvailable;
            _monthlyBattleLimitOneDayButton.Disabled = !debugAvailable || _isBattleFinished || _debugMonthlyBattleDayLimit > 0;
            _monthlyBattleLimitOneDayButton.Text = _debugMonthlyBattleDayLimit > 0
                ? BattleText("ui.battle.test_month_limit_1_day_enabled", "Month limit: 1 day queued")
                : BattleText("ui.battle.test_month_limit_1_day", "Month limit: 1 day");
            _monthlyBattleLimitOneDayButton.TooltipText = BattleText(
                "ui.battle.test_month_limit_1_day_hint",
                "End the next completed battle day and continue next month.");
        }

        if (_reinforcementEntranceDebugButton != null)
        {
            _reinforcementEntranceDebugButton.Visible = _activeCampaign != null;
            _reinforcementEntranceDebugButton.Disabled = _isBattleFinished || turnActionsLocked;
            _reinforcementEntranceDebugButton.Text = _debugBlockReinforcementEntrances
                ? BattleText("ui.battle.debug_entrance_blocked", "Reinforcement entrances: blocked")
                : BattleText("ui.battle.debug_entrance_open", "Reinforcement entrances: open");
        }
        if (_reinforcementArrivalDebugButton != null)
        {
            _reinforcementArrivalDebugButton.Visible = _activeCampaign != null;
            _reinforcementArrivalDebugButton.Disabled = _isBattleFinished || turnActionsLocked ||
                _activeCampaign?.Reinforcements.Exists(order => order.Status == ThreeKingdom.Data.ReinforcementStatus.Traveling && order.RemainingBattleDays > 1) != true;
            _reinforcementArrivalDebugButton.Text = BattleText("ui.battle.debug_reinforcements_one_day", "Reinforcements: 1 day");
        }
        if (_pauseCampaignAiDebugButton != null)
        {
            _pauseCampaignAiDebugButton.Visible = _activeCampaign != null;
            _pauseCampaignAiDebugButton.Disabled = _isBattleFinished || turnActionsLocked;
            _pauseCampaignAiDebugButton.Text = _debugPauseCampaignAi
                ? BattleText("ui.battle.debug_enemy_ai_paused", "Enemy AI: paused (debug)")
                : BattleText("ui.battle.debug_enemy_ai_running", "Enemy AI: automatic");
        }

        if (_endTurnButton != null && (IsStandaloneBattleAiTest || IsDebugAiStepMode))
        {
            _endTurnButton.Disabled = !_isFieldAiRoundStarted || _isBattleFinished || turnActionsLocked;
        }

        if (_drillAction == null || _aiRoundStatusLabel == null) return;
        if (IsManualBattleTurn())
        {
            RefreshPatrolButton();
            return;
        }
        _drillAction.Visible = IsStandaloneBattleAiTest && !_isBattleFinished;
        _aiRoundStatusLabel.Text = string.Empty;
        if (!_drillAction.Visible) return;

        var started = _isFieldAiRoundStarted;
        _drillAction.Text = started
            ? BattleText("ui.battle.next_ai", "Next")
            : BattleText("ui.battle.start_round", "Start Round");
        _drillAction.Disabled = turnActionsLocked || (started && (!isAiSide || allActed));
        var hint = turnActionsLocked ? BattleText("ui.battle.drill_wait", "AI drill · Preparing turn…")
            : !started ? BattleText("ui.battle.drill_start", "AI drill · Press Start Round")
            : !isAiSide ? BattleText("ui.battle.drill_manual", "Manual · Select your unit")
            : allActed ? BattleText("ui.battle.drill_end", "Done · Press End Turn")
            : BattleText("ui.battle.drill_step", "AI drill · Next runs one action");
        _aiRoundStatusLabel.Text = hint;
        _drillAction.TooltipText = hint;
    }

    private Button? _drillAction;

    private void OnDrillActionPressed()
    {
        if (IsManualBattleTurn())
        {
            CycleIdleUnit(1);
            return;
        }
        if (!IsStandaloneBattleAiTest || _drillAction?.Disabled != false ||
            _battleDebugOverlay?.Visible == true || _battleOptionOverlay?.Visible == true ||
            _battleResultOverlay?.Visible == true) return;
        if (_isFieldAiRoundStarted) OnNextAiButtonPressed();
        else OnStartRoundButtonPressed();
    }

    private void OnBattleDebugButtonPressed()
    {
        if (!IsBattleDebugAvailable)
        {
            return;
        }

        RefreshDebugNoLossOfficers();
        ConfigureFieldAiTestControls();
        RefreshBattleDebugDialogText();
        if (_battleDebugOverlay != null)
        {
            _battleDebugOverlay.Visible = true;
        }
    }

    private void RefreshDebugNoLossOfficers()
    {
        if (_debugNoLossOfficer == null) return;
        var previousIndex = _debugNoLossOfficer.Selected;
        var previous = previousIndex >= 0 && previousIndex < _debugNoLossChoices.Count
            ? _debugNoLossChoices[previousIndex] : ((int, string)?)null;
        _debugNoLossOfficer.Clear();
        _debugNoLossChoices.Clear();
        foreach (var unit in _occupantsByGrid.Values.SelectMany(units => units)
                     .Where(unit => unit.Category == CategoryUnit && !string.IsNullOrWhiteSpace(unit.OfficerName))
                     .OrderBy(unit => unit.TeamName).ThenBy(unit => unit.OfficerName))
        {
            var key = (unit.FactionId, unit.OfficerName);
            if (_debugNoLossChoices.Contains(key)) continue;
            _debugNoLossChoices.Add(key);
            _debugNoLossOfficer.AddItem($"{FormatTeamName(unit.TeamName)} · {FormatOfficerName(unit.OfficerName)}");
        }
        if (previous.HasValue && _debugNoLossChoices.IndexOf(previous.Value) is var selected && selected >= 0)
            _debugNoLossOfficer.Select(selected);
        RefreshDebugNoLossButton();
    }

    private void RefreshDebugNoLossButton()
    {
        if (_debugNoLossToggle == null || _debugNoLossOfficer == null) return;
        var index = _debugNoLossOfficer.Selected;
        var valid = index >= 0 && index < _debugNoLossChoices.Count;
        _debugNoLossToggle.Disabled = !valid || _isBattleFinished;
        var enabled = valid && _debugNoLossOfficers.Contains(_debugNoLossChoices[index]);
        _debugNoLossToggle.Text = BattleText(enabled ? "ui.battle.debug_no_loss_on" : "ui.battle.debug_no_loss_off", enabled ? "No troop loss: ON" : "No troop loss: OFF");
    }

    private void ToggleDebugNoLoss()
    {
        if (_debugNoLossOfficer == null || _isBattleFinished) return;
        var index = _debugNoLossOfficer.Selected;
        if (index < 0 || index >= _debugNoLossChoices.Count) return;
        var key = _debugNoLossChoices[index];
        if (!_debugNoLossOfficers.Add(key)) _debugNoLossOfficers.Remove(key);
        RefreshDebugNoLossButton();
        AppendBattleLog(key.OfficerName, "Debug", $"No troop loss: {(_debugNoLossOfficers.Contains(key) ? "ON" : "OFF")}");
    }

    private void HideBattleDebugDialog()
    {
        _isDraggingBattleDebugDialog = false;
        if (_battleDebugOverlay != null)
        {
            _battleDebugOverlay.Visible = false;
        }
    }

    // The draggable debugger is non-modal for map clicks, but retains keyboard shortcuts.
    private bool DebugPanelOwnsInput(InputEvent? input) =>
        _battleDebugOverlay?.Visible == true &&
        (input is not InputEventMouse mouse || _isDraggingBattleDebugDialog ||
         _battleDebugPanel?.GetGlobalRect().HasPoint(mouse.GlobalPosition) == true ||
         _debugNoLossOfficer?.GetPopup().Visible == true);

    private void HandleBattleDebugDialogInput(InputEvent @event)
    {
        if (_battleDebugOverlay?.Visible != true || _battleDebugPanel == null)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton mouseButton when mouseButton.ButtonIndex == MouseButton.Left:
                if (mouseButton.Pressed)
                {
                    if (_battleDebugTitleBar?.GetGlobalRect().HasPoint(mouseButton.GlobalPosition) == true &&
                        !(_battleDebugCloseButton?.GetGlobalRect().HasPoint(mouseButton.GlobalPosition) ?? false))
                    {
                        _isDraggingBattleDebugDialog = true;
                        _battleDebugDialogDragOffset = mouseButton.GlobalPosition - _battleDebugPanel.Position;
                        GetViewport().SetInputAsHandled();
                    }
                }
                else
                {
                    if (_isDraggingBattleDebugDialog) GetViewport().SetInputAsHandled();
                    _isDraggingBattleDebugDialog = false;
                }

                break;
            case InputEventMouseMotion mouseMotion when _isDraggingBattleDebugDialog:
                _battleDebugPanel.Position = ClampBattleDebugDialogPosition(
                    mouseMotion.GlobalPosition - _battleDebugDialogDragOffset,
                    _battleDebugPanel.Size);
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private Vector2 ClampBattleDebugDialogPosition(Vector2 desiredPosition, Vector2 panelSize)
    {
        var viewportSize = GetViewportRect().Size;
        return new Vector2(
            Mathf.Clamp(desiredPosition.X, 0.0f, Mathf.Max(0.0f, viewportSize.X - panelSize.X)),
            Mathf.Clamp(desiredPosition.Y, 0.0f, Mathf.Max(0.0f, viewportSize.Y - panelSize.Y)));
    }

    private void RefreshBattleDebugDialogText()
    {
        if (_debugAddCityGuard != null)
        {
            _debugAddCityGuard.Visible = _activeCampaign?.Stage == CampaignStage.FieldBattle;
            _debugAddCityGuard.Disabled = _isBattleFinished || _activeCampaign?.Stage != CampaignStage.FieldBattle;
            _debugAddCityGuard.Text = BattleText("ui.battle.debug_add_city_guard", "Test: add inner city defender");
        }
        if (_battleOptionDebugButton != null)
        {
            _battleOptionDebugButton.Text = BattleText("ui.battle.debug", "Debug");
        }
        if (_battleDebugTitleLabel != null)
        {
            _battleDebugTitleLabel.Text = BattleText("ui.battle.debug_title", "Battle Debug");
        }
    }

    private void DebugAddCityGuard()
    {
        var world = CampaignRuntimeContext.World;
        var campaign = _activeCampaign;
        var city = world?.GetCity(campaign?.TargetCityId ?? 0);
        var faction = world?.GetFaction(campaign?.DefenderFactionId ?? 0);
        if (world == null || campaign?.Stage != CampaignStage.FieldBattle || city == null || faction == null ||
            city.OwnerFactionId != faction.Id || city.InfantryTroops <= 0 || _isBattleFinished)
            return;
        var officer = faction.OfficerIds.Select(world.GetOfficer).FirstOrDefault(o => o != null &&
            o.CityId != city.Id && o.CaptiveFactionId <= 0 && o.Appointments.Count == 0 &&
            o.IsAliveIn(world.Year) &&
            world.GetCity(o.CityId)?.OwnerFactionId == faction.Id &&
            !BattleCampaignService.IsOfficerCommitted(world, o.Id) &&
            !OfficerAvailabilityRules.IsTravelingWithLogistics(world, o.Id) &&
            !(o.LastAssignedYear == world.Year && o.LastAssignedMonth == world.Month) &&
            !world.PendingCommands.Any(command => command.OfficerIds.Contains(o.Id)));
        if (officer == null)
        {
            AppendBattleLog("Debug", "Debug", "No available defender to add to the inner city.");
            return;
        }
        var count = Math.Min(200, city.InfantryTroops);
        world.InternalAffairsSchedules.RemoveAll(schedule => schedule.OfficerId == officer.Id);
        world.GetCity(officer.CityId)?.OfficerIds.Remove(officer.Id);
        officer.CityId = city.Id;
        if (!city.OfficerIds.Contains(officer.Id)) city.OfficerIds.Add(officer.Id);
        city.InfantryTroops -= count;
        campaign.Teams.Add(new CampaignBattleTeamData
        {
            Id = campaign.Teams.Select(team => team.Id).DefaultIfEmpty(0).Max() + 1,
            FactionId = faction.Id, Side = CampaignBattleSide.Defender,
            ControllerType = faction.IsPlayer ? CampaignControllerType.Player : CampaignControllerType.Ai,
            OfficerId = officer.Id, TroopType = TroopType.Infantry, ActiveTroops = count,
            MaximumTroops = count, OriginCityId = city.Id, Location = CampaignTeamLocation.InnerCity
        });
        var participant = campaign.Participants.FirstOrDefault(p => p.FactionId == faction.Id && p.Side == CampaignBattleSide.Defender);
        if (participant != null) participant.TroopsCommitted += count;
        AppendBattleLog("Debug", "Debug", $"Added inner city defender {officer.NameZhHant}: {count} infantry from the city.");
    }

    private void OnEnableAiButtonPressed()
    {
        if (!IsBattleDebugAvailable || _isBattleFinished || IsTurnBannerInputLocked() || _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn)
        {
            return;
        }

        _aiControlledSides |= GetCurrentAiSideFlag();
        AppendBattleLog(GetCurrentTurnSideName(), "AI", "AI control enabled for this side.");
        ConfigureHud();
        RefreshBattleLogPanel();
    }

    private void OnDisableAiButtonPressed()
    {
        if (!IsBattleDebugAvailable || _isBattleFinished || IsTurnBannerInputLocked() || _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn)
        {
            return;
        }

        _aiControlledSides &= ~GetCurrentAiSideFlag();
        AppendBattleLog(GetCurrentTurnSideName(), "AI", BattleText("log.ai_control_disabled", "AI control disabled for this side."));
        ConfigureHud();
        RefreshBattleLogPanel();
    }

    private void OnStartRoundButtonPressed()
    {
        if (!IsBattleDebugAvailable || _isFieldAiRoundStarted || _isBattleFinished || IsTurnBannerInputLocked() || _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn)
        {
            return;
        }

        _actedByMarkerThisRound.Clear();
        _orderedThisTurn.Clear();
        _strategyUsedByMarkerThisTurn.Clear();
        _supplyUsedByMarkerThisTurn.Clear();
        _chargeUsedByMarkerThisTurn.Clear();
        _isFieldAiRoundStarted = true;
        if (_activeCampaign != null)
        {
            // Match the standalone field-battle test: Debug owns both sides until the
            // tester explicitly disables AI for the side currently taking its turn.
            _aiControlledSides = BattleAiControlledSides.Attacker | BattleAiControlledSides.Defender;
            AppendBattleLog(GetCurrentTurnSideName(), "AI", BattleText("log.debug_round_started", "Debug round started: AI control enabled for both sides."));
        }
        AppendBattleLog(GetCurrentTurnSideName(), "Round", BattleFormat("log.round_started", "Round started. Controller: {0}.", IsCurrentTurnAiControlled() ? BattleText("log.controller_ai_review", "AI (step review)") : BattleText("log.controller_player", "Player")));
        if (IsCurrentTurnAiControlled())
        {
            AppendBattleLog(GetCurrentTurnSideName(), "AI", BuildAiOpeningPlanLog());
        }
        ConfigureHud();
        RefreshBattleLogPanel();
        RefreshInfoPanel();
        RefreshHighlights();
    }

    private void OnNextAiButtonPressed()
    {
        if (!IsBattleDebugAvailable || !_isFieldAiRoundStarted || !IsCurrentTurnAiControlled() || _isBattleFinished || IsTurnBannerInputLocked())
        {
            return;
        }

        ExecuteOneAiAction();
        if (HaveAllActingBattlePiecesActed())
        {
            AppendBattleLog(GetCurrentTurnSideName(), "AI", BattleText("log.ai_all_acted", "All AI battle teams have acted. Player: click End Turn."));
        }

        ConfigureHud();
        RefreshBattleLogPanel();
        RefreshInfoPanel();
        RefreshHighlights();
    }

    private void OnAttackerOneDayFoodButtonPressed()
    {
        SetTeamFoodForAiTest(TeamAInfo.Name);
    }

    private void OnDefenderOneDayFoodButtonPressed()
    {
        SetTeamFoodForAiTest(TeamBInfo.Name);
    }

    private void OnMonthlyBattleLimitOneDayButtonPressed()
    {
        if (!IsBattleDebugAvailable || _isBattleFinished || _debugMonthlyBattleDayLimit > 0)
        {
            return;
        }

        _debugMonthlyBattleDayLimit = _activeCampaign?.BattleDaysThisMonth + 1 ?? _battleDateDay;
        AppendBattleLog(
            "Battle",
            "Debug",
            BattleText(
                "log.debug_month_limit_1_day",
                "Debug: the next completed battle day reaches this month's limit; the campaign will continue next month."));
        ConfigureHud();
        ConfigureFieldAiTestControls();
        RefreshBattleLogPanel();
    }

    private void OnReinforcementEntranceDebugButtonPressed()
    {
        if (_activeCampaign == null || _isBattleFinished || IsTurnBannerInputLocked() ||
            _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn) return;
        _debugBlockReinforcementEntrances = !_debugBlockReinforcementEntrances;
        AppendBattleLog("Battle", "Debug", _debugBlockReinforcementEntrances
            ? BattleText("log.debug_entrance_blocked", "Debug: reinforcement entrances blocked until reopened.")
            : BattleText("log.debug_entrance_open", "Debug: reinforcement entrances reopened; retrying reserve deployment."));
        if (!_debugBlockReinforcementEntrances) RetryCampaignReinforcementDeploymentForDebug();
        ConfigureFieldAiTestControls();
        RefreshBattleLogPanel();
    }

    private void OnPauseCampaignAiDebugButtonPressed()
    {
        if (_activeCampaign == null || _isBattleFinished || IsTurnBannerInputLocked() ||
            _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn) return;
        _debugPauseCampaignAi = !_debugPauseCampaignAi;
        AppendBattleLog("Battle", "Debug", _debugPauseCampaignAi
            ? BattleText("log.debug_enemy_ai_paused", "Debug: enemy AI paused; end its turns manually.")
            : BattleText("log.debug_enemy_ai_running", "Debug: enemy AI automatic turns resumed."));
        ConfigureFieldAiTestControls();
        RefreshBattleLogPanel();
        if (!_debugPauseCampaignAi) TryStartCampaignAiTurn();
    }

    private void OnReinforcementArrivalDebugButtonPressed()
    {
        if (_activeCampaign == null || _isBattleFinished || IsTurnBannerInputLocked() ||
            _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn) return;
        foreach (var order in _activeCampaign.Reinforcements)
            if (order.Status == ThreeKingdom.Data.ReinforcementStatus.Traveling && order.RemainingBattleDays > 1)
                order.RemainingBattleDays = 1;
        AppendBattleLog("Battle", "Debug", BattleText("log.debug_reinforcements_one_day", "Debug: traveling reinforcements arrive after one battle day."));
        ConfigureFieldAiTestControls();
        RefreshBattleLogPanel();
    }

    private void SetTeamFoodForAiTest(string teamName)
    {
        if (!IsBattleDebugAvailable || _isBattleFinished)
        {
            return;
        }

        var foodForOneDay = CalculateDailyFoodNeed(GetTeamActiveTroops(teamName));
        ApplyTeamResourceDelta(teamName, 0, foodForOneDay - GetTeamFood(teamName));
        AppendBattleLog(teamName, "AI Test", $"Food test: set {FormatTeamName(teamName)} food to {foodForOneDay:N0} (1 day of current active-troop upkeep).");
        ConfigureHud();
        RefreshBattleLogPanel();
    }
}
