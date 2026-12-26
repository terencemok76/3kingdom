using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private void ResolveBattleStatusAtTurnStart(string actingSideName)
    {
        foreach (var (grid, occupants) in _occupantsByGrid.ToList())
        {
            foreach (var unit in occupants.ToList())
            {
                if (unit.TeamName != actingSideName || unit.Category != CategoryUnit)
                {
                    continue;
                }

                var currentUnit = unit;
                if (IsMessed(currentUnit))
                {
                    currentUnit = ApplyMessDesertion(grid, currentUnit);
                }

                if (currentUnit.HitPoints <= 0)
                {
                    continue;
                }

                TryApplyLowMoraleMessAtTurnStart(grid, currentUnit);
            }
        }
    }

    private void ResolveBattleStatusAtTurnEnd(string endingSideName)
    {
        foreach (var (grid, occupants) in _occupantsByGrid.ToList())
        {
            foreach (var unit in occupants.ToList())
            {
                if (unit.TeamName != endingSideName || !IsMessed(unit))
                {
                    continue;
                }

                var updatedUnit = unit with { MessTurns = Math.Max(0, unit.MessTurns - 1) };
                ReplaceOccupantAtGrid(grid, unit, updatedUnit);
                if (_selectedUnit == unit)
                {
                    _selectedUnit = updatedUnit;
                }
            }
        }

        ResolveBuildingRestAtTurnEnd(endingSideName);
    }

    private void ResolveBuildingRestAtTurnEnd(string endingSideName)
    {
        if (GetTeamFood(endingSideName) <= 0)
        {
            return;
        }

        foreach (var (grid, occupants) in _occupantsByGrid.ToList())
        {
            foreach (var unit in occupants.ToList())
            {
                if (!CanUnitRestInBuilding(grid, unit, endingSideName))
                {
                    continue;
                }

                var recoveredTroops = RecoverWoundedTroops(grid, unit, BuildingRestWoundedRecoveryAmount);
                if (recoveredTroops > 0)
                {
                    AppendBattleLog(unit, "Rest", $"{FormatLogUnit(unit)} rests in a defensive position and recovers {recoveredTroops:N0} wounded troop(s).");
                }
            }
        }
    }

    private bool CanUnitRestInBuilding(BattleGridKey grid, BattleOccupantInfo unit, string endingSideName)
    {
        if (unit.TeamName != endingSideName ||
            unit.Category != CategoryUnit ||
            unit.WoundedTroops <= 0 ||
            IsMessed(unit) ||
            !IsBuildingOrOwnedOutpost(grid, unit.TeamName) ||
            HasUnitActed(unit) ||
            unit.HasAttackedThisTurn ||
            unit.IsGuarding ||
            unit.Energy != GetTeamEnergyCap(unit.TeamName) ||
            unit.RemainingMoveRange != GetTeamMoveRangeCap(unit) ||
            HasAdjacentEnemy(grid, unit.TeamName))
        {
            return false;
        }

        return true;
    }

    private bool IsBuildingOrOwnedOutpost(BattleGridKey grid, string teamName)
    {
        if (_mapData == null || grid.Level != 0 || !IsWithinMap(grid.Grid))
        {
            return false;
        }

        var cell = _mapData.GetCell(grid.X, grid.Y);
        var ownsOutpost = cell.IsDefenseOutpost &&
                          cell.DefenseOutpostOwner == (IsDefenderTeamName(teamName) ? BattleOutpostOwner.Defender : BattleOutpostOwner.Attacker);
        return IsBuildingCoverActive(grid) || ownsOutpost;
    }

    private bool HasAdjacentEnemy(BattleGridKey grid, string teamName)
    {
        return GetAllBattlePieces().Any(entry =>
            entry.Grid.Level == grid.Level &&
            entry.Occupant.TeamName != teamName &&
            Math.Abs(entry.Grid.X - grid.X) <= 1 &&
            Math.Abs(entry.Grid.Y - grid.Y) <= 1);
    }

    private BattleOccupantInfo ApplyMessDesertion(BattleGridKey grid, BattleOccupantInfo unit)
    {
        if (_debugNoLossOfficers.Contains((unit.FactionId, unit.OfficerName)))
            return unit;
        var deserters = Math.Max(1, Mathf.FloorToInt(unit.TroopCount * (MessDesertionPercent / 100.0f)));
        deserters = Math.Min(deserters, unit.TroopCount);
        if (deserters <= 0)
        {
            return unit;
        }

        var updatedUnit = unit with
        {
            TroopCount = unit.TroopCount - deserters,
            HitPoints = Math.Max(0, unit.HitPoints - deserters)
        };
        UpdateMarkerStrengthBar(updatedUnit);
        ReplaceOccupantAtGrid(grid, unit, updatedUnit);
        ApplyTeamTroopLoss(unit, deserters);
        ShowDamagePopup(grid, deserters);
        AppendBattleLog(unit, "Status", $"{FormatLogUnit(unit)} is in Mess: {deserters:N0} troop(s) leave battle");
        if (_selectedUnit == unit)
        {
            _selectedUnit = updatedUnit;
        }

        if (updatedUnit.HitPoints <= 0)
        {
            DestroyOccupantAfterDelay(grid, updatedUnit, 0.0);
        }

        return updatedUnit;
    }

    private static float LowMoraleMessChance(int morale) =>
        Mathf.Clamp(45.0f + (MessMoraleThreshold - morale) * 3.0f, 45.0f, 75.0f);

    private bool TryApplyLowMoraleMessAtTurnStart(BattleGridKey grid, BattleOccupantInfo unit)
    {
        if (IsMessed(unit) ||
            unit.Morale == null ||
            unit.Morale.Value > MessMoraleThreshold ||
            !TryGetCurrentOccupantAtGrid(grid, unit, out var currentUnit))
        {
            return false;
        }

        unit = currentUnit;
        var morale = unit.Morale.GetValueOrDefault(DefaultUnitMorale);
        if (morale > MessMoraleThreshold)
        {
            return false;
        }

        var chance = LowMoraleMessChance(morale);
        if (GD.Randf() * 100.0f > chance)
        {
            return false;
        }

        var updatedUnit = unit with { MessTurns = Math.Max(unit.MessTurns, 1) };
        ReplaceOccupantAtGrid(grid, unit, updatedUnit);
        if (_selectedUnit == unit)
        {
            _selectedUnit = updatedUnit;
        }

        AppendBattleLog(unit, "Status", $"{FormatLogUnit(unit)} morale is too low and falls into Mess ({chance:N0}%)");
        return true;
    }






    private int GetAttackTargetPriority(BattleGridKey targetGrid, string attackerTeamName)
    {
        if (!_occupantsByGrid.TryGetValue(targetGrid, out var occupants))
        {
            return int.MaxValue;
        }

        var target = GetAttackTargetForAttack(occupants, attackerTeamName, targetGrid);
        return target == null ? int.MaxValue : target.Category == CategorySiegeEngine ? target.HitPoints : target.TroopCount;
    }

    private IEnumerable<(BattleGridKey Grid, BattleOccupantInfo Occupant)> GetAllBattlePieces()
    {
        foreach (var (grid, occupants) in _occupantsByGrid)
        {
            foreach (var occupant in occupants)
            {
                if (IsBattlePiece(occupant))
                {
                    yield return (grid, occupant);
                }
            }
        }
    }

    private IEnumerable<(BattleGridKey Grid, BattleOccupantInfo Occupant)> GetActingBattlePieces()
    {
        return GetAllBattlePieces().Where(entry => entry.Occupant.TeamName == GetCurrentTurnSideName());
    }

    private IEnumerable<(BattleGridKey Grid, BattleOccupantInfo Occupant)> GetAiActingBattlePieces()
    {
        var actingPieces = GetActingBattlePieces();
        return IsCurrentTurnAiControlled()
            ? actingPieces
            : actingPieces.Where(entry => entry.Occupant.ControllerType == CampaignControllerType.Ai);
    }

    private bool HasPendingAlliedAiActions()
    {
        return _activeCampaign != null &&
               !IsCurrentTurnAiControlled() &&
               GetAiActingBattlePieces().Any(entry => !HasUnitActed(entry.Occupant));
    }

    private bool HaveAllActingBattlePiecesActed()
    {
        return GetActingBattlePieces().All(entry => HasUnitActed(entry.Occupant));
    }

    private bool HasUnitActed(BattleOccupantInfo unit)
    {
        return unit.Marker != null && _actedByMarkerThisRound.Contains(unit.Marker);
    }

    private void MarkUnitActed(BattleOccupantInfo unit)
    {
        if (unit.Marker != null)
        {
            _actedByMarkerThisRound.Add(unit.Marker);
            _patrolDirty = true;
        }
    }

    private void MarkUnitActedForAiOnly(BattleOccupantInfo unit)
    {
        if ((IsDebugAiStepMode && IsCurrentTurnAiControlled()) || _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn)
        {
            MarkUnitActed(unit);
        }
    }

    private void RestoreTeamUnitEnergy(string teamName)
    {
        var energyCap = GetTeamEnergyCap(teamName);
        _occupantsByGrid.UpdateAll((_, occupant) =>
        {
            if (!IsBattlePiece(occupant) || occupant.TeamName != teamName)
            {
                return occupant;
            }

            var refreshed = occupant with
            {
                Energy = IsPalaceGuard(occupant) ? DefaultUnitEnergy : energyCap,
                HasAttackedThisTurn = false,
                RemainingMoveRange = GetTeamMoveRangeCap(occupant),
                IsGuarding = false,
                GuardCounterAvailable = false,
                GuardDamageReductionCount = 0
            };
            UpdateMarkerStatusIndicator(refreshed);
            return refreshed;
        });

        if (energyCap < DefaultUnitEnergy)
        {
            AppendBattleLog(teamName, "Supply", $"Food is 0: all troops and vehicles begin this turn with Energy {energyCap}/{DefaultUnitEnergy}.");
        }
    }

    private BattleAiControlledSides GetCurrentAiSideFlag()
    {
        return _currentTurnSide == BattleTurnSide.TeamA
            ? BattleAiControlledSides.Attacker
            : BattleAiControlledSides.Defender;
    }

    private bool IsCurrentTurnAiControlled()
    {
        if ((_aiControlledSides & GetCurrentAiSideFlag()) == 0) return false;
        // An allied army stays autonomous until the player's contingent actually deploys.
        if (_playerSupportSide is not { } side || _isFieldAiRoundStarted ||
            (side == CampaignBattleSide.Attacker) != (_currentTurnSide == BattleTurnSide.TeamA)) return true;
        return !GetActingBattlePieces().Any(entry => entry.Occupant.ControllerType == CampaignControllerType.Player);
    }

    private bool IsCurrentTurnManagedByAi()
    {
        return IsCurrentTurnAiControlled() || _isResolvingAlliedAiTurn;
    }

    private bool IsPlayerControllableCurrentTurnPiece(BattleOccupantInfo occupant)
    {
        if (IsPalaceGuard(occupant) || _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn || !IsCurrentTurnPiece(occupant))
        {
            return false;
        }

        // ControllerType is meaningful only in campaign battles.  In a
        // player-controlled campaign side, allied AI teams remain visible for
        // inspection but never receive the player's command menu.
        return _activeCampaign == null ||
               IsCurrentTurnAiControlled() ||
               occupant.ControllerType == CampaignControllerType.Player;
    }

    private void FocusCameraOnBattleGrid(BattleGridKey grid)
    {
        if (_camera == null || _mapRoot == null)
        {
            return;
        }

        _mapRoot.Position = GetClampedMapPosition(_camera.GlobalPosition - GetMarkerPosition(grid));
    }

    private void FocusCameraOnCurrentTurnTeam()
    {
        if (_camera == null || _mapRoot == null)
        {
            return;
        }

        var teamPositions = GetActingBattlePieces()
            .Select(entry => GetMarkerPosition(entry.Grid))
            .ToList();
        if (teamPositions.Count == 0)
        {
            return;
        }

        var teamCenter = teamPositions.Aggregate(Vector2.Zero, static (sum, position) => sum + position) /
                         teamPositions.Count;
        _mapRoot.Position = GetClampedMapPosition(_camera.GlobalPosition - teamCenter);
    }

    private void OnEndTurnButtonPressed()
    {
        if (_turnReview != null || BattleOverlayOpen()) return;
        if (_isBattleFinished || IsTurnBannerInputLocked() || _isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn)
        {
            return;
        }

        if (IsStandaloneBattleAiTest && !_isFieldAiRoundStarted)
        {
            AppendBattleLog(GetCurrentTurnSideName(), "Round", BattleText("ui.battle.next_ai_start_round_hint", "Start the round first."));
            RefreshBattleLogPanel();
            return;
        }

        if (IsManualBattleTurn() && IdleUnits() is { Count: > 0 } idle)
        {
            ShowTurnReview(idle);
            return;
        }
        FinishBattleSide();
    }

    private void FinishBattleSide()
    {
        if (HasPendingAlliedAiActions())
        {
            ResolveAutomaticAiTurnThenEndTurn(alliedOnly: true);
            return;
        }

        CompleteCurrentTurn();
    }

    private void TryStartCampaignAiTurn()
    {
        if (_activeCampaign != null && !_debugPauseCampaignAi && !_isBattleFinished && !IsTurnBannerInputLocked() &&
            !_isFieldAiRoundStarted && IsCurrentTurnAiControlled() &&
            !_isResolvingAlliedAiTurn && !_isResolvingCampaignAiTurn)
        {
            ResolveAutomaticAiTurnThenEndTurn(alliedOnly: false);
        }
    }

    private async void ResolveAutomaticAiTurnThenEndTurn(bool alliedOnly)
    {
        if (_isResolvingAlliedAiTurn || _isResolvingCampaignAiTurn || _isBattleFinished)
        {
            return;
        }

        _isResolvingAlliedAiTurn = alliedOnly;
        _isResolvingCampaignAiTurn = !alliedOnly;
        _alliedAiMovementAnimations = 0;
        _alliedAiVisualUntilMsec = 0;
        CancelCommandAction(clearSelection: true);
        HideCommandMenu();
        AppendBattleLog(GetCurrentTurnSideName(), "AI", alliedOnly ? "Allied AI is resolving its remaining battle teams." : "AI is resolving its battle teams.");
        ConfigureHud();
        RefreshBattleLogPanel();

        bool HasPendingActions() => alliedOnly ? HasPendingAlliedAiActions() : GetAiActingBattlePieces().Any(entry => !HasUnitActed(entry.Occupant));
        while (!_isBattleFinished && HasPendingActions())
        {
            var actedCountBefore = _actedByMarkerThisRound.Count;
            ExecuteOneAiAction();

            // Most actions mark immediately; planned move-and-attack marks only
            // after its movement callback.  Wait for that callback (or for a
            // retreat to remove its unit) before asking the next ally to act.
            for (var elapsed = 0.0; elapsed < 6.0 && !_isBattleFinished; elapsed += 0.1)
            {
                if ((_actedByMarkerThisRound.Count > actedCountBefore || !HasPendingActions()) &&
                    _alliedAiMovementAnimations == 0 && Time.GetTicksMsec() >= _alliedAiVisualUntilMsec)
                {
                    break;
                }

                await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
            }

            while (!_isBattleFinished && GodotObject.IsInstanceValid(this) &&
                   (_alliedAiMovementAnimations > 0 || Time.GetTicksMsec() < _alliedAiVisualUntilMsec))
            {
                await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
            }

            // Let the final movement/attack visual finish before the camera is
            // moved to the next allied unit.
            if (!_isBattleFinished)
            {
                await ToSignal(GetTree().CreateTimer(0.75), SceneTreeTimer.SignalName.Timeout);
            }
        }

        if (!GodotObject.IsInstanceValid(this))
        {
            return;
        }

        _isResolvingAlliedAiTurn = false;
        _isResolvingCampaignAiTurn = false;
        if (_isBattleFinished)
        {
            return;
        }

        AppendBattleLog(GetCurrentTurnSideName(), "AI", alliedOnly ? "Allied AI actions complete; ending this side's turn." : "AI actions complete; ending this side's turn.");
        CompleteCurrentTurn();
    }

    private void CompleteCurrentTurn()
    {
        if (_isBattleFinished || IsTurnBannerInputLocked())
        {
            return;
        }

        var endingSideName = GetCurrentTurnSideName();
        var completesTimePeriod = _currentTurnSide == BattleTurnSide.TeamB;
        CancelCommandAction(clearSelection: true);
        if (completesTimePeriod)
        {
            ResolveBattleFireAtTimePeriodEnd();
        }
        ResolveBattleStatusAtTurnEnd(endingSideName);
        ConfirmAttackerOutpostVictoryAtTurnEnd();
        RefreshBattleResultState();
        if (_isBattleFinished)
        {
            return;
        }

        if (completesTimePeriod)
        {
            ResolveBattlePeriodSupply();
            if (AdvanceBattleEnvironmentPeriod())
            {
                ResolveEndOfDaySupplyEffects();
                CheckCampaignPauseAfterSupply();
            }

            RefreshBattleResultState();
            if (_isBattleFinished)
            {
                return;
            }
        }
        _strategyUsedByMarkerThisTurn.Clear();
        _supplyUsedByMarkerThisTurn.Clear();
        _chargeUsedByMarkerThisTurn.Clear();
        _actedByMarkerThisRound.Clear();
        _orderedThisTurn.Clear();
        if (_activeCampaign != null && _isFieldAiRoundStarted) RestoreCampaignAiControlledSides();
        _isFieldAiRoundStarted = false;

        if (_currentTurnSide == BattleTurnSide.TeamA)
        {
            _currentTurnSide = BattleTurnSide.TeamB;
        }
        else
        {
            _currentTurnSide = BattleTurnSide.TeamA;
            _turnNumber++;
        }

        var actingSideName = GetCurrentTurnSideName();
        RestoreTeamUnitEnergy(actingSideName);
        ResolveBattleStatusAtTurnStart(actingSideName);
        ShowTurnBanner();
        AppendBattleLog(actingSideName, "Turn", BattleFormat("log.acting_side", "Acting side: {0}", FormatLogTeamName(actingSideName)));
        ConfigureHud();
        RefreshBattleLogPanel();
        RefreshCoordinateLabel();
        RefreshInfoPanel();
        RefreshHighlights();
    }

    private void AdvanceBattleDate()
    {
        (_battleDateYear, _battleDateMonth, _battleDateDay) =
            BattleTurnResolver.AdvanceDate(_battleDateYear, _battleDateMonth, _battleDateDay);
    }

    private void InitializeEnvironmentSimulation()
    {
        if (_environmentSeed != 0)
        {
            return;
        }

        _environmentSeed = GD.Randi();
        if (_environmentSeed == 0)
        {
            _environmentSeed = 1;
        }
    }

    private BattleEnvironmentForecast GetEnvironmentForecast()
    {
        return BattleEnvironmentSystem.CreateForecast(
            _environmentSeed,
            _environmentStep,
            GetCurrentBattleTimeOfDay(),
            GetCurrentBattleWeather(),
            GetCurrentBattleWindDirection(),
            GetCurrentBattleWindPower());
    }

    private bool AdvanceBattleEnvironmentPeriod()
    {
        var forecast = GetEnvironmentForecast();
        _currentBattleTimeOfDay = forecast.TimeOfDay;
        _currentBattleWeather = forecast.Weather;
        _currentBattleWindDirection = forecast.WindDirection;
        _currentBattleWindPower = forecast.WindPower;
        _environmentStep++;
        if (forecast.StartsNewDay)
        {
            AdvanceBattleDate();
            HandleCampaignCompletedDay();
            HandleStandaloneTestCompletedDay();
        }

        ApplyTimeOfDayVisual(animate: true);
        ApplyWeatherVisual(animate: true);
        AppendBattleLog(
            BattleTeamIdentity.AttackerName,
            "Environment",
            $"Environment: {forecast.TimeOfDay}, {forecast.Weather}, wind {forecast.WindDirection} {forecast.WindPower}" +
            (forecast.StartsNewDay ? $"; new day {FormatBattleDate()}" : string.Empty));
        return forecast.StartsNewDay;
    }

    private void OnWeatherButtonPressed()
    {
        if (!CanUseEnvironmentDebugControls)
        {
            return;
        }

        _currentBattleWeather = GetNextBattleWeather(GetCurrentBattleWeather());
        ConfigureHud();
        ApplyWeatherVisual(animate: true);
        RefreshHighlights();
    }

    private void OnTimeButtonPressed()
    {
        if (!CanUseEnvironmentDebugControls)
        {
            return;
        }

        _currentBattleTimeOfDay = GetNextBattleTimeOfDay(GetCurrentBattleTimeOfDay());
        ConfigureHud();
        ApplyTimeOfDayVisual(animate: true);
        RefreshHighlights();
    }

    private void OnWindButtonPressed()
    {
        if (!CanUseEnvironmentDebugControls)
        {
            return;
        }

        _currentBattleWindDirection = GetNextBattleWindDirection(GetCurrentBattleWindDirection());
        ConfigureHud();
    }

    private void OnWindPowerButtonPressed()
    {
        if (!CanUseEnvironmentDebugControls)
        {
            return;
        }

        _currentBattleWindPower = GetNextBattleWindPower(GetCurrentBattleWindPower());
        ConfigureHud();
    }

    private string FormatCommandMode(BattleCommandMode commandMode)
    {
        return commandMode switch
        {
            BattleCommandMode.MoveSelect => BattleText("ui.battle.command_move_select", "Select Move Target"),
            BattleCommandMode.AttackSelect => BattleText("ui.battle.command_attack_select", "Select Attack Target"),
            BattleCommandMode.UnionSelect => BattleText("ui.battle.union_attack", "Union Attack"),
            BattleCommandMode.WorkSelect => BattleText("ui.battle.command_work_select", "Select Work Target"),
            BattleCommandMode.StrategySelect => BattleText("ui.battle.command_strategy_select", "Strategy Pending"),
            BattleCommandMode.DuelSelect => BattleText("ui.battle.command_duel_select", "Select Duel Target"),
            BattleCommandMode.ChargeSelect => BattleText("ui.battle.command_charge_select", "Select Charge Target"),
            BattleCommandMode.HireOfficerSelect => BattleText("ui.battle.command_hire_officer_select", "Select Hire Target"),
            BattleCommandMode.AllyCooperationTargetSelect => BattleText("ui.battle.select_ally_attack", "Select an area for allies to attack"),
            BattleCommandMode.AllyCooperationProtectSelect => BattleText("ui.battle.select_ally_protect", "Select a team for allies to protect"),
            BattleCommandMode.AwaitingCommand => BattleText("ui.battle.command_awaiting", "Awaiting Command"),
            _ => BattleText("ui.battle.none", "None")
        };
    }

    private string GetCurrentTurnSideName()
    {
        return BattleTeamIdentity.GetName(_currentTurnSide);
    }

    private string GetPlayerTeamName()
    {
        var world = CampaignRuntimeContext.World;
        var playerFactionId = world?.Factions.FirstOrDefault(faction => faction.IsPlayer)?.Id ?? -1;
        if (_activeCampaign != null && playerFactionId > 0)
        {
            if (_activeCampaign.AttackerFactionId == playerFactionId || _playerSupportSide == CampaignBattleSide.Attacker)
            {
                return BattleTeamIdentity.AttackerName;
            }

            if (_activeCampaign.DefenderFactionId == playerFactionId || _playerSupportSide == CampaignBattleSide.Defender)
            {
                return BattleTeamIdentity.DefenderName;
            }
        }

        return GetCurrentTurnSideName();
    }

    private string FormatTeamName(string teamName)
    {
        if (BattleTeamIdentity.IsAttacker(teamName))
        {
            var campaignFactionName = GetCampaignFactionArmyName(CampaignBattleSide.Attacker);
            if (!string.IsNullOrWhiteSpace(campaignFactionName))
            {
                return campaignFactionName;
            }

            return BattleText("ui.battle.team_attacker", "Cao Cao");
        }

        if (BattleTeamIdentity.IsDefender(teamName))
        {
            var campaignFactionName = GetCampaignFactionArmyName(CampaignBattleSide.Defender);
            if (!string.IsNullOrWhiteSpace(campaignFactionName))
            {
                return campaignFactionName;
            }

            return BattleText("ui.battle.team_defender", "Dong Zhuo");
        }

        return teamName;
    }

    private bool IsCurrentTurnPiece(BattleOccupantInfo occupant)
    {
        if (occupant.TeamName != GetCurrentTurnSideName() || occupant.HasAttackedThisTurn)
        {
            return false;
        }

        if (IsStandaloneBattleAiTest)
        {
            return _isFieldAiRoundStarted && !HasUnitActed(occupant);
        }

        return !IsDebugAiStepMode || !IsCurrentTurnAiControlled() || !HasUnitActed(occupant);
    }


}
