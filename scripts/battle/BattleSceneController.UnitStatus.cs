using System.Linq;
using System.Text;
using ThreeKingdom.Core;
using Godot;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private string DescribeReadiness(BattleOccupantInfo unit, bool canCommand)
    {
        if (unit.HasAttackedThisTurn) return BattleText("ui.battle.unit_spent", "Finished");
        if (unit.TeamName != GetCurrentTurnSideName())
            return BattleFormat("ui.battle.not_acting_side", "Not Acting Side ({0})", FormatTeamName(GetCurrentTurnSideName()));
        if (!canCommand) return BattleText("ui.battle.unit_inspect", "Inspect only");
        var count = GetCommandActionButtons().Count(b => b.Visible && !b.Disabled);
        return count == 0 ? BattleText("ui.battle.unit_none", "No actions available") : BattleFormat("ui.battle.unit_available", "{0} actions available", count);
    }

    private string AvailableActionNames()
    {
        // Read the configured controls so map, resource and target checks stay identical.
        string NameFor(Button b)
        {
            if (b == _moveButton) return BattleText("ui.battle.move", "Move");
            if (b == _attackButton) return BattleText("ui.battle.attack", "Attack");
            if (b == _guardButton) return BattleText("ui.battle.unit_guardcmd", "Guard");
            if (b == _unionAttackButton) return BattleText("ui.battle.union_attack", "Union Attack");
            if (b == _strategyButton) return BattleText("ui.battle.strategy", "Strategy");
            return b.Text;
        }

        var enabled = GetCommandActionButtons().Where(b => b.Visible && !b.Disabled).ToList();
        if (enabled.Count == 0) return BattleText("ui.battle.unit_none", "No actions available");
        var names = string.Join(" · ", enabled.Take(4).Select(NameFor));
        return enabled.Count > 4 ? names + "   " + BattleFormat("ui.battle.unit_more", "+{0} more", enabled.Count - 4) : names;
    }

    private void AppendUnitSummary(StringBuilder text, BattleGridKey grid, BattleOccupantInfo unit)
    {
        var strength = unit.Category == CategorySiegeEngine
            ? BattleFormat("ui.battle.menu_hp", "HP: {0}/{1}", unit.HitPoints, unit.MaxHitPoints)
            : BattleFormat("ui.battle.unit_strength", "Troops {0:N0}   Morale {1}", unit.TroopCount, FormatMorale(unit));
        text.AppendLine(FormatLogUnit(unit));
        if (IsPalaceGuard(unit) && CampaignRuntimeContext.World?.ImperialCourt is { } court)
            text.AppendLine(BattleFormat("palace.hold", "Hold position · Defense {0} · Damage −{1}%",
                court.PalaceDefense, court.PalaceDefense / 4f));
        text.AppendLine(strength);
        text.AppendLine(BattleFormat("ui.battle.unit_budget", "Energy {0}   Move {1}/{2}", unit.Energy, GetAvailableMoveRange(unit), GetTeamMoveRangeCap(unit)));

        var canCommand = IsPlayerControllableCurrentTurnPiece(unit);
        if (unit.HasAttackedThisTurn || !canCommand)
            text.AppendLine(DescribeReadiness(unit, canCommand));
        else if (_commandMenu?.Visible == true)
            text.AppendLine(AvailableActionNames());
        else if (_commandMode is not (BattleCommandMode.None or BattleCommandMode.AwaitingCommand))
            text.AppendLine(FormatCommandMode(_commandMode));

        if (_activeFireByGrid.TryGetValue(grid, out var fire))
            text.AppendLine(BattleFormat("ui.battle.unit_fire", "Standing in fire · {0} turns left", fire.RemainingTurns));
        if (IsMessed(unit))
        {
            text.AppendLine(BattleFormat("ui.battle.unit_confusion", "Confused for {0} turns. Move capped at 1. No normal attacks or tactics.", unit.MessTurns));
            if (unit.Category == CategoryUnit) text.AppendLine(BattleFormat("ui.battle.unit_desert", "If still confused at turn start, {0}% desert.", MessDesertionPercent));
        }
        else if (unit.Category == CategoryUnit && unit.Morale is int morale && morale <= MessMoraleThreshold)
            text.AppendLine(BattleFormat("ui.battle.unit_low", "Low morale · {0:0.#}% confusion risk at turn start if unchanged.", LowMoraleMessChance(morale)));

        if (unit.IsGuarding)
        {
            text.AppendLine(unit.GuardCounterAvailable ? BattleText("ui.battle.unit_guard", "Guard · one counter left") : BattleText("ui.battle.unit_counter", "Guard · counter spent"));
            text.AppendLine(BattleFormat("ui.battle.unit_guardrate", "Next eligible hit reduced by {0:0.#}%", GetGuardDamageReductionRatio(unit.GuardDamageReductionCount) * 100));
        }
        if (unit.IsHidden) text.AppendLine(BattleText("ui.battle.status_hidden", "Hidden"));
        if (unit.Category == CategorySiegeEngine && GetSiegeEngineMovePenalty(unit) > 0)
            text.AppendLine(BattleFormat("ui.battle.unit_damage_move", "Damaged · move cap −{0}", GetSiegeEngineMovePenalty(unit)));
        if (CanUseAmmoDepletedWeakAttack(unit))
            text.AppendLine(BattleFormat("ui.battle.unit_weak", "No ammo · melee only at {0:0}% base damage", AmmoDepletedWeakAttackDamageRatio * 100));
        else if (unit.MaxWeaponAmmo.HasValue)
            text.AppendLine(BattleFormat("ui.battle.menu_ammo", "Ammo: {0}", FormatWeaponAmmo(unit)));
        if (canCommand && unit.Energy < NormalAttackEnergyCost && CanUseAttackCommand(unit))
            text.AppendLine(BattleFormat("ui.battle.unit_short", "Need {0} more energy to attack", NormalAttackEnergyCost - unit.Energy));
        if (unit.Marker != null && _strategyUsedByMarkerThisTurn.Contains(unit.Marker))
            text.AppendLine(BattleText("ui.battle.unit_used", "Tactic used this turn"));
        if (canCommand && GetTeamEnergyCap(unit.TeamName) < DefaultUnitEnergy)
            text.AppendLine(BattleFormat("ui.battle.unit_ration", "No food · energy recovery capped at {0}", GetTeamEnergyCap(unit.TeamName)));
        if (unit.TroopType == TroopSupplyCart) text.AppendLine(FormatCartStock(unit, "\n"));
        text.AppendLine();
    }
}
