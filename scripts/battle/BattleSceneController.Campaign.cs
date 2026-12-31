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
    private const string GameplayScenePath = "res://scenes/main/Main.tscn";
    private const string CampaignReturnLoadingOverlayName = "CampaignReturnLoadingOverlay";
    private ActiveBattleCampaignData? _activeCampaign;
    // Reserved snapshot identity, outside campaign.Teams to prevent transfers, promotions and captures.
    private const int PalaceGuardId = int.MaxValue;
    private bool _palaceTransitionPending;

    private void EnterPalaceBattle()
    {
        _palaceTransitionPending = false;
        if (!IsInsideTree() || _campaignReturnQueued || _isBattleFinished ||
            _activeCampaign is not { Stage: CampaignStage.CityBattle, PalaceLastStand: true } campaign ||
            ScenarioType == BattleScenarioType.PalaceDefense || !HasActiveOfficerBattleTeam(false) ||
            PalaceStrength() == 0) return;

        // Remap the live pieces, not the original army list. The snapshot also carries the current
        // side, time, spent actions, wounded, reserves of ammunition and the campaign supply ledger.
        SyncCampaignFromBattle();
        var state = CreateBattleSaveData();
        state.ScenarioType = BattleScenarioType.PalaceDefense;
        state.UseEditorAuthoredLayout = false;
        state.Cells.Clear();
        state.ActiveFires.Clear();
        state.WallTopAmmo.Clear();
        state.Occupants.RemoveAll(unit => unit.HitPoints <= 0);
        var map = BattleMapData.Create(GD.Load<BattleScenarioDefinition>("res://data/scenarios/battle/palace_defense.tres"));
        Queue<Vector2I> Formation(BattleDeploymentZone zone) => new(
            map.Cells.Cast<BattleCellData>().Where(c => c.DeploymentZone == zone &&
                !c.BlocksMovement && !PalacePosts.Contains(c.Grid))
            .OrderBy(c => c.Grid.Y).ThenBy(c => Math.Abs(c.Grid.X - BattleMapData.PalaceSteps.X))
            .Select(c => c.Grid));
        var attackers = Formation(BattleDeploymentZone.Attacker);
        var defenders = Formation(BattleDeploymentZone.Defender);
        foreach (var unit in state.Occupants.OrderBy(u => u.Category == CategorySiegeEngine))
        {
            var grid = IsPalaceGuardId(unit.CampaignTeamId) ? PalacePosts[PalaceGuardId - unit.CampaignTeamId] :
                BattleTeamIdentity.IsDefender(unit.TeamName) ? defenders.Dequeue() : attackers.Dequeue();
            unit.X = grid.X;
            unit.Y = grid.Y;
            unit.Level = 0;
            unit.IsHidden = false;
        }
        ApplyBattleSaveData(state);
        AppendBattleLog("Battle", "Campaign", BattleText("palace.last", "The Imperial Guard holds the palace steps."));
        campaign.BattleSnapshotJson = CreateCampaignBattleSnapshot();
        FramePalace();
    }

    private void FramePalace()
    {
        if (_camera == null || _mapRoot == null) return;
        _camera.Zoom = Vector2.One * 0.82f;
        _camera.ForceUpdateScroll();
        var focus = GetMarkerPosition(ToGroundGridKey(BattleMapData.PalaceSteps));
        _mapRoot.Position = GetClampedMapPosition(_camera.GlobalPosition - focus + new Vector2(-65, 125));
    }
    private static readonly Vector2I[] PalacePosts =
    {
        new(11, 6), new(12, 8), new(10, 8), new(14, 8), new(13, 6), new(14, 6), new(12, 7)
    };

    private static bool IsPalaceGuardId(int id) => id >= PalaceGuardId - CourtSecurity.CompanyCount;
    private static bool IsPalaceGuard(BattleOccupantInfo unit) => IsPalaceGuardId(unit.CampaignTeamId);
    private int PalaceStrength() => GetAllBattlePieces().Where(p => IsPalaceGuard(p.Occupant) && p.Occupant.Category == CategoryUnit)
        .Sum(p => p.Occupant.TroopCount);

    private void DeployPalaceGuard(Node2D layer)
    {
        if (_activeCampaign is not { Stage: CampaignStage.CityBattle } campaign ||
            CampaignRuntimeContext.World is not { } world || _mapData == null ||
            GetAllBattlePieces().Any(p => IsPalaceGuard(p.Occupant))) return;
        if (campaign.PalaceGuardInitial == null && !CourtSecurity.CanDefend(world, campaign)) return;
        if (world.ImperialCourt is not { ImperialGuards: > 0 } court || campaign.TargetCityId != court.SeatCityId) return;
        var occupied = _occupantsByGrid.Select(p => p.Key.Grid).ToHashSet();
        var courtyard = (from y in Enumerable.Range(0, BattleMapData.Height)
                         from x in Enumerable.Range(0, BattleMapData.Width)
                         let grid = new Vector2I(x, y)
                         where IsInsideCityGroundGrid(grid) && IsCampaignSpawnGridAvailable(grid, occupied)
                         select grid).ToList();
        if (courtyard.Count == 0) return;
        var center = new Vector2((float)courtyard.Average(g => g.X), (float)courtyard.Average(g => g.Y));
        var gate = courtyard.OrderBy(g => ((Vector2)g).DistanceSquaredTo(center)).First();
        int count = Math.Min(court.ImperialGuards, CourtSecurity.Capacity);
        var companies = CourtSecurity.Muster(count);
        if (courtyard.Count < companies.Count(c => c.Count > 0) + 1) return;
        if (campaign.PalaceGuardInitial == null && !CourtSecurity.Deploy(world, campaign)) return;
        for (int i = 0; i < companies.Length; i++)
        {
            var (type, troops) = companies[i];
            if (troops == 0) continue;
            var offset = PalacePosts[i] - BattleMapData.PalaceSteps - Vector2I.Down;
            var desired = gate + (center.X < center.Y ? new Vector2I(offset.Y, offset.X) : offset);
            var post = courtyard.OrderBy(g => g.DistanceSquaredTo(desired)).First();
            courtyard.Remove(post);
            var marker = new BattlePieceMarker { Name = $"PalaceGuard{type}" };
            layer.AddChild(marker);
            string troop = type == TroopType.Engineer ? TroopWorker : type.ToString();
            CreateMarker(marker, post, $"G{i}", "palace.guard", CategoryUnit,
                BattleTeamIdentity.DefenderName, "", troop, troops, new Color("9d4427"), new Color("ffda86"),
                moveRange: type == TroopType.Cavalry ? 6 : 4,
                attackRange: type is TroopType.Archer or TroopType.Crossbow ? 3 : 1,
                campaignTeamId: PalaceGuardId - i, factionId: campaign.DefenderFactionId,
                controllerType: CampaignControllerType.Ai);
        }
        var cart = new BattlePieceMarker { Name = "PalaceSupplyCart" };
        layer.AddChild(cart);
        CreateMarker(cart, courtyard.OrderBy(g => g.DistanceSquaredTo(gate)).First(),
            CartMarkerKey, "palace.guard", CategorySiegeEngine, BattleTeamIdentity.DefenderName, "",
            TroopSupplyCart, SupplyCartMaxHitPoints, new Color("9d4427"), new Color("ffda86"),
            moveRange: 3, attackRange: 0, campaignTeamId: PalaceGuardId - companies.Length,
            factionId: campaign.DefenderFactionId, controllerType: CampaignControllerType.Ai);
        AppendBattleLog("Battle", "Campaign", BattleFormat("palace.deployed",
            "Palace guard at {0}: {1} guards, defense {2}.", gate, count, court.PalaceDefense));
    }
    private CampaignBattleSide? _playerSupportSide;
    private bool _campaignResultHandled;
    private bool _campaignReturnQueued;
    private bool _campaignMonthLimitReached;
    private bool _standaloneMonthLimitReached;
    private int _debugMonthlyBattleDayLimit;
    private bool _debugBlockReinforcementEntrances;
    private VBoxContainer? _campaignDecisionPanel;

    private int GetMonthlyBattleDayLimit() =>
        _debugMonthlyBattleDayLimit > 0
            ? _debugMonthlyBattleDayLimit
            : BattleCampaignService.MaximumBattleDaysPerMonth;

    private bool IsCampaignMonthLimitReached => _campaignMonthLimitReached && _activeCampaign != null;
    private bool IsStandaloneMonthLimitReached => _standaloneMonthLimitReached && _activeCampaign == null;

    private const string CooperationObjectiveFree = "free";
    private const string CooperationObjectiveHoldPosition = "hold-position";
    private const string CooperationObjectiveSuggestRetreat = "suggest-retreat";
    private const string CooperationObjectiveAttackPrefix = "attack:";
    private const string CooperationObjectiveProtectPrefix = "protect:";

    private bool CanIssueAllyCooperationOrder(BattleOccupantInfo occupant)
    {
        return _activeCampaign != null &&
               !_isResolvingAlliedAiTurn &&
               !_isResolvingCampaignAiTurn &&
               IsCurrentTurnPiece(occupant) &&
               !IsPalaceGuard(occupant) &&
               occupant.CampaignTeamId > 0 &&
               occupant.ControllerType == CampaignControllerType.Ai;
    }

    private CampaignBattleTeamData? GetCampaignTeam(BattleOccupantInfo occupant)
    {
        return _activeCampaign?.Teams.FirstOrDefault(team => team.Id == occupant.CampaignTeamId);
    }

    private void ConfigureAllyCooperationObjectiveControl()
    {
        var actionButtons = GetNodeOrNull<VBoxContainer>("UiLayer/CommandMenu/MenuMargin/MenuButtons/CommandScroll/ActionButtons");
        if (actionButtons == null)
        {
            return;
        }

        _allyCooperationObjectiveOption ??= new OptionButton
        {
            Name = "AllyCooperationObjectiveOption",
            TooltipText = "Set an advisory objective for this allied AI team."
        };
        if (_allyCooperationObjectiveOption.GetParent() == null)
        {
            actionButtons.AddChild(_allyCooperationObjectiveOption);
            _allyCooperationObjectiveOption.ItemSelected += OnAllyCooperationObjectiveSelected;
        }

        var canIssueOrder = _selectedUnit != null && CanIssueAllyCooperationOrder(_selectedUnit);
        _allyCooperationObjectiveOption.Visible = canIssueOrder;
        _allyCooperationObjectiveOption.Disabled = !canIssueOrder;
        if (!canIssueOrder || _selectedUnit == null)
        {
            return;
        }

        var objective = GetCampaignTeam(_selectedUnit)?.CooperationObjective;
        _allyCooperationObjectiveOption.Clear();
        _allyCooperationObjectiveOption.AddItem(BattleText("ui.battle.ally_free", "Ally order: Free action"));
        _allyCooperationObjectiveOption.AddItem(BattleText("ui.battle.ally_hold", "Ally order: Hold position"));
        _allyCooperationObjectiveOption.AddItem(BattleText("ui.battle.ally_retreat", "Ally order: Suggest retreat"));
        _allyCooperationObjectiveOption.AddItem(BattleText("ui.battle.ally_attack", "Ally order: Attack an area…"));
        _allyCooperationObjectiveOption.AddItem(BattleText("ui.battle.ally_protect", "Ally order: Protect a team…"));
        _allyCooperationObjectiveOption.Select(objective == CooperationObjectiveHoldPosition ? 1 :
            objective == CooperationObjectiveSuggestRetreat ? 2 :
            IsAttackCooperationObjective(objective, out _) ? 3 :
            IsProtectCooperationObjective(objective, out _) ? 4 : 0);
    }

    private void OnAllyCooperationObjectiveSelected(long selectedIndex)
    {
        if (_selectedUnit == null || !CanIssueAllyCooperationOrder(_selectedUnit))
        {
            return;
        }

        var team = GetCampaignTeam(_selectedUnit);
        if (team == null)
        {
            return;
        }

        team.CooperationObjective = selectedIndex switch
        {
            1 => CooperationObjectiveHoldPosition,
            2 => CooperationObjectiveSuggestRetreat,
            3 => string.Empty,
            4 => string.Empty,
            _ => CooperationObjectiveFree
        };
        if (selectedIndex == 3)
        {
            _commandMode = BattleCommandMode.AllyCooperationTargetSelect;
            HideCommandMenu();
            AppendBattleLog(_selectedUnit, "Cooperation", _localization.T("ui.battle.select_ally_attack"));
            RefreshBattleLogPanel();
            RefreshHighlights();
            return;
        }
        if (selectedIndex == 4)
        {
            _commandMode = BattleCommandMode.AllyCooperationProtectSelect;
            HideCommandMenu();
            AppendBattleLog(_selectedUnit, "Cooperation", _localization.T("ui.battle.select_ally_protect"));
            RefreshBattleLogPanel();
            RefreshHighlights();
            return;
        }
        AppendBattleLog(_selectedUnit, "Cooperation", _localization.T(team.CooperationObjective switch
        {
            CooperationObjectiveHoldPosition => "ui.battle.ally_hold",
            CooperationObjectiveSuggestRetreat => "ui.battle.ally_retreat",
            _ => "ui.battle.ally_free"
        }));
        RefreshBattleLogPanel();
    }

    private void SetSelectedAllyAttackObjective(BattleGridKey targetGrid)
    {
        if (_selectedUnit == null || !CanIssueAllyCooperationOrder(_selectedUnit))
        {
            CancelCommandAction(clearSelection: true);
            return;
        }

        var team = GetCampaignTeam(_selectedUnit);
        if (team == null)
        {
            CancelCommandAction(clearSelection: true);
            return;
        }

        team.CooperationObjective = $"{CooperationObjectiveAttackPrefix}{targetGrid.X},{targetGrid.Y},{targetGrid.Level}";
        AppendBattleLog(_selectedUnit, "Cooperation", _localization.Format("ui.battle.ally_attack_set", targetGrid));
        _commandMode = BattleCommandMode.None;
        HideCommandMenu();
        RefreshBattleLogPanel();
    }

    private static bool IsAttackCooperationObjective(string? objective, out BattleGridKey targetGrid)
    {
        targetGrid = default;
        if (string.IsNullOrWhiteSpace(objective) || !objective.StartsWith(CooperationObjectiveAttackPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var parts = objective[CooperationObjectiveAttackPrefix.Length..].Split(',');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var x) || !int.TryParse(parts[1], out var y) || !int.TryParse(parts[2], out var level))
        {
            return false;
        }

        targetGrid = new BattleGridKey(x, y, level);
        return true;
    }

    private void SetSelectedAllyProtectObjective(BattleGridKey targetGrid)
    {
        if (_selectedUnit == null || !CanIssueAllyCooperationOrder(_selectedUnit) ||
            !_occupantsByGrid.TryGetValue(targetGrid, out var occupants))
        {
            CancelCommandAction(clearSelection: true);
            return;
        }

        var protectedUnit = occupants.FirstOrDefault(occupant =>
            IsBattlePiece(occupant) &&
            occupant.TeamName == _selectedUnit.TeamName &&
            occupant.ControllerType == CampaignControllerType.Player &&
            occupant.CampaignTeamId > 0);
        var team = GetCampaignTeam(_selectedUnit);
        if (protectedUnit == null || team == null || protectedUnit.CampaignTeamId == team.Id)
        {
            AppendBattleLog(_selectedUnit, "Cooperation", "Protection objective requires another friendly player-controlled team.");
            CancelCommandAction(clearSelection: true);
            RefreshBattleLogPanel();
            return;
        }

        team.CooperationObjective = $"{CooperationObjectiveProtectPrefix}{protectedUnit.CampaignTeamId}";
        AppendBattleLog(_selectedUnit, "Cooperation", _localization.Format("ui.battle.ally_protect_set", FormatLogUnit(protectedUnit)));
        _commandMode = BattleCommandMode.None;
        HideCommandMenu();
        RefreshBattleLogPanel();
    }

    private static bool IsProtectCooperationObjective(string? objective, out int protectedTeamId)
    {
        protectedTeamId = 0;
        return !string.IsNullOrWhiteSpace(objective) &&
               objective.StartsWith(CooperationObjectiveProtectPrefix, StringComparison.Ordinal) &&
               int.TryParse(objective[CooperationObjectiveProtectPrefix.Length..], out protectedTeamId) &&
               protectedTeamId > 0;
    }

    private void InitializeCampaignRuntime()
    {
        _activeCampaign = CampaignRuntimeContext.GetActiveCampaign();
        if (_activeCampaign == null)
        {
            return;
        }

        _battleDateYear = _activeCampaign.CurrentYear;
        _battleDateMonth = _activeCampaign.CurrentMonth;
        _battleDateDay = Math.Clamp(_activeCampaign.BattleDaysThisMonth + 1, 1, DateTime.DaysInMonth(_battleDateYear, _battleDateMonth));
        if (_activeCampaign.Stage == CampaignStage.CityBattle &&
            _activeCampaign.PostFieldDecision == PostFieldBattleDecision.ImmediateAssault &&
            string.IsNullOrWhiteSpace(_activeCampaign.BattleSnapshotJson))
        {
            // A new siege after the field victory starts on the next dawn;
            // saved battle snapshots restore their own time of day instead.
            _currentBattleTimeOfDay = BattleTimeOfDay.Dawn;
        }
        _teamAGold = _activeCampaign.AttackerGold;
        _teamAFood = _activeCampaign.AttackerFood;
        SyncCampaignDefenderSupplyToBattle();

        RestoreCampaignAiControlledSides();
    }

    private void RestoreCampaignAiControlledSides()
    {
        if (_activeCampaign == null) return;
        var playerFactionId = CampaignRuntimeContext.World?.Factions.FirstOrDefault(faction => faction.IsPlayer)?.Id ?? -1;
        _playerSupportSide = playerFactionId > 0 && _activeCampaign.IsPlayerInvolved &&
            _activeCampaign.AttackerFactionId != playerFactionId && _activeCampaign.DefenderFactionId != playerFactionId
            ? _activeCampaign.Invitations.FirstOrDefault(i => i.InvitedFactionId == playerFactionId &&
                i.Status == BattleInvitationStatus.Accepted)?.Side
            : null;
        _aiControlledSides = BattleAiControlledSides.None;
        if (_activeCampaign.AttackerFactionId != playerFactionId)
        {
            _aiControlledSides |= BattleAiControlledSides.Attacker;
        }
        if (_activeCampaign.DefenderFactionId != playerFactionId)
        {
            _aiControlledSides |= BattleAiControlledSides.Defender;
        }
    }

    private string GetCampaignHudScenarioName()
    {
        if (_activeCampaign == null || CampaignRuntimeContext.World == null)
        {
            return FormatScenarioName(ResolveScenarioDefinition().DisplayName);
        }

        var targetCity = CampaignRuntimeContext.World.GetCity(_activeCampaign.TargetCityId);
        var cityName = targetCity == null
            ? BattleText("ui.unknown", "Unknown")
            : _localization.GetCityName(targetCity);
        if (_activeCampaign.IsCaravanEscortBattle)
        {
            return BattleFormat("ui.battle.caravan_escort_title", "Caravan Escort Battle ({0})", cityName);
        }
        return _activeCampaign.Stage == CampaignStage.FieldBattle
            ? BattleFormat("ui.battle.campaign_field_title", "Field Battle ({0})", cityName)
            : BattleFormat("ui.battle.campaign_city_title", "Siege Battle ({0})", cityName);
    }

    private string GetCampaignFactionArmyName(CampaignBattleSide side)
    {
        if (_activeCampaign == null || CampaignRuntimeContext.World == null)
        {
            return string.Empty;
        }

        if (_activeCampaign.IsCaravanEscortBattle && side == CampaignBattleSide.Attacker)
        {
            return BattleText("ui.battle.caravan_bandit", "Bandit");
        }

        var factionId = side == CampaignBattleSide.Attacker
            ? _activeCampaign.AttackerFactionId
            : _activeCampaign.DefenderFactionId;
        var ruler = CampaignRuntimeContext.World.GetFaction(factionId) is { } faction
            ? CampaignRuntimeContext.World.GetOfficer(faction.RulerOfficerId)
            : null;
        var displayName = ruler == null
            ? _localization.GetFactionName(CampaignRuntimeContext.World, factionId)
            : _localization.GetOfficerName(ruler);
        return displayName;
    }

    private bool TryPopulateCampaignMarkers()
    {
        if (_activeCampaign == null || _mapData == null)
        {
            return false;
        }

        var unitLayer = GetNodeOrNull<Node2D>("MapRoot/UnitLayer");
        if (unitLayer == null)
        {
            return false;
        }

        foreach (var child in unitLayer.GetChildren().OfType<BattlePieceMarker>())
        {
            child.Visible = false;
        }

        if (string.IsNullOrWhiteSpace(_activeCampaign.BattleSnapshotJson))
            DeployPalaceGuard(unitLayer);
        DeployCampaignTeams(unitLayer);
        return true;
    }

    private void RestoreCampaignSnapshotIfAvailable()
    {
        if (_activeCampaign == null || string.IsNullOrWhiteSpace(_activeCampaign.BattleSnapshotJson))
        {
            return;
        }

        if (TryApplyCampaignBattleSnapshot(_activeCampaign.BattleSnapshotJson))
        {
            if (_activeCampaign.PalaceGuardInitial == null)
                DeployPalaceGuard(GetNode<Node2D>("MapRoot/UnitLayer"));
            if (IsCampaignSnapshotFromPreviousMonth())
            {
                RebaseCampaignSnapshotForNewMonth();
                _activeCampaign.BattleSnapshotJson = CreateCampaignBattleSnapshot();
            }

            AppendBattleLog("Battle", "Campaign", BattleFormat("ui.battle.resume_day",
                "Campaign resumed on day {0} of the month.", _activeCampaign.BattleDaysThisMonth + 1));
        }
        else
        {
            _activeCampaign.BattleSnapshotJson = string.Empty;
            DeployPalaceGuard(GetNode<Node2D>("MapRoot/UnitLayer"));
        }
    }

    private bool IsCampaignSnapshotFromPreviousMonth()
    {
        return _activeCampaign != null &&
               (_battleDateYear != _activeCampaign.CurrentYear ||
                _battleDateMonth != _activeCampaign.CurrentMonth);
    }

    private void RebaseCampaignSnapshotForNewMonth()
    {
        if (_activeCampaign == null)
        {
            return;
        }

        // The snapshot is deliberately retained for terrain, gates, fires, positions, and unit state.
        // Only the temporal/action state starts the new strategic month again at its first dawn.
        _battleDateYear = _activeCampaign.CurrentYear;
        _battleDateMonth = _activeCampaign.CurrentMonth;
        _battleDateDay = 1;
        _currentBattleTimeOfDay = BattleTimeOfDay.Dawn;
        _currentTurnSide = BattleTurnSide.TeamA;
        _turnNumber = Math.Max(1, _turnNumber + 1);
        _isFieldAiRoundStarted = false;
        _strategyUsedByMarkerThisTurn.Clear();
        _supplyUsedByMarkerThisTurn.Clear();
        _chargeUsedByMarkerThisTurn.Clear();
        _actedByMarkerThisRound.Clear();
        _orderedThisTurn.Clear();

        _teamAGold = _activeCampaign.AttackerGold;
        _teamAFood = _activeCampaign.AttackerFood;
        SyncCampaignDefenderSupplyToBattle();
        ResetCampaignTeamDailyUpkeep(_state.TeamA);
        ResetCampaignTeamDailyUpkeep(_state.TeamB);
        ApplyCampaignMonthRecoveryToBattleUnits();
        // Restore the previous month's positions first, then try the normal
        // entry rules for reserve teams whose wounded have recovered.
        if (GetNodeOrNull<Node2D>("MapRoot/UnitLayer") is { } unitLayer)
        {
            BattleCampaignService.PromoteReserves(_activeCampaign, CampaignBattleSide.Attacker);
            BattleCampaignService.PromoteReserves(_activeCampaign, CampaignBattleSide.Defender);
            DeployCampaignTeams(unitLayer);
        }
        RestoreTeamUnitEnergy(BattleTeamIdentity.AttackerName);
        RestoreTeamUnitEnergy(BattleTeamIdentity.DefenderName);
        RecalculateBattleHudTotals();
        ConfigureHud();
        ApplyTimeOfDayVisual(animate: false);
        RefreshInfoPanel();
        RefreshHighlights();
    }

    private static void ResetCampaignTeamDailyUpkeep(BattleTeamState team)
    {
        team.FoodUpkeepRemainder = 0;
        team.GoldUpkeepRemainder = 0;
        team.HadFoodShortageThisDay = false;
    }

    private void ApplyCampaignMonthRecoveryToBattleUnits()
    {
        if (_activeCampaign == null)
        {
            return;
        }

        var teamsById = _activeCampaign.Teams.ToDictionary(team => team.Id);
        _occupantsByGrid.UpdateAll((_, occupant) =>
        {
            if (occupant.Category != CategoryUnit ||
                occupant.CampaignTeamId <= 0 ||
                !teamsById.TryGetValue(occupant.CampaignTeamId, out var team))
            {
                return occupant;
            }

            return occupant with
            {
                TroopCount = team.ActiveTroops,
                HitPoints = team.ActiveTroops,
                MaxHitPoints = Math.Max(team.MaximumTroops, team.ActiveTroops + team.WoundedTroops),
                WoundedTroops = team.WoundedTroops,
                Morale = team.Morale
            };
        });

        foreach (var occupant in _occupantsByGrid.Values.SelectMany(items => items))
        {
            if (occupant.Category == CategoryUnit && occupant.CampaignTeamId > 0)
            {
                UpdateMarkerStrengthBar(occupant);
            }
        }
    }

    private void DeployCampaignTeams(Node2D unitLayer)
    {
        if (_activeCampaign == null || _mapData == null)
        {
            return;
        }

        foreach (var side in Enum.GetValues<CampaignBattleSide>())
        {
            var alreadyDeployed = _occupantsByGrid
                .SelectMany(entry => entry.Value)
                .Count(occupant => occupant.CampaignTeamId > 0 && !IsPalaceGuard(occupant) &&
                                   (side == CampaignBattleSide.Attacker
                                       ? BattleTeamIdentity.IsAttacker(occupant.TeamName)
                                       : BattleTeamIdentity.IsDefender(occupant.TeamName)));
            var teams = _activeCampaign.Teams
                .Where(team => team.Side == side && team.ActiveTroops > 0 && IsCampaignTeamDeployable(team))
                .Where(team => !_occupantsByGrid.Values.SelectMany(items => items).Any(occupant => occupant.CampaignTeamId == team.Id))
                .ToList();
            var availableSlots = Math.Max(0, BattleCampaignService.MaximumActivePiecesPerSide - alreadyDeployed);
            var occupied = _occupantsByGrid.Select(entry => entry.Key.Grid).ToHashSet();
            foreach (var team in teams)
            {
                if (availableSlots <= 0)
                {
                    KeepBlockedCampaignTeamInReserve(team);
                    continue;
                }
                var spawn = GetCampaignSpawnGrids(team, occupied)
                    .Select(grid => (Found: true, Grid: grid))
                    .FirstOrDefault();
                if (!spawn.Found)
                {
                    KeepBlockedCampaignTeamInReserve(team);
                    continue;
                }

                CreateCampaignMarker(unitLayer, spawn.Grid, team);
                BattleCampaignService.MarkReinforcementTeamPlaced(_activeCampaign, team);
                occupied.Add(spawn.Grid);
                availableSlots--;
            }
        }
        BattleCampaignService.CompleteReinforcementPlacement(_activeCampaign);
        SyncCampaignResourcesToHud();
    }

    private bool IsCampaignTeamDeployable(CampaignBattleTeamData team)
    {
        if (team.Location == CampaignTeamLocation.Field)
        {
            return _activeCampaign?.Stage != CampaignStage.FieldBattle ||
                   team.SiegeEngineType is not (SiegeEngineType.Ram or SiegeEngineType.Ladder);
        }

        return _activeCampaign?.Stage == CampaignStage.CityBattle && team.Location == CampaignTeamLocation.InnerCity;
    }

    private IEnumerable<Vector2I> GetCampaignSpawnGrids(CampaignBattleTeamData team, HashSet<Vector2I> occupied)
    {
        if (_mapData == null)
        {
            yield break;
        }

        var deploymentZone = team.Side == CampaignBattleSide.Attacker
            ? BattleDeploymentZone.Attacker
            : BattleDeploymentZone.Defender;
        // Existing field maps place Attacker in the south-west and Defender in
        // the north-east.  A caravan therefore reverses those deployment zones:
        // transport starts/retreats SW; bandits ambush from NE.
        if (_activeCampaign?.IsCaravanEscortBattle == true)
        {
            deploymentZone = deploymentZone == BattleDeploymentZone.Attacker
                ? BattleDeploymentZone.Defender
                : BattleDeploymentZone.Attacker;
        }
        if (ScenarioType == BattleScenarioType.PalaceDefense)
        {
            foreach (var grid in GetCampaignDeploymentZoneGrids(deploymentZone, occupied)
                         .OrderBy(g => Math.Abs(g.X - BattleMapData.PalaceSteps.X)))
                yield return grid;
            yield break;
        }
        if (team.ReinforcementOrderId > 0)
        {
            if (_debugBlockReinforcementEntrances)
            {
                yield break;
            }
            var configuredGrids = team.Side == CampaignBattleSide.Attacker
                ? _mapData.ScenarioDefinition.AttackerReinforcementEntranceGrids
                : _mapData.ScenarioDefinition.DefenderReinforcementEntranceGrids;
            if (FieldAtlas.IsWest(SceneFilePath))
            {
                // Reserve a blocked column rather than spawning along a different edge.
                foreach (var grid in configuredGrids)
                    if (IsCampaignSpawnGridAvailable(grid, occupied)) yield return grid;
                yield break;
            }
            if (_activeCampaign?.Stage == CampaignStage.FieldBattle)
            {
                foreach (var grid in configuredGrids
                             .Where(grid => IsFieldBattleReinforcementEdgeGrid(grid, team.Side))
                             .Where(grid => IsCampaignSpawnGridAvailable(grid, occupied)))
                {
                    yield return grid;
                }

                foreach (var grid in GetFieldBattleReinforcementEdgeGrids(team.Side)
                             .Where(grid => !configuredGrids.Contains(grid))
                             .Where(grid => IsCampaignSpawnGridAvailable(grid, occupied)))
                {
                    yield return grid;
                }
                yield break;
            }

            foreach (var grid in configuredGrids)
            {
                if (IsCampaignReinforcementEntranceGrid(grid, team.Side) &&
                    IsCampaignSpawnGridAvailable(grid, occupied))
                {
                    yield return grid;
                }
            }

            if (_activeCampaign?.Stage == CampaignStage.CityBattle &&
                team.Side == CampaignBattleSide.Defender)
            {
                foreach (var grid in GetCityBattleDefenderReinforcementEdgeGrids(occupied)
                             .Where(grid => !configuredGrids.Contains(grid)))
                {
                    yield return grid;
                }
                yield break;
            }

            foreach (var grid in GetCampaignDeploymentZoneGrids(deploymentZone, occupied)
                         .Where(grid => !configuredGrids.Contains(grid)))
            {
                yield return grid;
            }
            yield break;
        }

        foreach (var grid in GetCampaignDeploymentZoneGrids(deploymentZone, occupied))
        {
            yield return grid;
        }
    }

    private static IEnumerable<Vector2I> GetDefaultFieldBattleReinforcementEdgeGrids(CampaignBattleSide side)
    {
        const int entranceDepth = 2;
        const int entranceWidth = 4;
        var startX = (BattleMapData.Width - entranceWidth) / 2;
        var startY = side == CampaignBattleSide.Attacker ? BattleMapData.Height - entranceDepth : 0;
        for (var y = startY; y < startY + entranceDepth; y += 1)
        {
            for (var x = startX; x < startX + entranceWidth; x += 1)
            {
                yield return new Vector2I(x, y);
            }
        }
    }

    private static IEnumerable<Vector2I> GetFieldBattleReinforcementEdgeGrids(CampaignBattleSide side)
    {
        var yielded = new HashSet<Vector2I>();
        foreach (var grid in GetDefaultFieldBattleReinforcementEdgeGrids(side))
        {
            if (yielded.Add(grid))
            {
                yield return grid;
            }
        }

        // Stay on this side's rear edge even when obstacles block the preferred
        // entrance. Never scan the lateral edges into the opponent's rear.
        var firstY = side == CampaignBattleSide.Attacker ? BattleMapData.Height - 2 : 0;
        for (var y = firstY; y < firstY + 2; y += 1)
        {
            for (var x = 0; x < BattleMapData.Width; x += 1)
            {
                var grid = new Vector2I(x, y);
                if (yielded.Add(grid))
                {
                    yield return grid;
                }
            }
        }
    }

    private static bool IsFieldBattleReinforcementEdgeGrid(Vector2I grid, CampaignBattleSide side)
    {
        return side == CampaignBattleSide.Attacker
            ? grid.Y is >= BattleMapData.Height - 2 and < BattleMapData.Height
            : grid.Y is >= 0 and < 2;
    }

    private IEnumerable<Vector2I> GetCampaignDeploymentZoneGrids(
        BattleDeploymentZone deploymentZone,
        HashSet<Vector2I> occupied)
    {
        if (_mapData == null)
        {
            yield break;
        }

        for (var y = 0; y < BattleMapData.Height; y++)
        {
            for (var x = 0; x < BattleMapData.Width; x++)
            {
                var cell = _mapData.GetCell(x, y);
                if (cell.DeploymentZone == deploymentZone && IsCampaignSpawnGridAvailable(cell.Grid, occupied))
                {
                    yield return cell.Grid;
                }
            }
        }
    }

    private IEnumerable<Vector2I> GetCityBattleDefenderReinforcementEdgeGrids(HashSet<Vector2I> occupied)
    {
        if (_mapData == null)
        {
            yield break;
        }

        for (var y = 0; y < BattleMapData.Height; y += 1)
        {
            for (var x = 0; x < BattleMapData.Width; x += 1)
            {
                var gate = _mapData.GetCell(x, y);
                if (gate.Structure != BattleStructureType.Gate)
                {
                    continue;
                }

                if (gate.StructureFacing == BattleStructureFacing.NorthWest)
                {
                    for (var edgeY = 0; edgeY < BattleMapData.Height; edgeY += 1)
                    {
                        var grid = new Vector2I(BattleMapData.Width - 1, edgeY);
                        if (IsCampaignReinforcementEntranceGrid(grid, CampaignBattleSide.Defender) &&
                            IsCampaignSpawnGridAvailable(grid, occupied))
                        {
                            yield return grid;
                        }
                    }
                    continue;
                }

                for (var edgeY = gate.Grid.Y + 1; edgeY < BattleMapData.Height; edgeY += 1)
                {
                    foreach (var edgeX in new[] { 0, BattleMapData.Width - 1 })
                    {
                        var grid = new Vector2I(edgeX, edgeY);
                        if (IsCampaignReinforcementEntranceGrid(grid, CampaignBattleSide.Defender) &&
                            IsCampaignSpawnGridAvailable(grid, occupied))
                        {
                            yield return grid;
                        }
                    }
                }
            }
        }
    }

    private bool IsCampaignReinforcementEntranceGrid(Vector2I grid, CampaignBattleSide side)
    {
        if (_mapData == null ||
            grid.X < 0 || grid.X >= BattleMapData.Width ||
            grid.Y < 0 || grid.Y >= BattleMapData.Height)
        {
            return false;
        }

        var cell = _mapData.GetCell(grid.X, grid.Y);
        if (side == CampaignBattleSide.Attacker)
        {
            return cell.DeploymentZone == BattleDeploymentZone.Attacker;
        }

        if (_activeCampaign?.Stage == CampaignStage.CityBattle)
        {
            // The defender's authored deployment zone is the inner courtyard.
            // Relief forces must be outside the wall, even when a scenario
            // supplies custom entrance coordinates.
            return cell.DeploymentZone == BattleDeploymentZone.None &&
                   !cell.HideGroundOccupantWithForeground &&
                   IsOutsideCityWall(grid);
        }

        return cell.DeploymentZone == BattleDeploymentZone.Defender;
    }

    private bool IsOutsideCityWall(Vector2I grid)
    {
        if (_mapData == null)
        {
            return false;
        }

        for (var y = 0; y < BattleMapData.Height; y += 1)
        {
            for (var x = 0; x < BattleMapData.Width; x += 1)
            {
                var gate = _mapData.GetCell(x, y);
                if (gate.Structure != BattleStructureType.Gate)
                {
                    continue;
                }

                if (gate.StructureFacing == BattleStructureFacing.NorthWest
                    ? grid.X > gate.Grid.X
                    : grid.Y > gate.Grid.Y)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsCampaignSpawnGridAvailable(Vector2I grid, ISet<Vector2I> occupied)
    {
        return _mapData != null &&
               grid.X >= 0 && grid.X < BattleMapData.Width &&
               grid.Y >= 0 && grid.Y < BattleMapData.Height &&
               !_mapData.GetCell(grid.X, grid.Y).BlocksMovement &&
               !occupied.Contains(grid);
    }

    private void KeepBlockedCampaignTeamInReserve(CampaignBattleTeamData team)
    {
        if (_activeCampaign == null)
        {
            return;
        }
        BattleCampaignService.MarkCampaignTeamSpawnBlocked(_activeCampaign, team);
        var order = _activeCampaign.Reinforcements.FirstOrDefault(item => item.Id == team.ReinforcementOrderId);
        if (order == null)
        {
            return;
        }

        AppendBattleLog(
            team.Side == CampaignBattleSide.Attacker ? BattleTeamIdentity.AttackerName : BattleTeamIdentity.DefenderName,
            "Reinforcement",
            BattleFormat(
                "log.campaign.reinforcement_entrance_blocked",
                "Reinforcement entrance blocked; reserve retained: {0} ({1}).",
                GetCampaignReinforcementSideName(order),
                FormatCampaignReinforcementTeams(order)));
    }

    private void CreateCampaignMarker(Node2D unitLayer, Vector2I grid, CampaignBattleTeamData team)
    {
        var (troopType, category, label, moveRange, attackRange, hitPoints) = GetCampaignBattleProfile(team);
        var teamName = team.Side == CampaignBattleSide.Attacker
            ? BattleTeamIdentity.AttackerName
            : BattleTeamIdentity.DefenderName;
        var officer = CampaignRuntimeContext.World?.GetOfficer(team.OfficerId);
        var officerName = officer == null
            ? string.Empty
            : (!string.IsNullOrWhiteSpace(officer.NameZhHant) ? officer.NameZhHant : officer.Name);
        var marker = new BattlePieceMarker
        {
            Name = $"CampaignTeam{team.Id}"
        };
        unitLayer.AddChild(marker);
        var attacker = team.Side == CampaignBattleSide.Attacker;
        CreateMarker(
            marker,
            grid,
            label,
            $"{officerName} {troopType}".Trim(),
            category,
            teamName,
            officerName,
            troopType,
            hitPoints,
            attacker ? new Color("ad4832") : new Color("326b8d"),
            attacker ? new Color("f0d6a8") : new Color("e0f0ff"),
            moveRange: moveRange,
            attackRange: attackRange,
            campaignTeamId: team.Id,
            factionId: team.FactionId,
            controllerType: team.ControllerType);

        var gridKey = GetDefaultGridKey(grid);
        var occupant = _occupantsByGrid[gridKey].Last(item => item.CampaignTeamId == team.Id);
        var updated = occupant with
        {
            TroopCount = category == CategoryUnit ? team.ActiveTroops : occupant.TroopCount,
            HitPoints = category == CategoryUnit ? team.ActiveTroops : occupant.HitPoints,
            MaxHitPoints = category == CategoryUnit ? Math.Max(team.MaximumTroops, team.ActiveTroops + team.WoundedTroops) : occupant.MaxHitPoints,
            WoundedTroops = category == CategoryUnit ? team.WoundedTroops : 0,
            Morale = category == CategoryUnit ? team.Morale : occupant.Morale,
            MessTurns = team.MessTurns ?? occupant.MessTurns,
            Energy = team.Energy ?? occupant.Energy,
            WeaponAmmo = team.WeaponAmmo ?? occupant.WeaponAmmo,
            MaxWeaponAmmo = team.MaxWeaponAmmo ?? occupant.MaxWeaponAmmo,
            CartStock = BattleCartRules.Restore(occupant.TroopType, team.CartStock)
        };
        ReplaceOccupantAtGrid(gridKey, occupant, updated);
        UpdateMarkerStrengthBar(updated);
    }

    private static (string TroopType, string Category, string Label, int Move, int Range, int HitPoints) GetCampaignBattleProfile(CampaignBattleTeamData team)
    {
        if (team.EquipmentType != BattleEquipmentType.None)
        {
            return team.EquipmentType switch
            {
                BattleEquipmentType.SupplyCart => (TroopSupplyCart, CategorySiegeEngine, CartMarkerKey, 3, 0, SupplyCartMaxHitPoints),
                BattleEquipmentType.Ram => (TroopRam, CategorySiegeEngine, "R", 3, 1, RamMaxHitPoints),
                BattleEquipmentType.Ladder => (TroopLadder, CategorySiegeEngine, "L", 3, 1, LadderMaxHitPoints),
                BattleEquipmentType.Catapult => (TroopCatapult, CategorySiegeEngine, "T", 2, 4, CatapultMaxHitPoints),
                _ => (TroopInfantry, CategoryUnit, "I", 4, 1, team.ActiveTroops)
            };
        }

        if (team.TroopType == TroopType.Siege)
        {
            return team.SiegeEngineType switch
            {
                SiegeEngineType.Ram => (TroopRam, CategorySiegeEngine, "R", 3, 1, RamMaxHitPoints),
                SiegeEngineType.Ladder => (TroopLadder, CategorySiegeEngine, "L", 3, 1, LadderMaxHitPoints),
                _ => (TroopCatapult, CategorySiegeEngine, "T", 2, 4, CatapultMaxHitPoints)
            };
        }

        return team.TroopType switch
        {
            TroopType.Spearman => (TroopSpearman, CategoryUnit, "S", 4, 1, team.ActiveTroops),
            TroopType.Cavalry => (TroopCavalry, CategoryUnit, "C", 6, 1, team.ActiveTroops),
            TroopType.Archer => (TroopArcher, CategoryUnit, "A", 4, 3, team.ActiveTroops),
            TroopType.Crossbow => (TroopCrossbow, CategoryUnit, "X", 4, 3, team.ActiveTroops),
            TroopType.Engineer => (TroopInfantry, CategoryUnit, EngineerMarkerKey, 4, 1, team.ActiveTroops),
            _ => (TroopInfantry, CategoryUnit, "I", 4, 1, team.ActiveTroops)
        };
    }

    private string GetCampaignReinforcementSideName(ReinforcementOrderData order)
    {
        var factionName = CampaignRuntimeContext.World == null
            ? FormatTeamName(order.Side == CampaignBattleSide.Attacker
                ? BattleTeamIdentity.AttackerName
                : BattleTeamIdentity.DefenderName)
            : _localization.GetFactionName(CampaignRuntimeContext.World, order.FactionId);
        return BattleFormat("ui.battle.reinforcement_side", "{0} reinforcements", factionName);
    }

    private string FormatCampaignReinforcementTeams(ReinforcementOrderData order)
    {
        return string.Join("、", order.Teams
            .Where(team => team.ActiveTroops > 0)
            .Select(team =>
            {
                var officer = CampaignRuntimeContext.World?.GetOfficer(team.OfficerId);
                var officerName = officer == null
                    ? BattleText("ui.unknown", "Unknown")
                    : FormatOfficerName(!string.IsNullOrWhiteSpace(officer.NameZhHant) ? officer.NameZhHant : officer.Name);
                var troopType = FormatTroopType(GetCampaignBattleProfile(team).TroopType);
                return BattleFormat("ui.battle.reinforcement_team", "{0}/{1} {2:N0}", officerName, troopType, team.ActiveTroops);
            }));
    }

    private void AnnounceCampaignReinforcementArrivals(ISet<int> arrivingOrderIds, ISet<int> deliveredSupplyOrderIds)
    {
        if (_activeCampaign == null || arrivingOrderIds.Count == 0)
        {
            return;
        }

        var arrivals = _activeCampaign.Reinforcements
            .Where(order => arrivingOrderIds.Contains(order.Id) &&
                            order.Status is ReinforcementStatus.Deployed or ReinforcementStatus.Reserve)
            .OrderBy(order => order.Id)
            .ToList();
        if (arrivals.Count == 0)
        {
            return;
        }

        // AdvanceCompletedBattleDay applies every newly-deployed order before this
        // presentation pass. Rebuild the per-side running balance so each log row
        // reports its own prior value, addition, and resulting value rather than
        // subtracting only one order from the already-final total.
        var attackerGold = _teamAGold - arrivals
            .Where(order => deliveredSupplyOrderIds.Contains(order.Id) && order.Side == CampaignBattleSide.Attacker)
            .Sum(order => order.Gold);
        var attackerFood = _teamAFood - arrivals
            .Where(order => deliveredSupplyOrderIds.Contains(order.Id) && order.Side == CampaignBattleSide.Attacker)
            .Sum(order => order.Food);
        var defenderGold = _teamBGold - arrivals
            .Where(order => deliveredSupplyOrderIds.Contains(order.Id) && order.Side == CampaignBattleSide.Defender)
            .Sum(order => order.Gold);
        var defenderFood = _teamBFood - arrivals
            .Where(order => deliveredSupplyOrderIds.Contains(order.Id) && order.Side == CampaignBattleSide.Defender)
            .Sum(order => order.Food);

        var deferredMoralePopups = new List<(BattleGridKey Grid, int MoraleDelta)>();
        var deployedReinforcementOrderIds = arrivals
            .Where(order => deliveredSupplyOrderIds.Contains(order.Id))
            .Select(order => order.Id)
            .ToHashSet();
        var deployedReinforcementTeamIds = _activeCampaign.Teams
            .Where(team => deployedReinforcementOrderIds.Contains(team.ReinforcementOrderId))
            .Select(team => team.Id)
            .ToHashSet();
        var arrivingOfficerSpeakers = _occupantsByGrid.Values
            .SelectMany(occupants => occupants)
            .Where(occupant => occupant.Category == CategoryUnit &&
                               !string.IsNullOrWhiteSpace(occupant.OfficerName) &&
                               deployedReinforcementTeamIds.Contains(occupant.CampaignTeamId))
            .ToList();
        foreach (var order in arrivals)
        {
            var sideName = GetCampaignReinforcementSideName(order);
            var teams = FormatCampaignReinforcementTeams(order);
            AppendBattleLog(
                order.Side == CampaignBattleSide.Attacker ? BattleTeamIdentity.AttackerName : BattleTeamIdentity.DefenderName,
                "Reinforcement",
                BattleFormat(
                    "log.campaign.reinforcement_arrived",
                    "Reinforcements arrived: {0}; teams: {1}; gold {2:N0}, food {3:N0}.",
                    sideName,
                    teams,
                    deliveredSupplyOrderIds.Contains(order.Id) ? order.Gold : 0,
                    deliveredSupplyOrderIds.Contains(order.Id) ? order.Food : 0));
            if (deliveredSupplyOrderIds.Contains(order.Id))
            {
                var previousGold = order.Side == CampaignBattleSide.Attacker ? attackerGold : defenderGold;
                var previousFood = order.Side == CampaignBattleSide.Attacker ? attackerFood : defenderFood;
                var finalGold = previousGold + order.Gold;
                var finalFood = previousFood + order.Food;
                AppendBattleLog(
                    order.Side == CampaignBattleSide.Attacker ? BattleTeamIdentity.AttackerName : BattleTeamIdentity.DefenderName,
                    "Reinforcement",
                    BattleFormat(
                        "log.campaign.reinforcement_resources_applied",
                        "Reinforcement supplies applied: gold {0:N0} + {1:N0} = {2:N0}; food {3:N0} + {4:N0} = {5:N0}.",
                        previousGold, order.Gold, finalGold,
                        previousFood, order.Food, finalFood));
                if (order.Side == CampaignBattleSide.Attacker)
                {
                    attackerGold = finalGold;
                    attackerFood = finalFood;
                }
                else
                {
                    defenderGold = finalGold;
                    defenderFood = finalFood;
                }
                if (order.Teams.Any(team => team.ActiveTroops > 0 && team.Location == CampaignTeamLocation.Field))
                {
                    ApplyTeamMoraleBonus(
                        order.Side == CampaignBattleSide.Attacker ? BattleTeamIdentity.AttackerName : BattleTeamIdentity.DefenderName,
                        ReinforcementArrivalFriendlyMoraleBonus,
                        BattleText("log.campaign.reinforcement_morale_friendly", "reinforcements arrived"),
                        deferredPopups: deferredMoralePopups);
                    ApplyTeamMoralePenalty(
                        order.Side == CampaignBattleSide.Attacker ? BattleTeamIdentity.DefenderName : BattleTeamIdentity.AttackerName,
                        ReinforcementArrivalOpponentMoralePenalty,
                        BattleText("log.campaign.reinforcement_morale_opponent", "enemy reinforcements arrived"),
                        deferredPopups: deferredMoralePopups);
                }
            }
        }

        ShowCampaignReinforcementArrivalNotice(
            FormatCampaignReinforcementArrivalNotice(arrivals, deliveredSupplyOrderIds),
            deferredMoralePopups,
            arrivingOfficerSpeakers);
    }

    private string FormatCampaignReinforcementArrivalNotice(IReadOnlyCollection<ReinforcementOrderData> arrivals, ISet<int> deliveredSupplyOrderIds)
    {
        var lines = arrivals
            .GroupBy(order => new { order.Side, order.FactionId })
            .OrderBy(group => group.Key.Side)
            .ThenBy(group => group.Key.FactionId)
            .Select(group =>
            {
                var representative = group.First();
                var teams = string.Join("、", group.SelectMany(order => order.Teams)
                    .Where(team => team.ActiveTroops > 0)
                    .Select(team =>
                    {
                        var officer = CampaignRuntimeContext.World?.GetOfficer(team.OfficerId);
                        var officerName = officer == null
                            ? BattleText("ui.unknown", "Unknown")
                            : FormatOfficerName(!string.IsNullOrWhiteSpace(officer.NameZhHant) ? officer.NameZhHant : officer.Name);
                        return BattleFormat(
                            "ui.battle.reinforcement_team",
                            "{0}/{1} {2:N0}",
                            officerName,
                            FormatTroopType(GetCampaignBattleProfile(team).TroopType),
                            team.ActiveTroops);
                    }));
                var gold = group.Where(order => deliveredSupplyOrderIds.Contains(order.Id)).Sum(order => order.Gold);
                var food = group.Where(order => deliveredSupplyOrderIds.Contains(order.Id)).Sum(order => order.Food);
                if (gold > 0 || food > 0)
                {
                    var supplies = BattleFormat("ui.battle.reinforcement_arrival_supplies", "Gold {0:N0}, food {1:N0}", gold, food);
                    teams = string.IsNullOrEmpty(teams) ? supplies : $"{teams} · {supplies}";
                }
                return BattleFormat(
                    "ui.battle.reinforcement_arrival_group",
                    "{0}: {1}",
                    GetCampaignReinforcementSideName(representative),
                    teams);
            });
        return BattleFormat(
            "ui.battle.reinforcement_arrival_batch",
            "Reinforcements arrived ({0})\n{1}",
            arrivals.Count,
            string.Join("\n", lines));
    }

    private void HandleCampaignCompletedDay()
    {
        if (_activeCampaign == null || _campaignReturnQueued)
        {
            return;
        }

        SyncCampaignFromBattle();
        var previousOrders = _activeCampaign.Reinforcements.ToDictionary(order => order.Id, order =>
            (order.Status, SuppliesDelivered: order.SuppliesDelivered ?? order.Status == ReinforcementStatus.Deployed));
        var previousInvitations = _activeCampaign.Invitations.ToDictionary(item => item.Id, item => item.Status);
        BattleCampaignService.AdvanceCompletedBattleDay(_activeCampaign, CampaignRuntimeContext.World);
        AnnounceCampaignInvitationResponses(previousInvitations);
        ApplyCovertOfficerDefections();
        SyncCampaignResourcesToHud();
        if (GetNodeOrNull<Node2D>("MapRoot/UnitLayer") is { } unitLayer)
        {
            DeployCampaignTeams(unitLayer);
        }
        var arrivingOrderIds = _activeCampaign.Reinforcements.Where(order => previousOrders.TryGetValue(order.Id, out var previous) &&
                ((previous.Status == ReinforcementStatus.Traveling && order.Status is ReinforcementStatus.Reserve or ReinforcementStatus.Deployed) ||
                 (previous.Status == ReinforcementStatus.Reserve && order.Status == ReinforcementStatus.Deployed)))
            .Select(order => order.Id).ToHashSet();
        var deliveredSupplyOrderIds = _activeCampaign.Reinforcements.Where(order => arrivingOrderIds.Contains(order.Id) &&
                order.Status == ReinforcementStatus.Deployed && order.SuppliesDelivered == true &&
                previousOrders.TryGetValue(order.Id, out var previous) && !previous.SuppliesDelivered)
            .Select(order => order.Id).ToHashSet();
        AnnounceCampaignReinforcementArrivals(arrivingOrderIds, deliveredSupplyOrderIds);
        RecalculateBattleHudTotals();
        ConfigureHud();
    }

    private void CheckCampaignPauseAfterSupply()
    {
        if (_activeCampaign == null || _campaignReturnQueued) return;

        // Arrivals are processed before desertion. Persist both before handing
        // the campaign back to the map for a reply or monthly recovery.
        SyncCampaignFromBattle();
        RefreshBattleResultState();
        if (_isBattleFinished) return;
        var playerFactionId = CampaignRuntimeContext.World?.Factions.FirstOrDefault(faction => faction.IsPlayer)?.Id ?? 0;
        if (playerFactionId > 0 && !BattleCampaignService.HasReachedMonthlyBattleLimit(_activeCampaign, GetMonthlyBattleDayLimit()) &&
            _activeCampaign.Invitations.Any(item => item.InvitedFactionId == playerFactionId && item.Status == BattleInvitationStatus.Pending && item.ResponseBattleDays <= 0))
        {
            _activeCampaign.BattleSnapshotJson = CreateCampaignBattleSnapshot();
            _activeCampaign.IsAwaitingPlayerSupportResponse = true;
            QueueCampaignReturnToGameplay();
            return;
        }
        // A caravan ambush is resolved in one uninterrupted encounter: it has
        // no monthly pause and therefore cannot open reinforcement windows.
        if (_activeCampaign.IsCaravanEscortBattle ||
            !BattleCampaignService.HasReachedMonthlyBattleLimit(_activeCampaign, GetMonthlyBattleDayLimit()))
        {
            return;
        }

        _activeCampaign.BattleSnapshotJson = CreateCampaignBattleSnapshot();
        _campaignMonthLimitReached = true;
        if (CampaignRuntimeContext.World != null)
        {
            // A monthly pause returns control to Gameplay.  Do not resume the
            // original attack-resolution chain, or it would advance the month
            // and immediately launch this campaign again before the map is seen.
            CampaignRuntimeContext.World.ResumeAttackResolutionAfterCampaign = false;
            CampaignRuntimeContext.World.IsBattleResolutionPhase = true;
        }
        AppendBattleLog(
            "Battle",
            "Campaign",
            BattleFormat(
                "log.campaign.month_limit_reached",
                "Monthly battle limit reached: battle suspended after {0} days.",
                GetMonthlyBattleDayLimit()));
    }

    private void RetryCampaignReinforcementDeploymentForDebug()
    {
        if (_activeCampaign == null || GetNodeOrNull<Node2D>("MapRoot/UnitLayer") is not { } unitLayer) return;
        var previous = _activeCampaign.Reinforcements.ToDictionary(order => order.Id,
            order => (order.Status, SuppliesDelivered: order.SuppliesDelivered == true));
        BattleCampaignService.PromoteReserves(_activeCampaign, CampaignBattleSide.Attacker);
        BattleCampaignService.PromoteReserves(_activeCampaign, CampaignBattleSide.Defender);
        DeployCampaignTeams(unitLayer);
        var deployed = _activeCampaign.Reinforcements.Where(order => previous.TryGetValue(order.Id, out var old) &&
            old.Status is ReinforcementStatus.Reserve or ReinforcementStatus.Arrived && order.Status == ReinforcementStatus.Deployed)
            .Select(order => order.Id).ToHashSet();
        var supplied = _activeCampaign.Reinforcements.Where(order => deployed.Contains(order.Id) &&
            order.SuppliesDelivered == true && !previous[order.Id].SuppliesDelivered).Select(order => order.Id).ToHashSet();
        AnnounceCampaignReinforcementArrivals(deployed, supplied);
        RecalculateBattleHudTotals();
        ConfigureHud();
        RefreshBattleResultState();
    }

    private void AnnounceCampaignInvitationResponses(IReadOnlyDictionary<int, BattleInvitationStatus> previous)
    {
        if (_activeCampaign == null || CampaignRuntimeContext.World is not { } world) return;
        var playerId = world.Factions.FirstOrDefault(faction => faction.IsPlayer)?.Id ?? 0;
        foreach (var invitation in _activeCampaign.Invitations.Where(item => item.InviterFactionId == playerId &&
                     previous.TryGetValue(item.Id, out var status) && status == BattleInvitationStatus.Pending &&
                     item.Status is BattleInvitationStatus.Accepted or BattleInvitationStatus.Declined))
        {
            var name = _localization.GetFactionName(world, invitation.InvitedFactionId);
            var order = BattleCampaignService.GetInvitationReinforcement(_activeCampaign, invitation);
            var message = invitation.Status == BattleInvitationStatus.Accepted && order != null
                ? BattleFormat("log.campaign.envoy_accepted", "{0} accepted: troops {1:N0}, gold {2:N0}, food {3:N0}; arrival in {4} days.", name,
                    order.Teams.Sum(team => team.ActiveTroops), order.Gold, order.Food, order.RemainingBattleDays)
                : BattleFormat("log.campaign.envoy_declined", "{0} declined the support request.", name);
            var returnedEnvoy = invitation.Status == BattleInvitationStatus.Declined ||
                                (invitation.Status == BattleInvitationStatus.Accepted && order != null &&
                                 !order.Teams.Any(team => team.OfficerId == invitation.EnvoyOfficerId))
                ? _activeCampaign.Teams.FirstOrDefault(team => team.OfficerId == invitation.EnvoyOfficerId && team.FactionId == playerId)
                : null;
            if (returnedEnvoy != null)
                message += " " + (returnedEnvoy.ActiveTroops > 0
                    ? BattleFormat("log.campaign.envoy_returned_troops", "The envoy returned with {0:N0} reserve troops.", returnedEnvoy.ActiveTroops)
                    : BattleFormat("log.campaign.envoy_returned_waiting", "The envoy returned and is waiting for reserve troops."));
            AppendBattleLog("Battle", "Diplomacy", message);
            ShowBattleEventNotice(message);
        }
    }

    private void ApplyCovertOfficerDefections()
    {
        var world = CampaignRuntimeContext.World;
        if (_activeCampaign == null || world == null || _activeCampaign.TotalBattleDays != 1) return;
        foreach (var (grid, occupants) in _occupantsByGrid.ToList())
        {
            foreach (var occupant in occupants.Where(item => item.Category == CategoryUnit && item.CampaignTeamId > 0).ToList())
            {
                var team = _activeCampaign.Teams.FirstOrDefault(item => item.Id == occupant.CampaignTeamId);
                if (team == null) continue;
                var agent = world.CovertOfficerRecords.FirstOrDefault(item => item.OfficerId == team.OfficerId && CovertOfficerRules.IsValid(world, item));
                if (agent == null) continue;
                var opposingFaction = team.Side == CampaignBattleSide.Attacker ? _activeCampaign.DefenderFactionId : _activeCampaign.AttackerFactionId;
                if (agent.SponsorFactionId != opposingFaction) continue;
                if (world.GetFaction(agent.SponsorFactionId)?.IsPlayer == false) agent.AwaitingDefection = true;
                if (!CovertOfficerRules.TryDefect(world, _activeCampaign, team)) continue;
                var converted = occupant with
                {
                    TeamName = team.Side == CampaignBattleSide.Attacker ? BattleTeamIdentity.AttackerName : BattleTeamIdentity.DefenderName,
                    FactionId = team.FactionId,
                    ControllerType = team.ControllerType,
                    TroopCount = team.ActiveTroops,
                    HitPoints = team.ActiveTroops,
                    MaxHitPoints = team.MaximumTroops,
                    WoundedTroops = 0
                };
                ReplaceOccupantAtGrid(grid, occupant, converted);
                if (_selectedUnit == occupant) CancelCommandAction(clearSelection: true);
                RefreshMarkerTeamVisual(converted);
                var name = world.GetOfficer(team.OfficerId) is { } officer ? _localization.GetOfficerName(officer) : occupant.OfficerName;
                var message = BattleFormat("ui.battle.covert_defection", "{0} defects with {1:N0} soldiers; {2:N0} withdraw.", name, team.ActiveTroops, occupant.TroopCount - team.ActiveTroops);
                AppendBattleLog("Battle", "Defection", message);
                ShowBattleEventNotice(message);
            }
        }
        RefreshHiddenUnitVisibility();
        RefreshHighlights();
    }

    private void HandleStandaloneTestCompletedDay()
    {
        if (_activeCampaign != null ||
            _debugMonthlyBattleDayLimit <= 0 ||
            _standaloneMonthLimitReached ||
            _battleDateDay <= _debugMonthlyBattleDayLimit)
        {
            return;
        }

        _standaloneMonthLimitReached = true;
        AppendBattleLog(
            "Battle",
            "Debug",
            BattleText(
                "log.debug_month_limit_test_reached",
                "Debug: the standalone test reached its monthly battle limit."));
    }

    private void SyncCampaignFromBattle()
    {
        if (_activeCampaign == null)
        {
            return;
        }

        CampaignReorganizationRules.SynchronizeReinforcementTeamReferences(_activeCampaign);

        var occupants = _occupantsByGrid.Values.SelectMany(items => items)
            .Where(item => item.CampaignTeamId > 0)
            .ToDictionary(item => item.CampaignTeamId);
        if (_activeCampaign.PalaceGuardInitial != null && CampaignRuntimeContext.World is { } world)
            CourtSecurity.RecordDefense(world, _activeCampaign, PalaceStrength());
        foreach (var team in _activeCampaign.Teams.Where(team => team.Location == CampaignTeamLocation.Field ||
                                                                  (_activeCampaign.Stage == CampaignStage.CityBattle && team.Location == CampaignTeamLocation.InnerCity)))
        {
            if (!occupants.TryGetValue(team.Id, out var occupant))
            {
                CampaignTroopOriginRules.ApplyCounts(team, 0, team.WoundedTroops);
                team.Location = CampaignTeamLocation.Eliminated;
                continue;
            }

            if (occupant.Category == CategoryUnit)
            {
                CampaignTroopOriginRules.ApplyCounts(team, occupant.TroopCount, occupant.WoundedTroops);
                team.MaximumTroops = Math.Max(team.MaximumTroops, team.ActiveTroops + team.WoundedTroops);
                team.Morale = occupant.Morale ?? team.Morale;
            }
            team.MessTurns = occupant.MessTurns;
            team.Energy = occupant.Energy;
            team.WeaponAmmo = occupant.WeaponAmmo;
            team.MaxWeaponAmmo = occupant.MaxWeaponAmmo;
            team.CartStock = occupant.CartStock;
        }

        _activeCampaign.AttackerGold = _teamAGold;
        _activeCampaign.AttackerFood = _teamAFood;
        if (_activeCampaign.IsCaravanEscortBattle)
        {
            // Escort cargo is deliberately outside the generic defender supply
            // pool so its gold is not consumed as upkeep.
            _activeCampaign.CaravanFood = Math.Max(0, _teamBFood);
            _activeCampaign.DefenderGold = 0;
            _activeCampaign.DefenderFood = 0;
        }
        else
        {
            _activeCampaign.DefenderGold = _teamBGold;
            _activeCampaign.DefenderFood = _teamBFood;
        }
    }

    private void SyncCampaignResourcesToHud()
    {
        if (_activeCampaign == null)
        {
            return;
        }

        _teamAGold = _activeCampaign.AttackerGold;
        _teamAFood = _activeCampaign.AttackerFood;
        SyncCampaignDefenderSupplyToBattle();
    }

    private void SyncCampaignDefenderSupplyToBattle()
    {
        if (_activeCampaign?.IsCaravanEscortBattle == true)
        {
            _teamBGold = 0;
            _teamBFood = Math.Max(0, _activeCampaign.CaravanFood);
            return;
        }

        _teamBGold = _activeCampaign?.DefenderGold ?? 0;
        _teamBFood = _activeCampaign?.DefenderFood ?? 0;
    }

    private bool HandleCampaignBattleFinished()
    {
        if (_activeCampaign == null || _campaignResultHandled || CampaignRuntimeContext.World == null)
        {
            return false;
        }

        _campaignResultHandled = true;
        SyncCampaignFromBattle();
        if (_activeCampaign.IsCaravanEscortBattle)
        {
            _activeCampaign.CaravanEscortOutcome = HasCaravanEscortDeliveryCompleted()
                ? CaravanEscortOutcome.Delivered
                : HasActiveCaravanBattleTeam(isDefender: false)
                    ? HasCaravanTransportTeamReturnedToSource()
                        ? CaravanEscortOutcome.ReturnedToSource
                        : CaravanEscortOutcome.Plundered
                    : CaravanEscortOutcome.Delivered;
            BattleCampaignService.CompleteCaravanEscortCampaign(
                CampaignRuntimeContext.World,
                _activeCampaign,
                _activeCampaign.CaravanEscortOutcome);
            QueueCampaignReturnToGameplay(showResult: true);
            return true;
        }
        var attackerWon = HasActiveOfficerBattleTeam(isDefender: false) || _attackerOutpostVictorySecured;
        if (_activeCampaign.Stage == CampaignStage.FieldBattle && attackerWon)
        {
            _activeCampaign.AttackerWonFieldBattle = true;
            _activeCampaign.BattleSnapshotJson = string.Empty;
            if (BattleCampaignService.HasEffectiveInnerCityDefender(_activeCampaign) ||
                CourtSecurity.CanDefend(CampaignRuntimeContext.World, _activeCampaign))
            {
                // The field encounter consumes its current battle day.  The
                // next stage begins at the following dawn, including normal
                // reinforcement and invitation progress for the elapsed day.
                BattleCampaignService.AdvanceCompletedBattleDay(_activeCampaign, CampaignRuntimeContext.World, promoteArrivedReinforcements: false);
                if (CampaignRuntimeContext.World.GetFaction(_activeCampaign.AttackerFactionId)?.IsPlayer != true)
                    _activeCampaign.PostFieldDecision = CampaignPostFieldDecisionRules.ChooseAiDecision(CampaignRuntimeContext.World, _activeCampaign, GetMonthlyBattleDayLimit());
                _activeCampaign.IsAwaitingPlayerDecision = true;
                ShowPostFieldBattleDecision();
                return true;
            }

            _activeCampaign.Stage = CampaignStage.CityBattle;
        }

        var world = CampaignRuntimeContext.World;
        var reportStart = world.BattleReports.Count;
        BattleCampaignService.CompleteCampaign(
            world,
            _activeCampaign,
            attackerWon ? CampaignBattleSide.Attacker : CampaignBattleSide.Defender);
        var captives = world.BattleReports.Skip(reportStart).SelectMany(r => r.CapturedOfficerIds).Distinct().ToList();
        if (captives.Count > 0 && _resultDetail != null)
        {
            var names = captives.Select(id => world.GetOfficer(id)).OfType<OfficerData>()
                .Select(o => _localization.GetOfficerName(o)).Take(4);
            _resultDetail.Text = BattleFormat("ui.battle.result_captives", "Captured officers ({0})  {1}",
                captives.Count, string.Join(" · ", names) + (captives.Count > 4 ? " …" : ""));
            _resultDetail.Visible = true;
        }
        QueueCampaignReturnToGameplay(showResult: true);
        return true;
    }

    private void ShowPostFieldBattleDecision()
    {
        var campaign = _activeCampaign;
        if (campaign == null) return;
        if (_campaignDecisionPanel != null)
        {
            _campaignDecisionPanel.Visible = true;
            return;
        }

        var canvas = new CanvasLayer { Layer = 200 };
        AddChild(canvas);
        var shade = new ColorRect
        {
            Color = new Color(0.02f, 0.025f, 0.04f, 0.78f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        canvas.AddChild(shade);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        canvas.AddChild(center);
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(480, 0)
        };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.06f, 0.09f, 0.99f),
            BorderColor = new Color(0.68f, 0.51f, 0.22f),
            BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2,
            CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6,
            ContentMarginLeft = 20, ContentMarginTop = 20, ContentMarginRight = 20, ContentMarginBottom = 20
        });
        center.AddChild(panel);
        _campaignDecisionPanel = new VBoxContainer();
        _campaignDecisionPanel.AddThemeConstantOverride("separation", 10);
        panel.AddChild(_campaignDecisionPanel);
        var playerControlsAttacker = CampaignRuntimeContext.World?.GetFaction(campaign.AttackerFactionId)?.IsPlayer == true;
        var title = playerControlsAttacker
            ? BattleText("ui.battle.campaign_field_victory", "Field victory: choose the next operation")
            : campaign.PostFieldDecision switch
            {
                PostFieldBattleDecision.ImmediateAssault => BattleText("ui.battle.ai_assault_now", "The attacker will assault now."),
                PostFieldBattleDecision.PrepareNextMonthSiege => BattleText("ui.battle.ai_prepare_siege", "The attacker will prepare for next month."),
                _ => BattleText("ui.battle.ai_withdraw", "The attacker will withdraw.")
            };
        var titleLabel = new Label
        {
            Text = title,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        titleLabel.AddThemeFontSizeOverride("font_size", 22);
        titleLabel.AddThemeColorOverride("font_color", new Color(0.94f, 0.86f, 0.68f));
        _campaignDecisionPanel.AddChild(titleLabel);
        if (playerControlsAttacker || campaign.PostFieldDecision != PostFieldBattleDecision.Withdraw)
        {
            var reorganize = new Button { Text = BattleText("ui.battle.reorganize", "Reorganize troops"), CustomMinimumSize = new Vector2(390, 48) };
            ApplyBattleOptionButtonStyle(reorganize);
            reorganize.Pressed += ShowCampaignReorganization;
            _campaignDecisionPanel.AddChild(reorganize);
        }
        if (playerControlsAttacker)
        {
            if (BattleCampaignService.HasReachedMonthlyBattleLimit(campaign, GetMonthlyBattleDayLimit()))
                _campaignDecisionPanel.AddChild(new Label { Text = BattleText("ui.battle.campaign_month_assault_unavailable", "Monthly battle limit reached; assault starts next month."), AutowrapMode = TextServer.AutowrapMode.WordSmart });
            AddCampaignDecisionButton(BattleText("ui.battle.campaign_assault_now", "Assault now"), PostFieldBattleDecision.ImmediateAssault,
                BattleCampaignService.HasReachedMonthlyBattleLimit(campaign, GetMonthlyBattleDayLimit()));
            AddCampaignDecisionButton(BattleText("ui.battle.campaign_prepare_next_month", "Prepare next month"), PostFieldBattleDecision.PrepareNextMonthSiege);
            AddCampaignDecisionButton(BattleText("ui.battle.campaign_withdraw", "Withdraw"), PostFieldBattleDecision.Withdraw);
        }
        else
            AddCampaignDecisionButton(BattleText("ui.battle.ai_decision_continue", "Continue"), campaign.PostFieldDecision);
    }

    private void AddCampaignDecisionButton(string text, PostFieldBattleDecision decision, bool disabled = false)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(390, 48), Disabled = disabled };
        ApplyBattleOptionButtonStyle(button);
        button.Pressed += () => OnPostFieldBattleDecision(decision);
        _campaignDecisionPanel?.AddChild(button);
    }

    private void OnPostFieldBattleDecision(PostFieldBattleDecision decision)
    {
        if (_activeCampaign == null || CampaignRuntimeContext.World == null)
        {
            return;
        }

        if (decision is PostFieldBattleDecision.ImmediateAssault or PostFieldBattleDecision.PrepareNextMonthSiege)
        {
            var playerFaction = CampaignRuntimeContext.World.Factions.FirstOrDefault(faction => faction.IsPlayer);
            if (playerFaction != null)
            {
                CampaignReorganizationRules.InitializeCapacities(CampaignRuntimeContext.World, _activeCampaign);
                CampaignReorganizationRules.ReorganizeAiTeams(_activeCampaign, playerFaction.Id);
            }
        }
        BattleCampaignService.ApplyPostFieldDecision(_activeCampaign, decision);
        if (decision == PostFieldBattleDecision.ImmediateAssault)
        {
            _activeCampaign.BattleSnapshotJson = string.Empty;
            var targetCity = CampaignRuntimeContext.World.GetCity(_activeCampaign.TargetCityId);
            PendingLaunchOptions = new LaunchOptions(BattleScenarioType.SiegeAssault, true, _activeCampaign.Id);
            var scenePath = targetCity?.Id % 2 == 0
                ? "res://scenes/battle/BattleSceneNorthWest.tscn"
                : "res://scenes/battle/BattleScene.tscn";
            GetTree().ChangeSceneToFile(scenePath);
            return;
        }
        if (decision == PostFieldBattleDecision.Withdraw)
        {
            BattleCampaignService.CompleteCampaign(CampaignRuntimeContext.World, _activeCampaign, CampaignBattleSide.Defender);
        }
        QueueCampaignReturnToGameplay();
    }

    private void HandleCampaignTeamRetreat(BattleOccupantInfo unit)
    {
        if (_activeCampaign == null || unit.CampaignTeamId <= 0)
        {
            return;
        }

        var team = _activeCampaign.Teams.FirstOrDefault(item => item.Id == unit.CampaignTeamId);
        if (team == null)
        {
            return;
        }

        CampaignTroopOriginRules.ApplyCounts(team, unit.TroopCount, unit.WoundedTroops);
        team.Location = team.Side == CampaignBattleSide.Defender && _activeCampaign.Stage == CampaignStage.FieldBattle
            ? CampaignTeamLocation.InnerCity
            : CampaignTeamLocation.NeighborCity;
    }

    // Returns true whenever this is a campaign retreat, including a blocked or
    // player-prompted retreat.  Standalone test battles keep their old behaviour.
    private bool TryHandleCampaignRetreat(BattleOccupantInfo unit, BattleGridKey grid)
    {
        if (_activeCampaign == null || CampaignRuntimeContext.World == null || unit.CampaignTeamId <= 0)
        {
            return false;
        }

        var team = _activeCampaign.Teams.FirstOrDefault(item => item.Id == unit.CampaignTeamId);
        if (team == null)
        {
            return false;
        }

        // Battle damage is held on the live occupant until the campaign snapshot
        // sync.  Copy it before a retreat writes the team back to a city.
        CampaignTroopOriginRules.ApplyCounts(team, unit.TroopCount, unit.WoundedTroops);

        if (IsCaravanEscortArrivalExit(unit, grid))
        {
            if (!BattleCampaignService.TryDeliverCaravanEscortTeam(CampaignRuntimeContext.World, _activeCampaign, team))
            {
                ShowBattleEventNotice(BattleText("ui.battle.retreat_no_destination", "No city is available for this retreat."));
                return true;
            }

            CompleteSelectedRetreat(unit, grid, campaignReturnHandled: true, isArrival: true);
            return true;
        }

        if (IsCaravanEscortReturnExit(unit, grid))
        {
            if (!BattleCampaignService.TryReturnCaravanEscortTeamToSource(CampaignRuntimeContext.World, _activeCampaign, team))
            {
                ShowBattleEventNotice(BattleText("ui.battle.retreat_no_destination", "No city is available for this retreat."));
                return true;
            }

            AppendBattleLog(unit, "Retreat", $"{FormatLogUnit(unit)} returns to the source city.");
            CompleteSelectedRetreat(unit, grid, campaignReturnHandled: true);
            return true;
        }

        if (team.OfficerId <= 0)
        {
            if (!BattleCampaignService.TryReturnSupportTeamToOrigin(CampaignRuntimeContext.World, team))
            {
                ShowBattleEventNotice(BattleText(
                    "ui.battle.retreat_no_destination",
                    "No city is available for this retreat."));
                AppendBattleLog(unit, "Retreat", $"{FormatLogUnit(unit)} cannot retreat: no valid origin city.");
                MarkCampaignRetreatBlockedForAi(unit);
                return true;
            }

            CompleteSelectedRetreat(unit, grid, campaignReturnHandled: true);
            return true;
        }

        var destinations = BattleCampaignService.GetRetreatDestinations(CampaignRuntimeContext.World, _activeCampaign, team);
        if (destinations.Count == 0)
        {
            ShowBattleEventNotice(BattleText(
                "ui.battle.retreat_no_destination",
                "No city is available for this retreat."));
            AppendBattleLog(unit, "Retreat", $"{FormatLogUnit(unit)} cannot retreat: no adjacent friendly or neutral city.");
            MarkCampaignRetreatBlockedForAi(unit);
            return true;
        }

        if (team.ControllerType == CampaignControllerType.Player)
        {
            ShowCampaignRetreatDestinationDialog(unit, grid, team, destinations);
            return true;
        }

        // AI prefers an existing friendly city with the strongest garrison; it
        // only claims a neutral neighbour when no friendly refuge exists.
        var destination = destinations
            .OrderBy(city => city.OwnerFactionId == team.FactionId ? 0 : 1)
            .ThenByDescending(city => city.Troops + city.Defense * 10)
            .ThenBy(city => city.Id)
            .First();
        if (BattleCampaignService.TryRetreatTeamToCity(CampaignRuntimeContext.World, _activeCampaign, team, destination.Id))
        {
            AppendBattleLog(unit, "Retreat", $"{FormatLogUnit(unit)} retreats to {destination.NameZhHant}.");
            if (team.DisbandedTroops > 0)
                AppendBattleLog(unit, "Retreat", $"{BattleText("ui.battle.loan_troops_disband", "Borrowed troops disband")}: {team.DisbandedTroops}");
            CompleteSelectedRetreat(unit, grid, campaignReturnHandled: true);
        }

        return true;
    }

    private bool HasCaravanEscortDeliveryCompleted()
    {
        if (_activeCampaign?.IsCaravanEscortBattle != true)
        {
            return false;
        }

        // A convoy only completes after every transport piece has left the
        // battle map. At least one must have used NE to reach the destination;
        // the remaining teams may have withdrawn through SW to the source.
        if (HasActiveCaravanBattleTeam(isDefender: true))
        {
            return false;
        }

        return _activeCampaign.Teams.Any(team =>
            team.Side == CampaignBattleSide.Defender &&
            team.Location == CampaignTeamLocation.NeighborCity &&
            team.RetreatDestinationCityId == _activeCampaign.TargetCityId);
    }

    private bool HasCaravanTransportTeamReturnedToSource()
    {
        return _activeCampaign?.IsCaravanEscortBattle == true &&
               _activeCampaign.Teams.Any(team =>
                   team.Side == CampaignBattleSide.Defender &&
                   team.Location == CampaignTeamLocation.NeighborCity &&
                   team.RetreatDestinationCityId == _activeCampaign.SourceCityId);
    }

    private void MarkCampaignRetreatBlockedForAi(BattleOccupantInfo unit)
    {
        if (IsCurrentTurnManagedByAi())
        {
            MarkUnitActed(unit);
        }
    }

    private void ShowCampaignRetreatDestinationDialog(
        BattleOccupantInfo unit,
        BattleGridKey grid,
        CampaignBattleTeamData team,
        IReadOnlyList<CityData> destinations)
    {
        var scene = GD.Load<PackedScene>("res://scenes/ui/main/RetreatDestinationDialog.tscn");
        var overlay = scene?.Instantiate<Control>();
        var uiLayer = GetNodeOrNull<CanvasLayer>("UiLayer");
        if (overlay == null || uiLayer == null)
        {
            ShowBattleEventNotice(BattleText("ui.battle.retreat_no_destination", "No city is available for this retreat."));
            return;
        }

        var root = overlay.GetNodeOrNull<VBoxContainer>("CenterContainer/AdvisorDialogPanel/AdvisorDialogRoot");
        var panel = overlay.GetNodeOrNull<PanelContainer>("CenterContainer/AdvisorDialogPanel");
        var centerContainer = overlay.GetNodeOrNull<Control>("CenterContainer");
        var titleBar = root?.GetNodeOrNull<Control>("TitleBarPanel/TitleBar");
        var titleLabel = root?.GetNodeOrNull<Label>("TitleBarPanel/TitleBar/TitleLabel");
        var titleCloseButton = root?.GetNodeOrNull<Button>("TitleBarPanel/TitleBar/CloseButton");
        var promptLabel = root?.GetNodeOrNull<Label>("PromptLabel");
        var destinationContainer = root?.GetNodeOrNull<VBoxContainer>("DestinationScroll/Destinations");
        var noDestinationLabel = root?.GetNodeOrNull<Label>("DestinationScroll/Destinations/NoDestinationLabel");
        var cancelButton = root?.GetNodeOrNull<Button>("ButtonRow/CancelButton");
        if (root == null || panel == null || centerContainer == null || titleBar == null || promptLabel == null || destinationContainer == null || noDestinationLabel == null || cancelButton == null)
        {
            overlay.QueueFree();
            ShowBattleEventNotice(BattleText("ui.battle.retreat_no_destination", "No city is available for this retreat."));
            return;
        }

        uiLayer.AddChild(overlay);
        overlay.ZIndex = 220;
        overlay.MouseFilter = Control.MouseFilterEnum.Ignore;
        centerContainer.MouseFilter = Control.MouseFilterEnum.Ignore;
        panel.MouseFilter = Control.MouseFilterEnum.Stop;
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        titleBar.MouseFilter = Control.MouseFilterEnum.Stop;
        titleBar.MouseDefaultCursorShape = Control.CursorShape.Drag;
        panel.Size = panel.CustomMinimumSize;
        var viewportSize = overlay.GetViewportRect().Size;
        panel.Position = new Vector2(
            Mathf.Max(0.0f, (viewportSize.X - panel.Size.X) * 0.5f),
            Mathf.Max(0.0f, (viewportSize.Y - panel.Size.Y) * 0.5f));

        var isDragging = false;
        var dragOffset = Vector2.Zero;
        titleBar.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mouseButton && mouseButton.ButtonIndex == MouseButton.Left)
            {
                if (mouseButton.Pressed)
                {
                    isDragging = true;
                    dragOffset = mouseButton.GlobalPosition - panel.GlobalPosition;
                }
                else
                {
                    isDragging = false;
                }

                titleBar.AcceptEvent();
                return;
            }

            if (@event is InputEventMouseMotion mouseMotion && isDragging)
            {
                var maxX = Mathf.Max(0.0f, overlay.GetViewportRect().Size.X - panel.Size.X);
                var maxY = Mathf.Max(0.0f, overlay.GetViewportRect().Size.Y - panel.Size.Y);
                var target = mouseMotion.GlobalPosition - dragOffset;
                panel.Position = new Vector2(
                    Mathf.Clamp(target.X, 0.0f, maxX),
                    Mathf.Clamp(target.Y, 0.0f, maxY));
                titleBar.AcceptEvent();
            }
        };
        panel.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton or InputEventMouseMotion)
            {
                panel.AcceptEvent();
            }
        };

        if (titleLabel != null)
        {
            titleLabel.Text = BattleText("ui.battle.retreat_destination_title", "Choose retreat destination");
        }
        var retreatOriginCityId = BattleCampaignService.GetRetreatOriginCityId(_activeCampaign!, team);
        var retreatFactionId = CampaignRuntimeContext.World == null
            ? team.FactionId
            : BattleCampaignService.GetRetreatFactionId(CampaignRuntimeContext.World, team);
        var defendedCityId = _activeCampaign!.TargetCityId;
        var canFallBackToDefendedCity = team.Side == CampaignBattleSide.Defender &&
                                        _activeCampaign.Stage == CampaignStage.FieldBattle;
        promptLabel.Text = BattleText(
            canFallBackToDefendedCity
                ? "ui.battle.retreat_destination_prompt_defender"
                : "ui.battle.retreat_destination_prompt",
            "Fall back into the defended city, or choose an adjacent friendly or neutral city.");
        if (team.CooperationObjective == "allied-envoy-loan" && CampaignRuntimeContext.World != null &&
            !CampaignRuntimeContext.World.Cities.Any(city => city.OwnerFactionId == team.FactionId))
            promptLabel.Text += "\n" + BattleText("ui.battle.loan_troops_disband", "Borrowed troops disband") + "（" + BattleText("ui.battle.retreat", "Retreat") + "）";
        noDestinationLabel.Visible = destinations.Count == 0;
        noDestinationLabel.Text = BattleText("ui.battle.retreat_no_destination", "No city is available for this retreat.");
        cancelButton.Text = BattleText("ui.battle.retreat_cancel", "Cancel");
        ApplyBattleOptionButtonStyle(cancelButton);

        void Close()
        {
            overlay.QueueFree();
        }

        cancelButton.Pressed += Close;
        if (titleCloseButton != null)
        {
            titleCloseButton.Pressed += Close;
        }

        foreach (var city in destinations)
        {
            var destination = city;
            var button = new Button
            {
                CustomMinimumSize = new Vector2(0.0f, 42.0f),
                Text = canFallBackToDefendedCity && destination.Id == defendedCityId
                    ? $"{BattleText("ui.battle.retreat_defend_city", "Fall back to defend city")}：{destination.NameZhHant}"
                    : destination.Id == retreatOriginCityId
                    ? $"{BattleText("ui.battle.retreat_return_origin", "Return to origin")}：{destination.NameZhHant}"
                    : destination.OwnerFactionId == retreatFactionId
                    ? $"{BattleText("ui.battle.retreat", "Retreat")}：{destination.NameZhHant}"
                    : $"{BattleText("ui.battle.retreat", "Retreat")}：{destination.NameZhHant}（{BattleText("ui.battle.retreat_neutral", "Neutral")}）"
            };
            ApplyBattleOptionButtonStyle(button);
            button.Pressed += () =>
            {
                if (CampaignRuntimeContext.World != null && _activeCampaign != null &&
                    BattleCampaignService.TryRetreatTeamToCity(CampaignRuntimeContext.World, _activeCampaign, team, destination.Id))
                {
                    AppendBattleLog(unit, "Retreat", $"{FormatLogUnit(unit)} retreats to {destination.NameZhHant}.");
                    if (team.DisbandedTroops > 0)
                        AppendBattleLog(unit, "Retreat", $"{BattleText("ui.battle.loan_troops_disband", "Borrowed troops disband")}: {team.DisbandedTroops}");
                    Close();
                    CompleteSelectedRetreat(unit, grid, campaignReturnHandled: true);
                }
            };
            destinationContainer.AddChild(button);
        }
    }

    private void HandleCampaignTeamRemoved(BattleOccupantInfo unit)
    {
        if (_activeCampaign == null || unit.CampaignTeamId <= 0)
        {
            return;
        }

        var team = _activeCampaign.Teams.FirstOrDefault(item => item.Id == unit.CampaignTeamId);
        if (team == null || team.Location is CampaignTeamLocation.InnerCity or CampaignTeamLocation.NeighborCity)
        {
            return;
        }

        CampaignTroopOriginRules.ApplyCounts(team, 0, Math.Max(team.WoundedTroops, unit.WoundedTroops));
        team.Location = CampaignTeamLocation.Eliminated;
    }

    private void QueueCampaignReturnToGameplay(bool showResult = false)
    {
        if (_campaignReturnQueued)
        {
            return;
        }

        _campaignReturnQueued = true;
        if (CampaignRuntimeContext.World != null)
        {
            // A completed battle returns to the strategic battle-resolution phase.
            // The player acknowledges its report and explicitly advances to the next
            // same-month battle instead of immediately chaining scenes.
            CampaignRuntimeContext.World.ResumeAttackResolutionAfterCampaign = false;
            CampaignRuntimeContext.World.IsBattleResolutionPhase = true;
        }
        if (showResult && _resultHint != null && _battleResultOverlay?.Visible == true)
        {
            _showingSettledResult = true;
            _resultHint.Text = BattleText("ui.battle.result_return", "Returning to map · Enter to skip");
            _resultHint.Visible = true;
            CreateTween().TweenCallback(Callable.From(FinishSettledResult)).SetDelay(3.4);
            return;
        }
        StartCampaignReturn();
    }

    private void FinishSettledResult()
    {
        if (!_showingSettledResult) return;
        _showingSettledResult = false;
        StartCampaignReturn();
    }

    private void StartCampaignReturn()
    {
        BeginCampaignReturnTransition();
        CampaignRuntimeContext.ReturnToGameplay();
        CallDeferred(nameof(ReturnCampaignToGameplay));
    }

    private async void QueueCampaignReturnToGameplayAfterMonthLimitResult()
    {
        if (_campaignReturnQueued)
        {
            return;
        }

        _campaignReturnQueued = true;
        BeginCampaignReturnTransition();
        CampaignRuntimeContext.ReturnToGameplay();
        await ToSignal(GetTree().CreateTimer(2.5), SceneTreeTimer.SignalName.Timeout);
        if (IsInsideTree())
        {
            ReturnCampaignToGameplay();
        }
    }

    private async void ReturnCampaignToGameplay()
    {
        BeginCampaignReturnTransition();

        // Render the transition before beginning the threaded scene load.  The
        // overlay belongs to SceneTree.Root, so it remains visible while the
        // battle scene is replaced by the strategic map.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var requestError = ResourceLoader.LoadThreadedRequest(GameplayScenePath, "PackedScene");
        if (requestError != Error.Ok)
        {
            GD.PushWarning($"Could not start threaded strategic-map load: {requestError}.");
            GetTree().ChangeSceneToFile(GameplayScenePath);
            return;
        }

        while (IsInsideTree())
        {
            var status = ResourceLoader.LoadThreadedGetStatus(GameplayScenePath);
            if (status == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                var gameplayScene = ResourceLoader.LoadThreadedGet(GameplayScenePath) as PackedScene;
                if (gameplayScene != null)
                {
                    GetTree().ChangeSceneToPacked(gameplayScene);
                    return;
                }

                GD.PushWarning("Threaded strategic-map load completed without a PackedScene.");
                break;
            }

            if (status == ResourceLoader.ThreadLoadStatus.Failed ||
                status == ResourceLoader.ThreadLoadStatus.InvalidResource)
            {
                GD.PushWarning($"Threaded strategic-map load failed: {status}.");
                break;
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        GetTree().ChangeSceneToFile(GameplayScenePath);
    }

    private void BeginCampaignReturnTransition()
    {
        ShowCampaignReturnLoadingOverlay();
    }

    private void ShowCampaignReturnLoadingOverlay()
    {
        var sceneRoot = GetTree().Root;
        if (sceneRoot.GetNodeOrNull<CanvasLayer>(CampaignReturnLoadingOverlayName) != null)
        {
            return;
        }

        var layer = new CanvasLayer
        {
            Name = CampaignReturnLoadingOverlayName,
            Layer = 100
        };
        sceneRoot.AddChild(layer);

        var shade = new ColorRect
        {
            Color = new Color(0.02f, 0.025f, 0.04f, 0.88f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(shade);

        var center = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(420.0f, 118.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.06f, 0.09f, 0.97f),
            BorderColor = new Color(0.68f, 0.51f, 0.22f, 0.95f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6
        };
        panel.AddThemeStyleboxOverride("panel", panelStyle);
        center.AddChild(panel);

        var message = new Label
        {
            Text = $"{BattleText("ui.battle.returning_to_map", "Returning to strategic map")}\n{BattleText("ui.battle.preparing_battle_report", "Preparing battle report")}",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        message.AddThemeFontSizeOverride("font_size", 22);
        message.AddThemeColorOverride("font_color", new Color(0.94f, 0.86f, 0.68f, 1.0f));
        panel.AddChild(message);
    }
}
