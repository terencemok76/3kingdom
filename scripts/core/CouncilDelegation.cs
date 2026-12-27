using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;
using static ThreeKingdom.Core.OfficerAppointmentRules;

namespace ThreeKingdom.Core;

internal static class CouncilDelegation
{
    internal static int FloorLimit(int cities) => cities switch { <= 2 => 5, <= 5 => 7, <= 10 => 9, _ => 12 };

    // Compare weighted averages, since the appointment formulas use different totals.
    internal static string Specialty(OfficerData o) =>
        new[] { Chancellor, ChiefStrategist, GrandGeneral }.OrderByDescending(role =>
            GetAppointmentFit(o, role) * (role == Chancellor ? 10 : role == ChiefStrategist ? 12 : 15)).First();

    internal static CouncilSeat[] Arrange(WorldState w, FactionData f, CouncilStrategy.District[] survey,
        AnnualCouncil.Proposal[] proposals, HashSet<int> representatives, HashSet<int> requested)
    {
        int court = w.GetOfficer(f.RulerOfficerId)!.CityId;
        var districts = survey.ToDictionary(x => x.City.Id);
        // Traverse friendly roads toward court. A longer safe detour can bypass a dangerous direct road.
        Dictionary<int, int> Distances(bool safe)
        {
            var distance = new Dictionary<int, int> { [court] = 0 };
            var queue = new Queue<int>();
            queue.Enqueue(court);
            while (queue.TryDequeue(out int destination))
            {
                foreach (var x in survey)
                {
                    var c = x.City;
                    if (distance.ContainsKey(c.Id) || !c.ConnectedCityIds.Contains(destination)) continue;
                    if (safe && CaravanRoadRiskRules.Assess(w, c, districts[destination].City).Level > CaravanRoadRiskLevel.Low)
                        continue;
                    distance.Add(c.Id, distance[destination] + 1);
                    queue.Enqueue(c.Id);
                }
            }
            return distance;
        }
        var routes = Distances(false);
        var safeRoutes = Distances(true);
        int remaining = FloorLimit(survey.Length);
        var seats = new Dictionary<int, CouncilSeat>();
        foreach (var p in proposals.OrderBy(p => p.Invited && !requested.Contains(p.OfficerId)))
        {
            var o = w.GetOfficer(p.OfficerId)!;
            var origin = districts[o.CityId];
            var kind = requested.Contains(o.Id) ? CouncilSeatKind.Summoned :
                representatives.Contains(o.Id) ? CouncilSeatKind.Representative :
                p.Invited ? CouncilSeatKind.Adviser : CouncilSeatKind.Appointed;
            var reason = CouncilAbsence.None;
            if (o.CityId != court)
            {
                if (HasAppointment(o, Governor) && (origin.Borders > 0 || origin.FoodGap > 0 || origin.GarrisonGap > 0))
                    reason = CouncilAbsence.GuardDuty;
                else if (!routes.ContainsKey(o.CityId)) reason = CouncilAbsence.NoRoute;
                else if (!safeRoutes.TryGetValue(o.CityId, out int legs)) reason = CouncilAbsence.RoadRisk;
                else if (legs > 3) reason = CouncilAbsence.Distance;
            }
            if (reason == CouncilAbsence.None && remaining == 0) reason = CouncilAbsence.FloorLimit;
            if (reason == CouncilAbsence.None) remaining--;
            var mode = reason != CouncilAbsence.None ? CouncilAttendance.Memorial :
                o.CityId == court ? CouncilAttendance.Present : CouncilAttendance.Travel;
            seats.Add(o.Id, new(o.Id, o.CityId, p.Role, kind, mode, reason));
        }
        return proposals.Select(p => seats[p.OfficerId]).ToArray();
    }
}
