using System;
using System.Collections.Generic;
using static ThreeKingdom.Battle.BattleBalanceSettings;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private string BuildUnionGuide(BattleOccupantInfo lead, BattleGridKey source, out bool risk)
    {
        risk = false;
        if (!TryGetBestUnionAttackCandidate(out var candidate) || !_attackableGrids.Contains(candidate.TargetGrid))
            return BattleText("ui.battle.preview_unknown", "No visible target. Damage and counter unknown.");

        var grid = candidate.TargetGrid;
        var target = GetAiAttackTargetForAttack(_occupantsByGrid[grid], lead.TeamName, grid);
        if (target == null)
            return BattleText("ui.battle.preview_unknown", "No visible target. Damage and counter unknown.");

        var ambush = IsHiddenAmbushAttack(source, lead);
        var projected = new List<UnionAttackParticipant>();
        var lines = new List<string> { BattleFormat("ui.battle.guide_union", "Union ×{0} → {1}  {2}", candidate.Participants.Count, FormatLogUnit(target), grid) };
        foreach (var part in candidate.Participants)
        {
            if (!ProjectUnionParticipant(part, grid, source, ambush, out var after)) continue;
            projected.Add(new UnionAttackParticipant(part.Grid, after));
            var role = part.Grid == source ? BattleText("ui.battle.guide_lead", "Lead") : BattleText("ui.battle.guide_support", "Assist");
            var line = BattleFormat("ui.battle.guide_unit", "{0}  {1}   Energy {2} → {3}", role, FormatLogUnit(part.Occupant), part.Occupant.Energy, after.Energy);
            if (part.Occupant.WeaponAmmo is int ammo && after.WeaponAmmo is int left && ammo != left)
                line += "   " + BattleFormat("ui.battle.preview_ammo", "Ammo {0} → {1}", ammo, left);
            lines.Add(line);
        }

        if (projected.Count != candidate.Participants.Count)
            return BattleText("ui.battle.preview_unknown", "No visible target. Damage and counter unknown.");
        // Union damage is resolved after spending ammunition, including the last shot.
        var raw = GetUnionAttackDamage(projected, target, ambush);
        lines.Add(DescribeHit(projected[0].Occupant, target, grid, source, raw, ambush, false, out risk));
        lines.Add(BattleText("ui.battle.guide_confirm", "Click the red tile to attack or another tile to cancel."));
        return string.Join("\n", lines);
    }

    private string MoraleChange(BattleOccupantInfo unit, int delta, bool friendly)
    {
        if (unit.Morale is not int morale) return "";
        var side = friendly ? BattleText("ui.battle.guide_us", "Our") : BattleText("ui.battle.guide_them", "Enemy");
        return BattleFormat("ui.battle.guide_morale", "{0} morale {1} → {2}", side, morale, Math.Clamp(morale + delta, 0, 120));
    }

    private string BuildDuelGuide(BattleOccupantInfo actor, out bool risk)
    {
        risk = false;
        if (_hoverGridKey is not { } grid || !_duelTargetGrids.Contains(grid) ||
            !_occupantsByGrid.TryGetValue(grid, out var units) ||
            GetAttackTarget(units, actor.TeamName) is not { } foe || !CanStartDuel(foe))
            return BattleText("ui.battle.guide_duel", "Hover a duel target to compare combat and capture risk.");

        var a = GetDuelBattleScore(actor);
        var b = GetDuelBattleScore(foe);
        var outcome = PredictDuel(a, b);
        risk = outcome == DuelOutcome.Loss;
        var title = BattleFormat("ui.battle.guide_score", "Duel   {0} {1}  vs  {2} {3}", FormatOfficerName(actor.OfficerName), a, FormatOfficerName(foe.OfficerName), b);
        var (own, enemy) = DuelMorale(outcome);
        var result = outcome switch
        {
            DuelOutcome.Refused => BattleText("ui.battle.guide_refuse", "Opponent refuses. Both units stay."),
            DuelOutcome.Draw => BattleText("ui.battle.guide_draw", "Draw. Both units stay."),
            DuelOutcome.Win when _activeCampaign != null => BattleText("ui.battle.duel_campaign_win", "Victory. Enemy unit leaves. Captures are settled after the campaign."),
            DuelOutcome.Loss when _activeCampaign != null => BattleText("ui.battle.duel_campaign_loss", "! Defeat. Your unit leaves. Captures are settled after the campaign."),
            DuelOutcome.Win => BattleText("ui.battle.guide_win", "Victory. Enemy officer captured and unit removed."),
            _ => BattleText("ui.battle.guide_loss", "! Defeat. Your officer is captured and the unit leaves.")
        };
        var morale = own == 0 ? "" : MoraleChange(actor, own, true);
        if (enemy != 0) morale += "   " + MoraleChange(foe, enemy, false);
        return $"{title}\n{result}\n{morale.Trim()}".TrimEnd();
    }

    private string BuildStrategyGuide(BattleOccupantInfo actor)
    {
        var hint = BattleText("ui.battle.guide_strategy", "Hover a strategy target to see odds and costs.");
        if (_hoverGridKey is not { } grid || !_strategyTargetGrids.Contains(grid)) return hint;
        if (_selectedStrategyAction == BattleStrategyAction.Extinguish)
        {
            var chance = GetExtinguishFireSuccessChance(actor, grid);
            var cost = BattleFormat("ui.battle.preview_cost", "Energy {0} → {1}",
                actor.Energy, actor.Energy - ExtinguishFireEnergyCost);
            return BattleFormat("ui.battle.guide_ext", "Extinguish {0}   Success {1:0.#}%", grid, chance) + "\n" + cost + "\n" + BattleText("ui.battle.guide_extfail", "Failure still costs energy and leaves the fire burning.");
        }

        var plans = GetStrategyPlans(actor.TeamName);
        var planCost = BattleFormat("ui.battle.guide_plans", "Plans {0} → {1}", plans, plans - 1);
        if (_selectedStrategyAction == BattleStrategyAction.Fire && _mapData != null)
        {
            var turns = GetInitialFireDuration(GetCurrentBattleWeather(), _mapData.GetCell(grid.X, grid.Y));
            if (_activeFireByGrid.TryGetValue(grid, out var fire)) turns = Math.Max(turns, fire.RemainingTurns);
            var ammo = actor.WeaponAmmo.GetValueOrDefault();
            return BattleFormat("ui.battle.guide_fire", "Fire {0}   Guaranteed ignition · {1} turns", grid, turns) + "\n" + planCost + "   " +
                BattleFormat("ui.battle.preview_ammo", "Ammo {0} → {1}", ammo, ammo - 1);
        }

        var target = GetMentalStrategyTarget(actor, grid);
        if (target == null) return hint;
        if (CanApplyCalmStrategy(actor, target))
            return BattleFormat("ui.battle.guide_calm", "Calm · {0}   Guaranteed recovery", FormatLogUnit(target)) + "\n" + planCost + "   " +
                MoraleChange(target, CalmStrategyMoraleRestore, true);
        if (!CanApplyMessStrategy(actor, target)) return hint;
        return BattleFormat("ui.battle.guide_mess", "Confuse · {0}   Success {1:0.#}%", FormatLogUnit(target), GetMessStrategySuccessChance(actor, target)) +
            "\n" + BattleFormat("ui.battle.guide_effect", "On success, confused for {0} turns", MessStrategyDurationTurns) + "   " + MoraleChange(target, -MessStrategyMoraleDamage, false) +
            "\n" + planCost + "   " + BattleText("ui.battle.guide_fail", "Plan spent even on failure");
    }
}
