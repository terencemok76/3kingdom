using System.Text.Json;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunHistoricalRosterTests()
    {
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var scenarios = Path.Combine(data, "scenarios");
        var path = Path.Combine(data, "person", "officer_data.json");
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var world = WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale);
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        Assert(locale.GetLegacyCityName("Luoyang") == "洛陽" && locale.GetLegacyCityName("Custom") == "Custom",
            "Legacy map names fall back to authored English for unknown cities", "Luoyang/Custom");
        var roster = world.Officers;
        var additions = roster.Where(o => o.Id > 212).ToList();
        Assert(roster.Count == json.RootElement.GetProperty("count").GetInt32() &&
            roster.Select(o => o.Id).SequenceEqual(Enumerable.Range(1, 450)) &&
            roster.Select(o => o.NameZhHant).Distinct().Count() == roster.Count,
            "Official officer IDs and unique names", $"count={roster.Count}");
        Assert(json.RootElement.GetProperty("characters").EnumerateArray().Skip(212).All(o =>
            o.GetProperty("sanguozhi_volume").GetInt32() is >= 1 and <= 65 &&
            o.GetProperty("birth_year_estimated").ValueKind is JsonValueKind.True or JsonValueKind.False),
            "Source volume and birth year provenance", "new entries");
        Assert(additions.All(o => !string.IsNullOrWhiteSpace(o.Name) && !string.IsNullOrWhiteSpace(o.NameZhHant) &&
            o.BirthYear > 0 && roster.Count(r => r.Name == o.Name) == 1 &&
            new[] { o.Strength, o.Combat, o.Intelligence, o.Leadership, o.Politics, o.Charm, o.Loyalty, o.Ambition }
                .All(value => value is >= 1 and <= 100)), "Playable attributes and distinct English labels", "IDs 213–450");
        Assert(additions.All(o => o.RelationshipType.All(pair => roster.Any(r => r.Id != o.Id &&
            r.NameZhHant == pair.Key && r.RelationshipType.GetValueOrDefault(o.NameZhHant) == pair.Value))) &&
            OfficerRelationshipRules.HasFamilyRelationship(world.GetOfficer(57), world.GetOfficer(350)) &&
            OfficerRelationshipRules.HasFamilyRelationship(world.GetOfficer(54), world.GetOfficer(372)),
            "New family links resolve in both directions", "Zhuge Jin and Zhuge Ke, Ling Tong and Ling Cao");
        var assigned = world.Factions.SelectMany(f => f.OfficerIds).ToList();
        Assert(world.Cities.Count == 47 && world.Cities.Select(c => c.StartingBonus).Distinct().Count() == 47 &&
            world.Cities.All(c => c.StartingBonus is { } b && b.Farm + b.Commercial + b.Defense == 12 &&
                c.Farm == 60 + b.Farm && c.Commercial == 60 + b.Commercial && c.Defense == 55 + b.Defense),
            "Every city receives its distinct starting bonus once", $"cities={world.Cities.Count}");
        var rebels = world.Cities.Where(c => c.OwnerFactionId == 4).ToList();
        Assert(rebels.Select(c => c.Id).Order().SequenceEqual(new[] { 5, 15, 16 }) &&
            rebels.Sum(c => c.Troops) == 3500 && rebels.Sum(c => c.Gold) == 1500 &&
            rebels.Sum(c => c.Food) == 3400 && rebels.Sum(c => c.OfficerIds.Count) == 17 &&
            rebels.SelectMany(c => c.OfficerIds).Order().SequenceEqual(world.GetFaction(4)!.OfficerIds.Order()) &&
            new[] { 6, 7, 8, 11, 12 }.All(id => world.GetCity(id)?.OwnerFactionId == 0),
            "Yellow Turban starting positions and reserves", $"cities={rebels.Count}");
        Assert(assigned.Count == 65 && assigned.All(id => id <= 212) &&
            world.Cities.SelectMany(c => c.OfficerIds).Order().SequenceEqual(assigned.Order()),
            "Original starting appointments retained", $"assigned={assigned.Count}");
        var available = additions.Count(o => FreeOfficerMovement.IsFreeOfficer(world, o));
        Assert(available == 89 && roster.Count(o => FreeOfficerMovement.IsFreeOfficer(world, o)) == 144 &&
            additions.Where(o => o.BirthYear > 170).All(o => o.CityId == 0),
            "Adult newcomers enter the free pool", $"eligible={available}");
        var xuShu = world.GetOfficer(409)!;
        var startYear = world.Year;
        world.Year = 186;
        var tooYoung = !FreeOfficerMovement.IsFreeOfficer(world, xuShu);
        world.Year++;
        Assert(xuShu.NameZhHant == "徐庶" && tooYoung && FreeOfficerMovement.IsFreeOfficer(world, xuShu),
            "New officer enters free pool at age 14", "Xu Shu in 187");
        world.Year = startYear;
        var capital = world.GetCity(1)!;
        Assert(world.Cities.All(c => c.ConnectedCityIds.All(id => c.RoadTerrains.ContainsKey(id) &&
            world.GetCity(id)!.RoadTerrains[c.Id] == c.RoadTerrains[id])) &&
            world.Cities.SelectMany(c => c.RoadTerrains.Values).Distinct().Count() == 4,
            "All official road terrains are symmetric", "plain, mountain, river and sea");
        capital.DevelopmentDirection = CityDevelopmentDirection.Logistics;
        capital.HasMerchant = true;
        MarketRules.EnsureMarketInitialized(capital);
        capital.Parts = 8;
        capital.PartsProgress = 3;
        capital.Raided = true;
        capital.PendingMarketTrades.Add(new(1, MarketProductType.Food, false, 100, 700));
        var repo = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        var save = Path.Combine(Path.GetTempPath(), $"roster-{Guid.NewGuid():N}.json");
        try
        {
            foreach (var (size, lastName) in new[] { (450, "留贊"), (350, "諸葛恪"), (212, "曹豹") })
            {
                roster.RemoveAll(o => o.Id > size);
                var loaded = repo.SaveGame(save, world, "Roster", 1) ? repo.LoadSavedGame(save) : null;
                Assert(loaded?.GetCity(1) is { Raided: true } restored && restored.StartingBonus == capital.StartingBonus &&
                    restored.Farm == capital.Farm && restored.DevelopmentDirection == CityDevelopmentDirection.Logistics &&
                    restored.RoadTerrains[4] == RoadTerrain.Mountain && restored.MarketPriceReasons.Count == 6 &&
                    restored.Parts == 8 && restored.PartsProgress == 3 && restored.LastPartsBuyPrice == capital.LastPartsBuyPrice &&
                    restored.MerchantPartsStock == capital.MerchantPartsStock && restored.LastFoodBuyPrice == capital.LastFoodBuyPrice && restored.PendingMarketTrades.SequenceEqual(capital.PendingMarketTrades),
                    "Save retains trade, raid and starting values without reapplying bonuses", $"size={size}");
                Assert(loaded?.Officers.Count == size && loaded.GetOfficer(212)?.NameZhHant == "曹豹" &&
                    loaded.GetOfficer(size)?.NameZhHant == lastName && loaded.GetOfficer(size + 1) == null,
                    "Save preserves campaign roster", $"size={size}");
            }
        }
        finally { File.Delete(save); }
    }
}
