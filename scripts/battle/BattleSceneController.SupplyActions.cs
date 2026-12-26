using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using static ThreeKingdom.Battle.BattleAiSettings;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattlePresentationSettings;
using static ThreeKingdom.Battle.BattleResourcePaths;
using static ThreeKingdom.Battle.BattleUnitTypes;
using static ThreeKingdom.Battle.BattleUnitVisualCatalog;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private void OnSupplyActionRequested()
    {
        TryExecuteSelectedBattleAction(BattleActionKind.Supply);
    }

    private void ExecuteSelectedSupply()
    {
        if (_selectedUnit == null ||
            !_selectedUnitGrid.HasValue ||
            _selectedUnit.Marker == null ||
            _selectedUnit.TroopType != TroopSupplyCart ||
            _selectedUnit.Energy < SupplyActionEnergyCost ||
            _supplyUsedByMarkerThisTurn.Contains(_selectedUnit.Marker))
        {
            return;
        }

        var suppliedUnits = GetSupplyMoraleTargets(_selectedUnitGrid.Value, _selectedUnit).ToList();
        var stock = _selectedUnit.Stock;
        var recoveryTargets = PlanCartSupport(_selectedUnitGrid.Value, _selectedUnit, repair: false).ToList();
        var repairTargets = PlanCartSupport(_selectedUnitGrid.Value, _selectedUnit, repair: true).ToList();
        var supportMultiplier = GetSupplyCartSupportMultiplier(_selectedUnit);
        if (suppliedUnits.Count == 0 && recoveryTargets.Count == 0 && repairTargets.Count == 0)
        {
            return;
        }

        var suppliedTargetCount = 0;
        var moraleRestored = 0;
        foreach (var (targetGrid, target) in suppliedUnits)
        {
            if (UpdateUnitMorale(targetGrid, target, Mathf.Max(1, Mathf.RoundToInt(SupplyCartMoraleRestore * supportMultiplier)), out var updated))
            {
                suppliedTargetCount++;
                moraleRestored += updated.Morale.GetValueOrDefault() - target.Morale.GetValueOrDefault();
            }
        }

        var recoveredTroops = 0;
        var recoveredTargetCount = 0;
        foreach (var (targetGrid, target, amount) in recoveryTargets)
        {
            var targetRecoveredTroops = RecoverWoundedTroops(targetGrid, target, amount);
            if (targetRecoveredTroops > 0)
            {
                recoveredTroops += targetRecoveredTroops;
                recoveredTargetCount++;
            }
        }

        var repairedHp = 0;
        var repairedTargetCount = 0;
        foreach (var (targetGrid, target, amount) in repairTargets)
        {
            var targetRepairedHp = RepairSiegeEngine(targetGrid, target, amount);
            if (targetRepairedHp > 0)
            {
                repairedHp += targetRepairedHp;
                repairedTargetCount++;
            }
        }

        var logParts = new List<string>();
        if (suppliedTargetCount > 0)
        {
            logParts.Add(BattleFormat("log.cart.morale", "morale +{1} total across {0} units", suppliedTargetCount, moraleRestored));
        }

        if (recoveredTargetCount > 0)
        {
            logParts.Add(BattleFormat("log.cart.wounded", "{0} units recovered {1:N0} wounded", recoveredTargetCount, recoveredTroops));
        }

        if (repairedTargetCount > 0)
        {
            logParts.Add(BattleFormat("log.cart.repair", "{0} engines repaired +{1:N0} HP", repairedTargetCount, repairedHp));
        }

        if (logParts.Count == 0)
        {
            return;
        }

        CommitCartAction(stock with { Medicine = stock.Medicine - recoveredTroops, Parts = stock.Parts - repairedHp });

        AppendBattleLog(
            _selectedUnit,
            "Recovery",
            BattleFormat("log.cart.result", "{0} support: {1}", FormatLogUnit(_selectedUnit), string.Join(BattleText("log.cart.separator", ", "), logParts)));

        _commandMode = BattleCommandMode.None;
        _movableGrids.Clear();
        _attackableGrids.Clear();
        _workableGrids.Clear();
        _strategyTargetGrids.Clear();
        _duelTargetGrids.Clear();
        _workerWorkAction = WorkerWorkAction.General;
        HideCommandMenu();
        ConfigureHud();
        RefreshInfoPanel();
        RefreshHighlights();
        RefreshBattleLogPanel();
    }

    private void OnResupplyWeaponButtonPressed()
    {
        TryExecuteSelectedBattleAction(BattleActionKind.ResupplyWeapon);
    }

    private void ExecuteSelectedWeaponResupply()
    {
        if (_selectedUnit == null ||
            !_selectedUnitGrid.HasValue ||
            _selectedUnit.Marker == null ||
            _selectedUnit.TroopType != TroopSupplyCart ||
            _selectedUnit.Energy < SupplyActionEnergyCost ||
            _supplyUsedByMarkerThisTurn.Contains(_selectedUnit.Marker))
        {
            return;
        }

        var stock = _selectedUnit.Stock;
        var resupplyTargets = PlanAmmoTransfers(_selectedUnitGrid.Value, _selectedUnit, IsCurrentTurnManagedByAi()).ToList();
        if (resupplyTargets.Count == 0)
        {
            return;
        }

        var refilledAmmo = 0;
        var served = 0;
        foreach (var (targetGrid, target, amount) in resupplyTargets)
        {
            if (RefillWeaponAmmo(targetGrid, target, amount, out var targetRefilledAmmo))
            {
                stock = stock.SpendAmmo(target.TroopType, targetRefilledAmmo);
                served++;
                refilledAmmo += targetRefilledAmmo;
            }
        }

        if (served == 0) return;
        CommitCartAction(stock);
        AppendBattleLog(
            _selectedUnit,
            "Supply",
            BattleFormat("log.cart.ammo", "{0} resupplies {1} units. Ammo +{2:N0}", FormatLogUnit(_selectedUnit), served, refilledAmmo));

        _commandMode = BattleCommandMode.None;
        _movableGrids.Clear();
        _attackableGrids.Clear();
        _workableGrids.Clear();
        _strategyTargetGrids.Clear();
        _duelTargetGrids.Clear();
        _workerWorkAction = WorkerWorkAction.General;
        HideCommandMenu();
        RefreshInfoPanel();
        RefreshHighlights();
        RefreshBattleLogPanel();
    }

    private void OnCaptureSupplyCartButtonPressed()
    {
        if (_selectedUnit == null ||
            !_selectedUnitGrid.HasValue ||
            !TryGetCapturableSupplyCartTarget(out var targetGrid, out var supplyCart) ||
            supplyCart == null)
        {
            return;
        }

        var captor = _selectedUnit;
        var previousTeamName = supplyCart.TeamName;
        var capturedResources = ApplySupplyCartLostPenalty(supplyCart, "captured");
        ApplyTeamResourceDelta(captor.TeamName, capturedResources.GoldLoss, capturedResources.FoodLoss);
        ApplyTeamMoraleBonus(captor.TeamName, SupplyCartCaptureMoraleBonus, "captured supplies");
        ConvertBattlePieceToSide(targetGrid, supplyCart, captor.TeamName);
        MarkUnitActed(captor);
        TryShowOfficerSpeech(captor, BattleOfficerSpeechEvent.Capture);
        AppendBattleLog(
            captor,
            "Supply",
            $"{FormatLogUnit(captor)} captures {FormatLogUnit(supplyCart)} at {targetGrid}: gold +{capturedResources.GoldLoss:N0}, food +{capturedResources.FoodLoss:N0}. Supply Cart changes side: {previousTeamName} -> {captor.TeamName}");

        _commandMode = BattleCommandMode.None;
        _movableGrids.Clear();
        _attackableGrids.Clear();
        _workableGrids.Clear();
        _strategyTargetGrids.Clear();
        _duelTargetGrids.Clear();
        HideCommandMenu();
        ConfigureHud();
        RefreshInfoPanel();
        RefreshHighlights();
        RefreshBattleLogPanel();
        RefreshBattleDepthLayerOrder();
        RefreshOccludedUnitSilhouettes();
    }

    private bool TryGetCapturableSupplyCartTarget(out BattleGridKey targetGrid, out BattleOccupantInfo? supplyCart)
    {
        targetGrid = default;
        supplyCart = default;
        if (_selectedUnit == null || !_selectedUnitGrid.HasValue || _selectedUnit.Category != CategoryUnit)
        {
            return false;
        }

        var selectedGrid = _selectedUnitGrid.Value;
        var selectedIsAttacker = IsAttackerPiece(_selectedUnit);
        foreach (var (grid, occupants) in GetAdjacentOccupantEntries(selectedGrid))
        {
            var cart = occupants.FirstOrDefault(occupant =>
                occupant.Category == CategorySiegeEngine &&
                occupant.TroopType == TroopSupplyCart && !IsPalaceGuard(occupant) &&
                IsAttackerPiece(occupant) != selectedIsAttacker);
            if (cart != null)
            {
                targetGrid = grid;
                supplyCart = cart;
                return true;
            }
        }

        return false;
    }

    private bool HasSupplyTargets()
    {
        return _selectedUnit != null &&
               _selectedUnitGrid.HasValue &&
               _selectedUnit.TroopType == TroopSupplyCart &&
               _selectedUnit.Marker != null &&
               _selectedUnit.Energy >= SupplyActionEnergyCost &&
               !_supplyUsedByMarkerThisTurn.Contains(_selectedUnit.Marker) &&
               (GetSupplyMoraleTargets(_selectedUnitGrid.Value, _selectedUnit).Any() ||
                GetWoundedRecoveryTargets(_selectedUnitGrid.Value, _selectedUnit).Any() ||
                GetSupplyRepairTargets(_selectedUnitGrid.Value, _selectedUnit).Any());
    }

    private bool HasWeaponResupplyTargets()
    {
        return _selectedUnit != null &&
               _selectedUnitGrid.HasValue &&
               _selectedUnit.TroopType == TroopSupplyCart &&
               _selectedUnit.Marker != null &&
               _selectedUnit.Energy >= SupplyActionEnergyCost &&
               !_supplyUsedByMarkerThisTurn.Contains(_selectedUnit.Marker) &&
               GetWeaponResupplyTargets(_selectedUnitGrid.Value, _selectedUnit).Any();
    }

    private void CommitCartAction(SupplyCartStock remaining)
    {
        // Self-repair may already have replaced the selected record.
        var cart = _selectedUnit!;
        var updated = cart with { Energy = cart.Energy - SupplyActionEnergyCost, CartStock = remaining };
        ReplaceOccupantAtGrid(_selectedUnitGrid!.Value, cart, updated);
        _selectedUnit = updated;
        _supplyUsedByMarkerThisTurn.Add(updated.Marker!);
        MarkUnitActed(updated);
        AppendBattleLog(updated, "Supply", FormatCartStock(updated, " · "));
    }

    private IEnumerable<(BattleGridKey Grid, BattleOccupantInfo Occupant)> GetSupplyMoraleTargets(BattleGridKey supplyGrid, BattleOccupantInfo supplyCart)
    {
        foreach (var neighborGrid in GetAdjacentEightNeighbors(supplyGrid.Grid))
        {
            if (!IsWithinMap(neighborGrid))
            {
                continue;
            }

            foreach (var (targetGrid, target) in GetOccupantsAtGrid(neighborGrid))
            {
                if (targetGrid.Level != supplyGrid.Level ||
                    IsPalaceGuard(supplyCart) != IsPalaceGuard(target) ||
                    target.Morale == null ||
                    target.Morale.Value >= 120 ||
                    target.TeamName != supplyCart.TeamName ||
                    target.TroopType == TroopSupplyCart)
                {
                    continue;
                }

                yield return (targetGrid, target);
            }
        }
    }

    private IEnumerable<(BattleGridKey Grid, BattleOccupantInfo Occupant)> GetSupplyRepairTargets(BattleGridKey supplyGrid, BattleOccupantInfo supplyCart)
    {
        if (supplyCart.Stock.Parts <= 0) yield break;
        foreach (var occupant in GetOccupantsAtGrid(supplyGrid.Grid))
        {
            if (IsSupplyRepairTarget(supplyGrid, supplyCart, occupant.Grid, occupant.Occupant, allowSelf: true))
            {
                yield return occupant;
            }
        }

        foreach (var neighborGrid in GetAdjacentEightNeighbors(supplyGrid.Grid))
        {
            if (!IsWithinMap(neighborGrid))
            {
                continue;
            }

            foreach (var occupant in GetOccupantsAtGrid(neighborGrid))
            {
                if (IsSupplyRepairTarget(supplyGrid, supplyCart, occupant.Grid, occupant.Occupant, allowSelf: false))
                {
                    yield return occupant;
                }
            }
        }
    }

    private IEnumerable<(BattleGridKey Grid, BattleOccupantInfo Occupant)> GetWoundedRecoveryTargets(BattleGridKey supplyGrid, BattleOccupantInfo supplyCart)
    {
        foreach (var neighborGrid in GetAdjacentEightNeighbors(supplyGrid.Grid))
        {
            if (!IsWithinMap(neighborGrid))
            {
                continue;
            }

            foreach (var (targetGrid, target) in GetOccupantsAtGrid(neighborGrid))
            {
                if (targetGrid.Level != supplyGrid.Level ||
                    target.TeamName != supplyCart.TeamName ||
                    IsPalaceGuard(supplyCart) != IsPalaceGuard(target) ||
                    target.Category != CategoryUnit ||
                    supplyCart.Stock.Medicine <= 0 || RecoverableWounded(target) <= 0)
                {
                    continue;
                }

                yield return (targetGrid, target);
            }
        }
    }

    private IEnumerable<(BattleGridKey Grid, BattleOccupantInfo Occupant)> GetWeaponResupplyTargets(BattleGridKey supplyGrid, BattleOccupantInfo supplyCart)
    {
        foreach (var neighborGrid in GetAdjacentEightNeighbors(supplyGrid.Grid))
        {
            if (!IsWithinMap(neighborGrid))
            {
                continue;
            }

            foreach (var occupant in GetOccupantsAtGrid(neighborGrid))
            {
                if (IsWeaponResupplyTarget(supplyGrid, supplyCart, occupant.Grid, occupant.Occupant))
                {
                    yield return occupant;
                }
            }
        }
    }

    private IEnumerable<(BattleGridKey Grid, BattleOccupantInfo Occupant, int Amount)> PlanCartSupport(
        BattleGridKey grid, BattleOccupantInfo cart, bool repair)
    {
        var remaining = repair ? cart.Stock.Parts : cart.Stock.Medicine;
        if (remaining <= 0) yield break;
        var cap = Mathf.RoundToInt((repair ? SupplyCartRepairAmount : SupplyCartWoundedRecoveryAmount)
            * GetSupplyCartSupportMultiplier(cart));
        var targets = repair
            ? GetSupplyRepairTargets(grid, cart)
                .OrderByDescending(t => t.Occupant.Marker == cart.Marker &&
                    t.Occupant.HitPoints <= t.Occupant.MaxHitPoints * SiegeEngineCriticalHpRatio)
                .ThenBy(t => (float)t.Occupant.HitPoints / Math.Max(1, t.Occupant.MaxHitPoints))
            : GetWoundedRecoveryTargets(grid, cart)
                .OrderByDescending(t => IsAiVulnerable(t.Occupant)).ThenByDescending(t => RecoverableWounded(t.Occupant));
        foreach (var (targetGrid, unit) in targets)
        {
            var need = repair ? unit.MaxHitPoints - unit.HitPoints : RecoverableWounded(unit);
            var amount = Math.Min(remaining, Math.Min(cap, need));
            if (amount <= 0) continue;
            yield return (targetGrid, unit, amount);
            remaining -= amount;
            if (remaining == 0) yield break;
        }
    }

    private IEnumerable<(BattleGridKey Grid, BattleOccupantInfo Occupant, int Amount)> PlanAmmoTransfers(
        BattleGridKey grid, BattleOccupantInfo cart, bool ai)
    {
        var stock = cart.Stock;
        var targets = GetWeaponResupplyTargets(grid, cart)
            .Where(t => !ai || stock.NeedsAiAmmo(t.Occupant.TroopType, t.Occupant.WeaponAmmo))
            .OrderBy(t => t.Occupant.WeaponAmmo).ToArray();
        foreach (var (targetGrid, unit) in targets)
        {
            var available = stock.Available(unit.TroopType);
            // The guard has one bow and one crossbow company. Equalize remaining shots
            // when both are in reach instead of giving the last bundle to the first.
            if (ai && IsPalaceGuard(cart) && targets.Length == 2 && unit == targets[0].Occupant)
            {
                var other = targets[1].Occupant;
                int difference = other.WeaponAmmo.GetValueOrDefault() - unit.WeaponAmmo.GetValueOrDefault();
                int otherNeed = other.MaxWeaponAmmo.GetValueOrDefault() - other.WeaponAmmo.GetValueOrDefault();
                available = Math.Min(available, Math.Max(available - otherNeed, (available + difference + 1) / 2));
            }
            var amount = Math.Min(available,
                unit.MaxWeaponAmmo.GetValueOrDefault() - unit.WeaponAmmo.GetValueOrDefault());
            if (amount <= 0) continue;
            stock = stock.SpendAmmo(unit.TroopType, amount);
            yield return (targetGrid, unit, amount);
        }
    }

    private static bool IsSupplyRepairTarget(
        BattleGridKey supplyGrid,
        BattleOccupantInfo supplyCart,
        BattleGridKey targetGrid,
        BattleOccupantInfo target,
        bool allowSelf)
    {
        var isSelf = target.Marker != null && target.Marker == supplyCart.Marker;
        return targetGrid.Level == supplyGrid.Level &&
               target.TeamName == supplyCart.TeamName &&
               !IsPalaceGuard(supplyCart) && !IsPalaceGuard(target) &&
               target.Category == CategorySiegeEngine &&
               target.HitPoints < target.MaxHitPoints &&
               (allowSelf || !isSelf);
    }

    private static bool IsWeaponResupplyTarget(
        BattleGridKey supplyGrid,
        BattleOccupantInfo supplyCart,
        BattleGridKey targetGrid,
        BattleOccupantInfo target)
    {
        return targetGrid.Level == supplyGrid.Level &&
               target.TeamName == supplyCart.TeamName &&
               IsPalaceGuard(supplyCart) == IsPalaceGuard(target) &&
               supplyCart.Stock.Available(target.TroopType) > 0 &&
               target.WeaponAmmo.HasValue &&
               target.MaxWeaponAmmo.HasValue &&
               target.WeaponAmmo.Value < target.MaxWeaponAmmo.Value;
    }

    private int RepairSiegeEngine(BattleGridKey targetGrid, BattleOccupantInfo target, int repairAmount)
    {
        if (!TryGetCurrentOccupantAtGrid(targetGrid, target, out var currentTarget))
        {
            return 0;
        }

        target = currentTarget;
        if (!BattleSupplySystem.TryRepairSiegeEngine(target, repairAmount, out var updatedTarget, out var actualRepair))
        {
            return 0;
        }

        UpdateMarkerStrengthBar(updatedTarget);
        ReplaceOccupantAtGrid(targetGrid, target, updatedTarget);
        if (_selectedUnit == target)
        {
            _selectedUnit = updatedTarget;
        }

        ShowRepairPopup(targetGrid, actualRepair);
        return actualRepair;
    }

    private static float GetSupplyCartSupportMultiplier(BattleOccupantInfo supplyCart)
    {
        if (supplyCart.MaxHitPoints <= 0)
        {
            return 1.0f;
        }

        return supplyCart.HitPoints / (float)supplyCart.MaxHitPoints <= SiegeEngineCriticalHpRatio
            ? CriticalSupplyCartSupportRatio
            : 1.0f;
    }

    private int RecoverWoundedTroops(BattleGridKey targetGrid, BattleOccupantInfo target, int recoveryAmount)
    {
        if (!TryGetCurrentOccupantAtGrid(targetGrid, target, out var currentTarget))
        {
            return 0;
        }

        target = currentTarget;
        if (!BattleSupplySystem.TryRecoverWoundedTroops(target, recoveryAmount, out var updatedTarget, out var actualRecovery))
        {
            return 0;
        }

        UpdateMarkerStrengthBar(updatedTarget);
        ReplaceOccupantAtGrid(targetGrid, target, updatedTarget);
        ApplyTeamTroopDelta(target.Category, target.TeamName, actualRecovery);
        if (IsPalaceGuard(target) && _activeCampaign != null && CampaignRuntimeContext.World is { } world)
            CourtSecurity.RecordDefense(world, _activeCampaign, PalaceStrength());
        if (_selectedUnit == target)
        {
            _selectedUnit = updatedTarget;
        }

        ShowRepairPopup(targetGrid, actualRecovery);
        return actualRecovery;
    }
}
