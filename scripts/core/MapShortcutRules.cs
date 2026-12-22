using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class MapShortcutRules
{
    // Distances are in viewport units, independent of the window stretch factor.
    internal static bool IsDrag(float distanceSquared) => distanceSquared >= 8f * 8f;

    internal static bool CanCommand(WorldState world, CityData? city, int playerId) =>
        playerId > 0 && city?.OwnerFactionId == playerId && !world.IsBattleResolutionPhase;

    internal static string? Unavailable(WorldState world, CityData city, int playerId, CommandType type)
    {
        if (!CanCommand(world, city, playerId)) return "ui.city_command.own_city";
        return type switch
        {
            CommandType.Merchant when !city.HasMerchant => "ui.city_command.no_merchant",
            CommandType.Move when !city.ConnectedCityIds.Any(id => id != city.Id && world.GetCity(id)?.OwnerFactionId == playerId)
                => "ui.no_connected_friendly_city",
            CommandType.Attack when !city.ConnectedCityIds.Any(id => world.GetCity(id) is { } target && target.OwnerFactionId != playerId)
                => "ui.no_connected_enemy_city",
            _ => null
        };
    }
}
