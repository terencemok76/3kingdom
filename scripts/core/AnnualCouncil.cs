using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;
using static ThreeKingdom.Core.OfficerAppointmentRules;

namespace ThreeKingdom.Core;

internal static class AnnualCouncil
{
    internal sealed record Proposal(int OfficerId, string Role, int CityId, DomesticPolicy Domestic, ForeignPolicy Foreign,
        DomesticPolicy RoleFocus, CouncilDeliberation.Merits Reasons, bool Invited = false)
    {
        internal CouncilStrategy.Advice? Strategy { get; init; }
        internal int Scope => Strategy?.View == CouncilStrategy.Horizon.National ? Nationwide : CityId;
    }
    internal const int Nationwide = 0;
    internal sealed record Session(int FactionId, int Year, int RulerId, Proposal[] Proposals)
    {
        internal bool Extraordinary { get; init; }
        internal int Month { get; init; }
        internal AnnualPlan? Prior { get; init; }
        internal int[] Cities { get; init; } = [];
        internal CouncilSeat[] Seats { get; init; } = [];
        internal int[] Summoned => Seats.Where(s => s.Kind == CouncilSeatKind.Summoned).Select(s => s.OfficerId).ToArray();
        internal CouncilStrategy.District[] Survey { get; init; } = [];
        internal DomesticPolicy Domestic { get; init; }
        internal ForeignPolicy Foreign { get; init; }
    }

    internal static bool Due(WorldState w, FactionData f) => f.IsPlayer && f.CouncilClosedYear != w.Year &&
        (w.Month == 1 || f.CouncilDueYear == w.Year || f.CouncilDeferredYear == w.Year);

    internal static bool Available(WorldState w, FactionData f, OfficerData o) =>
        f.OfficerIds.Contains(o.Id) && o.IsAliveIn(w.Year) && o.CaptiveFactionId <= 0 && o.JailedCityId <= 0 &&
        w.GetCity(o.CityId)?.OwnerFactionId == f.Id && !OfficerAvailabilityRules.IsTravelingWithLogistics(w, o.Id) &&
        !BattleCampaignService.IsOfficerCommitted(w, o.Id);

    internal static bool CanConvene(WorldState w, FactionData f) =>
        f.IsPlayer && !w.IsBattleResolutionPhase && w.GetPendingSuccession(f.Id) == null &&
        w.GetOfficer(f.RulerOfficerId) is { } ruler && Available(w, f, ruler);

    internal static Session? Prepare(WorldState w, int id, bool extraordinary = false, int[]? summoned = null)
    {
        if (w.GetFaction(id) is not { } f || !CanConvene(w, f) || Due(w, f) == extraordinary) return null;
        var cities = w.Cities.Where(c => c.OwnerFactionId == id).OrderBy(c => c.Id).ToArray();
        var policy = FactionPolicyRules.Resolve(w, id);
        var survey = CouncilStrategy.Survey(w, cities, policy);
        var proposals = new List<Proposal>();
        var candidates = new List<OfficerData>();
        foreach (var n in f.OfficerIds.Distinct().Order())
        {
            if (n == f.RulerOfficerId || w.GetOfficer(n) is not { } o || !Available(w, f, o)) continue;
            string? role = n == f.ChancellorOfficerId ? Chancellor : n == f.ChiefStrategistOfficerId ? ChiefStrategist :
                new[] { Chancellor, ChiefStrategist, GrandGeneral, VanguardGeneral, RearGeneral, Strategist, Governor }
                    .FirstOrDefault(r => HasAppointment(o, r));
            if (role == null) candidates.Add(o);
            else Invite(o, role, false);
        }
        // Fill a small advisory panel without granting offices or displacing appointed ministers.
        foreach (var role in new[] { Chancellor, ChiefStrategist, GrandGeneral })
        {
            if (proposals.Count >= 3 || candidates.Count == 0) break;
            if (proposals.Any(p => p.Role == role)) continue;
            var guest = candidates.OrderByDescending(o => GetAppointmentFit(o, role)).ThenBy(o => o.Id).First();
            candidates.Remove(guest);
            Invite(guest, role, true);
        }
        var representatives = new HashSet<int>();
        var represented = proposals.Select(p => w.GetOfficer(p.OfficerId)!.CityId).ToHashSet();
        foreach (var district in survey.OrderByDescending(x => x.Pressure).ThenBy(x => x.City.Id))
        {
            if (represented.Contains(district.City.Id)) continue;
            var delegateOfficer = candidates.Where(o => o.CityId == district.City.Id)
                .OrderByDescending(o => GetAppointmentFit(o, Governor)).ThenBy(o => o.Id).FirstOrDefault();
            if (delegateOfficer == null) continue;
            candidates.Remove(delegateOfficer);
            representatives.Add(delegateOfficer.Id);
            Invite(delegateOfficer, Governor, true);
        }
        var requested = new HashSet<int>();
        foreach (int n in (summoned ?? []).Order())
        {
            if (!requested.Add(n) || candidates.FirstOrDefault(o => o.Id == n) is not { } guest) return null;
            Invite(guest, CouncilDelegation.Specialty(guest), true);
        }
        void Invite(OfficerData o, string role, bool invited) =>
            proposals.Add(CouncilStrategy.Recommend(w, f, o, role, survey, policy) with { Invited = invited });
        var ordered = proposals.OrderBy(p => p.Invited).ThenBy(p => p.Role switch
            { Chancellor => 0, ChiefStrategist => 1, Governor => 3, _ => 2 }).ToArray();
        var seats = CouncilDelegation.Arrange(w, f, survey, ordered, representatives, requested);
        return new(id, w.Year, f.RulerOfficerId, ordered)
        {
            Seats = seats,
            Extraordinary = extraordinary, Month = w.Month, Domestic = f.DomesticPolicy, Foreign = f.ForeignPolicy,
            Cities = cities.Select(c => c.Id).ToArray(), Survey = survey,
            Prior = f.LastAnnualPlan?.Year == w.Year ? f.LastAnnualPlan : null
        };
    }

