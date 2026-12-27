using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class CouncilIntel
{
    internal enum Layer { Realm, Military, Threat, Support, Supply }
    internal enum Stock { Grain, Gold, Horses, Wood, Metal, Stone, Parts, Siege, Carts }
    internal enum Risk { Interior, Low, Unknown, Guarded, High }
    internal sealed record Strength(int Troops, int Defense, int? Mobile);
    internal sealed record Exposure(Risk Level, int Remaining, int Strongest, int Unseen, int[] Borders);

    internal static Strength? Military(WorldState w, int faction, CityData c, FactionPolicy policy, int objective)
    {
        if (!w.CanFactionViewCity(faction, c.Id)) return null;
        int? mobile = null;
        if (c.OwnerFactionId == faction)
        {
            int flank = CouncilSiege.Flanks(w, faction, c, objective).Where(x => w.CanFactionViewCity(faction, x.Id))
                .Select(x => x.Troops).DefaultIfEmpty().Max();
            mobile = Math.Max(0, c.Troops - CouncilSiege.Reserve(policy, flank));
        }
        return new(c.Troops, c.Defense, mobile);
    }

    internal static Exposure? Threat(WorldState w, int faction, CityData city, FactionPolicy policy, int objective)
    {
        if (city.OwnerFactionId != faction) return null;
        var neighbors = CouncilSiege.Flanks(w, faction, city, objective);
        var known = neighbors.Where(x => w.CanFactionViewCity(faction, x.Id)).ToArray();
        int strongest = known.Select(x => x.Troops).DefaultIfEmpty().Max();
        int unseen = neighbors.Length - known.Length;
        int remaining = objective > 0 ? Math.Min(city.Troops, CouncilSiege.Reserve(policy, strongest)) : city.Troops;
        var risk = neighbors.Length == 0 ? Risk.Interior :
            remaining < policy.Garrison || strongest > remaining ? Risk.High :
            unseen > 0 ? Risk.Unknown : strongest * 2L >= remaining || neighbors.Length > 1 ? Risk.Guarded : Risk.Low;
        return new(risk, remaining, strongest, unseen, neighbors.Select(x => x.Id).ToArray());
    }

    internal static int? Inventory(WorldState w, int faction, CityData c, Stock stock) =>
        !w.CanFactionViewCity(faction, c.Id) ? null : stock switch
        {
            Stock.Grain => c.Food, Stock.Gold => c.Gold, Stock.Horses => c.Horses,
            Stock.Wood => c.Wood, Stock.Metal => c.Metal, Stock.Stone => c.Stone,
            Stock.Parts => c.Parts, Stock.Siege => c.RamCount + c.LadderCount + c.CatapultCount,
            Stock.Carts => c.SupplyCartCount, _ => null
        };
}
