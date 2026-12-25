using System;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class ImperialCourtRules
{
    // The protector follows control of the seat, even between a conquest and the next month.
    internal static FactionData? Protector(WorldState world) =>
        world.ImperialCourt is { } court && world.GetCity(court.SeatCityId) is { OwnerFactionId: > 0 } seat
            ? world.GetFaction(seat.OwnerFactionId) : null;

    internal static CourtStanding? Standing(WorldState world, int factionId)
    {
        if (world.ImperialCourt is not { } court || world.GetFaction(factionId) == null) return null;
        return court.Standings.TryGetValue(factionId, out var value) ? value : new CourtStanding();
    }

    internal static void AdjustFavor(WorldState world, int factionId, int amount)
    {
        if (amount == 0 || Standing(world, factionId) is not { } standing) return;
        world.ImperialCourt!.Standings[factionId] = standing with
        {
            Favor = (int)Math.Clamp((long)standing.Favor + amount, -100, 100)
        };
    }

    internal static int StanceFavor(RulerStance choice) => choice switch
    {
        RulerStance.Court => 20,
        RulerStance.Yellow => -40,
        RulerStance.Independent => -10,
        _ => 0
    };

    internal static string StanceEffect(WorldState world, LocalizationService text, RulerStance choice)
    {
        string factions = text.Format("stance.effect." + choice, text.GetFactionName(world, 2), text.GetFactionName(world, 4));
        return world.ImperialCourt == null ? factions :
            text.T("court.favor") + " " + StanceFavor(choice).ToString("+0;-0;0") + "   ·   " + factions;
    }
}
