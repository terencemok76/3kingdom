using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestGovernance()
    {
        var plan = new AnnualPlan(190, 1, 1, 1, DomesticPolicy.Recovery, ForeignPolicy.Neutral, 50, 60, [1], 0);
        var f = new FactionData { Id = 1, IsPlayer = true, LastAnnualPlan = plan, DomesticPolicy = plan.Domestic };
        var c = new CityData { Id = 1, OwnerFactionId = 1, Farm = 55, OfficerIds = [2],
            PrefectAuthorizationType = PrefectAuthorizationType.Full };
        var o = new OfficerData { Id = 2, CityId = 1 };
        OfficerAppointmentRules.AddAppointment(o, OfficerAppointmentRules.Governor);
        var w = new WorldState { Year = 190, Month = 1, Cities = [c], Factions = [f], Officers = [o] };
        var goal = Governance.Goal(w, f)!;
        Assert(Governance.Percent(goal) == 50 && goal.ShortFood && goal.ShortGold, "Governance baseline and shortages", "");
        Assert(Governance.Percent(goal with { Value = 49 }) == 0 && Governance.Percent(goal with { Value = 65 }) == 100 &&
            Governance.Percent(goal with { Plan = plan with { Target = 50 } }) == 100 &&
            Governance.Percent(goal with { Plan = plan with { Target = 50 }, Value = 49 }) == 0,
            "Governance bounded and maintenance goals", "");
        c.OwnerFactionId = 2;
        Assert(Governance.Goal(w, f) is { Lost: true, Value: 0 }, "Governance hides lost city metrics", "");
        c.OwnerFactionId = 1;
        var row = Governance.Local(w, c)!;
        Governance.Produced(row, 1);
        Governance.Produced(row, 1);
        Governance.Observe(w, c, default);
        Assert(row.Months.Count == 1 && row.Productive.Count == 1 && Governance.Assess(row) == Governance.Rating.Pending,
            "Governance does not double count months", "");
        w.Month = 2;
        Governance.Observe(w, c, ("缺石", "Stone"));
        Governance.Observe(w, c, ("缺石", "Stone"));
        w.Month = 3;
        Governance.Observe(w, c, default);
        Assert(row.Blocked.Count == 1 && row.LastBlockEn == "Stone" && Governance.Assess(row) == Governance.Rating.Review,
            "Governance records causes and review threshold", "");
        Governance.Produced(row, 3);
        Assert(Governance.Assess(row) == Governance.Rating.Steady, "Governance steady threshold", "");
        w.Month = 4;
        Governance.Produced(Governance.Local(w, c)!, 4);
        Assert(Governance.Assess(row) == Governance.Rating.Excellent, "Governance excellent threshold", "");
        w.Month = 12;
        var successor = Governance.Record(w, 1, 1, 3)!;
        Assert(successor != row && successor.Months.SequenceEqual([12]) && row.Months.Count == 4,
            "Governance separates governors in the same city", "");
        Governance.CloseYear(w, f);
        c.Farm = 90;
        Governance.CloseYear(w, f);
        w.Year++;
        w.Month = 1;
        Governance.Local(w, c);
        Assert(f.LastYearReview is { Year: 190, ClosingGoal.Value: 55, Records.Count: 2 } &&
            f.Governance is { Year: 191, Records.Count: 1 } && Governance.Goal(w, f) == null,
            "Governance freezes December and separates next year", "");
    }
}
