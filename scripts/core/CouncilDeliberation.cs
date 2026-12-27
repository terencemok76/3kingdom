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
    private static int Trust(WorldState w, OfficerData o, int target)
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

    internal static CouncilOpinion[] Poll(WorldState w, AnnualCouncil.Session session, CityData city,
        DomesticPolicy domestic, ForeignPolicy foreign, int sponsor)
    {
        var current = FactionPolicyRules.Resolve(w, session.FactionId);
        var effective = FactionPolicyRules.Resolve(w, session.FactionId, domestic, foreign).Foreign;
        return session.Proposals.Select(p =>
        {
            var o = w.GetOfficer(p.OfficerId)!;
            int trust = Trust(w, o, session.RulerId);
            var draft = Evaluate(o, city, domestic, p.RoleFocus, current, trust);
            int policy = Math.Clamp(8 + draft.Total - p.Reasons.Total, -20, 16);
            int place = p.CityId == city.Id ? 3 : p.Role == OfficerAppointmentRules.Governor ? -6 : -2;
            int diplomacy = p.Foreign == effective ? 4 :
                p.Foreign == ForeignPolicy.Neutral || effective == ForeignPolicy.Neutral ? -1 : -6;
            int ruler = trust / 2;
            int author = sponsor == session.RulerId ? 0 : Trust(w, o, sponsor);
            var opinion = new CouncilOpinion(o.Id, CouncilPosition.Undecided, policy, place, diplomacy, ruler, author,
                p.CityId, p.Domestic, p.Foreign);
            return opinion with { Position = o.Id == sponsor ? CouncilPosition.Proposer :
                opinion.Total >= Threshold ? CouncilPosition.Support :
                opinion.Total <= -Threshold ? CouncilPosition.Oppose : CouncilPosition.Undecided };
        }).ToArray();
    }
}