    internal static int Value(CityData city, DomesticPolicy focus) => focus switch
    {
        DomesticPolicy.Defense => city.Defense,
        DomesticPolicy.Recovery => city.Farm,
        DomesticPolicy.Prosperity => city.Commercial,
        DomesticPolicy.Expansion => city.Troops,
        _ => city.Loyalty
    };

    internal static int Target(CityData city, DomesticPolicy focus) => focus == DomesticPolicy.Expansion
        ? (int)Math.Min(int.MaxValue, (long)city.Troops + 500)
        : Math.Min(100, Value(city, focus) + 5);

    internal static int NationalValue(IEnumerable<CityData> cities, DomesticPolicy focus)
    {
        long sum = 0;
        int count = 0;
        foreach (var c in cities) { sum += Value(c, focus); count++; }
        return focus == DomesticPolicy.Expansion ? (int)Math.Min(int.MaxValue, sum) : (int)(sum / Math.Max(1, count));
    }

    internal static (int Baseline, int Target) Goal(WorldState w, Session session, int scope, DomesticPolicy focus)
    {
        if (scope != Nationwide) return Goal(session, w.GetCity(scope)!, focus);
        if (session.Prior is { CityId: Nationwide } prior && prior.Domestic == focus)
            return (prior.Baseline, prior.Target);
        var cities = w.Cities.Where(c => c.OwnerFactionId == session.FactionId).ToArray();
        int start = NationalValue(cities, focus);
        return (start, focus == DomesticPolicy.Expansion
            ? (int)Math.Min(int.MaxValue, start + 500L * cities.Length) : Math.Min(100, start + 5));
    }

    private static FactionData? Current(WorldState w, Session session) =>
        session.Year == w.Year && w.GetFaction(session.FactionId) is { } f && f.RulerOfficerId == session.RulerId &&
        Due(w, f) != session.Extraordinary && CanConvene(w, f) &&
        ReferenceEquals(session.Prior, f.LastAnnualPlan?.Year == w.Year ? f.LastAnnualPlan : null) ? f : null;

    internal static bool Postpone(WorldState w, Session session, bool skip)
    {
        if (session.Extraordinary || Current(w, session) is not { } f) return false;
        if (skip) f.CouncilClosedYear = w.Year;
        else f.CouncilDeferredYear = w.Year;
        return true;
    }

    internal static (int Baseline, int Target) Goal(Session session, CityData city, DomesticPolicy focus) =>
        session.Prior is { } old && old.CityId == city.Id && old.Domestic == focus
            ? (old.Baseline, old.Target) : (Value(city, focus), Target(city, focus));

