#if DEBUG
using Godot;
using static ThreeKingdom.Battle.BattleUnitTypes;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    internal void CheckGuardMonth(string previous)
    {
        var saved = System.Text.Json.JsonSerializer.Deserialize<BattleSaveData>(previous, BattleSaveJsonOptions)!;
        var now = CreateBattleSaveData();
        static string Roster(BattleSaveData state) => string.Join(" ", state.Occupants
            .Where(u => IsPalaceGuardId(u.CampaignTeamId)).OrderBy(u => u.CampaignTeamId)
            .Select(u => $"{u.CampaignTeamId}/{u.TroopType}@{u.X},{u.Y},{u.Level}={u.TroopCount}/{u.HitPoints}/{u.WoundedTroops}/{u.WeaponAmmo}/{u.CartStock}"));
        static string Barriers(BattleSaveData state) => string.Join(" ", state.Cells
            .Where(c => c.Structure is BattleStructureType.WoodenFence or BattleStructureType.Gate)
            .Select(c => $"{c.X},{c.Y}={c.Structure}/{c.StructureHealth}/{c.IsGateOpen}").OrderBy(s => s));
        if (saved.ScenarioType != ScenarioType || Roster(saved) != Roster(now) || Barriers(saved) != Barriers(now) ||
            _currentTurnSide != BattleTurnSide.TeamA || _turnNumber != saved.TurnNumber + 1 ||
            _battleDateDay != 1 || _battleDateMonth != _activeCampaign!.CurrentMonth ||
            _currentBattleTimeOfDay != BattleTimeOfDay.Dawn || _actedByMarkerThisRound.Count != 0 ||
            GetAllBattlePieces().Any(p => IsPalaceGuard(p.Occupant) && (p.Occupant.HasAttackedThisTurn ||
                p.Occupant.ControllerType != CampaignControllerType.Ai || p.Occupant.RemainingMoveRange != p.Occupant.MoveRange)))
            throw new InvalidOperationException($"Guard month mismatch {Roster(saved)} -> {Roster(now)} turn={_turnNumber} day={_battleDateDay}");
        GD.Print($"G8 restored {ScenarioType} {_battleDateYear}/{_battleDateMonth} turn={_turnNumber} {Roster(now)}");
    }

    private void SetUpSiegeRemnantTrial()
    {
        var roster = GetAllBattlePieces().ToArray();
        var horse = roster.Single(p => IsAttackerPiece(p.Occupant) && p.Occupant.TroopType == TroopCavalry);
        var guard = roster.Single(p => IsPalaceGuard(p.Occupant) && p.Occupant.TroopType == TroopInfantry);
        var cart = roster.Single(p => IsPalaceGuard(p.Occupant) && p.Occupant.TroopType == TroopSupplyCart);
        int Cap(int troops, int incoming, bool charge = false) => CapUnitCasualties(
            guard.Occupant with { TroopCount = troops, HitPoints = troops }, incoming, charge);
        if (Cap(2, 100) != 100 || Cap(19, 100) != 100 || Cap(19, 3) != 3 ||
            Cap(20, 100) != 7 || Cap(21, 100) != 8 || Cap(20, 3) != 3 || Cap(2, 100, true) != 1)
            throw new InvalidOperationException("Normal or charge casualty limit");
        var gate = new Vector2I(7, 12);
        if (!_mapData!.GetCell(gate.X, gate.Y).IsGateOpen) ToggleGateGroup(GetConnectedGateGroup(gate));
        _teamAStrategyPlans = 0; // Late siege, no remaining confusion or fire plans.
        // Recreate the blocked northwest entrance. Only the two opposing melee
        // units and the cart participate. Remove unrelated targets in this isolated battle.
        foreach (var (grid, unit) in roster)
            if (IsPalaceGuard(unit) && unit != guard.Occupant && unit != cart.Occupant)
                RemoveOccupant(grid, unit);
        if (!_occupantsByGrid.Move(horse.Grid, horse.Occupant, new(7, 12, 0), horse.Occupant) ||
            !_occupantsByGrid.Move(guard.Grid, guard.Occupant, new(6, 12, 0),
                guard.Occupant with { TroopCount = 2, HitPoints = 2 }) ||
            !_occupantsByGrid.Move(cart.Grid, cart.Occupant, new(5, 12, 0), cart.Occupant))
            throw new InvalidOperationException("Blocked counter fixture");
    }

    internal async Task<bool> RunPalaceTrial(bool siege, bool resume = false)
    {
        _debugPauseCampaignAi = true;
        if (!resume)
        {
            _environmentSeed = 7157;
            GD.Seed(7157);
            if (!siege && OS.GetCmdlineUserArgs().Contains("--g8")) _debugMonthlyBattleDayLimit = 3;
        }
        Engine.TimeScale = 5;
        async Task Frames(int n)
        {
            // Stop before the map transition frees the battle scene and its signal awaiter.
            for (int i = 0; i < n && !_campaignReturnQueued; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        if (!siege && !resume)
        {
            foreach (var (key, unit) in GetAllBattlePieces().Where(p => IsDefenderTeam(p.Occupant) &&
                !IsPalaceGuard(p.Occupant)).ToList()) RemoveOccupant(key, unit);
            TryBuildBattleResultMessage(out _);
            await Frames(5);
            if (ScenarioType != BattleScenarioType.PalaceDefense) throw new InvalidOperationException("No palace");
        }
        int actions = 0, exposed = 0, empty = 0, breach = 0;
        bool traceActions = OS.GetCmdlineUserArgs().Contains("--trace-actions");
        bool remnantTrial = OS.GetCmdlineUserArgs().Contains("--remnant-check");
        if (remnantTrial) SetUpSiegeRemnantTrial();
        int limit = OS.GetCmdlineUserArgs().Contains("--extended") ? _turnNumber + 44 :
            resume ? _turnNumber + 11 : siege ? 45 : 30;
        int Strength(bool attacker) => GetAllBattlePieces().Where(p => IsAttackerPiece(p.Occupant) == attacker &&
            p.Occupant.Category == CategoryUnit).Sum(p => p.Occupant.TroopCount);
        void Trace(string label)
        {
            var pieces = GetAllBattlePieces().Select(p =>
                $"{(IsPalaceGuard(p.Occupant) ? "G" : IsAttackerPiece(p.Occupant) ? "A" : "D")}{p.Occupant.TroopType}@{p.Grid.X}/{p.Grid.Y}={p.Occupant.HitPoints}/{p.Occupant.WeaponAmmo}");
            var cart = GetAllBattlePieces().FirstOrDefault(p => IsPalaceGuard(p.Occupant) &&
                p.Occupant.TroopType == TroopSupplyCart).Occupant;
            GD.Print($"G7 {label} {_turnNumber} {ScenarioType} A={Strength(true)} D={Strength(false)} G={PalaceStrength()} actions={actions} exposed={exposed} empty={empty} stock={cart?.Stock.Arrows}/{cart?.Stock.Medicine} breach={breach} " + string.Join(" ", pieces));
        }
        while (!_campaignReturnQueued && !_isBattleFinished && !_campaignMonthLimitReached && _turnNumber <= limit)
        {
            for (int i = 0; !_campaignReturnQueued && IsTurnBannerInputLocked() && i < 180; i++) await Frames(1);
            if (_campaignReturnQueued) break;
            if (IsTurnBannerInputLocked()) throw new InvalidOperationException("Banner stalled");
            _isFieldAiRoundStarted = true;
            _aiControlledSides = BattleAiControlledSides.Attacker | BattleAiControlledSides.Defender;
            if (remnantTrial)
                foreach (var (_, unit) in GetAiActingBattlePieces().ToArray())
                    if (!IsPalaceGuard(unit) && !(IsAttackerPiece(unit) && unit.TroopType == TroopCavalry))
                        MarkUnitActed(unit);
            if (_currentTurnSide == BattleTurnSide.TeamA)
            {
                var roster = GetAllBattlePieces().ToArray();
                foreach (var (pos, unit) in roster.Where(p => IsPalaceGuard(p.Occupant) &&
                             p.Occupant.TroopType is TroopArcher or TroopCrossbow))
                {
                    if (unit.WeaponAmmo == 0) empty++;
                    if (roster.Any(p => IsAttackerPiece(p.Occupant) && p.Grid.Level == pos.Level &&
                        GetManhattanDistance(pos.Grid, p.Grid.Grid) == 1)) exposed++;
                }
                Trace("round");
            }
            int budget = GetAiActingBattlePieces().Count() * 4 + 5;
            while (!_campaignReturnQueued && !_isBattleFinished && !HaveAllActingBattlePiecesActed())
            {
                if (--budget < 0) { Trace("stalled"); throw new InvalidOperationException("AI stalled"); }
                int logStart = _battleLogs.Count;
                ExecuteOneAiAction();
                actions++;
                if (siege && breach == 0 && HasBreachedCityGate()) breach = _turnNumber;
                await Frames(8);
                if (traceActions)
                    foreach (var entry in _battleLogs.Skip(logStart)) GD.Print($"G9 {_turnNumber} {entry}");
                if (IsTurnBannerInputLocked()) break;
            }
            if (remnantTrial)
            {
                var roster = GetAllBattlePieces().ToArray();
                int left = roster.Where(p => IsPalaceGuard(p.Occupant) && p.Occupant.TroopType == TroopInfantry)
                    .Sum(p => p.Occupant.TroopCount);
                if (actions != 1 || left != 0) throw new InvalidOperationException("Expected first-hit rout");
                GD.Print("G9 REMNANT PASS");
                Trace("limit");
                Engine.TimeScale = 1;
                return false;
            }
            if (!_campaignReturnQueued && !_isBattleFinished && !IsTurnBannerInputLocked()) CompleteCurrentTurn();
            await Frames(3);
        }
        if (_campaignMonthLimitReached || !_isBattleFinished)
            Trace(_campaignMonthLimitReached ? "month" : "limit");
        else
        {
            var report = CampaignRuntimeContext.World!.BattleReports.Single(r =>
                r.TargetCityId == _activeCampaign!.TargetCityId && r.AttackerFactionId == _activeCampaign.AttackerFactionId);
            Trace(report.WinnerFactionId == 0 ? "draw" :
                report.WinnerFactionId == report.AttackerFactionId ? "attack" : "defense");
        }
        Engine.TimeScale = 1;
        return _campaignReturnQueued;
    }

    internal void CheckPalaceDeployment()
    {
        var companies = GetAllBattlePieces().Where(p => IsPalaceGuard(p.Occupant)).ToArray();
        if (companies.Select(p => p.Occupant.TroopType).Distinct().Count() != 7 || PalaceStrength() != 3000 ||
            companies.Any(p => !IsInsideCityGroundGrid(p.Grid.Grid) || !IsDefenderTeam(p.Occupant) ||
                p.Occupant.ControllerType != CampaignControllerType.Ai || p.Occupant.MoveRange <= 0 ||
                CanStartDuel(p.Occupant)) || _activeCampaign!.Teams.Any(t => IsPalaceGuardId(t.Id)))
            throw new InvalidOperationException("Palace guard deployment");
        var (grid, guard) = companies.Single(p => p.Occupant.TroopType == TroopInfantry);
        var hit = ApplyUnitCasualties(grid, guard, 400, 0.5f);
        SyncCampaignFromBattle();
        if (hit.ActualDamage != 300 || CampaignRuntimeContext.World!.ImperialCourt is not
            { ImperialGuards: 2700, PalaceDefense: 97 }) throw new InvalidOperationException("Palace armor/accounting");
        GD.Print($"PALACE deployed {grid}, hit {hit.ActualDamage}");
    }

    internal void BeginPalaceLastStand()
    {
        var (grid, guard) = GetAllBattlePieces().Single(p => p.Occupant.CampaignTeamId == PalaceGuardId);
        if (PalaceStrength() != 2700 || guard.TroopCount != 500 || CampaignRuntimeContext.World!.ImperialCourt!.PalaceDefense != 97)
            throw new InvalidOperationException("Palace save/load");
        foreach (var (key, unit) in GetAllBattlePieces().Where(p => IsDefenderTeam(p.Occupant) &&
            !IsPalaceGuard(p.Occupant)).ToList()) RemoveOccupant(key, unit);
        if (TryBuildBattleResultMessage(out _) || !_activeCampaign!.PalaceLastStand)
            throw new InvalidOperationException("Palace last stand skipped");
    }

    internal void CheckPalaceMap()
    {
        if (_staticMap != null || _fieldLayer != null || _luoLandscape != null)
            throw new InvalidOperationException("Siege landscape retained in palace");
        var guard = GetAllBattlePieces().Single(p => p.Occupant.CampaignTeamId == PalaceGuardId);
        var attack = GetAllBattlePieces().First(p => IsAttackerPiece(p.Occupant));
        if (ScenarioType != BattleScenarioType.PalaceDefense || PalaceStrength() != 2700 ||
            GetAllBattlePieces().Count(p => IsPalaceGuard(p.Occupant) && p.Grid.Grid == PalacePosts[PalaceGuardId - p.Occupant.CampaignTeamId]) != 7 || _mapData!.Cells.Cast<BattleCellData>().Count(c =>
                c.Structure == BattleStructureType.ImperialHall && IsCellBlockingMovement(c)) != 25 ||
            _mapData.Cells.Cast<BattleCellData>().Any(c => c.Structure is BattleStructureType.Wall or BattleStructureType.Gate) ||
            !_buildingDepthSpritesByGrid.TryGetValue(BattleMapData.HallCenter, out var hall) || hall.Texture == null ||
            _mapData.GetCell(attack.Grid.X, attack.Grid.Y).DeploymentZone != BattleDeploymentZone.Attacker)
            throw new InvalidOperationException("Palace map, guard or hall missing");
        _selectedUnit = attack.Occupant;
        var reachable = CalculateReachableGrids(attack.Grid, 2000, 40).ToHashSet();
        if (!TryGetAiPathEndpointTowardEnemy(attack.Grid, attack.Occupant, ToGroundGridKey(PalacePosts[1]), out var approach,
                out _, out _) || approach.Y >= attack.Grid.Y)
            throw new InvalidOperationException("Palace AI cannot approach guard");
        _selectedUnit = null;
        if (!reachable.Contains(ToGroundGridKey(PalacePosts[1] + Vector2I.Down)) ||
            reachable.Any(g => _mapData.GetCell(g.X, g.Y).Structure == BattleStructureType.ImperialHall))
            throw new InvalidOperationException("Palace path or collision failed");
        GD.Print($"PALACE MAP {guard.Grid}, attacker {attack.Grid}, reachable {reachable.Count}");
    }

    internal async Task CheckPalaceLastStand()
    {
        var (grid, guard) = GetAllBattlePieces().Single(p => p.Occupant.CampaignTeamId == PalaceGuardId);
        _currentTurnSide = BattleTurnSide.TeamB;
        _aiControlledSides = BattleAiControlledSides.None;
        RecalculateBattleHudTotals();
        if (!HasPendingAlliedAiActions() || GetTeamActiveTroops(guard.TeamName) != 0)
            throw new InvalidOperationException("Guard should be autonomous and supplied by court");
        if (IsPlayerControllableCurrentTurnPiece(guard) || CanIssueAllyCooperationOrder(guard) ||
            TryExecuteBattleActionIntent(new(BattleActionKind.Retreat, grid, grid), guard))
            throw new InvalidOperationException("Guard accepts commands");
        _isResolvingAlliedAiTurn = true;
        var supply = GetAllBattlePieces().Single(p => IsPalaceGuard(p.Occupant) && p.Occupant.TroopType == TroopSupplyCart);
        var archers = GetAllBattlePieces().Where(p => IsPalaceGuard(p.Occupant) &&
            p.Occupant.TroopType is TroopArcher or TroopCrossbow).ToArray();
        foreach (var (post, shooter) in archers)
            ReplaceOccupantAtGrid(post, shooter, shooter with { WeaponAmmo = 0 });
        for (int arrows = 0; arrows <= 30; arrows++)
        {
            var limited = supply.Occupant with { CartStock = supply.Occupant.Stock with { Arrows = arrows } };
            var plan = PlanAmmoTransfers(supply.Grid, limited, true).ToList();
            if (plan.Sum(p => p.Amount) != Math.Min(arrows, 18) ||
                (arrows >= 2 && (plan.Count != 2 || Math.Abs(plan[0].Amount - plan[1].Amount) > 2)))
                throw new InvalidOperationException($"Guard shared arrow allocation {arrows}");
        }
        foreach (var (post, shooter) in archers)
            ReplaceOccupantAtGrid(post, shooter with { WeaponAmmo = 0 }, shooter);
        NewTurn();
        ExecuteOneAiAction();
        var held = GetAllBattlePieces().Single(p => p.Occupant.CampaignTeamId == PalaceGuardId);
        if (held.Grid != grid || !held.Occupant.IsGuarding)
            throw new InvalidOperationException($"Guard failed: turn={GetCurrentTurnSideName()} energy={guard.Energy} acted={HasUnitActed(guard)} candidates={GetAiActingBattlePieces().Count()}");
        var (source, attacker) = GetAllBattlePieces().First(p => !IsDefenderTeam(p.Occupant));
        BattleOccupantInfo Guard() => GetAllBattlePieces().Single(p => p.Occupant.CampaignTeamId == PalaceGuardId).Occupant;
        void NewTurn(string type = TroopArcher)
        {
            _actedByMarkerThisRound.Clear();
            _strategyUsedByMarkerThisTurn.Clear();
            _supplyUsedByMarkerThisTurn.Clear();
            RestoreTeamUnitEnergy(guard.TeamName);
            foreach (var p in GetAllBattlePieces().Where(p => IsPalaceGuard(p.Occupant) && p.Occupant.TroopType != type))
                MarkUnitActed(p.Occupant);
        }
        var distant = GetDefaultGridKey(grid.Grid + Vector2I.Down * 3);
        _occupantsByGrid.Move(source, attacker, distant, attacker);
        NewTurn();
        ExecuteOneAiAction();
        if (Guard().WeaponAmmo != 9 || !HasUnitActed(Guard()))
            throw new InvalidOperationException("Guard did not shoot at range three");
        await ToSignal(GetTree().CreateTimer(2.0), SceneTreeTimer.SignalName.Timeout);
        if (!TryGetCurrentOccupantAtGrid(distant, attacker, out var enemy) || enemy.TroopCount >= attacker.TroopCount)
            throw new InvalidOperationException("Guard arrow missed stationary target");
        var saved = BattleOccupantSaveData.FromOccupant(grid, Guard());
        if (saved.ToOccupant(guard.Marker!).WeaponAmmo != 9) throw new InvalidOperationException("Guard ammo reset");
        var adjacent = GetDefaultGridKey(grid.Grid + Vector2I.Down);
        _occupantsByGrid.Move(distant, enemy, adjacent, enemy);
        var supportGrid = GetDefaultGridKey(adjacent.Grid + Vector2I.Left);
        var marker = new BattlePieceMarker();
        GetNode<Node2D>("MapRoot/UnitLayer").AddChild(marker);
        CreateMarker(marker, supportGrid.Grid, "I", "Ally", guard.Category, guard.TeamName, "Ally",
            attacker.TroopType, 400, Colors.Blue, Colors.White);
        NewTurn();
        _activeFireByGrid[supportGrid] = new BattleFireState(2, 0);
        ExecuteOneAiAction();
        if (!_strategyUsedByMarkerThisTurn.Contains(guard.Marker!) || Guard().WeaponAmmo != 9)
            throw new InvalidOperationException("Guard did not try to extinguish ally fire");
        _activeFireByGrid.Remove(supportGrid);
        NewTurn();
        // With movement spent, the archer must still be able to lead a joint attack.
        var stationary = Guard();
        ReplaceOccupantAtGrid(grid, stationary, stationary with { RemainingMoveRange = 0 });
        ExecuteOneAiAction();
        var ally = GetAllBattlePieces().Single(p => p.Occupant.Marker == marker).Occupant;
        if (ally.Energy != 6 || Guard().WeaponAmmo != 8 || !HasUnitActed(Guard()))
            throw new InvalidOperationException("Guard did not coordinate attack");
        RemoveOccupant(supportGrid, ally);
        NewTurn();
        var ready = Guard();
        ReplaceOccupantAtGrid(grid, ready, ready with { WeaponAmmo = 0 });
        var before = GetAllBattlePieces().Single(p => p.Grid == adjacent).Occupant;
        ExecuteOneAiAction();
        if (!TryGetCurrentOccupantAtGrid(adjacent, before, out var after) || after.TroopCount >= before.TroopCount ||
            !GetAllBattlePieces().Any(p => p.Grid == grid && IsPalaceGuard(p.Occupant)))
            throw new InvalidOperationException("Guard failed to repel adjacent attacker");
        GD.Print("PALACE ranged attack, fire response, joint attack and empty quiver OK");
        var lane = ToGroundGridKey(new Vector2I(14, 9));
        _occupantsByGrid.Move(adjacent, after, lane, after with { TroopType = TroopInfantry });
        NewTurn(TroopCavalry);
        ExecuteOneAiAction();
        var horse = GetAllBattlePieces().Single(p => IsPalaceGuard(p.Occupant) && p.Occupant.TroopType == TroopCavalry);
        if (!HasUsedChargeThisTurn(horse.Occupant) || horse.Grid.Grid != new Vector2I(14, 10))
            throw new InvalidOperationException($"Palace charge {horse.Grid}");
        await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        for (int i = 0; i < 2; i++)
        {
            NewTurn(TroopWorker);
            ExecuteOneAiAction();
            await ToSignal(GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
        }
        if (_mapData!.GetCell(13, 8).Structure != BattleStructureType.WoodenFence)
            throw new InvalidOperationException("Palace fence");
        GD.Print("PALACE cavalry and engineer OK");
        for (int i = 0; i < 2; i++)
        {
            NewTurn(TroopSupplyCart);
            ExecuteOneAiAction();
            await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        }
        var (cartGrid, cart) = GetAllBattlePieces().Single(p => p.Occupant.TroopType == TroopSupplyCart);
        if (Guard().WeaponAmmo != 10 || cart.Stock.Arrows != 20 || cart.Stock.Medicine >= 3000 ||
            BattleOccupantSaveData.FromOccupant(cartGrid, cart).ToOccupant(cart.Marker!).Stock != cart.Stock ||
            PalaceStrength() != CampaignRuntimeContext.World!.ImperialCourt!.ImperialGuards)
            throw new InvalidOperationException($"Palace supply {cart.Stock}, ammo={Guard().WeaponAmmo}, strength={PalaceStrength()}");
        GD.Print($"PALACE supply OK {cart.Stock}");
        foreach (var (post, company) in GetAllBattlePieces().Where(p => IsPalaceGuard(p.Occupant) &&
                     p.Occupant.Category == CategoryUnit).ToArray())
        {
            var hit = ApplyUnitCasualties(post, company, 10000, 1);
            RemoveOccupant(post, hit.UpdatedTarget);
            if (CampaignRuntimeContext.World!.ImperialCourt!.ImperialGuards != PalaceStrength())
                throw new InvalidOperationException("Palace aggregate casualties");
        }
        SyncCampaignFromBattle();
        if (!TryBuildBattleResultMessage(out _) || CampaignRuntimeContext.World!.ImperialCourt is not
            { ImperialGuards: 0, PalaceDefense: 50 }) throw new InvalidOperationException("Palace fall");
        var world = CampaignRuntimeContext.World;
        BattleCampaignService.CompleteCampaign(world, _activeCampaign!, CampaignBattleSide.Attacker);
        if (world.GetCity(_activeCampaign!.TargetCityId)!.OwnerFactionId != _activeCampaign.AttackerFactionId ||
            world.BattleReports.Last() is not { PalaceGuardInitial: 3000, PalaceGuardRemaining: 0, PalaceDefenseRemaining: 50 })
            throw new InvalidOperationException("Palace settlement");
    }
}
#endif
