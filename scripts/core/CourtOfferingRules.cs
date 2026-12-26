using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class CourtOfferingRules
{
    internal static bool IsOffering(DiplomacyActionType type) =>
        type is DiplomacyActionType.CourtTribute or DiplomacyActionType.CourtGrain;

    internal static int Unit(DiplomacyActionType type) => type == DiplomacyActionType.CourtTribute ? 100 : 200;
    internal const int MaxUnits = 3;

    // The same quote validates the preview, scheduled order and final settlement.
    internal static string? Quote(WorldState world, int factionId, CityData city, int officerId,
        DiplomacyActionType type, int gold, int food, out CourtOffering? offer, PendingCommandData? order = null)
    {
        offer = null;
        var standing = ImperialCourtRules.Standing(world, factionId);
        var faction = world.GetFaction(factionId);
        if (standing == null || faction == null || world.ImperialCourt is not { Emperor: not null } court ||
            world.GetCity(court.SeatCityId) == null || city.OwnerFactionId != factionId ||
            world.GetPendingSuccession(factionId) != null) return "offering.unavailable";
        bool tribute = type == DiplomacyActionType.CourtTribute;
        int amount = tribute ? gold : food;
        int unit = Unit(type);
        if (!IsOffering(type) || (tribute ? food : gold) != 0 ||
            amount < unit || amount > MaxUnits * unit || amount % unit != 0) return "offering.amount";
        if (standing.LastOffering is { } last && last.Year == world.Year && last.Month == world.Month)
            return "offering.used";
        if (world.PendingCommands.Any(c => c.Type == CommandType.Diplomacy && c.ActorFactionId == factionId &&
            !ReferenceEquals(c, order) && IsOffering(c.DiplomacyActionType))) return "offering.pending";
        if (world.PendingCommands.Any(c => c.Type == CommandType.Diplomacy && c.SourceCityId == city.Id &&
            !ReferenceEquals(c, order))) return "offering.cityBusy";
        if (gold > city.Gold || food > city.Food) return "offering.shortage";
        if (court.Treasury > int.MaxValue - gold || court.Granary > int.MaxValue - food)
            return "offering.unavailable";
        if (world.GetOfficer(officerId) is not { } officer || !officer.IsAliveIn(world.Year) ||
            officer.CityId != city.Id || !city.OfficerIds.Contains(officerId) || !faction.OfficerIds.Contains(officerId) ||
            faction.RulerOfficerId == officerId || officer.CaptiveFactionId > 0 ||
            BattleCampaignService.IsOfficerCommitted(world, officerId) ||
            OfficerAvailabilityRules.IsTravelingWithLogistics(world, officerId) ||
            CommandOfficerAssignmentRules.HasActiveInternalAffairsSchedule(world, officerId) ||
            (order == null ? !CommandOfficerAssignmentRules.CanReceiveOrder(world, officer) :
                officer.LastAssignedYear != world.Year || officer.LastAssignedMonth != world.Month ||
                officer.LastAssignedCommand != CommandType.Diplomacy)) return "offering.officer";
        int units = amount / unit;
        int favor = Math.Min(100 - standing.Favor, units * (tribute ? 3 : 2));
        int merit = Math.Min(int.MaxValue - standing.Merit, units * (tribute ? 2 : 4));
        offer = new(world.Year, world.Month, city.Id, officerId, gold, food, favor, merit);
        return null;
    }
}
