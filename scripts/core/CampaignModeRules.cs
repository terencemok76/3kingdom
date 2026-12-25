using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public static class CampaignModeRules
{
    public static string LabelKey(this CampaignMode mode) =>
        mode == CampaignMode.Historical ? "mode.historical" : "mode.non_historical";

    // The scenario may list an officer who was too young for the initial appointment.
    // Respect changed ownership and never assign that officer to a faction here.
    internal static CityData? PreferredDebutCity(WorldState world, OfficerData officer)
    {
        if (world.Mode != CampaignMode.Historical || world.Month != 1 || officer.IsCustomRuler) return null;
        var start = world.CityStarts.FirstOrDefault(c => c.OwnerFactionId > 0 && c.OfficerIds.Contains(officer.Id));
        if (start == null) return null;
        var city = world.GetCity(start.CityId);
        return city?.OwnerFactionId == start.OwnerFactionId ? city : null;
    }
}
