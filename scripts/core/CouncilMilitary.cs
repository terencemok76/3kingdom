using System;
using System.Linq;
using ThreeKingdom.Data;
using static ThreeKingdom.Core.OfficerAppointmentRules;

namespace ThreeKingdom.Core;

// Planning only. The campaign system remains the sole owner of deployments.
internal static class CouncilMilitary
{
    internal sealed record Route(CityData Source, CityData Target, bool Scouted);
    internal enum Status { Active, Captured, LostBase, ChangedOwner, Treaty, NoRoad, Invalid }

    internal static bool Attacking(MilitaryPosture posture) =>
        posture is MilitaryPosture.Limited or MilitaryPosture.Offensive;

    internal static Route[] Routes(WorldState w, int faction) =>
        w.Cities.Where(c => c.OwnerFactionId == faction).OrderBy(c => c.Id)
            .SelectMany(c => c.ConnectedCityIds.Distinct().Order().Select(w.GetCity).OfType<CityData>()
                .Where(t => t.OwnerFactionId > 0 && t.OwnerFactionId != faction && w.GetFaction(t.OwnerFactionId) != null &&
                    !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, faction, t.OwnerFactionId))
                .Select(t => new Route(c, t, w.CanFactionViewCity(faction, t.Id)))).ToArray();

    internal static Status Check(WorldState w, int faction, AnnualMilitaryPlan p)
    {
        if (!Enum.IsDefined(p.Posture) || p.Month is < 0 or > 12 || p.AuthorId < 0) return Status.Invalid;
        if (!Attacking(p.Posture))
            return p.EnemyId == 0 && p.SourceId == 0 && p.TargetId == 0 && p.SecondaryId == 0 && p.Month == 0
                ? Status.Active : Status.Invalid;
        if (p.EnemyId <= 0 || p.EnemyId == faction || w.GetFaction(p.EnemyId) == null ||
            p.TargetId <= 0 || p.SecondaryId < 0 || p.TargetId == p.SecondaryId ||
            w.GetCity(p.TargetId) is not { } primary) return Status.Invalid;
        if (primary.OwnerFactionId == faction) return Status.Captured;
        if (w.GetCity(p.SourceId) is not { } source || source.OwnerFactionId != faction) return Status.LostBase;
        if (primary.OwnerFactionId != p.EnemyId ||
            p.SecondaryId != 0 && w.GetCity(p.SecondaryId)?.OwnerFactionId != p.EnemyId) return Status.ChangedOwner;
        if (CommandDiplomacyRules.HasActiveDiplomacyBlock(w, faction, p.EnemyId)) return Status.Treaty;
        if (!source.ConnectedCityIds.Contains(primary.Id) ||
            p.SecondaryId != 0 && !source.ConnectedCityIds.Contains(p.SecondaryId)) return Status.NoRoad;
        return Status.Active;
    }

    internal static AnnualMilitaryPlan Suggest(WorldState w, AnnualCouncil.Proposal p, Route[] routes)
    {
        var officer = w.GetOfficer(p.OfficerId)!;
        bool bold = officer.ActionPersonality is OfficerActionPersonality.Bold or OfficerActionPersonality.Reckless;
        bool cautious = officer.ActionPersonality is OfficerActionPersonality.Cautious or OfficerActionPersonality.Conservative;
        bool general = p.Role is GrandGeneral or VanguardGeneral or RearGeneral;
        bool strategist = p.Role is ChiefStrategist or Strategist;
        var home = w.GetCity(officer.CityId)!;
        if (!general && !strategist && !bold && p.Domestic != DomesticPolicy.Expansion)
            return new(p.Domestic == DomesticPolicy.Defense ? MilitaryPosture.Defend : MilitaryPosture.Rest, AuthorId: officer.Id);
        var choices = routes.Where(r => p.Strategy?.View switch
        {
            CouncilStrategy.Horizon.National => true,
            CouncilStrategy.Horizon.Regional => r.Source.Id == home.Id || home.ConnectedCityIds.Contains(r.Source.Id),
            _ => r.Source.Id == home.Id
        });
        var policy = FactionPolicyRules.Resolve(w, home.OwnerFactionId, p.Domestic, p.Foreign);
        int Priority(Route r)
        {
            var rating = CouncilTargets.Evaluate(w, r.Source.OwnerFactionId, policy, r);
            int score = rating.Score + (r.Source.Id == p.CityId ? 6 : 0);
            if (strategist) score += rating.Access / 2 + (rating.Economy ?? 12) / 3;
            if (general) score += rating.Forces / 3;
            if (cautious) score += rating.Security - (r.Scouted ? 0 : 20);
            if (bold) score += rating.Access / 2 - rating.Security / 3;
            if (rating.Siege.State == CouncilSiege.Readiness.Hold) score -= 25;
            // A valuable fortress can still be far beyond this base's striking power.
            if (rating.Siege.Required > 2L * rating.Siege.Mobile) score -= 40;
            return score;
        }
        var best = choices.OrderByDescending(Priority).ThenBy(r => r.Target.Id).FirstOrDefault();
        if (best == null || best.Source.Troops == 0 || best.Source.Food < 500 ||
            cautious && (!best.Scouted || best.Target.Troops >= best.Source.Troops) ||
            !bold && best.Scouted && best.Target.Troops > best.Source.Troops * 2L)
            return new(MilitaryPosture.Defend, AuthorId: officer.Id);
        bool offensive = bold && best.Scouted && best.Source.Troops > best.Target.Troops && best.Source.Food >= 1800;
        int secondary = offensive ? choices.Where(r => r.Source == best.Source && r.Target.Id != best.Target.Id &&
                r.Target.OwnerFactionId == best.Target.OwnerFactionId).OrderByDescending(Priority)
            .Select(r => r.Target.Id).FirstOrDefault() : 0;
        return new(offensive ? MilitaryPosture.Offensive : MilitaryPosture.Limited, best.Target.OwnerFactionId,
            best.Source.Id, best.Target.Id, secondary, best.Scouted ? Math.Min(12, w.Month + 1) : 0, officer.Id);
    }

    [Flags]
    internal enum Conflict { None = 0, Recovery = 1, Defense = 2, Peace = 4 }

    internal static Conflict Conflicts(FactionPolicy policy, AnnualMilitaryPlan? draft)
    {
        if (draft == null || !Attacking(draft.Posture)) return Conflict.None;
        var issues = policy.Foreign == ForeignPolicy.Peaceful ? Conflict.Peace : Conflict.None;
        if (draft.Posture == MilitaryPosture.Offensive)
            issues |= policy.Domestic switch
            {
                DomesticPolicy.Recovery => Conflict.Recovery,
                DomesticPolicy.Defense => Conflict.Defense,
                _ => Conflict.None
            };
        return issues;
    }

    internal static CouncilOpinion[] Poll(WorldState w, FactionPolicy policy, AnnualMilitaryPlan? draft,
        CouncilOpinion[] votes, AnnualMilitaryPlan[] proposals, int faction)
    {
        if (draft == null || Check(w, faction, draft) != Status.Active) return votes;
        var siege = CouncilSiege.Assess(w, faction, draft, policy);
        var issues = Conflicts(policy, draft);
        var positions = proposals.ToDictionary(p => p.AuthorId, p =>
        {
            var stance = Position(w, faction, p, draft, siege);
            if (issues == Conflict.None || stance is CouncilPosition.Proposer or CouncilPosition.Oppose) return stance;
            bool cautious = w.GetOfficer(p.AuthorId)?.ActionPersonality is
                OfficerActionPersonality.Cautious or OfficerActionPersonality.Conservative;
            return cautious || (issues.HasFlag(Conflict.Peace) && issues != Conflict.Peace)
                ? CouncilPosition.Oppose : CouncilPosition.Undecided;
        });
        return votes.Select(v => v with { MilitaryPosition = positions[v.OfficerId] }).ToArray();
    }

    internal static CouncilPosition Position(WorldState w, int faction, AnnualMilitaryPlan advice, AnnualMilitaryPlan draft,
        CouncilSiege.Estimate? forecast = null)
    {
        if (advice.AuthorId == draft.AuthorId) return CouncilPosition.Proposer;
        if (Attacking(advice.Posture) != Attacking(draft.Posture)) return CouncilPosition.Oppose;
        if (!Attacking(draft.Posture))
            return advice.Posture == draft.Posture ? CouncilPosition.Support : CouncilPosition.Undecided;
        if (advice.EnemyId != draft.EnemyId) return CouncilPosition.Oppose;
        if (forecast?.State == CouncilSiege.Readiness.Hold || forecast?.Odds == CouncilSiege.Outlook.Poor)
            return CouncilPosition.Oppose;
        if (draft.Posture == MilitaryPosture.Offensive && advice.Posture == MilitaryPosture.Limited &&
            !w.CanFactionViewCity(faction, draft.TargetId)) return CouncilPosition.Oppose;
        if (forecast?.State == CouncilSiege.Readiness.Prepare || draft.TargetId != advice.TargetId || draft.SourceId != advice.SourceId ||
            draft.Month != 0 && (advice.Month == 0 || draft.Month < advice.Month) ||
            draft.Posture == MilitaryPosture.Offensive && advice.Posture == MilitaryPosture.Limited)
            return CouncilPosition.Undecided;
        return CouncilPosition.Support;
    }

    internal static bool ValidDraft(WorldState w, AnnualCouncil.Session session, AnnualMilitaryPlan? draft)
    {
        if (draft == null) return true;
        if (Check(w, session.FactionId, draft) != Status.Active) return false;
        if (draft == session.Prior?.Military) return true;
        if (draft.Month != 0 && draft.Month < w.Month) return false;
        return draft.AuthorId == 0 || session.Proposals.FirstOrDefault(p => p.OfficerId == draft.AuthorId) is { } author &&
            Suggest(w, author, Routes(w, session.FactionId)) == draft;
    }

    internal static bool SameOrders(AnnualMilitaryPlan? a, AnnualMilitaryPlan? b) =>
        a == null || b == null ? a == b : a with { AuthorId = 0 } == b with { AuthorId = 0 };

    internal static AnnualMilitaryPlan? MapOrder(WorldState w, int faction, AnnualMilitaryPlan? current,
        int source, int target, bool secondary)
    {
        if (w.GetCity(target) is not { } city) return null;
        bool active = current != null && Attacking(current.Posture) && Check(w, faction, current) == Status.Active;
        if (secondary && (!active || source != current!.SourceId || target == current.TargetId)) return null;
        var posture = active ? current!.Posture : MilitaryPosture.Limited;
        int month = active && current!.Month >= w.Month ? current.Month : 0;
        int other = active && current!.SourceId == source && current.EnemyId == city.OwnerFactionId &&
            current.SecondaryId != target ? current.SecondaryId : 0;
        var next = secondary ? current! with { SecondaryId = target, AuthorId = 0, Month = month } :
            new AnnualMilitaryPlan(posture, city.OwnerFactionId, source, target, other, month);
        if (Check(w, faction, next) != Status.Active) return null;
        return SameOrders(next, current) ? current : next;
    }
}
