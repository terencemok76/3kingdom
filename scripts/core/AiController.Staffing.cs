using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class AiController
{
    // An administrator doing local work still holds the city. A traveling officer at a relay does not.
    private static bool IsResident(WorldState world, FactionData faction, CityData city, OfficerData officer) =>
        officer.CityId == city.Id && faction.OfficerIds.Contains(officer.Id) && officer.CaptiveFactionId <= 0 &&
        (officer.DeathYear <= 0 || world.Year <= officer.DeathYear) &&
        !OfficerAvailabilityRules.IsTravelingWithLogistics(world, officer.Id) &&
        !BattleCampaignService.IsOfficerCommitted(world, officer.Id) &&
        !world.PendingCommands.Any(c => c.ActorFactionId == faction.Id &&
            c.Type is CommandType.Attack or CommandType.Move && c.OfficerIds.Contains(officer.Id));

    private static List<OfficerData> Residents(WorldState world, FactionData faction, CityData city) =>
        city.OfficerIds.Select(world.GetOfficer).OfType<OfficerData>()
            .Where(o => IsResident(world, faction, city, o)).ToList();

    private static OfficerData? ReliefOfficer(FactionData faction, List<OfficerData> residents, List<int> available) =>
        residents.Count < 2 ? null : residents.Where(o => available.Contains(o.Id) &&
            o.Id != faction.RulerOfficerId && o.Id != faction.ChancellorOfficerId && o.Id != faction.ChiefStrategistOfficerId &&
            !OfficerAppointmentRules.HasAppointment(o, OfficerAppointmentRules.Governor))
            .OrderByDescending(ScoreCityPrefectCandidate).ThenBy(o => o.Id).FirstOrDefault();

    // Reserve real move orders before individual cities spend their officers on routine tasks.
    private void ScheduleCityRelief(WorldState world, FactionData faction, List<CommandResult> results)
    {
        var actor = faction.Id;
        if (_commandResolver == null || faction.IsPlayer || HasActiveCampaign(world, actor)) return;
        var policy = FactionPolicyRules.Resolve(world, actor);
        var cities = world.Cities.Where(c => c.OwnerFactionId == actor).ToList();
        if (cities.Count < 2) return;
        var staff = cities.ToDictionary(c => c.Id, c => Residents(world, faction, c));
        var incoming = world.PendingCommands.Where(c => c.Type == CommandType.Move && c.ActorFactionId == actor)
            .ToLookup(c => c.TargetCityId);
        var busy = world.PendingCommands.Where(c => c.ActorFactionId == actor &&
            c.Type is CommandType.Move or CommandType.Attack).Select(c => c.SourceCityId).ToHashSet();
        bool NewCity(CityData c) => IsConsolidating(world, c, policy);
        bool Front(CityData c) => c.ConnectedCityIds.Any(id => world.GetCity(id) is { } other &&
            other.OwnerFactionId != actor && !HasActiveDiplomacyBlock(world, actor, other.OwnerFactionId));
        var targets = cities.Where(c => !busy.Contains(c.Id)).Select(c => new
        {
            City = c, New = NewCity(c), Border = Front(c),
            Staff = staff[c.Id].Count + incoming[c.Id].Sum(m => m.OfficerIds.Count),
            Troops = Math.Max(0, policy.Garrison - c.Troops - incoming[c.Id].Sum(m => m.TroopsToSend)),
            Food = Math.Max(0, Math.Min(policy.FoodReserve, MarketRules.GetCapacity(c, MarketProductType.Food)) -
                c.Food - incoming[c.Id].Sum(m => m.FoodToSend))
        }).Where(t => t.Staff == 0 || t.New && (t.Staff < 2 || t.Troops + t.Food > 0) ||
            t.Staff == 1 && t.Border && t.City.Troops >= 2 * policy.Garrison)
            .OrderByDescending(t => t.Staff == 0).ThenByDescending(t => t.New).ThenByDescending(t => t.Border)
            .ThenByDescending(t => t.Troops).ThenBy(t => t.City.Id);
        foreach (var need in targets)
        {
            var target = need.City;
            if (busy.Contains(target.Id)) continue;
            var wantsOfficer = need.Staff < 2 && !incoming[target.Id].Any(m => m.OfficerIds.Count > 0);
            var donor = cities.Where(c => c != target && !busy.Contains(c.Id) && !incoming[c.Id].Any() &&
                    !NewCity(c) && staff[c.Id].Count > 0)
                .Select(c => new
                {
                    City = c,
                    Officer = wantsOfficer && staff[c.Id].Count >= (need.Staff == 0 && !Front(c) ? 2 : 3)
                        ? ReliefOfficer(faction, staff[c.Id], GetAvailableOfficerIds(world, c)) : null,
                    Troops = Math.Min(Math.Max(0, c.Troops - policy.Garrison), need.Troops),
                    Food = Math.Min(CityBudget.Calculate(world, c, policy).RecruitmentFood, need.Food),
                    Distance = CaravanRouteRules.FindFriendlyRoute(world, c.Id, target.Id, actor).Count
                })
                .Where(x => x.Distance > 0 && (x.Officer != null || need.New && x.Troops + x.Food > 0))
                .OrderByDescending(x => x.Officer != null).ThenBy(x => x.Distance).ThenBy(x => Front(x.City))
                .ThenByDescending(x => x.Troops).ThenByDescending(x => x.Food)
                .ThenByDescending(x => staff[x.City.Id].Count).ThenByDescending(x => x.Officer == null ? 0 : ScoreCityPrefectCandidate(x.Officer))
                .ThenBy(x => x.City.Id).FirstOrDefault();
            if (donor == null) continue;
            var source = donor.City;
            var result = _commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Move, ActorFactionId = actor, SourceCityId = source.Id,
                TargetCityId = target.Id, OfficerIds = donor.Officer == null ? [] : [donor.Officer.Id],
                TroopsToSend = donor.Troops, FoodToSend = donor.Food
            });
            if (result.Success)
            {
                busy.Add(source.Id);
                busy.Add(target.Id);
            }
            results.Add(result);
        }
    }
}
