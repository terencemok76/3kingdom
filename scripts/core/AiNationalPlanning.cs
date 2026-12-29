using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class AiNationalPlanning
{
    private static bool Eligible(WorldState w, FactionData f) =>
        !f.IsPlayer && f.DomesticPolicy == DomesticPolicy.Auto && f.RulerOfficerId > 0 &&
        w.GetOfficer(f.RulerOfficerId)?.IsAliveIn(w.Year) == true && w.GetPendingSuccession(f.Id) == null;

    internal static AiNationalPlan? Current(WorldState w, FactionData f) =>
        f.NationalPlan is { } p && p.Year == w.Year && p.Deadline >= QuestRules.Date(w) && p.RulerId == f.RulerOfficerId &&
        Eligible(w, f) && w.GetCity(p.CityId)?.OwnerFactionId == f.Id && ValidTarget(w, f, p) ? p : null;

    private static bool ValidTarget(WorldState w, FactionData f, AiNationalPlan p) =>
        p.Objective != AiObjective.Capture || f.ForeignPolicy != ForeignPolicy.Peaceful &&
        w.GetCity(p.CityId)?.ConnectedCityIds.Contains(p.TargetId) == true &&
        w.GetCity(p.TargetId)?.OwnerFactionId == p.TargetOwner &&
        !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, f.Id, p.TargetOwner) &&
        !AiController.HasOutgoingPact(w, f.Id, p.TargetOwner);

    internal static int Value(WorldState w, int actor, AiNationalPlan p) => p.Objective switch
    {
        AiObjective.Capture => w.GetCity(p.TargetId)?.OwnerFactionId == actor ? 1 : 0,
        AiObjective.Agriculture => w.GetCity(p.CityId)?.Farm ?? 0,
        AiObjective.Commerce => w.GetCity(p.CityId)?.Commercial ?? 0,
        AiObjective.Fortify => w.GetCity(p.CityId)?.Defense ?? 0,
        _ => w.GetCity(p.CityId)?.Troops ?? 0
    };

    // Called after succession and appointments, before any city plans its orders.
    internal static void Review(WorldState w, FactionData f)
    {
        var cities = w.Cities.Where(c => c.OwnerFactionId == f.Id).OrderBy(c => c.Id).ToArray();
        if (!Eligible(w, f) || cities.Length == 0)
        {
            f.NationalPlan = null;
            return;
        }
        int now = QuestRules.Date(w);
        var old = f.NationalPlan;
        int regroup = AiStrategicMemory.Review(w, f, old);
        var territory = cities.Select(c => c.Id).ToArray();
        var assessment = RulerStrategy.Assess(w, f, f.Id);
        bool famine = assessment.Stance == StrategicStance.Recover;
        bool emergency = famine || assessment.WarLoad >= 60 ||
            cities.Count(c => c.Defense < 25 && AiConstructionRules.IsFrontlineCity(w, c)) * 2 > cities.Length;
        int stable = emergency || old?.Emergency != true ? 0 :
            old.StableMonths + (old.Reviewed < now ? 1 : 0);
        AiReview reason;
        if (old == null) reason = AiReview.Initial;
        else if (old.RulerId != f.RulerOfficerId) reason = AiReview.Succession;
        else if (emergency && (!old.Emergency || famine != (old.Domestic == DomesticPolicy.Recovery)))
            reason = AiReview.Emergency;
        else if (old.Objective == AiObjective.Capture && Value(w, f.Id, old) == 1) reason = AiReview.Completed;
        else if (!territory.SequenceEqual(old.Territory)) reason = AiReview.Territory;
        else if (!ValidTarget(w, f, old)) reason = AiReview.TargetChanged;
        else if (now > old.Deadline) reason = AiReview.Deadline;
        else if (old.RegroupUntil != regroup ||
            old.Objective == AiObjective.Capture && AiStrategicMemory.Avoid(w, f, w.GetCity(old.TargetId)!) ||
            old.WaitingForRoute && f.AvoidedTargets.Count == 0)
            reason = AiReview.Setback;
        else if (stable >= 2) reason = AiReview.Recovered;
        else if (old.Reviewed < now && old.Goal > old.Baseline && Value(w, f.Id, old) >= old.Goal)
            reason = AiReview.Completed;
        else if (old.Year != w.Year) reason = AiReview.NewYear;
        else
        {
            f.NationalPlan = old with { Reviewed = now, StableMonths = stable };
            return;
        }

        var policy = FactionPolicyRules.Evaluate(w, f.Id);
        if (regroup > now && !emergency)
            policy = FactionPolicyRules.Evaluate(w, f.Id, DomesticPolicy.Defense,
                f.ForeignPolicy == ForeignPolicy.Auto ? ForeignPolicy.Peaceful : f.ForeignPolicy);
        if (reason == AiReview.NewYear && old != null && old.Domestic == policy.Domestic &&
            !(old.Objective == AiObjective.Capture && policy.Foreign == ForeignPolicy.Peaceful))
        {
            f.NationalPlan = old with { Year = w.Year, Foreign = policy.Foreign, Reviewed = now,
                Reason = reason, Milestone = Milestone(old, w.Year), StableMonths = stable };
            return;
        }

        // Keep a short-lived crisis policy through one healthy month, even across December.
        if (stable == 1 && old != null && reason is AiReview.NewYear or AiReview.Completed)
        {
            f.NationalPlan = old with { Year = w.Year, StableMonths = stable, Reviewed = now,
                Milestone = Milestone(old, w.Year) };
            return;
        }
        AiNationalPlan Plan(AiObjective type, CityData city, int start, int goal, CityData? target = null)
        {
            var plan = new AiNationalPlan(w.Year, f.RulerOfficerId, policy.Domestic, policy.Foreign, type,
                city.Id, target?.Id ?? 0, target?.OwnerFactionId ?? 0, now, now + 23, start, 0, goal,
                territory, reason, now, emergency, RegroupUntil: regroup,
                WaitingForRoute: type != AiObjective.Capture && policy.Domestic == DomesticPolicy.Expansion &&
                    f.AvoidedTargets.Count > 0);
            return plan with { Milestone = Milestone(plan, w.Year) };
        }
        AiNationalPlan Choose()
        {
            if (!emergency && policy.Domestic == DomesticPolicy.Expansion && policy.Foreign != ForeignPolicy.Peaceful)
            {
                // Rank by our own supply and public roads. Only scouted targets contribute a garrison estimate.
                var route = (from c in cities
                    where c.OfficerIds.Count > 0
                    from id in c.ConnectedCityIds
                    let t = w.GetCity(id)
                    where t != null && t.OwnerFactionId != f.Id &&
                        !AiStrategicMemory.Avoid(w, f, t) &&
                        !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, f.Id, t.OwnerFactionId) &&
                        !AiController.HasOutgoingPact(w, f.Id, t.OwnerFactionId)
                    let cost = w.CanFactionViewCity(f.Id, id) ? t.Troops + t.Defense * 8 : 2500
                    orderby c.Troops + Math.Min(c.Food, 2000) / 2 - cost descending, c.Id, id
                    select (Source: c, Target: t)).FirstOrDefault();
                if (route.Target != null) return Plan(AiObjective.Capture, route.Source, 0, 1, route.Target);
            }
            if (policy.Domestic == DomesticPolicy.Defense &&
                cities.Where(c => c.Defense < 100).OrderByDescending(c => AiConstructionRules.IsFrontlineCity(w, c))
                    .ThenBy(c => c.Defense).FirstOrDefault() is { } fort)
                return Plan(AiObjective.Fortify, fort, fort.Defense, Math.Min(100, fort.Defense + 20));
            if (policy.Domestic == DomesticPolicy.Expansion &&
                cities.OrderBy(c => c.Troops).First() is { Troops: < 4000 } depot)
                return Plan(AiObjective.Mobilize, depot, depot.Troops, Math.Min(4000, depot.Troops + 1600));
            var farm = cities.OrderBy(c => c.Farm).First();
            var market = cities.OrderBy(c => c.Commercial).First();
            if (farm.Farm < 100 && (policy.Domestic == DomesticPolicy.Recovery || market.Commercial >= 100 ||
                policy.Domestic != DomesticPolicy.Prosperity && farm.Farm < market.Commercial))
                return Plan(AiObjective.Agriculture, farm, farm.Farm, Math.Min(100, farm.Farm + 20));
            if (market.Commercial < 100)
                return Plan(AiObjective.Commerce, market, market.Commercial, Math.Min(100, market.Commercial + 20));
            var garrison = cities.OrderBy(c => c.Troops).First();
            // At full development maintain the normal garrison, without ratcheting up recruitment indefinitely.
            return Plan(AiObjective.Mobilize, garrison, garrison.Troops, policy.Garrison * 2);
        }
        f.NationalPlan = Choose();
        if (emergency || regroup > now || old?.Objective == AiObjective.Capture &&
            (old.TargetId != f.NationalPlan.TargetId || old.CityId != f.NationalPlan.CityId))
            f.Preparation = null;
    }

    private static int Milestone(AiNationalPlan p, int year) => p.Baseline +
        (int)Math.Ceiling((p.Goal - p.Baseline) * Math.Min(24, (year + 1) * 12 - p.Start) / 24.0);

    internal static InternalAffairsJobType? Priority(WorldState w, CityData c)
    {
        if (w.GetFaction(c.OwnerFactionId) is not { } f || Current(w, f) is not { } p ||
            c.Id != p.CityId || Value(w, f.Id, p) >= p.Milestone) return null;
        return p.Objective switch
        {
            AiObjective.Agriculture => InternalAffairsJobType.Farm,
            AiObjective.Commerce => InternalAffairsJobType.Commercial,
            AiObjective.Fortify when c.Stone >= 2 => InternalAffairsJobType.Defend,
            _ => null
        };
    }
}
