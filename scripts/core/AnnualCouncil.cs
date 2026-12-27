using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;
using static ThreeKingdom.Core.OfficerAppointmentRules;

namespace ThreeKingdom.Core;

internal static class AnnualCouncil
{
    internal sealed record Proposal(int OfficerId, string Role, int CityId, DomesticPolicy Domestic, ForeignPolicy Foreign,
        DomesticPolicy RoleFocus, CouncilDeliberation.Merits Reasons);
    internal sealed record Session(int FactionId, int Year, int RulerId, Proposal[] Proposals)
    {
        internal bool Extraordinary { get; init; }
        internal int Month { get; init; }
        internal AnnualPlan? Prior { get; init; }
        internal DomesticPolicy Domestic { get; init; }
        internal ForeignPolicy Foreign { get; init; }
    }

    internal static bool Due(WorldState w, FactionData f) => f.IsPlayer && f.CouncilClosedYear != w.Year &&
        (w.Month == 1 || f.CouncilDueYear == w.Year || f.CouncilDeferredYear == w.Year);

    private static bool Available(WorldState w, FactionData f, OfficerData o) =>
        f.OfficerIds.Contains(o.Id) && o.IsAliveIn(w.Year) && o.CaptiveFactionId <= 0 && o.JailedCityId <= 0 &&
        w.GetCity(o.CityId)?.OwnerFactionId == f.Id && !OfficerAvailabilityRules.IsTravelingWithLogistics(w, o.Id) &&
        !BattleCampaignService.IsOfficerCommitted(w, o.Id);

    internal static bool CanConvene(WorldState w, FactionData f) =>
        f.IsPlayer && !w.IsBattleResolutionPhase && w.GetPendingSuccession(f.Id) == null &&
        w.GetOfficer(f.RulerOfficerId) is { } ruler && Available(w, f, ruler);

    internal static Session? Prepare(WorldState w, int id, bool extraordinary = false)
    {
        if (w.GetFaction(id) is not { } f || !CanConvene(w, f) || Due(w, f) == extraordinary) return null;
        var cities = w.Cities.Where(c => c.OwnerFactionId == id).OrderBy(c => c.Id).ToArray();
        var policy = FactionPolicyRules.Resolve(w, id);
        var frontier = cities.Where(c => AiConstructionRules.IsFrontlineCity(w, c))
            .OrderBy(c => c.Defense).ThenBy(c => c.Troops).FirstOrDefault();
        var poorest = cities.OrderBy(c => c.Food).First();
        var proposals = new List<Proposal>();
        foreach (var n in f.OfficerIds.Distinct().Order())
        {
            if (n == f.RulerOfficerId || w.GetOfficer(n) is not { } o || !Available(w, f, o)) continue;
            string? role = n == f.ChancellorOfficerId ? Chancellor : n == f.ChiefStrategistOfficerId ? ChiefStrategist :
                new[] { Chancellor, ChiefStrategist, GrandGeneral, VanguardGeneral, RearGeneral, Strategist, Governor }
                    .FirstOrDefault(r => HasAppointment(o, r));
            if (role == null) continue;
            var city = w.GetCity(o.CityId)!;
            DomesticPolicy focus;
            if (role == Chancellor)
            {
                city = poorest.Food < policy.FoodReserve ? poorest : cities.OrderBy(c => c.Gold).First();
                focus = city.Food < policy.FoodReserve ? DomesticPolicy.Recovery : DomesticPolicy.Prosperity;
            }
            else if (role == Governor)
                focus = city.Food < policy.FoodReserve ? DomesticPolicy.Recovery :
                    city.Defense < 50 ? DomesticPolicy.Defense : DomesticPolicy.Prosperity;
            else
            {
                city = frontier ?? city;
                focus = city.Defense < 50 || city.Troops < policy.Garrison ? DomesticPolicy.Defense :
                    city.Food < policy.FoodReserve ? DomesticPolicy.Recovery :
                    role == RearGeneral ? DomesticPolicy.Balanced : DomesticPolicy.Expansion;
            }
            proposals.Add(CouncilDeliberation.Propose(w, f, o, role, city, focus, policy));
        }
        return new(id, w.Year, f.RulerOfficerId, proposals.OrderBy(p => p.Role switch
            { Chancellor => 0, ChiefStrategist => 1, Governor => 3, _ => 2 }).ToArray())
        {
            Extraordinary = extraordinary, Month = w.Month, Domestic = f.DomesticPolicy, Foreign = f.ForeignPolicy,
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

    internal static bool Changed(Session session, int city, DomesticPolicy domestic, ForeignPolicy foreign, int target) =>
        session.Prior is not { } old || old.CityId != city || old.Domestic != domestic || old.Foreign != foreign ||
        old.Target != target || session.Domestic != domestic || session.Foreign != foreign;

    internal static bool Adopt(WorldState w, Session session, int cityId, DomesticPolicy domestic, ForeignPolicy foreign,
        int sponsor, CommandResolver resolver, int? requestedTarget = null)
    {
        if (Current(w, session) is not { } f || w.GetCity(cityId) is not { } city || city.OwnerFactionId != f.Id ||
            session.Month != w.Month || session.Domestic != f.DomesticPolicy || session.Foreign != f.ForeignPolicy ||
            domestic == DomesticPolicy.Auto || Prepare(w, f.Id, session.Extraordinary) is not { } fresh ||
            !fresh.Proposals.SequenceEqual(session.Proposals) ||
            sponsor != 0 && !fresh.Proposals.Any(p => p.OfficerId == sponsor && p.CityId == cityId &&
                p.Domestic == domestic && p.Foreign == foreign)) return false;
        if (!Enum.IsDefined(domestic) || !Enum.IsDefined(foreign)) return false;
        var goal = Goal(session, city, domestic);
        int target = requestedTarget ?? goal.Target;
        if (target < goal.Baseline || (domestic != DomesticPolicy.Expansion && target > 100) ||
            !Changed(session, cityId, domestic, foreign, target)) return false;
        // Record opinions before applying policy, so incumbency and Auto use the same inputs as the preview.
        var opinions = CouncilDeliberation.Poll(w, fresh, city, domestic, foreign, sponsor);
        if (!resolver.ExecuteSetFactionPolicy(f.Id, cityId, domestic, foreign).Success) return false;
        if (session.Prior is { } previous) f.PreviousAnnualPlans.Add(previous);
        else f.PreviousAnnualPlans.Clear();
        f.LastAnnualPlan = new(w.Year, w.Month, f.RulerOfficerId, cityId, domestic, foreign, goal.Baseline,
            target, fresh.Proposals.Select(p => p.OfficerId).Prepend(f.RulerOfficerId).ToArray(), sponsor)
            { Opinions = opinions, Extraordinary = session.Extraordinary, Version = (session.Prior?.Version ?? 0) + 1 };
        f.CouncilClosedYear = w.Year;
        return true;
    }
}
