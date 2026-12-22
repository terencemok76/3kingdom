using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public sealed record LordPreview(CityData? MainCity, CityData[] Cities, OfficerData[] KeyOfficers,
    int[] Neighbors, int VacantCities, int Troops, int Gold, int Food, int Difficulty)
{
    public static LordPreview Create(WorldState world, FactionData faction)
    {
        var main = MainCityRules.FindMainCity(world, faction.Id);
        var cities = world.Cities.Where(c => c.OwnerFactionId == faction.Id)
            .OrderByDescending(c => c.Id == main?.Id).ThenBy(c => c.Id).ToArray();
        var borders = cities.SelectMany(c => c.ConnectedCityIds).Distinct()
            .Select(world.GetCity).OfType<CityData>().Where(c => c.OwnerFactionId != faction.Id).ToArray();
        var neighbors = borders.Select(c => c.OwnerFactionId).Where(id => id > 0).Distinct().OrderBy(id => id).ToArray();
        int vacant = borders.Count(c => c.OwnerFactionId <= 0);
        static int Ability(OfficerData o) => o.Leadership + o.Strength + o.Intelligence + o.Politics + o.Charm;
        var officers = faction.OfficerIds.Select(world.GetOfficer).OfType<OfficerData>()
            .OrderByDescending(Ability).ThenBy(o => o.Id).ToArray();
        var key = officers.Where(o => o.Id != faction.RulerOfficerId).Take(3).ToArray();
        int troops = cities.Sum(c => c.Troops), gold = cities.Sum(c => c.Gold), food = cities.Sum(c => c.Food);

        // Preview only. Compare border garrisons with available troops and cap each advantage.
        double pressure = borders.Where(c => c.OwnerFactionId > 0).Sum(c => c.Troops) / Math.Max(1d, troops);
        double strength = Math.Min(2, cities.Length - 1) + Math.Min(2, troops / 2500d)
            + Math.Min(1, gold / 2000d) + Math.Min(1, food / 4000d)
            + Math.Min(1, cities.Sum(c => c.Defense) / 200d)
            + Math.Min(2, officers.Length / 5d) + officers.Take(3).Sum(Ability) / 1050d
            + Math.Min(1, vacant * 0.4) - Math.Min(2, pressure * 0.6 + neighbors.Length * 0.25);
        int difficulty = strength switch { >= 8 => 1, >= 6 => 2, >= 4 => 3, >= 2 => 4, _ => 5 };
        return new(main, cities, key, neighbors, vacant, troops, gold, food, difficulty);
    }
}
