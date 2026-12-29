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
        RunStrategicDiplomacyTests(Setup);
    }

    private static void RunStrategicDiplomacyTests(Func<WorldState> setup)
    {
        var w = setup();
        w.GetCity(9)!.OwnerFactionId = 0;
        w.GetCity(11)!.Capture(2, 201, 1);
        var b = new BalanceOfPower(w);
        Assert(b.Size(1) == b.Size(2) && b.Threatens(2, 1), "BA5 fast expansion at parity", "two gains");
        w.GetFaction(2)!.IsPlayer = true;
        w.GetCity(2)!.InfantryTroops = 50000;
        Assert(new BalanceOfPower(w).SeekPact(1) == (2, 3), "BA5 public threat independent of player and garrison", "2/3");
        w.GetFaction(3)!.DiplomaticCredit = 30;
        Assert(b.SeekPact(1) == (2, 4), "BA5 prefer reliable ally", "4");
        w.GetFaction(4)!.DiplomaticCredit = 10;
        w.GetFaction(3)!.DiplomaticCredit = 10;
        Assert(b.SeekPact(1) == (2, 0), "BA5 avoid repeat breakers", "truce");
        var r = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 2);
        r.NextPactFromAToB = QuestRules.Date(w) + 3;
        Assert(b.SeekPact(1) == default && BalanceOfPower.PactAvailable(w, 2, 1, false),
            "BA5 directional refusal cooldown", "reverse free");
        w.Month += 3;
        Assert(BalanceOfPower.PactAvailable(w, 1, 2, false), "BA5 retry after three months", "ready");

        w = setup();
        AiNationalPlanning.Review(w, w.GetFaction(1)!);
        var f = w.GetFaction(1)!;
        f.NationalPlan = f.NationalPlan! with { Objective = AiObjective.Capture, CityId = 1, TargetId = 3, TargetOwner = 3, Emergency = false };
        Assert(new BalanceOfPower(w).SeekPact(1) == (2, 4) && !BalanceOfPower.PactAvailable(w, 1, 3, false),
            "BA5 preserve offensive objective", "skip 3");
        w.PendingCommands.Add(new() { Type = CommandType.Attack, ActorFactionId = 1, TargetCityId = 5 });
        Assert(!BalanceOfPower.PactAvailable(w, 1, 4, true), "BA5 avoid opposing orders", "attack pending");
        w.PendingCommands.Clear();
        var battle = new ActiveBattleCampaignData { Id = 1, Stage = CampaignStage.CityBattle, AttackerFactionId = 2, DefenderFactionId = 1 };
        battle.Teams.Add(new() { FactionId = 2, Side = CampaignBattleSide.Attacker, ActiveTroops = 2000 });
        w.ActiveBattleCampaigns.Add(battle);
        w.GetFaction(4)!.DiplomaticCredit = 10;
        Assert(new BalanceOfPower(w).SeekPact(1) == (3, 0), "BA5 secure secondary front under pressure", "truce 3");

        w = setup();
        r = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 3);
        r.Status = DiplomacyStatusType.Alliance;
        r.RemainingMonths = 1;
        var game = CreateServices(w);
        game.Turn.AdvanceMonth();
        game.Turn.AdvanceMonth();
        Assert(w.GetFaction(1)!.DiplomaticCredit == 53 && w.GetFaction(3)!.DiplomaticCredit == 53,
            "BA5 reward both once at expiry", "53");
        r.Status = DiplomacyStatusType.Truce;
        r.RemainingMonths = 3;
        Assert(CommandDiplomacyRules.TryBreakDiplomacyBlockForAttack(w, 1, 3) &&
            !CommandDiplomacyRules.TryBreakDiplomacyBlockForAttack(w, 1, 3) &&
            w.GetFaction(1)!.DiplomaticCredit == 33 && w.GetFaction(3)!.DiplomaticCredit == 53 &&
            BalanceOfPower.CreditBonus(w, 1) == -4, "BA5 only breaker penalized once", "33 vs 53");
    }
}
