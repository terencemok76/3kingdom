using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunBalanceOfPowerTests()
    {
        static WorldState Setup()
        {
            var w = TestHelpers.World(201, 2);
            w.Cities.Add(TestHelpers.City(1, "Base", 1, 3000, 3000, 4000, [101, 102], [2, 3, 4]));
            w.Cities.Add(TestHelpers.City(2, "Front", 2, 1000, 3000, 1000, [201], [1, 3, 5]));
            w.Cities.Add(TestHelpers.City(3, "Near", 3, 1000, 3000, 1000, [301], [1, 2]));
            w.Cities.Add(TestHelpers.City(4, "Other", 2, 1000, 3000, 1000, [202], [1]));
            w.Cities.Add(TestHelpers.City(5, "Far", 4, 1000, 3000, 1000, [401], [2]));
            for (int id = 6; id <= 11; id++)
                w.Cities.Add(TestHelpers.City(id, "Interior", id <= 8 ? 1 : 2, 500, 900, 1100, [], []));
            w.GetCity(9)!.Capture(2, 200, 9);
            w.GetCity(10)!.Capture(2, 201, 1);
            foreach (var city in w.Cities)
                foreach (var id in city.OfficerIds) w.Officers.Add(TestHelpers.Officer(id, $"Officer{id}", city.Id));
            for (int id = 1; id <= 4; id++)
                w.Factions.Add(TestHelpers.Faction(id, $"Faction{id}", false, id * 100 + 1,
                    w.Cities.Where(c => c.OwnerFactionId == id).SelectMany(c => c.OfficerIds)));
            CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 4).RelationScore = 80;
            return w;
        }

        var w = Setup();
        var balance = new BalanceOfPower(w);
        Assert(balance.Threatens(2, 1) && balance.Gains(2) == 2, "Rapid growth across year boundary", "5 vs 4 cities");
        w.GetFaction(3)!.IsPlayer = true;
        Assert(balance.AllianceIncentive(1, 3) == (2, 15) && balance.AllianceIncentive(3, 1) == (2, 15),
            "Symmetric player and AI shared threat bonus", "15 points");
        CreateServices(w).Ai.RunSingleCityDecision(1, 1);
        Assert(w.PendingCommands.Any(c => c.Type == CommandType.Diplomacy && c.TargetFactionId == 3 &&
            c.DiplomacyActionType == DiplomacyActionType.Alliance && c.DurationMonths == 6),
            "Four-city AI chooses adjacent ally over distant friend", "six months");
        w = Setup();
        w.Month++;
        balance = new BalanceOfPower(w);
        Assert(!balance.Threatens(2, 1) && balance.Gains(2) == 1 && balance.AllianceIncentive(1, 3).Bonus == 0,
            "Six-month window expires", "September to March");
        Assert(balance.AllianceIncentive(3, 4) == (2, 10), "Persistent size threat", "10 points");
        w = Setup();
        var relation = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 3);
        relation.TrustFromBToA = 44;
        Assert(new BalanceOfPower(w).AllianceIncentive(1, 3).Bonus == 0, "Require trust in both directions", "44");
        relation.TrustFromBToA = 50;
        relation.Status = DiplomacyStatusType.Alliance;
        relation.RemainingMonths = 3;
        balance = new BalanceOfPower(w);
        Assert(balance.HasPartner(1, 2) && balance.TargetScore(1, w.GetCity(2)!) > balance.TargetScore(1, w.GetCity(4)!),
            "Concentrate on border reachable by both allies", "shared front");
        Assert(balance.ExtraReserve(2, w.GetCity(2)!, w.GetCity(1)!) == 500,
            "Overextended faction leaves more troops", "two rivals");
        var pact = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 2, 3);
        pact.Status = DiplomacyStatusType.Truce;
        pact.RemainingMonths = 1;
        Assert(!balance.HasPartner(1, 2) && balance.TargetScore(1, w.GetCity(2)!) == 0,
            "Do not rely on an ally with a truce", "neutral ally");
        w = Setup();
        w.GetCity(9)!.OwnerFactionId = 1;
        Assert(new BalanceOfPower(w).Gains(2) == 1, "Exclude conquests already lost", "ownership changed");
    }
}
