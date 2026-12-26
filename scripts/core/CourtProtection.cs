using System;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class CourtProtection
{
    internal const int GoldReserve = 200;
    internal static int FoodReserve(CityData city) => Math.Max(300, 2 * TurnManager.MonthlyTroopUpkeep(city.Troops));

    internal static bool IsProtector(WorldState world, int factionId) =>
        world.ImperialCourt?.Emperor != null && ImperialCourtRules.Protector(world)?.Id == factionId;

    internal static (int Gold, int Food, int Favor) Terms(CourtPolicy policy) => policy switch
    {
        CourtPolicy.Suspended => (0, 0, -3),
        CourtPolicy.Frugal => (20, 15, -1),
        CourtPolicy.Normal => (40, 30, 0),
        CourtPolicy.Generous => (80, 60, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(policy))
    };

    internal static bool SetPolicy(WorldState world, int id, CourtPolicy policy)
    {
        if (!Enum.IsDefined(policy) || world.GetFaction(id)?.IsPlayer != true || !IsProtector(world, id)) return false;
        var court = world.ImperialCourt!;
        court.PolicyFactionId = id;
        court.Policy = policy;
        return true;
    }

    internal static CourtSubsidy? Preview(WorldState world)
    {
        if (world.ImperialCourt is not { Emperor: not null } court ||
            ImperialCourtRules.Protector(world) is not { } faction || world.GetCity(court.SeatCityId) is not { } city)
            return null;
        var requested = faction.IsPlayer && court.PolicyFactionId == faction.Id && Enum.IsDefined(court.Policy)
            ? court.Policy : CourtPolicy.Normal;
        var paid = requested;
        while (paid > CourtPolicy.Suspended)
        {
            var cost = Terms(paid);
            if (city.Gold >= GoldReserve + cost.Gold && city.Food >= FoodReserve(city) + cost.Food &&
                court.Treasury <= int.MaxValue - cost.Gold && court.Granary <= int.MaxValue - cost.Food) break;
            paid--;
        }
        var (gold, food, change) = Terms(paid);
        int favor = ImperialCourtRules.Standing(world, faction.Id)!.Favor;
        int actual = change > 0 && favor >= 50 ? 0 : Math.Clamp(favor + change, -100, 100) - favor;
        return new(faction.Id, city.Id, requested, paid, gold, food, actual);
    }

    internal static CourtSubsidy? Collect(WorldState world, ImperialCourtData court)
    {
        var payment = Preview(world);
        if (court.PolicyFactionId != payment?.FactionId)
        {
            court.PolicyFactionId = 0;
            court.Policy = CourtPolicy.Normal;
        }
        if (payment == null) return null;
        var seat = world.GetCity(payment.CityId)!;
        seat.Gold -= payment.Gold;
        seat.Food -= payment.Food;
        court.Treasury += payment.Gold;
        court.Granary += payment.Food;
        ImperialCourtRules.AdjustFavor(world, payment.FactionId, payment.Favor);
        return payment;
    }

    internal static string? Warning(WorldState world, CourtSubsidy payment)
    {
        var court = world.ImperialCourt!;
        if (court.Granary + payment.Food < 2L * court.MonthlyFoodCost) return "support.foodAlert";
        if (court.Treasury + payment.Gold < court.MonthlyGoldCost) return "support.goldAlert";
        return null;
    }
}
