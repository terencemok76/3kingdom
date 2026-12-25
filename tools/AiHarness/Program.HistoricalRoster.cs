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
        RunCampaignModeTests(mode => WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale, mode));
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        Assert(locale.GetLegacyCityName("Luoyang") == "洛陽" && locale.GetLegacyCityName("Custom") == "Custom",
            "Legacy map names fall back to authored English for unknown cities", "Luoyang/Custom");
        var roster = world.Officers;
        Assert(json.RootElement.GetProperty("characters").EnumerateArray().All(row =>
            world.GetOfficer(row.GetProperty("id").GetInt32())?.HistoricalDeathYear ==
                (row.TryGetProperty("death_year", out var year) ? year.GetInt32() : 0)),
            "All recorded and missing historical years match the roster", "Story 1");
        Assert(world.GetOfficer(230) is { HistoricalDeathYear: 226 } shang && shang.IsAliveIn(227) &&
            roster.All(o => o.HistoricalDeathYear == 0 || o.HistoricalDeathYear > o.BirthYear) &&
            roster.All(o => !o.IsDead && o.DeathYear == 0), "Historical years never initialize campaign deaths", "450 officers");
        Assert(world.GetOfficer(1)!.HistoricalDeathYear == 223 && world.GetOfficer(21)!.HistoricalDeathYear == 220 &&
            world.GetOfficer(41)!.HistoricalDeathYear == 252 && world.GetOfficer(66)!.IsAliveIn(185) &&
            new[] { 43, 80, 122, 173, 378 }.All(id => world.GetOfficer(id)!.HistoricalDeathYear == 0),
            "Historical rulers and unresolved biographies", "chronology and namesakes");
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
        Assert(world.Cities.Count == 48 && world.Cities.Select(c => c.StartingBonus).Distinct().Count() == 48 &&
            world.Cities.All(c => c.StartingBonus is { } b && b.Farm + b.Commercial + b.Defense == 12 &&
                c.Farm == 60 + b.Farm && c.Commercial == 60 + b.Commercial && c.Defense == 55 + b.Defense),
            "Every city receives its distinct starting bonus once", $"cities={world.Cities.Count}");
        var north = world.GetCity(41)!;
        var south = world.GetCity(48)!;
        Assert(north.NameZhHant == "北夷城" && south.NameZhHant == "南夷城" &&
            north.MapY < south.MapY && north.OwnerFactionId == 0 && south.OwnerFactionId == 0 &&
            north.OfficerIds.Count == 0 && south.OfficerIds.Count == 0 &&
            north.ResourceDeposits.Single().Type == StrategicResourceType.Wood &&
            north.Commercial > south.Commercial && south.Farm > north.Farm && south.Food > north.Food &&
            north.ConnectedCityIds.Order().SequenceEqual(new[] { 47, 48 }) &&
            south.ConnectedCityIds.SequenceEqual(new[] { 41 }) && world.GetCity(47)!.ConnectedCityIds.Contains(41) &&
            north.RoadTerrains[47] == RoadTerrain.Sea && south.RoadTerrains[41] == RoadTerrain.Plain,
            "Two neutral island cities with distinct economies", "Shanyue to Northern Yizhou to Southern Yizhou");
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

        RunOfficerLifeTests(WorldRepository.LoadScenarioFiles(Path.Combine(scenarios, "story1_scenario.json"), path,
            Path.Combine(scenarios, "map_locations.json"), Path.Combine(scenarios, "map_roads.json"), locale));
    }

    private static void RunCampaignModeTests(Func<CampaignMode, WorldState> load)
    {
        var repo = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        var file = Path.Combine(Path.GetTempPath(), $"campaign-mode-{Guid.NewGuid():N}.json");
        try
        {
            Assert(repo.LoadSaveSlotSummary(file, 1) is { Exists: false, Incompatible: false, CanLoad: false },
                "Absent slot is empty", "not incompatible");
            foreach (var mode in Enum.GetValues<CampaignMode>())
            {
                foreach (var offset in new int?[] { null, -1, 0, 1, 2, 3 })
                {
                    var campaign = load(mode);
                    var faction = campaign.Factions.First(f => !f.IsPlayer && f.OfficerIds.Count >= 3);
                    var ruler = campaign.GetOfficer(faction.RulerOfficerId)!;
                    ruler.BirthYear = campaign.Year - 40;
                    ruler.HistoricalDeathYear = (campaign.Year + offset) ?? 0;
                    foreach (var id in faction.OfficerIds)
                        campaign.GetOfficer(id)!.Loyalty = id == ruler.Id ? 50 : 100;
                    CreateServices(campaign).Ai.RunFactionAppointmentDecisions(faction.Id);
                    var expected = mode == CampaignMode.Historical && offset is >= 0 and <= 2;
                    Assert((faction.RulerOfficerId != ruler.Id) == expected &&
                        ruler.IsAliveIn(campaign.Year + 4) && ruler.DeathYear == 0,
                        "Historical year only affects early AI abdication", $"{mode}, offset={offset}");
                }
                var world = load(mode);
                Assert(world.Mode == mode && world.Factions.Sum(f => f.OfficerIds.Count) == 65 &&
                    world.Cities.Count(c => c.OwnerFactionId > 0) == 13, "Scenario mode and initial ownership", mode.ToString());
                world.Year = 186;
                world.Month = 1;
                var liao = world.GetOfficer(94)!;
                liao.HistoricalDeathYear = 185;
                var ye = world.GetCity(5)!;
                Assert(CampaignModeRules.PreferredDebutCity(world, liao)?.Id ==
                    (mode == CampaignMode.Historical ? 5 : (int?)null), "Scenario debut preference", mode.ToString());
                ye.OwnerFactionId = 1;
                Assert(CampaignModeRules.PreferredDebutCity(world, liao) == null, "Conquest cancels preference", mode.ToString());
                ye.OwnerFactionId = 4;
                // Keep the city's free slots open without depending on random initial placement.
                foreach (var o in world.Officers.Where(o => o.Id != liao.Id && !FreeOfficerMovement.IsEmployed(world, o)))
                {
                    o.CityId = 0;
                    o.FreeOfficerStayMonths = 5;
                }
                FreeOfficerMovement.Advance(world);
                Assert(FreeOfficerMovement.IsFreeOfficer(world, liao) &&
                    (mode != CampaignMode.Historical || liao.CityId == 5), "Debut remains free", mode.ToString());
                world.ActiveBattleCampaigns.Add(new() { Id = 7, BattleSnapshotJson = "{}" });
                foreach (bool battle in new[] { false, true })
                {
                    if (!repo.SaveGame(file, world, "Mode", 1, battle, battle ? 7 : 0)) throw new IOException(file);
                    var doc = repo.LoadSaveDocument(file);
                    var slot = repo.LoadSaveSlotSummary(file, 1);
                    Assert(doc?.FormatVersion == SaveGameData.CurrentVersion && doc.World.Mode == mode &&
                        slot.CanLoad && slot.Mode == mode && slot.IsCampaignBattleSave == battle,
                        "Mode persists in world and slot", $"{mode}, battle={battle}");
                }
            }
            foreach (var invalid in new[] { "{}", "{broken", """{"World":{"Mode":"Historical"}}""",
                """{"FormatVersion":999,"World":{"Mode":"Historical"}}""",
                """{"FormatVersion":1,"World":{}}""", """{"FormatVersion":1,"World":{"Mode":"Other"}}""" })
            {
                File.WriteAllText(file, invalid);
                Assert(repo.LoadSaveDocument(file) == null && repo.LoadSaveSlotSummary(file, 1) is
                    { Exists: true, Incompatible: true, CanLoad: false } && File.ReadAllText(file) == invalid,
                    "Unsupported save blocked without rewriting", invalid);
            }
        }
        finally { File.Delete(file); }
    }

    private static void RunOfficerLifeTests(WorldState world)
    {
        Assert(world.GetOfficer(138)!.Name == "Yan Pu" && world.GetOfficer(209)!.Name == "Liang Xing" &&
            world.GetOfficer(210)!.Name == "Cheng Yin" && world.GetOfficer(208)!.Name == "Yan Gang" &&
            new[] { 125, 126, 145, 149, 150, 173, 174 }.All(id => world.GetOfficer(id)!.Sex == "Female"),
            "Story 1 identity corrections", "three names, seven sex fields");
        var names = world.Officers.ToDictionary(o => o.NameZhHant);
        var wu = world.GetOfficer(173)!;
        Assert(world.GetOfficer(150)!.NameZhHant == "卞夫人" && !names.ContainsKey("卞氏") &&
            wu.NameZhHant == "吳夫人" && wu.Name == "Lady Wu" &&
            wu.RelationshipType.GetValueOrDefault("孫堅") == "family,non-blood" &&
            new[] { 41, 42, 58, 328, 425 }.All(id =>
                wu.RelationshipType.GetValueOrDefault(world.GetOfficer(id)!.NameZhHant) == "family,blood") &&
            FreeOfficerMovement.IsFreeOfficer(world, wu),
            "Lady Wu replaces the duplicate Lady Bian", "Story 1 #173, Sun family");
        Assert(world.Officers.All(o => o.RelationshipType.All(pair =>
            names.TryGetValue(pair.Key, out var related) && related.Id != o.Id &&
            related.RelationshipType.GetValueOrDefault(o.NameZhHant) == pair.Value)) &&
            world.GetOfficer(4)!.RelationshipType.GetValueOrDefault("諸葛瑾") == "family,blood",
            "All family links are reciprocal", "entire roster");

        // Hit Huang Zhong's natural death roll through the actual month transition.
        world.Year = 200;
        world.RandomSeed = Enumerable.Range(1, 100000).First(seed =>
            new Random(HashCode.Combine(seed, 200, 2, 7, 4703)).NextDouble() < 0.0015);
        var (turn, resolver, _) = CreateServices(world);
        var succession = TestHelpers.World(year: 200, month: 1);
        succession.RandomSeed = world.RandomSeed;
        succession.Cities.Add(TestHelpers.City(1, "Capital", 1, 1000, 1000, 1000, new[] { 7, 8 }, Array.Empty<int>()));
        succession.Factions.Add(TestHelpers.Faction(1, "Old", false, 7, new[] { 7, 8 }));
        var ruler = TestHelpers.Officer(7, "Old", 1);
        ruler.BirthYear = 148;
        var heir = TestHelpers.Officer(8, "Heir", 1);
        heir.BirthYear = 170;
        heir.NameZhHant = "繼任者";
        succession.Officers.AddRange(new[] { ruler, heir });
        CreateServices(succession).Turn.AdvanceMonth();
        Assert(ruler.IsDead && succession.GetFaction(1) is { RulerOfficerId: 8, NameEn: "Heir", NameZhHant: "繼任者" } &&
            OfficerAppointmentRules.HasAppointment(heir, OfficerAppointmentRules.Lord),
            "Natural ruler death updates lord and both faction names", "200/2");
        var huang = world.GetOfficer(7)!;
        Assert(FreeOfficerMovement.IsFreeOfficer(world, huang), "Natural death setup", "free before February");
        turn.AdvanceMonth();
        Assert(huang.IsDead && huang.DeathYear == 200 && huang.CityId == 0 &&
            !FreeOfficerMovement.IsFreeOfficer(world, huang), "Natural death immediately excludes free movement", "200/2");
        var faction = world.GetFaction(1)!;
        faction.OfficerIds.Add(huang.Id);
        Assert(!CommandOfficerAssignmentRules.CanReceiveOrder(world, huang) &&
            !OfficerSuccessionAndPrefectRules.GetSuccessionCandidates(world, faction, null).Contains(huang.Id),
            "Dead officer cannot take orders or succeed", "even with stale membership");
        faction.OfficerIds.Remove(huang.Id);
        var captive = world.GetOfficer(5)!;
        captive.CaptiveFactionId = 1;
        captive.JailedCityId = 1;
        captive.DisplacedRulerFactionId = 2;
        world.PendingCapturedOfficerRecords.Add(new() { OfficerId = 5, WinnerFactionId = 1, WinnerCityId = 1 });
        Assert(resolver.ResolveCapturedOfficerDisposition(1, 5, CapturedOfficerDisposition.Kill).Success &&
            captive.IsDead && captive.CaptiveFactionId == 0 && captive.DisplacedRulerFactionId == 0 &&
            !world.PendingCapturedOfficerRecords.Any(r => r.OfficerId == 5) &&
            !resolver.ResolveCapturedOfficerDisposition(1, 5, CapturedOfficerDisposition.Free).Success,
            "Executed captive cannot be released or reclaim a city", "pending decision cleared");
        var historical = world.GetOfficer(6)!;
        historical.HistoricalDeathYear = world.Year;
        var repo = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        var file = Path.Combine(Path.GetTempPath(), $"officer-life-{Guid.NewGuid():N}.json");
        try
        {
            if (!repo.SaveGame(file, world)) throw new IOException(file);
            var loaded = repo.LoadSavedGame(file)!;
            Assert(loaded.GetOfficer(7)!.IsDead && loaded.GetOfficer(5)!.IsDead &&
                FreeOfficerMovement.IsFreeOfficer(loaded, loaded.GetOfficer(6)!),
                "Save distinguishes actual deaths from biographical reference", "200");
            var services = CreateServices(loaded);
            for (int i = 0; i < 11; i++) services.Turn.AdvanceMonth();
            Assert(loaded.Year == 201 && new[] { 5, 7 }.All(id => loaded.GetOfficer(id)!.CityId == 0 &&
                !FreeOfficerMovement.IsFreeOfficer(loaded, loaded.GetOfficer(id)!)) &&
                loaded.GetOfficer(6)!.HistoricalDeathYear == 200 && loaded.GetOfficer(6)!.IsAliveIn(201),
                "Only campaign deaths affect survival across years", "201/1");

            loaded.GetOfficer(209)!.Name = "Yan Gang";
            loaded.GetOfficer(210)!.Name = "custom";
            loaded.GetOfficer(125)!.Sex = "Male";
            loaded.GetOfficer(4)!.RelationshipType.Clear();
            loaded.GetOfficer(7)!.HistoricalDeathYear = 0;
            WorldRepository.RefreshOfficerReferences(loaded, world.Officers);
            Assert(loaded.GetOfficer(209)!.Name == "Liang Xing" && loaded.GetOfficer(210)!.Name == "custom" &&
                loaded.GetOfficer(125)!.Sex == "Female" && loaded.GetOfficer(4)!.RelationshipType.ContainsKey("諸葛瑾") &&
                loaded.GetOfficer(7) is { IsDead: true, DeathYear: 200, HistoricalDeathYear: 220 },
                "Reference refresh preserves custom names and deaths", "Story 1");
        }
        finally { File.Delete(file); }
    }
}
