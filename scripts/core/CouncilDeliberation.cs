using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class CouncilDeliberation
{
    internal sealed record Merits(int Duty, int Need, int Skill, int Action, int Temperament, int Continuity)
    {
        internal int Total => Duty + Need + Skill + Action + Temperament + Continuity;
    }

    internal static OfficerTemperament Temperament(OfficerData o) =>
        StoryContent.Current.Rules.OfficerDecisions?.Resolve(o).Type ??
        (o.Temperament == OfficerTemperament.Auto ? OfficerTemperament.Balanced : o.Temperament);

    // Bonds are directional. Kinship is reciprocal and is counted once per distinct person.
    internal static int Trust(WorldState w, OfficerData o, int target)
    {
        if (target <= 0 || target == o.Id) return 0;
        int bond = StoryContent.Current.Rules.OfficerDecisions is { } policy ?
            OfficerDecisions.Towards(w, o, target, policy) : 0;
        int kin = OfficerRelationshipRules.GetSuccessionRelationshipPriority(o, w.GetOfficer(target));
        return Math.Clamp(bond + 3 * kin, -20, 20);
    }

    private static int ActionBias(OfficerActionPersonality action, DomesticPolicy d) => (action, d) switch
    {
        (OfficerActionPersonality.Reckless, DomesticPolicy.Expansion) => 16,
        (OfficerActionPersonality.Reckless, DomesticPolicy.Defense) => -6,
        (OfficerActionPersonality.Bold, DomesticPolicy.Expansion) => 12,
        (OfficerActionPersonality.Bold, DomesticPolicy.Defense) => 3,
        (OfficerActionPersonality.Calm, DomesticPolicy.Balanced) => 10,
        (OfficerActionPersonality.Calm, DomesticPolicy.Recovery) => 5,
        (OfficerActionPersonality.Cautious, DomesticPolicy.Defense) => 12,
        (OfficerActionPersonality.Cautious, DomesticPolicy.Expansion) => -8,
        (OfficerActionPersonality.Conservative, DomesticPolicy.Recovery) => 12,
        (OfficerActionPersonality.Conservative, DomesticPolicy.Defense) => 7,
        (OfficerActionPersonality.Conservative, DomesticPolicy.Expansion) => -12,
        (OfficerActionPersonality.Cunning, DomesticPolicy.Prosperity) => 10,
        (OfficerActionPersonality.Cunning, DomesticPolicy.Expansion) => 4,
        _ => 0
    };

    private static Merits Evaluate(OfficerData o, CityData city, DomesticPolicy d, DomesticPolicy duty,
        FactionPolicy current, int trust)
    {
        int ability = d switch
        {
            DomesticPolicy.Expansion => (o.Strength + o.Leadership + o.Ambition) / 3,
            DomesticPolicy.Defense => (o.Intelligence + o.Leadership) / 2,
            DomesticPolicy.Recovery => (o.Politics + o.Charm) / 2,
            DomesticPolicy.Prosperity => (o.Politics + o.Intelligence) / 2,
            _ => o.Charm
        };
        bool hunger = city.Food < current.FoodReserve;
        bool weak = city.Defense < 50 || city.Troops < current.Garrison;
        int need = d switch
        {
            DomesticPolicy.Recovery when hunger => 18,
            DomesticPolicy.Prosperity when city.Gold < current.GoldReserve => 12,
            DomesticPolicy.Defense when weak => 14,
            DomesticPolicy.Expansion when hunger || weak => -14,
            DomesticPolicy.Balanced when city.Loyalty < 60 => 10,
            _ => 0
        };
        int disposition = Temperament(o) switch
        {
            OfficerTemperament.Pragmatic => need > 0 ? 6 : d == DomesticPolicy.Prosperity ? 4 : 0,
            OfficerTemperament.Grateful when d == current.Domestic => 4,
            OfficerTemperament.Vindictive when d == DomesticPolicy.Expansion => 4,
            _ => 0
        };
        return new(d == duty ? 10 : 0, need, (ability - 50) / 4, ActionBias(o.ActionPersonality, d),
            disposition, d == current.Domestic ? trust / 2 : 0);
    }

    internal static AnnualCouncil.Proposal Propose(WorldState w, FactionData f, OfficerData o, string role,
        CityData city, DomesticPolicy duty, FactionPolicy current)
    {
        int trust = Trust(w, o, f.RulerOfficerId);
        var best = Enum.GetValues<DomesticPolicy>().Where(d => d != DomesticPolicy.Auto)
            .Select(d => (Focus: d, Reasons: Evaluate(o, city, d, duty, current, trust)))
            .OrderByDescending(x => x.Reasons.Total).ThenByDescending(x => x.Focus == duty).First();
        var foreign = o.ActionPersonality switch
        {
            OfficerActionPersonality.Reckless => ForeignPolicy.Assertive,
            OfficerActionPersonality.Cautious or OfficerActionPersonality.Conservative => ForeignPolicy.Peaceful,
            OfficerActionPersonality.Cunning => ForeignPolicy.Neutral,
            _ when best.Focus == DomesticPolicy.Expansion => ForeignPolicy.Assertive,
            _ when best.Focus is DomesticPolicy.Recovery or DomesticPolicy.Defense => ForeignPolicy.Peaceful,
            _ => ForeignPolicy.Neutral
        };
        return new(o.Id, role, city.Id, best.Focus, foreign, duty, best.Reasons);
    }

    internal const int Threshold = 6;

    internal enum Constraint { Time, Staff, Funds, Stone, Provisions, Loyalty, Population, Relief }
    internal sealed record Forecast(int Current, int Target, int Reach, int Months, Constraint Limit, int CityId)
    {
        internal int Difficulty => Target <= Current ? 0 : Target <= Reach
            ? (Target - Current) * 5L <= (Reach - Current) * 4L ? 1 : 2
            : (Target - Current) * 2L <= (Reach - Current) * 3L ? 3 : 4;

        internal int Adjustment(OfficerData o)
        {
            int caution = o.ActionPersonality switch
            {
                OfficerActionPersonality.Conservative or OfficerActionPersonality.Cautious => 3,
                OfficerActionPersonality.Bold or OfficerActionPersonality.Reckless => -3,
                _ => 0
            };
            return Difficulty switch
            {
                0 => 0, 1 => 2, 2 => -2 - caution, 3 => -10 - caution,
                _ => -22 - caution
            };
        }
    }

    // One planning action per city per remaining month. No future harvests, taxes or transfers.
    internal static Forecast Assess(WorldState w, FactionData f, CityData? city, DomesticPolicy d,
        ForeignPolicy foreign, int target)
    {
        var cities = city == null ? w.Cities.Where(c => c.OwnerFactionId == f.Id).ToArray() : new[] { city };
        int months = Math.Clamp(13 - w.Month, 1, 12);
        var policy = FactionPolicyRules.Resolve(w, f.Id, d, foreign);
        long projected = 0;
        int largest = -1, bottleneck = 0;
        var limit = Constraint.Time;
        foreach (var c in cities)
        {
            int start = AnnualCouncil.Value(c, d);
            var budget = CityBudget.Calculate(w, c, policy);
            int cash = budget.DiscretionaryGold;
            int grain = budget.RecruitmentFood;
            var staff = c.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()
                .Where(o => o.CityId == c.Id && AnnualCouncil.Available(w, f, o)).ToArray();
            int capacity = 0;
            var reason = Constraint.Time;
            void Cap(int available, Constraint cause)
            {
                if (available >= capacity) return;
                capacity = Math.Max(0, available);
                reason = cause;
            }
            if (staff.Length == 0) reason = Constraint.Staff;
            else if (d == DomesticPolicy.Expansion)
            {
                capacity = months * 300;
                Cap(RecruitRules.GetMaxRecruitableCount(c, TroopType.Infantry), Constraint.Population);
                Cap((c.Loyalty - StabilityForecast.LoyaltyGoal) * 100, Constraint.Loyalty);
                Cap(RecruitRules.AffordableInfantry(cash, grain), Constraint.Provisions);
            }
            else if (d == DomesticPolicy.Balanced)
            {
                capacity = Math.Min(100 - start, months * 10);
                int units = cash / CommandResolver.CivilReliefGoldPerTenLoyalty +
                    grain / CommandResolver.CivilReliefFoodPerTenLoyalty;
                Cap(Math.Min(months, units) * 10, Constraint.Relief);
            }
            else
            {
                var job = d == DomesticPolicy.Recovery ? InternalAffairsJobType.Farm :
                    d == DomesticPolicy.Defense ? InternalAffairsJobType.Defend : InternalAffairsJobType.Commercial;
                int cost = InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(job, 1);
                int gain = staff.Max(o => CommandResolver.MonthlyDomesticGains(w, o, job, cost).Primary);
                capacity = Math.Min(100 - start, months * gain);
                Cap(Math.Min(months, cash / cost) * gain, Constraint.Funds);
                if (d == DomesticPolicy.Defense) Cap(c.Stone / ConstructionRules.GetDefenseStoneCost(1), Constraint.Stone);
            }
            projected += (long)start + capacity;
            int pressure = d == DomesticPolicy.Expansion ? months * 300 - capacity : target - start - capacity;
            if (pressure > largest || bottleneck == 0)
            {
                largest = pressure;
                limit = reason;
                bottleneck = c.Id;
            }
        }
        if (d != DomesticPolicy.Expansion) projected /= Math.Max(1, cities.Length);
        return new(AnnualCouncil.NationalValue(cities, d), target, (int)Math.Min(int.MaxValue, projected),
            months, limit, bottleneck);
    }

    internal static CouncilOpinion[] Poll(WorldState w, AnnualCouncil.Session session, CityData? city,
        DomesticPolicy domestic, ForeignPolicy foreign, int sponsor, Forecast? forecast = null)
    {
        var current = FactionPolicyRules.Resolve(w, session.FactionId);
        var effective = FactionPolicyRules.Resolve(w, session.FactionId, domestic, foreign).Foreign;
        return session.Proposals.Select(p =>
        {
            var o = w.GetOfficer(p.OfficerId)!;
            int trust = Trust(w, o, session.RulerId);
            var draft = Evaluate(o, city ?? w.GetCity(p.CityId)!, domestic, p.RoleFocus, current, trust);
            int policy = Math.Clamp(8 + draft.Total - p.Reasons.Total, -20, 16);
            int place = p.Scope == (city?.Id ?? AnnualCouncil.Nationwide) ? 3 :
                city == null ? 0 : p.Role == OfficerAppointmentRules.Governor ? -6 : -2;
            int diplomacy = p.Foreign == effective ? 4 :
                p.Foreign == ForeignPolicy.Neutral || effective == ForeignPolicy.Neutral ? -1 : -6;
            int ruler = trust / 2;
            int author = sponsor == session.RulerId ? 0 : Trust(w, o, sponsor);
            var opinion = new CouncilOpinion(o.Id, CouncilPosition.Undecided, policy, place, diplomacy, ruler, author,
                p.Scope, p.Domestic, p.Foreign) { Feasibility = forecast?.Adjustment(o) ?? 0 };
            return opinion with { Position = o.Id == sponsor ? CouncilPosition.Proposer :
                opinion.Total >= Threshold ? CouncilPosition.Support :
                opinion.Total <= -Threshold ? CouncilPosition.Oppose : CouncilPosition.Undecided };
        }).ToArray();
    }
}