    internal static CouncilDivision? Division(Session session, int sponsor, int city, DomesticPolicy domestic)
    {
        if (sponsor != 0) return session.Proposals.FirstOrDefault(p => p.OfficerId == sponsor)?.Strategy?.Division;
        if (session.Prior is not { Division: { } prior } plan || plan.CityId != city || plan.Domestic != domestic)
            return null;
        return session.Cities.Contains(prior.LeadId) && session.Cities.Contains(prior.PartnerId) ? prior : null;
    }

    internal static bool Changed(Session session, int city, DomesticPolicy domestic, ForeignPolicy foreign, int target,
        int sponsor = 0, AnnualMilitaryPlan? military = null) =>
        session.Prior is not { } old || old.CityId != city || old.Domestic != domestic || old.Foreign != foreign ||
        !CouncilMilitary.SameOrders(old.Military, military) ||
        old.Division != Division(session, sponsor, city, domestic) ||
        old.Target != target || session.Domestic != domestic || session.Foreign != foreign;

    internal static bool Adopt(WorldState w, Session session, int cityId, DomesticPolicy domestic, ForeignPolicy foreign,
        int sponsor, CommandResolver resolver, int? requestedTarget = null, AnnualMilitaryPlan? military = null)
    {
        if (Current(w, session) is not { } f || cityId != Nationwide && w.GetCity(cityId)?.OwnerFactionId != f.Id ||
            session.Month != w.Month || session.Domestic != f.DomesticPolicy || session.Foreign != f.ForeignPolicy ||
            domestic == DomesticPolicy.Auto || Prepare(w, f.Id, session.Extraordinary, session.Summoned) is not { } fresh ||
            !fresh.Seats.SequenceEqual(session.Seats) ||
            cityId == Nationwide && !fresh.Cities.SequenceEqual(session.Cities) ||
            !fresh.Proposals.SequenceEqual(session.Proposals) ||
            sponsor != 0 && !fresh.Proposals.Any(p => p.OfficerId == sponsor && p.Scope == cityId &&
                p.Domestic == domestic && p.Foreign == foreign)) return false;
        if (!Enum.IsDefined(domestic) || !Enum.IsDefined(foreign) || !CouncilMilitary.ValidDraft(w, fresh, military)) return false;
        var goal = Goal(w, session, cityId, domestic);
        int target = requestedTarget ?? goal.Target;
        if (target < goal.Baseline || (domestic != DomesticPolicy.Expansion && target > 100) ||
            !Changed(session, cityId, domestic, foreign, target, sponsor, military)) return false;
        // Record opinions before applying policy, so incumbency and Auto use the same inputs as the preview.
        var city = cityId == Nationwide ? null : w.GetCity(cityId);
        var forecast = CouncilDeliberation.Assess(w, f, city, domestic, foreign, target);
        var opinions = CouncilDeliberation.Poll(w, fresh, city, domestic, foreign, sponsor, forecast);
        if (military != null)
        {
            var routes = CouncilMilitary.Routes(w, f.Id);
            opinions = CouncilMilitary.Poll(w, FactionPolicyRules.Resolve(w, f.Id, domestic, foreign), military,
                opinions, fresh.Proposals.Select(p => CouncilMilitary.Suggest(w, p, routes)).ToArray(), f.Id);
        }
        // The policy command still validates a real seat of government.
        int seat = city?.Id ?? w.GetOfficer(session.RulerId)!.CityId;
        if (!resolver.ExecuteSetFactionPolicy(f.Id, seat, domestic, foreign).Success) return false;
        if (session.Prior is { } previous) f.PreviousAnnualPlans.Add(previous);
        else f.PreviousAnnualPlans.Clear();
        f.LastAnnualPlan = new(w.Year, w.Month, f.RulerOfficerId, cityId, domestic, foreign, goal.Baseline,
            target, fresh.Proposals.Select(p => p.OfficerId).Prepend(f.RulerOfficerId).ToArray(), sponsor)
            { Objectives = AnnualMissions.Assign(w, f, cityId, domestic, goal.Baseline, target),
                Opinions = opinions, Seats = fresh.Seats, Military = military, Division = Division(fresh, sponsor, cityId, domestic),
                Extraordinary = session.Extraordinary, Version = (session.Prior?.Version ?? 0) + 1 };
        f.CouncilClosedYear = w.Year;
        return true;
    }
}
