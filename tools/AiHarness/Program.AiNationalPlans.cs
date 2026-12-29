using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestAiNationalPlans()
    {
        var w = TestHelpers.World(190, 12);
        var home = TestHelpers.City(1, "Base", 1, 3000, 5000, 4800, [11, 12], [2, 3]);
        var west = TestHelpers.City(2, "West", 2, 3000, 5000, 600, [21], [1]);
        var east = TestHelpers.City(3, "East", 2, 3000, 5000, 700, [22], [1]);
        w.Cities.AddRange([home, west, east]);
        var lord = TestHelpers.Officer(11, "Lord", 1);
        lord.Ambition = 90;
        var f = TestHelpers.Faction(1, "AI", false, 11, [11, 12]);
        var player = TestHelpers.Faction(2, "Player", true, 21, [21, 22]);
        w.Factions.AddRange([f, player]);
        w.Officers.AddRange([lord, TestHelpers.Officer(12, "Successor", 1),
            TestHelpers.Officer(21, "West", 2), TestHelpers.Officer(22, "East", 3)]);
        AiNationalPlan Review()
        {
            AiNationalPlanning.Review(w, f);
            return f.NationalPlan!;
        }
        AiNationalPlanning.Review(w, player);
        var first = Review();
        Assert(player.NationalPlan == null && first is { Objective: AiObjective.Capture, TargetId: 2 } &&
            first.Deadline - first.Start == 23, "BA2 AI only 24-month objective", first.ToString());
        f.NationalPlan = null;
        west.InfantryTroops = 50000;
        w.ViewAllInformationEnabled = true;
        Assert(Review().TargetId == 2, "BA2 hidden troops never change selection", "");
        w.UpsertCityIntel(1, 2, 6);
        w.UpsertCityIntel(1, 3, 6);
        f.NationalPlan = null;
        Assert(Review().TargetId == 3, "BA2 scouting changes new objective", "");
        west.InfantryTroops = 600;
        w.Year++; w.Month = 1;
        var renewed = Review();
        Assert(renewed is { Reason: AiReview.NewYear, TargetId: 3 } && renewed.Start == first.Start &&
            renewed.Deadline == first.Deadline, "BA2 January retains an unfinished objective", "");
        lord.Ambition = 50;
        w.Month++;
        Assert(Review().TargetId == 3 && FactionPolicyRules.Resolve(w, 1).Domestic == DomesticPolicy.Expansion &&
            FactionPolicyRules.Evaluate(w, 1).Domestic != DomesticPolicy.Expansion,
            "BA2 ordinary changes do not flip policy monthly", "");
        var services = CreateServices(w);
        services.Ai.RunSingleCityDecision(1, 1);
        Assert(w.PendingCommands.Any(p => p.Type == CommandType.Attack && p.TargetCityId == 3),
            "BA2 actual orders prefer retained objective", "");
        w.PendingCommands.Clear();
        var pact = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 2);
        pact.Status = DiplomacyStatusType.Truce;
        pact.RemainingMonths = 2;
        Assert(Review() is { Reason: AiReview.TargetChanged, TargetId: 0 }, "BA2 truce ends attack plan", "");
        pact.RemainingMonths = 0;
        w.Month++;
        home.Food = 0;
        f.Preparation = new() { SourceCityId = 1, TargetCityId = 2 };
        var crisis = Review();
        Assert(crisis is { Emergency: true, Domestic: DomesticPolicy.Recovery, Objective: AiObjective.Agriculture } &&
            f.Preparation == null && AiNationalPlanning.Priority(w, home) == InternalAffairsJobType.Farm,
            "BA2 famine replaces preparation with agricultural priority", "");
        home.Food = 5000;
        w.Month++;
        Assert(Review().StableMonths == 1 && Review().StableMonths == 1, "BA2 replay cannot shorten recovery", "");
        w.Month++;
        Assert(Review() is { Reason: AiReview.Recovered, Emergency: false }, "BA2 two stable months restore planning", "");
        f.RulerOfficerId = 12;
        w.GetOfficer(12)!.Ambition = 20;
        var fort = Review();
        Assert(fort is { Reason: AiReview.Succession, Objective: AiObjective.Fortify } &&
            fort.Milestone > home.Defense && fort.Milestone < fort.Goal, "BA2 successor sets prorated goal", "");
        home.Defense = fort.Goal;
        w.Month++;
        Assert(Review().Reason == AiReview.Completed, "BA2 completed objective replaced", "");
        east.OwnerFactionId = 1;
        Assert(Review().Reason == AiReview.Territory, "BA2 territory change redraws plan", "");
        east.OwnerFactionId = 2;
        var plan = Review();
        for (int i = 1; i <= 24; i++)
        {
            if (++w.Month > 12) { w.Year++; w.Month = 1; }
            var next = Review();
            if (i < 24 && next.Start != plan.Start) throw new InvalidOperationException("BA2 lost strategic horizon");
        }
        Assert(f.NationalPlan!.Reason == AiReview.Deadline && f.NationalPlan.Start == plan.Start + 24,
            "BA2 stalled goal expires after 24 monthly reviews", "");
        f.DomesticPolicy = DomesticPolicy.Prosperity;
        AiNationalPlanning.Review(w, f);
        Assert(f.NationalPlan == null && FactionPolicyRules.Resolve(w, 1).Domestic == DomesticPolicy.Prosperity,
            "BA2 explicit policy remains authoritative", "");

        // Exercise the same appointment -> city -> resolution sequence as the monthly AI turn.
        var sim = TestHelpers.World(190, 7);
        var town = TestHelpers.City(1, "Capital", 1, 5000, 5000, 3000, [11, 12, 13], []);
        town.Commercial = 20;
        sim.Cities.Add(town);
        var side = TestHelpers.Faction(1, "AI", false, 11, town.OfficerIds);
        sim.Factions.Add(side);
        foreach (int id in side.OfficerIds)
        {
            var member = TestHelpers.Officer(id, $"Officer{id}", 1);
            member.Politics = 85;
            sim.Officers.Add(member);
        }
        var game = CreateServices(sim);
        int continued = 0, renewals = 0, last = -1;
        for (int i = 0; i < 36; i++)
        {
            game.Ai.RunFactionAppointmentDecisions(1);
            var active = AiNationalPlanning.Current(sim, side);
            if (active == null || active.Reviewed != QuestRules.Date(sim) || active.Start > active.Reviewed ||
                active.Deadline < active.Reviewed || active.Year != sim.Year)
                throw new InvalidOperationException($"BA2 invalid plan in month {i}");
            if (active.Start == last) continued++;
            if (sim.Month == 1) renewals++;
            last = active.Start;
            game.Ai.RunSingleCityDecision(1, 1);
            game.Turn.ResolvePendingCommands(game.Resolver);
            game.Turn.AdvanceMonth();
            game.Turn.ApplyMonthlyEconomy();
        }
        Assert(renewals == 3 && continued > 0 && town.Commercial > 20, "BA2 36 monthly AI turns with settlement",
            $"continued={continued}, January={renewals}, commerce={town.Commercial}");
    }
}
