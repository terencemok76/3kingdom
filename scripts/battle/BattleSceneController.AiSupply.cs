using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static ThreeKingdom.Battle.BattleAiSettings;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private bool TryExecuteAiSupply(BattleGridKey sourceGrid, BattleOccupantInfo supplyCart)
    {
        if (supplyCart.TroopType != TroopSupplyCart || supplyCart.Energy < SupplyActionEnergyCost)
        {
            return false;
        }

        var recoveryCount = PlanCartSupport(sourceGrid, supplyCart, repair: false).Count();
        var moraleCount = GetSupplyMoraleTargets(sourceGrid, supplyCart)
            .Count(target => target.Occupant.Morale.GetValueOrDefault() < DefaultUnitMorale);
        var repairCount = PlanCartSupport(sourceGrid, supplyCart, repair: true).Count();
        if (recoveryCount == 0 && moraleCount == 0 && repairCount == 0)
        {
            return false;
        }

        _selectedUnit = supplyCart;
        _selectedUnitGrid = sourceGrid;
        FocusCameraOnBattleGrid(sourceGrid);
        AppendBattleLog(
            supplyCart,
            "AI",
            BattleFormat("log.ai.supply", "Decision: supply own team (wounded {0}, morale {1}, repair {2}).", recoveryCount, moraleCount, repairCount));
        return TryExecuteBattleActionIntent(
            new BattleActionIntent(BattleActionKind.Supply, sourceGrid, sourceGrid),
            supplyCart);
    }

    private bool TryExecuteAiWeaponResupply(BattleGridKey sourceGrid, BattleOccupantInfo supplyCart)
    {
        var targets = PlanAmmoTransfers(sourceGrid, supplyCart, true).ToList();
        if (targets.Count == 0)
        {
            return false;
        }

        var plannedAmmo = targets.Sum(target => target.Amount);
        FocusCameraOnBattleGrid(sourceGrid);
        AppendBattleLog(
            supplyCart,
            "AI",
            BattleFormat("log.ai.weapon_resupply", "Decision: {0} units below threshold, transfer {1} rounds.", targets.Count, plannedAmmo));
        return TryExecuteBattleActionIntent(
            new BattleActionIntent(BattleActionKind.ResupplyWeapon, sourceGrid, sourceGrid),
            supplyCart);
    }

    private bool TryExecuteAiPrioritySupply(BattleGridKey source, BattleOccupantInfo cart,
        IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates)
    {
        if (cart.Marker == null || _supplyUsedByMarkerThisTurn.Contains(cart.Marker) || IsMessed(cart)) return false;
        var previous = (_selectedUnit, _selectedUnitGrid);
        var acted = false;
        try
        {
            _selectedUnit = cart;
            _selectedUnitGrid = source;
            var danger = GetSupplyDanger(cart);
            if (danger.Contains(source) || !IsAiSafeMovementDestination(source))
            {
                var escape = CalculateReachableGrids(source, GetAvailableMoveEnergy(cart), GetAvailableMoveRange(cart))
                    .Where(g => IsSafeCartStop(g, danger))
                    .OrderByDescending(g => GetAdjacentEightNeighbors(g.Grid).Count(n =>
                        _occupantsByGrid.TryGetValue(ToGroundGridKey(n), out var units) &&
                        units.Any(u => u.TeamName == cart.TeamName && u.Category == CategoryUnit)))
                    .ThenByDescending(g => GetAllBattlePieces()
                        .Where(e => e.Occupant.TeamName != cart.TeamName && !IsHiddenFromSide(e.Occupant, cart.TeamName))
                        .Select(e => GetManhattanDistance(g.Grid, e.Grid.Grid)).DefaultIfEmpty(0).Min())
                    .ThenBy(g => GetManhattanDistance(source.Grid, g.Grid))
                    .FirstOrDefault();
                if (escape != default)
                {
                    acted = MoveSupplyCart(source, cart, escape, BattleFormat("log.ai.cart_escape",
                        "Evade attack: withdraw from {0} to {1}.", source, escape));
                    if (acted) return true;
                }
            }

            if (cart.Stock.Parts > 0 && cart.HitPoints <= cart.MaxHitPoints * SiegeEngineCriticalHpRatio && cart.Energy >= SupplyActionEnergyCost)
            {
                AppendBattleLog(cart, "AI", BattleFormat("log.ai.cart_repair", "Critical damage at {0}: repair supply cart.", source));
                acted = TryExecuteAiSupply(source, cart);
                if (acted) return true;
            }

            var best = GetAiSupplyPlans(source, cart, danger).OrderByDescending(p => p.Score).FirstOrDefault();
            if (best.Score >= BattleAiSupplyPlanner.Urgent)
            {
                acted = TryExecuteAiSupplyPlan(source, cart, best, 0);
                if (acted) return true;
            }

            if (IsDefenderPiece(cart) && _mapData?.ScenarioDefinition.ScenarioType != BattleScenarioType.FieldBattle)
                acted = TryCoordinateWallSupply(source, cart, candidates, danger);
            return acted;
        }
        finally
        {
            if (!acted) (_selectedUnit, _selectedUnitGrid) = previous;
        }
    }

    private bool TryCoordinateWallSupply(BattleGridKey source, BattleOccupantInfo cart,
        IReadOnlyList<(BattleGridKey Grid, BattleOccupantInfo Occupant)> candidates, HashSet<BattleGridKey> danger)
    {
        if (HasBreachedCityGate() || cart.Energy < SupplyActionEnergyCost || IsOutsideCityWall(source.Grid))
            return false;

        var invaders = GetAllBattlePieces().Where(e => IsAttackerPiece(e.Occupant) &&
            !IsHiddenFromSide(e.Occupant, cart.TeamName)).Select(e => e.Grid).ToList();
        if (invaders.Any(g => g.Level == 0 && IsInsideCityGroundGrid(g.Grid) && !IsOutsideCityWall(g.Grid)))
            return false;

        foreach (var (wall, unit) in candidates.Where(c => c.Grid.Level == 2 &&
                     c.Occupant.Category == CategoryUnit && c.Occupant.TeamName == cart.TeamName)
                     .OrderByDescending(c => IsAiVulnerable(c.Occupant)))
        {
            var engaged = invaders.Any(g => g.Level == 2 && GetManhattanDistance(wall.Grid, g.Grid) <= 1);
            if (!BattleAiSupplyPlanner.NeedsWallRelief(Math.Min(cart.Stock.Medicine, RecoverableWounded(unit)), IsAiVulnerable(unit),
                    cart.Stock.Available(unit.TroopType) > 0 ? unit.WeaponAmmo : null, engaged) || IsMessed(unit) || !string.IsNullOrEmpty(GetCampaignTeam(unit)?.CooperationObjective))
                continue;

            foreach (var gate in GetAiGateGrids().OrderBy(g => GetManhattanDistance(wall.Grid, g.Grid)))
            {
                if (HasBlockingOccupant(gate) || GetAiGateThreatLevel(gate) > 0) continue;
                var exit = GetOrthogonalNeighbors(gate.Grid).Where(g => IsInsideCityGroundGrid(g) && !IsOutsideCityWall(g))
                    .Select(ToGroundGridKey).FirstOrDefault(g => !HasBlockingOccupant(g) && IsSafeCartStop(g, danger));
                if (exit == default) continue;

                _selectedUnit = unit;
                _selectedUnitGrid = wall;
                if (!TryGetAiPathEndpointToward(wall, unit, exit, out var step, out _, out _) ||
                    (step.Level == 0 && step != exit) || danger.Contains(step)) continue;

                // Keep the gate and its inner exit free. The cart waits one row farther inside.
                _selectedUnit = cart;
                _selectedUnitGrid = source;
                foreach (var stop in GetAdjacentEightNeighbors(exit.Grid)
                    .Where(g => IsInsideCityGroundGrid(g) && !IsOutsideCityWall(g))
                    .Select(ToGroundGridKey)
                    .Where(g => IsSafeCartStop(g, danger) && (g == source || !HasBlockingOccupant(g)) &&
                                !GetOrthogonalNeighbors(g.Grid).Any(IsGateGrid))
                    .OrderBy(g => GetManhattanDistance(source.Grid, g.Grid)))
                {
                    if (stop != source)
                    {
                        if (!TryGetAiPathEndpointToward(source, cart, stop, out var next, out _, out _) ||
                            !IsSafeCartStop(next, danger) || next == exit) continue;
                        return MoveSupplyCart(source, cart, next, BattleFormat("log.ai.cart_gate",
                            "Move to {0} to meet {1} inside gate {2}.", next, FormatLogUnit(unit), gate));
                    }

                    FocusCameraOnBattleGrid(wall);
                    if (!TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move, wall, step), unit))
                        continue;
                    AppendBattleLog(unit, "AI", BattleFormat("log.ai.cart_descend",
                        "{0} moves toward {1} for supply beside the cart at {2}.", FormatLogUnit(unit), exit, source));
                    return true;
                }
            }
        }
        return false;
    }

    private HashSet<BattleGridKey> GetSupplyDanger(BattleOccupantInfo cart)
    {
        var danger = new HashSet<BattleGridKey>();
        foreach (var (grid, enemy) in GetAllBattlePieces())
        {
            if (enemy.TeamName == cart.TeamName || IsHiddenFromSide(enemy, cart.TeamName)) continue;
            // Capturing a cart is possible even without ammunition.
            if (grid.Level == 0 && enemy.Category == CategoryUnit)
                danger.UnionWith(GetOrthogonalNeighbors(grid.Grid).Select(ToGroundGridKey));
            if (CanUseAttackCommand(enemy with { HasAttackedThisTurn = false }))
                danger.UnionWith(CalculateAttackableGrids(grid, enemy));
        }
        return danger;
    }

    private bool IsSafeCartStop(BattleGridKey grid, HashSet<BattleGridKey> danger) =>
        grid.Level == 0 && IsAiSafeMovementDestination(grid) && !danger.Contains(grid) && !IsGateGrid(grid.Grid);

    private bool MoveSupplyCart(BattleGridKey source, BattleOccupantInfo cart, BattleGridKey next, string reason)
    {
        if (!TryExecuteBattleActionIntent(new BattleActionIntent(BattleActionKind.Move, source, next), cart))
            return false;
        FocusCameraOnBattleGrid(source);
        AppendBattleLog(cart, "AI", reason);
        return true;
    }

    private static int RecoverableWounded(BattleOccupantInfo unit) =>
        Math.Min(unit.WoundedTroops, Math.Max(0, unit.MaxHitPoints - unit.TroopCount));

    private IEnumerable<AiSupplyPlan> GetAiSupplyPlans(BattleGridKey sourceGrid, BattleOccupantInfo supplyCart,
        HashSet<BattleGridKey>? danger = null)
    {
        if (supplyCart.Energy < SupplyActionEnergyCost || supplyCart.Marker == null ||
            _supplyUsedByMarkerThisTurn.Contains(supplyCart.Marker) || IsMessed(supplyCart))
            yield break;

        var intelligence = GetAiCommandIntelligence(sourceGrid, supplyCart);
        danger ??= GetSupplyDanger(supplyCart);
        var positions = new List<BattleGridKey> { sourceGrid };
        var previous = (_selectedUnit, _selectedUnitGrid);
        try
        {
            _selectedUnit = supplyCart;
            _selectedUnitGrid = sourceGrid;
            positions.AddRange(CalculateReachableGrids(sourceGrid, supplyCart.Energy - SupplyActionEnergyCost,
                GetAvailableMoveRange(supplyCart)).Where(g => IsSafeCartStop(g, danger)));
        }
        finally
        {
            (_selectedUnit, _selectedUnitGrid) = previous;
        }
        var facts = positions.Select(grid => (
            Recovery: GetAiSupplyActionScore(grid, supplyCart, intelligence),
            Weapon: GetAiWeaponResupplyActionScore(grid, supplyCart, intelligence),
            Distance: GetManhattanDistance(sourceGrid.Grid, grid.Grid))).ToArray();
        foreach (var plan in BattleAiSupplyPlanner.BuildPlans(facts))
        {
            var kind = plan.Weapon ? AiSupplyActionKind.WeaponResupply : AiSupplyActionKind.RecoveryRepair;
            yield return new AiSupplyPlan(positions[plan.Index], plan.Index != 0, kind, plan.Score);
        }
    }

    private int GetAiSupplyActionScore(BattleGridKey grid, BattleOccupantInfo cart, int intelligence)
    {
        var multiplier = GetSupplyCartSupportMultiplier(cart);
        var priority = 0;
        var score = 0;
        foreach (var (_, unit, recoverable) in PlanCartSupport(grid, cart, repair: false))
        {
            score += BattleAiSupplyPlanner.RecoveryScore(recoverable, 1f) + intelligence * 4;
            priority = Math.Max(priority, BattleAiSupplyPlanner.RecoveryPriority(recoverable, IsAiVulnerable(unit), DefaultUnitMorale));
        }
        foreach (var (_, unit) in GetSupplyMoraleTargets(grid, cart))
        {
            var morale = unit.Morale ?? DefaultUnitMorale;
            score += BattleAiSupplyPlanner.MoraleScore(morale, multiplier);
            priority = Math.Max(priority, BattleAiSupplyPlanner.RecoveryPriority(0, false, morale));
        }
        foreach (var (_, engine, amount) in PlanCartSupport(grid, cart, repair: true))
        {
            var assault = engine.TroopType is TroopRam or TroopLadder or TroopCatapult;
            var critical = engine.HitPoints <= engine.MaxHitPoints * SiegeEngineCriticalHpRatio;
            score += BattleAiSupplyPlanner.RepairScore(amount, 1f);
            priority = Math.Max(priority, BattleAiSupplyPlanner.RepairPriority(engine.Marker == cart.Marker, critical, assault));
        }
        return Math.Min(score, BattleAiSupplyPlanner.Urgent - 500) + priority;
    }

    private int GetAiWeaponResupplyActionScore(BattleGridKey grid, BattleOccupantInfo cart, int intelligence)
    {
        var score = 0;
        var priority = 0;
        foreach (var (_, unit, amount) in PlanAmmoTransfers(grid, cart, true))
        {
            var ammo = unit.WeaponAmmo.GetValueOrDefault();
            var catapult = unit.TroopType == TroopCatapult;
            score += BattleAiSupplyPlanner.WeaponScore(ammo, ammo + amount,
                GetBaseAttackDamage(unit), catapult, intelligence);
            priority = Math.Max(priority, BattleAiSupplyPlanner.AmmoPriority(ammo, catapult));
        }
        return Math.Min(score, BattleAiSupplyPlanner.Urgent - 500) + priority;
    }

    private bool TryGetAiSupplyApproach(
        BattleGridKey sourceGrid,
        BattleOccupantInfo supplyCart,
        out BattleGridKey destinationGrid,
        out BattleGridKey supplyActionGrid,
        out int supplyScore,
        out int fullPathEnergyCost,
        out int fullPathSteps)
    {
        destinationGrid = default;
        supplyActionGrid = default;
        supplyScore = 0;
        fullPathEnergyCost = 0;
        fullPathSteps = 0;
        if (_mapData == null)
        {
            return false;
        }

        var commandIntelligence = GetAiCommandIntelligence(sourceGrid, supplyCart);
        var danger = GetSupplyDanger(supplyCart);
        var candidates = new List<(BattleGridKey ActionGrid, BattleGridKey DestinationGrid, int Score, int FullPathEnergy, int FullPathSteps)>();
        var stops = GetAllBattlePieces()
            .Where(e => e.Grid.Level == sourceGrid.Level && e.Occupant.TeamName == supplyCart.TeamName &&
                        e.Occupant.Marker != supplyCart.Marker && NeedsAiSupplySupport(e.Occupant, supplyCart))
            .SelectMany(e => GetAdjacentEightNeighbors(e.Grid.Grid)).Where(IsWithinMap)
            .Select(ToGroundGridKey).Distinct();
        foreach (var actionGrid in stops)
        {
            if (actionGrid == sourceGrid || HasBlockingOccupant(actionGrid) || !IsSafeCartStop(actionGrid, danger)) continue;
            var score = Math.Max(GetAiSupplyActionScore(actionGrid, supplyCart, commandIntelligence),
                GetAiWeaponResupplyActionScore(actionGrid, supplyCart, commandIntelligence));
            if (score <= 0 || !TryGetAiPathEndpointToward(sourceGrid, supplyCart, actionGrid,
                    out var nextDestination, out var pathEnergy, out var pathSteps) ||
                !IsSafeCartStop(nextDestination, danger)) continue;
            candidates.Add((actionGrid, nextDestination, score, pathEnergy, pathSteps));
        }

        var bestIndex = BattleAiSupplyPlanner.SelectApproachIndex(candidates
            .Select(candidate => (candidate.Score, candidate.FullPathEnergy, candidate.FullPathSteps)).ToArray());
        if (bestIndex < 0)
        {
            return false;
        }

        var best = candidates[bestIndex];
        destinationGrid = best.DestinationGrid;
        supplyActionGrid = best.ActionGrid;
        supplyScore = best.Score;
        fullPathEnergyCost = best.FullPathEnergy;
        fullPathSteps = best.FullPathSteps;
        return true;
    }

    private bool TryExecuteAiSupplyPlan(BattleGridKey sourceGrid, BattleOccupantInfo supplyCart, AiSupplyPlan plan, int noise)
    {
        var reason = GetAiSupplyPlanReasonText(plan, supplyCart);
        if (!plan.MoveBeforeSupply)
        {
            AppendBattleLog(supplyCart, "AI", BattleFormat("log.ai.supply_plan", "Decision: {0} (score {1}, variance {2}).", reason, plan.Score, noise));
            return plan.Kind == AiSupplyActionKind.WeaponResupply
                ? TryExecuteAiWeaponResupply(sourceGrid, supplyCart)
                : TryExecuteAiSupply(sourceGrid, supplyCart);
        }

        FocusCameraOnBattleGrid(sourceGrid);
        AppendBattleLog(supplyCart, "AI", BattleFormat("log.ai.supply_move_plan", "Decision: move {0} -> {1}, reserve {2} energy, then {3} (score {4}, variance {5}).", sourceGrid, plan.ActionGrid, SupplyActionEnergyCost, reason, plan.Score, noise));
        return TryExecuteBattleActionIntent(
            new BattleActionIntent(
                BattleActionKind.Move,
                sourceGrid,
                plan.ActionGrid,
                ReservedEnergy: SupplyActionEnergyCost,
                MarkActedAfterMove: false),
            supplyCart,
            () =>
            {
                if (!TryGetCurrentOccupantAtGrid(plan.ActionGrid, supplyCart, out var current)) return;
                var supplied = plan.Kind == AiSupplyActionKind.WeaponResupply
                    ? TryExecuteAiWeaponResupply(plan.ActionGrid, current)
                    : TryExecuteAiSupply(plan.ActionGrid, current);
                if (!supplied) MarkUnitActed(current);
            });
    }

    private string GetAiSupplyPlanReasonText(AiSupplyPlan plan, BattleOccupantInfo cart)
    {
        if (plan.Kind == AiSupplyActionKind.WeaponResupply &&
            GetWeaponResupplyTargets(plan.ActionGrid, cart).Any(e => IsAiAmmoDepletedCatapult(e.Occupant)))
            return BattleText("log.ai.cart_empty", "reload an empty catapult");
        if (plan.Kind == AiSupplyActionKind.RecoveryRepair &&
            GetWoundedRecoveryTargets(plan.ActionGrid, cart).Any(e => IsAiVulnerable(e.Occupant) && RecoverableWounded(e.Occupant) > 0))
            return BattleText("log.ai.cart_rescue", "recover wounded in a vulnerable unit");
        return plan.Kind == AiSupplyActionKind.WeaponResupply
            ? BattleText("log.ai.supply_reason_weapon", "resupply adjacent weapon units")
            : BattleText("log.ai.supply_reason_team", "supply adjacent team");
    }

    private bool TryExecuteAiSupplyMove(BattleGridKey sourceGrid, BattleOccupantInfo supplyCart)
    {
        if (IsMessed(supplyCart)) return false;

        // A* movement helpers still read the active unit while planning the route.
        _selectedUnit = supplyCart;
        _selectedUnitGrid = sourceGrid;
        if (!TryGetAiSupplyApproach(
                sourceGrid,
                supplyCart,
                out var destination,
                out var supplyActionGrid,
                out var supplyScore,
                out var fullPathEnergyCost,
                out var fullPathSteps))
        {
            return TryEscortSiegeEngine(sourceGrid, supplyCart);
        }

        FocusCameraOnBattleGrid(sourceGrid);
        AppendBattleLog(supplyCart, "AI", BattleFormat("log.ai.supply_route", "Decision: move {0} -> {1}; A* supply route to {2} (support score {3}, full path energy {4}, steps {5}).", sourceGrid, destination, supplyActionGrid, supplyScore, fullPathEnergyCost, fullPathSteps));
        return TryExecuteBattleActionIntent(
            new BattleActionIntent(BattleActionKind.Move, sourceGrid, destination),
            supplyCart);
    }

    private bool TryEscortSiegeEngine(BattleGridKey source, BattleOccupantInfo cart)
    {
        if (_mapData == null || _mapData.ScenarioDefinition.ScenarioType == BattleScenarioType.FieldBattle ||
            HasBreachedCityGate() || !IsAttackerPiece(cart)) return false;
        var danger = GetSupplyDanger(cart);
        var engines = GetAllBattlePieces().Where(e => e.Occupant.TeamName == cart.TeamName &&
            e.Occupant.TroopType is TroopRam or TroopLadder or TroopCatapult &&
            (cart.Stock.Parts > 0 || e.Occupant.TroopType == TroopCatapult && cart.Stock.Stones > 0)).ToList();
        var gates = GetAiGateGrids().ToList();
        if (engines.Count == 0 || gates.Count == 0) return false;
        int GateDistance(BattleGridKey grid) => gates.Min(g => GetManhattanDistance(g.Grid, grid.Grid));
        foreach (var (grid, engine) in engines.OrderBy(e => GateDistance(e.Grid)))
        {
            var stops = GetAdjacentEightNeighbors(grid.Grid).Where(IsWithinMap).Select(ToGroundGridKey)
                .Where(g => GateDistance(g) >= GateDistance(grid) && IsSafeCartStop(g, danger) &&
                    !_mapData.GetCell(g.X, g.Y).HasBridgeHealth && (g == source || !HasBlockingOccupant(g)) &&
                    !IsAiSiegeApproachReservedGrid(g, cart.TeamName))
                .OrderBy(g => GetManhattanDistance(source.Grid, g.Grid));
            foreach (var stop in stops)
            {
                if (stop == source) return false;
                if (!TryGetAiPathEndpointToward(source, cart, stop, out var next, out _, out _) ||
                    !IsSafeCartStop(next, danger) || IsAiSiegeApproachReservedGrid(next, cart.TeamName)) continue;
                return MoveSupplyCart(source, cart, next, BattleFormat("log.ai.cart_escort",
                    "Follow {0} at {1}. Move to {2} for repairs and ammunition.", FormatLogUnit(engine), grid, next));
            }
        }
        return false;
    }

    private static bool NeedsAiSupplySupport(BattleOccupantInfo candidate, BattleOccupantInfo supplyCart)
    {
        return BattleAiSupplyPlanner.NeedsSupport(candidate.Marker == supplyCart.Marker,
            candidate.Category == CategorySiegeEngine && supplyCart.Stock.Parts > 0, candidate.HitPoints, candidate.MaxHitPoints,
            Math.Min(supplyCart.Stock.Medicine, candidate.WoundedTroops), candidate.Morale,
            supplyCart.Stock.NeedsAiAmmo(candidate.TroopType, candidate.WeaponAmmo) ? candidate.WeaponAmmo : null,
            candidate.MaxWeaponAmmo);
    }

    private static bool IsAiAmmoDepletedCatapult(BattleOccupantInfo unit)
    {
        return unit.Category == CategorySiegeEngine &&
               unit.TroopType == TroopCatapult &&
               unit.MaxWeaponAmmo.HasValue &&
               unit.WeaponAmmo.GetValueOrDefault() <= 0;
    }

    private static int GetAiFallbackMovementPriority(BattleOccupantInfo unit)
    {
        if (unit.TroopType == TroopSupplyCart)
        {
            return 3;
        }

        if (unit.Category == CategorySiegeEngine)
        {
            return 2;
        }

        return unit.TroopType == TroopWorker ? 1 : 0;
    }

   private int GetSupplyActionTargetCount(BattleGridKey supplyGrid, BattleOccupantInfo supplyCart)
   {
       return GetSupplyMoraleTargets(supplyGrid, supplyCart).Count() +
              GetWoundedRecoveryTargets(supplyGrid, supplyCart).Count() +
              GetSupplyRepairTargets(supplyGrid, supplyCart).Count();
   }
}
