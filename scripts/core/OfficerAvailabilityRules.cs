using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public static class OfficerAvailabilityRules
{
    internal static void RecordDeath(WorldState world, OfficerData officer)
    {
        officer.DeathYear = world.Year;
        officer.IsDead = true;
        ClearInactiveOfficerState(world, officer);
    }

    internal static void ClearInactiveOfficerState(WorldState world, OfficerData officer)
    {
        officer.CityId = 0;
        officer.Belongs = "0";
        officer.FreeOfficerStayMonths = 0;
        officer.Appointments.Clear();
        officer.CaptiveFactionId = 0;
        officer.JailedCityId = 0;
        officer.DisplacedRulerFactionId = 0;
        world.PendingCapturedOfficerRecords.RemoveAll(record => record.OfficerId == officer.Id);
        world.CovertOfficerRecords.RemoveAll(record => record.OfficerId == officer.Id);
        foreach (var succession in world.PendingSuccessionRecords)
            succession.CandidateOfficerIds.RemoveAll(id => id == officer.Id);
    }

    public static bool IsTravelingWithLogistics(WorldState world, int officerId) =>
        world.PendingCommands.Any(command =>
            command.Type == CommandType.Move &&
            command.IsTraveling &&
            command.OfficerIds.Contains(officerId));
}
