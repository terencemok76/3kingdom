using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestStrategicMemory(Func<WorldState> scenario, Func<WorldState, int> attack)
    {
        static WorldState.BattleReportData Loss(int month, int target, int lost = 300) => new()
        {
            Year = 200, Month = month, SourceCityId = target == 2 ? 1 : 4, TargetCityId = target,
            AttackerFactionId = 1, DefenderFactionId = 2, WinnerFactionId = 2,
            AttackerCommittedTroops = 2000, AttackerLostTroops = lost
        };
        var w = scenario();
        w.InteractiveBattlesEnabled = false;
        w.GetFaction(2)!.IsPlayer = false;
        w.GetCity(2)!.InfantryTroops = 30000;
        var game = CreateServices(w);
        var sent = game.Resolver.Execute(new CommandRequest
        {
            Type = CommandType.Attack, ActorFactionId = 1, SourceCityId = 1, TargetCityId = 2,
            TroopsToSend = 1200, OfficerIds = [11], GoldToSend = 50, FoodToSend = 200
        });
        game.Turn.ResolvePendingCommands(game.Resolver);
        game.Turn.AdvanceMonth();
        Assert(sent.Success && w.RecentAutoDefeats is [{ Actor: 1, Source: 1, Target: 2, Defender: 2 }] &&
            AiFronts.RestMonths(w, w.GetCity(1)!) > 0 && AiFronts.RestMonths(w, w.GetCity(4)!) == 0 &&
            w.BattleReports.Count == 0, "BA7 auto defeat rests source without duplicate campaign report", sent.MessageEn);
        w.BattleReports.Add(Loss(12, 2));
        AiNationalPlanning.Review(w, w.GetFaction(1)!);
        Assert(w.GetFaction(1)!.AvoidedTargets.Any(x => x.CityId == 2),
            "BA7 combined campaign and automatic losses redirect strategy", "");
        for (int i = 0; i < 8; i++) game.Turn.AdvanceMonth();
        Assert(w.RecentAutoDefeats.Count == 0, "BA7 automatic memory expires after observation window", "");
        w = scenario();
        w.CityIntelRecords.Clear();
        // Leave the officer available for reconnaissance instead of a friendly convoy.
        w.GetCity(1)!.ConnectedCityIds.RemoveAll(id => id != 2);
        w.RecentAutoDefeats.Add(new(QuestRules.Date(w) - 3, 1, 1, 2, 2, false));
        Assert(attack(w) == 0 && w.PendingCommands.Any(c => c.Type == CommandType.Spy && c.TargetCityId == 2 &&
            c.SpyActionType == SpyActionType.Reconnaissance), "BA7 scout before blind retry", string.Join(",", w.PendingCommands.Select(c => c.Type)));
        foreach (int age in new[] { 5, 6 })
        {
            w = scenario();
            w.CityIntelRecords.Clear();
            w.GetFaction(1)!.NationalPlan = null;
            w.GetCity(1)!.ConnectedCityIds.RemoveAll(id => id != 2);
            w.GetCity(1)!.InfantryTroops = 6000;
            w.RecentAutoDefeats.Add(new(QuestRules.Date(w) - age, 1, 1, 2, 2, false));
            int target = attack(w);
            Assert(target == (age == 5 ? 0 : 2), "BA11 blind retry window survives missing national plan",
                $"age={age}, target={target}");
        }
        w = scenario();
        w.RecentAutoDefeats.Add(new(QuestRules.Date(w) - 3, 1, 1, 2, 2, false));
        Assert(attack(w) == 2, "BA7 known weak target still permits counterattack", "");
        w = scenario();
        var f = w.GetFaction(1)!;
        AiNationalPlan Review()
        {
            AiNationalPlanning.Review(w, f);
            return f.NationalPlan!;
        }
        w.BattleReports.AddRange([Loss(8, 2), Loss(11, 2)]);
        f.Preparation = new() { SourceCityId = 1, TargetCityId = 2 };
        var plan = Review();
        Assert(plan is { TargetId: 5, Reason: AiReview.Setback } && f.Preparation == null &&
            AiFronts.RestMonths(w, w.GetCity(1)!) == 0 && attack(w) == 0,
            "BA6 reroute after repeated setbacks beyond local rest", $"goal={plan.TargetId}, reason={plan.Reason}");
        int until = QuestRules.Date(w) + 2;
        Review();
        Assert(f.AvoidedTargets.Count == 1 && f.AvoidedTargets[0].Until == until,
            "BA6 review does not refresh memory", "");
        w.Month = 3;
        Review();
        Assert(f.AvoidedTargets.Count == 0, "BA6 temporary exclusion expires", "");

        w = scenario();
        f = w.GetFaction(1)!;
        w.BattleReports.AddRange([Loss(9, 2, 1000), Loss(12, 5, 1300)]);
        plan = Review();
        Assert(plan.Domestic == DomesticPolicy.Defense && plan.Foreign == ForeignPolicy.Peaceful &&
            plan.RegroupUntil == until && attack(w) == 0 && f.AvoidedTargets.Count == 0,
            "BA6 heavy losses on different fronts pause fresh attacks", $"{plan.Domestic}/{plan.Foreign}");
        w.Month = 3;
        Assert(Review() is { RegroupUntil: 0, Objective: AiObjective.Capture }, "BA6 resume after regroup", "");

        w = scenario();
        f = w.GetFaction(1)!;
        w.BattleReports.AddRange([Loss(6, 2, 1000), Loss(12, 2, 1200), Loss(12, 2, 1500)]);
        w.BattleReports.Last().IncompleteSettlement = true;
        Assert(Review().RegroupUntil == 0 && f.AvoidedTargets.Count == 0, "BA6 ignore incomplete and stale losses", "");
        w.GetCity(4)!.ConnectedCityIds.Remove(5);
        f.NationalPlan = f.NationalPlan! with { Deadline = QuestRules.Date(w) - 1 };
        plan = Review();
        Assert(plan.WaitingForRoute && plan.Objective != AiObjective.Capture && f.AvoidedTargets.Count == 1,
            "BA6 missed capture deadline redirects to development", plan.Objective.ToString());
        w.Month = 4;
        Assert(Review().TargetId == 2, "BA6 reconsider only route after deadline pause", "");
        f.AvoidedTargets.Add(new(2, 2, QuestRules.Date(w) + 3));
        w.GetCity(2)!.OwnerFactionId = 0;
        Review();
        Assert(f.AvoidedTargets.Count == 0, "BA6 changed defender clears pause", "");
        foreach (int breaker in new[] { 1, 2 })
        {
            w = scenario();
            int victim = 3 - breaker;
            // Isolate diplomatic memory from BA5's separate veto on pausing an annual offensive.
            w.GetFaction(victim)!.NationalPlan = null;
            var r = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 2);
            r.Status = DiplomacyStatusType.Alliance;
            r.RemainingMonths = 3;
            CommandDiplomacyRules.TryBreakDiplomacyBlockForAttack(w, breaker, victim);
            w.GetFaction(breaker)!.DiplomaticCredit = 90;
            Assert(BalanceOfPower.RemembersBreach(w, victim, breaker), "BA6 victim identifies breaker", $"breaker={breaker}");
            Assert(!BalanceOfPower.PactAvailable(w, victim, breaker, true) &&
                BalanceOfPower.PactAvailable(w, victim, breaker, false) &&
                !BalanceOfPower.RemembersBreach(w, breaker, victim),
                "BA6 bilateral breach memory allows truce", $"breaker={breaker}");
            w.Year++;
            Assert(!BalanceOfPower.RemembersBreach(w, victim, breaker), "BA6 breach memory expires", $"breaker={breaker}");
        }
    }
}
