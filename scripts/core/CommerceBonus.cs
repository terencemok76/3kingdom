using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public readonly record struct CommerceBonus(int Governor, int Specialist, int Treaties)
{
    public int Total => Governor + Specialist + Treaties;

    public static CommerceBonus Calculate(WorldState world, CityData city)
    {
        if (city.OwnerFactionId <= 0 || world.GetFaction(city.OwnerFactionId) is not { } faction)
            return default;

        var governor = 0;
        var specialist = 0;
        foreach (var id in city.OfficerIds)
        {
            if (world.GetOfficer(id) is not { CaptiveFactionId: <= 0 } officer || officer.CityId != city.Id ||
                !faction.OfficerIds.Contains(id) || (officer.DeathYear > 0 && officer.DeathYear < world.Year) ||
                OfficerAvailabilityRules.IsTravelingWithLogistics(world, id) ||
                BattleCampaignService.IsOfficerCommitted(world, id)) continue;

            if (OfficerAppointmentRules.HasAppointment(officer, OfficerAppointmentRules.Governor))
                governor = Math.Max(governor, Math.Clamp(officer.Politics / 15, 0, 6));
            specialist = Math.Max(specialist, Math.Clamp(officer.CommercialRank, 0, 5));
        }

        // Multiple roads to one partner count as one trading relationship.
        var treaties = city.ConnectedCityIds.Select(id => world.GetCity(id)?.OwnerFactionId ?? 0)
            .Where(id => id > 0 && id != faction.Id).Distinct()
            .Sum(id => world.GetDiplomacyRelation(faction.Id, id) switch
            {
                { RemainingMonths: > 0, Status: DiplomacyStatusType.Alliance } => 4,
                { RemainingMonths: > 0, Status: DiplomacyStatusType.Truce } => 2,
                _ => 0
            });
        return new(governor, specialist, Math.Min(8, treaties));
    }
}
