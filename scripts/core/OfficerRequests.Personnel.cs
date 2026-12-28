using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;
using Posts = ThreeKingdom.Core.OfficerAppointmentRules;

namespace ThreeKingdom.Core;

internal static partial class OfficerRequests
{
    private static bool Unposted(FactionData f, OfficerData o) =>
        o.Appointments.Count == 0 && f.ChiefStrategistOfficerId != o.Id && f.ChancellorOfficerId != o.Id;

    internal static int Fit(OfficerData o, string post) =>
        Posts.GetAppointmentFit(o, post) / (Posts.IsMilitaryAppointment(post) ? 4 : 5);

    private static IEnumerable<string> AvailablePosts(OfficerData o)
    {
        if (o.Appointments.Count != 0) yield break;
        if (Fit(o, Posts.Governor) >= 70) yield return Posts.Governor;
        if (Fit(o, Posts.Strategist) >= 70) yield return Posts.Strategist;
        if (Fit(o, Posts.GrandGeneral) >= 70)
        {
            if (Fit(o, Posts.GrandGeneral) >= 85) yield return Posts.GrandGeneral;
            if (o.Strength >= o.Leadership) yield return Posts.VanguardGeneral;
            yield return Posts.RearGeneral;
            if (o.Strength < o.Leadership) yield return Posts.VanguardGeneral;
        }
    }

    // Direct appointments can replace holders. A petition must never do so.
    private static bool Vacancy(WorldState w, FactionData f, OfficerData o, CityData c, string post)
    {
        if (!Unposted(f, o) || !AvailablePosts(o).Contains(post) ||
            !Posts.CanRecommend(w, f, o, post, c.Id)) return false;
        if (post == Posts.Strategist) return true;
        var pool = post == Posts.Governor ? c.OfficerIds : f.OfficerIds;
        return !pool.Select(w.GetOfficer).Any(x => x != null && Posts.HasAppointment(x, post));
    }

    private static bool Conflicts(WorldState w, FactionData f, OfficerRequest r)
    {
        var pending = w.OfficerRequests.Entries.Where(x => x.FactionId == f.Id && Open(x));
        return r.Kind switch
        {
            OfficerRequestKind.Appointment when r.Post == Posts.Strategist =>
                pending.Count(x => x.Post == r.Post) + Posts.CountStrategists(w, f) >= Posts.GetStrategistQuota(w, f),
            OfficerRequestKind.Appointment when Posts.IsMilitaryAppointment(r.Post) =>
                pending.Any(x => x.Post == r.Post),
            OfficerRequestKind.Transfer or OfficerRequestKind.Reunion => pending.Any(x =>
                (x.Kind is OfficerRequestKind.Transfer or OfficerRequestKind.Reunion) &&
                (x.DestinationId == r.DestinationId || x.RelativeId == r.OfficerId || x.OfficerId == r.RelativeId)),
            OfficerRequestKind.Reinforce => pending.Any(x => x.Kind == r.Kind && x.CampaignId == r.CampaignId),
            _ when IsSortie(r) => pending.Any(x => IsSortie(x) && x.DestinationId == r.DestinationId),
            OfficerRequestKind.Recommend => pending.Any(x => x.Kind == r.Kind && x.NomineeId == r.NomineeId),
            _ => false
        };
    }

    private static bool CanTransfer(WorldState w, FactionData f, OfficerData o, CityData c, int destination)
    {
        if (!Unposted(f, o) || destination == c.Id || !c.ConnectedCityIds.Contains(destination) ||
            w.GetCity(destination) is not { } dst || dst.OwnerFactionId != f.Id ||
            w.ActiveBattleCampaigns.Any(b => b.Stage != CampaignStage.Resolved &&
                (b.TargetCityId == c.Id || b.TargetCityId == destination))) return false;
        int Staff(CityData city) => city.OfficerIds.Distinct().Select(w.GetOfficer).Count(x =>
            x != null && x.CityId == city.Id && AnnualCouncil.Available(w, f, x) &&
            !w.PendingCommands.Any(p => p.Type == CommandType.Move && p.OfficerIds.Contains(x.Id)));
        int incoming = w.PendingCommands.Where(p => p.Type == CommandType.Move && p.ActorFactionId == f.Id &&
            p.TargetCityId == destination).Sum(p => p.OfficerIds.Count);
        int source = Staff(c), target = Staff(dst) + incoming;
        return source >= 2 && source - target >= (o.HomeCityId == destination ? 1 : 2) &&
            CaravanRouteRules.FindFriendlyRoute(w, c.Id, destination, f.Id).Count == 2;
    }

    private static bool CanRecommend(WorldState w, FactionData f, CityData c, int target) =>
        w.GetOfficer(target) is { } nominee && nominee.CityId == c.Id &&
        FreeOfficerMovement.IsVisibleFreeOfficer(w, nominee) &&
        !w.PendingCommands.Any(p => p.Type == CommandType.HireOfficer && p.ActorFactionId == f.Id &&
            (p.SourceCityId == c.Id || p.TargetOfficerId == target));

    private static int RecommendationScore(OfficerData applicant, OfficerData nominee)
    {
        int tie = OfficerRelationshipRules.HasFamilyRelationship(applicant, nominee) ? 35 :
            OfficerRelationshipRules.GetRelationshipType(applicant, nominee) != null ? 20 : 0;
        return 145 + tie + applicant.Charm / 10 +
            Math.Max(Math.Max(nominee.Politics, nominee.Intelligence), Math.Max(nominee.Strength, nominee.Leadership)) / 5;
    }

    private static CommandResult? ApprovePersonnel(WorldState w, FactionData f, OfficerData o,
        OfficerRequest r, CommandResolver resolver)
    {
        var c = w.GetCity(r.CityId)!;
        if (Cost(r.Kind) > 0 && CityBudget.AfterPendingOrders(w, c).Gold < Cost(r.Kind)) return null;
        if (r.Kind is OfficerRequestKind.Transfer or OfficerRequestKind.Reunion or OfficerRequestKind.Recommend &&
            !CommandOfficerAssignmentRules.CanReceiveOrder(w, o)) return null;
        return r.Kind switch
        {
            OfficerRequestKind.Appointment => resolver.ExecuteAssignOfficerAppointment(f.Id, c.Id, o.Id, r.Post),
            OfficerRequestKind.Reward => resolver.ExecutePersonnelBonus(f.Id, c.Id, o.Id, Cost(r.Kind), 0),
            OfficerRequestKind.Transfer or OfficerRequestKind.Reunion => resolver.Execute(new CommandRequest
            {
                Type = CommandType.Move, ActorFactionId = f.Id, SourceCityId = c.Id,
                TargetCityId = r.DestinationId, OfficerIds = [o.Id]
            }),
            OfficerRequestKind.Recommend => resolver.ScheduleHireOfficer(f.Id, c.Id, r.NomineeId, o.Id),
            _ => null
        };
    }
}
