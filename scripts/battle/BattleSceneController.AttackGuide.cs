using System;
using System.Linq;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private string BuildAttackGuide(BattleOccupantInfo attacker, BattleGridKey source, out bool risk)
    {
        risk = false;
        var charge = _commandMode == BattleCommandMode.ChargeSelect;
        var cost = BattleFormat("ui.battle.preview_cost", "Energy {0} → {1}", attacker.Energy, Math.Max(0, attacker.Energy - NormalAttackEnergyCost));
        if (!charge && CanUseAmmoDepletedWeakAttack(attacker))
            cost += "   " + BattleText("ui.battle.preview_weak", "No ammo · weak melee");
        else if (!charge && ShouldSpendWeaponAmmoForNormalAttack(attacker) &&
                 TrySpendNormalAttackWeaponAmmo(attacker, out var spent))
            cost += "   " + BattleFormat("ui.battle.preview_ammo", "Ammo {0} → {1}",
                attacker.WeaponAmmo.GetValueOrDefault(), spent.WeaponAmmo.GetValueOrDefault());

        if (_hoverGridKey is not { } grid || !(charge ? _chargeTargetGrids : _attackableGrids).Contains(grid))
            return cost + "\n" + BattleText("ui.battle.preview_choose", "Hover an enemy or structure on a red tile to preview damage.");

        var counterGrid = source;
        if (charge)
        {
            if (!TryGetChargeDestinationGrid(source, grid, out counterGrid))
                return cost + "\n" + BattleText("ui.battle.preview_choose", "Hover an enemy or structure on a red tile to preview damage.");
            cost += "   " + BattleFormat("ui.battle.preview_charge", "Charge ends at {0}", counterGrid);
        }

        var unknown = cost + "\n" + BattleText("ui.battle.preview_unknown", "No visible target. Damage and counter unknown.");
        var gate = !charge && IsClosedGateStructureTarget(grid);
        if (gate || !_occupantsByGrid.TryGetValue(grid, out var occupants))
        {
            if (charge || grid.Level != 0 || _mapData == null || !IsAttackableStructureGroundGrid(grid.Grid))
                return unknown;
            var cell = _mapData.GetCell(grid.X, grid.Y);
            var hp = cell.HasBridgeHealth ? cell.BridgeHealth : cell.StructureHealth;
            var name = cell.HasBridgeHealth ? BattleText("ui.battle.preview_bridge", "Bridge") : BattleText("ui.battle.preview_fence", "Wooden fence");
            if (!cell.HasBridgeHealth && cell.Structure == BattleStructureType.Gate)
            {
                name = BattleText("ui.battle.preview_gate", "Gate");
                hp = GetConnectedGateGroup(grid.Grid).Select(p => _mapData.GetCell(p.X, p.Y).StructureHealth)
                    .DefaultIfEmpty(0).Min();
            }
            var damage = Math.Min(hp, GetStructureAttackDamage(attacker));
            if(OnDeck(grid.Grid)) name=BattleText("ui.deck.name","Drawbridge");
            if(OnDeck(grid.Grid) && damage==hp)
                return $"{name}   {cost}\n" + BattleFormat("ui.battle.preview_hp", "Est. damage {0:N0}   HP {1:N0} → {2:N0}",damage,hp,0)
                    + "\n" + BattleText("ui.deck.warning","Collapse! Troops and engines may be lost.");
            return $"{name}   {cost}\n" + BattleFormat("ui.battle.preview_hp", "Est. damage {0:N0}   HP {1:N0} → {2:N0}", damage, hp, hp - damage) + "\n" + BattleText("ui.battle.preview_safe", "No counter on this attack");
        }

        // Blind attacks into forests must look identical to an empty tile.
        var target = charge ? GetAttackTarget(occupants, attacker.TeamName)
            : GetAiAttackTargetForAttack(occupants, attacker.TeamName, grid);
        if (target == null) return unknown;
        var ambush = !charge && IsHiddenAmbushAttack(source, attacker);
        var raw = charge ? GetChargeDamage(attacker, target) : NormalHitDamage(attacker, target, ambush);
        return $"{FormatLogUnit(target)}   {cost}\n" +
            DescribeHit(attacker, target, grid, counterGrid, raw, ambush, charge, out risk);
    }

    private string DescribeHit(BattleOccupantInfo attacker, BattleOccupantInfo target, BattleGridKey grid,
        BattleGridKey counterGrid, int raw, bool ambush, bool charge, out bool risk)
    {
        var capped = CapUnitCasualties(target, raw, charge);
        var hit = CalculateCasualties(grid, target, capped, NormalDamageKilledRatio, out var guard,
            isGuardReducibleAttack: !charge && IsGuardReducibleAttack(attacker));
        var after = hit.UpdatedTarget;
        var loss = target.Category == CategoryUnit
            ? BattleFormat("ui.battle.preview_troops", "Est. loss {0:N0}   Troops {1:N0} → {2:N0}", hit.ActualDamage, target.TroopCount, after.TroopCount)
            : BattleFormat("ui.battle.preview_hp", "Est. damage {0:N0}   HP {1:N0} → {2:N0}", hit.ActualDamage, target.HitPoints, after.HitPoints);
        if (ambush) loss += "   " + BattleText("ui.battle.preview_ambush", "Ambush");
        if (IsBuildingCoverActive(grid)) loss += "   " + BattleText("ui.battle.preview_cover", "Cover");
        if (guard.Before > guard.After) loss += "   " + BattleText("ui.battle.preview_block", "Guard");

        risk = charge ? target.TroopType == TroopSpearman : CanGuardCounter(after, attacker);
        var warning = BattleText("ui.battle.preview_safe", "No counter on this attack");
        if (risk)
        {
            // Charge uses the original spear unit and the cavalry's landing tile.
            var counter = CounterDamage(charge ? target : after, attacker, charge);
            var damage = CalculateCasualties(counterGrid, attacker, counter, NormalDamageKilledRatio, out _).ActualDamage;
            warning = charge ? BattleFormat("ui.battle.preview_spear", "! Spear counter · estimated loss {0:N0}", damage) : BattleFormat("ui.battle.preview_guard", "! Guard counter · estimated loss {0:N0}", damage);
        }
        return $"{loss}\n{warning}";
    }
}
