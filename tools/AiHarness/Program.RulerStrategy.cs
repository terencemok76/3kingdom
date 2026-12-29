using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestRulerStrategy()
    {
        var w = TestHelpers.World();
        var f = TestHelpers.Faction(1, "West", false, 11, [11, 12]);
        w.Factions.AddRange([f, TestHelpers.Faction(2, "East", true, 21, [21])]);
        var seat = TestHelpers.City(1, "Seat", 1, 3000, 5000, 4200, [11], [2]);
        var port = TestHelpers.City(2, "Port", 1, 3000, 5000, 3500, [12], [1, 3]);
        var enemy = TestHelpers.City(3, "East", 2, 5000, 3000, 4000, [21], [2]);
        w.Cities.AddRange([seat, port, enemy]);
        var lord = TestHelpers.Officer(11, "Lord", 1);
        lord.Ambition = 60;
        lord.ActionPersonality = OfficerActionPersonality.Bold;
        w.Officers.AddRange([lord, TestHelpers.Officer(12, "General", 2), TestHelpers.Officer(21, "Enemy", 3)]);
        RulerStrategy Own() => RulerStrategy.Assess(w, f, 1);
        RulerStrategy Estimate() => RulerStrategy.Assess(w, f, 2);
        var baseline = Own();
        Assert(baseline is { Coverage: 100, Stance: StrategicStance.Expand, WarLoad: 0 } &&
            FactionPolicyRules.Resolve(w, 1).Domestic == DomesticPolicy.Expansion, "BA1 strong bold ruler expands", baseline.ToString());
        Assert(Estimate() is { Coverage: 0, Personality: null, Power: null, Stance: StrategicStance.Unknown },
            "BA1 no scout no assessment", "");
        w.UpsertCityIntel(2, 2, 2);
        var partial = Estimate();
        seat.Food = seat.Gold = seat.InfantryTroops = 0;
        lord.ActionPersonality = OfficerActionPersonality.Reckless;
        Assert(partial is { Coverage: 50, Personality: null, Diplomacy: null, WarLoad: null } && Estimate() == partial,
            "BA1 unseen ruler and city cannot alter estimate", "");
        port.Food = 0;
        Assert(Own().Stance == StrategicStance.Recover && FactionPolicyRules.Resolve(w, 1) is
            { Domestic: DomesticPolicy.Recovery, Foreign: ForeignPolicy.Peaceful }, "BA1 hunger overrides recklessness", "");
        seat.Food = port.Food = 5000;
        seat.Gold = 3000;
        seat.InfantryTroops = 4200;
        lord.ActionPersonality = OfficerActionPersonality.Bold;
        enemy.Gold = enemy.InfantryTroops = 0;
        w.ViewAllInformationEnabled = true;
        Assert(Own() == baseline && Estimate().Coverage == 50, "BA1 debug display never upgrades AI intelligence", "");
        w.UpsertCityIntel(2, 1, 2);
        var scouted = Estimate();
        for (int i = 1; i <= 2; i++)
            w.ActiveBattleCampaigns.Add(new() { Id = i, Stage = CampaignStage.CityBattle,
                AttackerFactionId = 2, DefenderFactionId = 1, TargetCityId = i });
        Assert(Own().Stance == StrategicStance.Hold && Own().Power < baseline.Power && scouted == Estimate() &&
            scouted.Personality == lord.ActionPersonality, "BA1 multi-front pressure private despite scouting", "");
        w.ActiveBattleCampaigns.Clear();
        var treaty = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 2);
        treaty.Status = DiplomacyStatusType.Alliance;
        treaty.RemainingMonths = 3;
        Assert(Own().Diplomacy > baseline.Diplomacy, "BA1 alliance improves security", "");
        f.RulerOfficerId = 12;
        w.GetOfficer(12)!.ActionPersonality = OfficerActionPersonality.Conservative;
        Assert(Own().Stance == StrategicStance.Hold, "BA1 succession recalculates without cached strategy", "");
        f.DomesticPolicy = DomesticPolicy.Expansion;
        f.ForeignPolicy = ForeignPolicy.Assertive;
        Assert(FactionPolicyRules.Resolve(w, 1) is { Domestic: DomesticPolicy.Expansion, Foreign: ForeignPolicy.Assertive,
            StrategicCaution: 0 }, "BA1 explicit orders override AI", "");
    }
}
