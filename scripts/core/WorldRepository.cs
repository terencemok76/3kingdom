using System.Collections.Generic;
using System.Linq;
using File = System.IO.File;
using Directory = System.IO.Directory;
using Path = System.IO.Path;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public class WorldRepository
{
    private const int MinimumOfficerJoinAge = 14;
    private const string MapLocationsPath = "res://data/scenarios/map_locations.json";
    private const string MapRoadsPath = "res://data/scenarios/map_roads.json";
    private const string OfficerDataDirectoryPath = "res://data/person";
    private const string DefaultOfficerDataPath = "res://data/person/officer_data.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };

    // The live game reloads authored relationship data when opening a save so
    // development-data edits apply to existing campaigns.  The logic harness
    // runs as a plain .NET process, however, and must not call Godot's native
    // FileAccess API without an initialized engine.
    private readonly bool _refreshOfficerReferenceDataOnLoad;

    private readonly LocalizationService? _localization;

    public WorldRepository(bool refreshOfficerReferenceDataOnLoad = true, LocalizationService? localization = null)
    {
        _refreshOfficerReferenceDataOnLoad = refreshOfficerReferenceDataOnLoad;
        _localization = localization;
    }

    public WorldState? LoadScenario(string path, CampaignMode mode = CampaignMode.NonHistorical, bool applyWorkshop = true)
    {
        if (!FileAccess.FileExists(path))
        {
            GD.PushError($"Scenario file missing: {path}");
            return null;
        }

        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        var json = file.GetAsText();
        var world = JsonSerializer.Deserialize<WorldState>(json, JsonOptions);
        if (world == null)
        {
            return null;
        }

        ActivateStory(world.StoryId);
        world.Mode = mode;
        world.StorySeed ??= System.Random.Shared.Next();
        LoadOfficerData(world, path);
        if (FileAccess.FileExists(MapLocationsPath))
            ApplyMapLocations(world, FileAccess.GetFileAsString(MapLocationsPath),
                FileAccess.FileExists(MapRoadsPath) ? FileAccess.GetFileAsString(MapRoadsPath) : null,
                message => GD.PushWarning(message), _localization);
        EnsureCityResourceDeposits(world);
        if (applyWorkshop) ScenarioWorkshop.Apply(world);
        world.CampaignStartMonth = world.Year * 12 + world.Month;
        return world;
    }

    private void ActivateStory(string id)
    {
        if (StoryContent.Current.Scenario == id) return;
        var text = _localization;
        if (text == null && _refreshOfficerReferenceDataOnLoad)
        {
            text = new LocalizationService();
            text.Load();
        }
        StoryContent.Select(id, text);
    }

    // Plain .NET simulations share the game's parsers and initialization without native Godot file APIs.
    internal static WorldState LoadScenarioFiles(string scenario, string officers, string locations, string roads, LocalizationService locale,
        CampaignMode mode = CampaignMode.NonHistorical)
    {
        var world = JsonSerializer.Deserialize<WorldState>(File.ReadAllText(scenario), JsonOptions)
            ?? throw new System.IO.InvalidDataException(scenario);
        StoryContent.Select(world.StoryId, null);
        world.Mode = mode;
        ApplyOfficerData(world, File.ReadAllText(officers), officers, Fail);
        ApplyMapLocations(world, File.ReadAllText(locations), File.ReadAllText(roads), Fail, locale);
        EnsureCityResourceDeposits(world);
        world.CampaignStartMonth = world.Year * 12 + world.Month;
        return world;

        static void Fail(string message) => throw new System.IO.InvalidDataException(message);
    }

    public bool SaveGame(string path, WorldState world, string description = "", int slotIndex = 0, bool isCampaignBattleSave = false, int battleCampaignId = 0)
    {
        var resolvedPath = ResolveWritablePath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath))
        {
            return false;
        }

        var directory = Path.GetDirectoryName(resolvedPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (world.History != null) CampaignHistory.Record(world);
        var document = new SaveGameData
        {
            FormatVersion = SaveGameData.CurrentVersion,
            SlotIndex = slotIndex,
            Description = description.Trim(),
            SavedAtUtc = DateTime.UtcNow.ToString("O"),
            IsCampaignBattleSave = isCampaignBattleSave,
            BattleCampaignId = isCampaignBattleSave ? battleCampaignId : 0,
            World = world
        };
        var json = JsonSerializer.Serialize(document, JsonOptions);
        File.WriteAllText(resolvedPath, json);
        return true;
    }

    public WorldState? LoadSavedGame(string path)
    {
        return LoadSaveDocument(path)?.World;
    }

    public SaveGameData? LoadSaveDocument(string path) => LoadSaveDocument(path, out _);

    public SaveGameData? LoadSaveDocument(string path, out bool incompatible, bool activate = true)
    {
        incompatible = false;
        var resolvedPath = ResolveWritablePath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath) || !File.Exists(resolvedPath))
        {
            return null;
        }

        incompatible = true;
        SaveGameData? document;
        try
        {
            var bytes = File.ReadAllBytes(resolvedPath);
            using var json = JsonDocument.Parse(bytes);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty(nameof(SaveGameData.FormatVersion), out var version) ||
                version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) ||
                number != SaveGameData.CurrentVersion ||
                !root.TryGetProperty(nameof(SaveGameData.World), out var world) || world.ValueKind != JsonValueKind.Object ||
                !world.TryGetProperty(nameof(WorldState.Mode), out var mode) || mode.ValueKind != JsonValueKind.String ||
                mode.GetString() is not (nameof(CampaignMode.Historical) or nameof(CampaignMode.NonHistorical)))
                return null;
            document = root.Deserialize<SaveGameData>(JsonOptions);
            // Reopening the same pre-history save must not create a new campaign each time.
            if (document?.World is { History: null } legacy)
                legacy.History = new CampaignHistory
                {
                    CampaignId = new Guid(System.Security.Cryptography.SHA256.HashData(bytes).AsSpan(0, 16))
                };
            if (document?.World?.ImperialCourt is { } court &&
                world.TryGetProperty(nameof(WorldState.ImperialCourt), out var savedCourt) &&
                !savedCourt.TryGetProperty(nameof(ImperialCourtData.OfficeScale), out _))
                CourtOfficeRules.UpgradeFourRanks(court);
        }
        catch (JsonException) { return null; }
        if (document?.World == null || !Enum.IsDefined(document.World.Mode)) return null;
        if (activate) ActivateStory(document.World.StoryId);
        NormalizeLoadedWorld(document.World);
        foreach (var f in document.World.Factions)
            if (f.LastAnnualPlan is { Objectives.Length: 0 } p && p.Year == document.World.Year)
                f.LastAnnualPlan = p with { Objectives = AnnualMissions.Assign(document.World, f, p.CityId,
                    p.Domestic, p.Baseline, p.Target) };
        if (_refreshOfficerReferenceDataOnLoad) RefreshOfficerRelationshipData(document.World);
        incompatible = false;
        return document;
    }

    public SaveSlotSummary LoadSaveSlotSummary(string path, int slotIndex)
    {
        var document = LoadSaveDocument(path, out var incompatible, activate: false);
        return incompatible
            ? new SaveSlotSummary { SlotIndex = slotIndex, Exists = true, Incompatible = true }
            : BuildSaveSlotSummary(document, slotIndex, _localization);
    }

    public static SaveSlotSummary BuildSaveSlotSummary(SaveGameData? document, int slotIndex, LocalizationService? localization = null)
    {
        if (document?.World == null)
        {
            return new SaveSlotSummary
            {
                SlotIndex = slotIndex,
                Exists = false
            };
        }

        var battleCampaign = document.IsCampaignBattleSave == false ? null : document.World.ActiveBattleCampaigns.FirstOrDefault(campaign =>
            campaign.Stage != CampaignStage.Resolved &&
            (document.BattleCampaignId == 0 || document.BattleCampaignId == campaign.Id) &&
            !string.IsNullOrWhiteSpace(campaign.BattleSnapshotJson));
        var attacker = document.World.GetFaction(battleCampaign?.AttackerFactionId ?? 0);
        string AttackerFallback(GameLanguage language) => battleCampaign?.AttackerFactionId == 0
            ? localization?.TForLanguage(language, "faction.bandits") ?? "Bandits"
            : string.Empty;
        var defender = document.World.GetFaction(battleCampaign?.DefenderFactionId ?? 0);
        var location = document.World.GetCity(battleCampaign?.TargetCityId ?? 0);
        var playerFaction = document.World.Factions.FirstOrDefault(faction => faction.IsPlayer);
        var playerRuler = document.World.GetOfficer(playerFaction?.RulerOfficerId ?? 0);
        return new SaveSlotSummary
        {
            SlotIndex = slotIndex,
            Exists = true,
            Description = document.Description,
            SavedAtUtc = document.SavedAtUtc,
            StoryNameEn = document.World.StoryNameEn,
            Mode = document.World.Mode,
            StoryNameZhHant = document.World.StoryNameZhHant,
            Year = document.World.Year,
            Month = document.World.Month,
            IsCampaignBattleSave = battleCampaign != null,
            BattleAttackerNameEn = attacker?.NameEn ?? AttackerFallback(GameLanguage.English),
            BattleAttackerNameZhHant = attacker?.NameZhHant ?? AttackerFallback(GameLanguage.TraditionalChinese),
            BattleDefenderNameEn = defender?.NameEn ?? string.Empty,
            BattleDefenderNameZhHant = defender?.NameZhHant ?? string.Empty,
            BattleLocationNameEn = location?.NameEn ?? location?.Name ?? string.Empty,
            BattleLocationNameZhHant = location?.NameZhHant ?? location?.Name ?? string.Empty,
            PlayerRulerNameEn = playerRuler?.Name ?? string.Empty,
            PlayerRulerNameZhHant = !string.IsNullOrWhiteSpace(playerRuler?.NameZhHant) ? playerRuler.NameZhHant : playerRuler?.Name ?? string.Empty
        };
    }

    internal static AtlasCity[] HistoricalLocations()
    {
        if (!FileAccess.FileExists(MapLocationsPath)) return [];
        var map = JsonSerializer.Deserialize<MapLocationDocument>(FileAccess.GetFileAsString(MapLocationsPath), JsonOptions);
        if (map == null) return [];
        return (map.Locations.Count > 0 ? map.Locations : map.Cities).Select((c, i) =>
            new AtlasCity(c.Id > 0 ? c.Id : i + 1, c.X + (map.MapMetadata?.MapBorderX ?? 0),
                c.Y + (map.MapMetadata?.MapBorderY ?? 0), c.NameChi, c.NameEn)).ToArray();
    }

    private static void ApplyMapLocations(WorldState world, string json, string? roads, Action<string> warn, LocalizationService? locale)
    {
        var mapDoc = JsonSerializer.Deserialize<MapLocationDocument>(json, JsonOptions);
        if (mapDoc == null)
        {
            return;
        }

        var sourceLocations = mapDoc.Locations;
        if (sourceLocations.Count == 0)
        {
            sourceLocations = mapDoc.Cities;
        }

        if (sourceLocations.Count == 0)
        {
            return;
        }

        var borderOffsetX = mapDoc.MapMetadata?.MapBorderX ?? 0.0f;
        var borderOffsetY = mapDoc.MapMetadata?.MapBorderY ?? 0.0f;
        var nextCityId = 1;
        var cities = new List<CityData>();
        foreach (var entry in sourceLocations)
        {
            var nameEn = !string.IsNullOrWhiteSpace(entry.NameEn)
                ? entry.NameEn.Trim()
                : ExtractMapCityName(entry.Name);
            var nameZh = !string.IsNullOrWhiteSpace(entry.NameChi)
                ? entry.NameChi.Trim()
                : locale?.GetLegacyCityName(nameEn) ?? nameEn;

            if (string.IsNullOrWhiteSpace(nameEn) && string.IsNullOrWhiteSpace(nameZh))
            {
                continue;
            }

            var cityId = entry.Id > 0 ? entry.Id : nextCityId;

            var city = new CityData
            {
                Id = cityId,
                Name = !string.IsNullOrWhiteSpace(nameZh) ? nameZh : nameEn,
                NameEn = nameEn,
                NameZhHant = nameZh,
                OwnerFactionId = 0,
                Gold = 700,
                Food = 1300,
                Horses = 120,
                Population = 45000,
                Troops = 1400,
                HasBowWorkshop = false,
                HasSiegeWorkshop = false,
                StartingBonus = entry.StartingBonus,
                Farm = 60 + (entry.StartingBonus?.Farm ?? 0),
                Commercial = 60 + (entry.StartingBonus?.Commercial ?? 0),
                Defense = 55 + (entry.StartingBonus?.Defense ?? 0),
                Loyalty = 70,
                MapX = entry.X + borderOffsetX,
                MapY = entry.Y + borderOffsetY
            };

            cities.Add(city);
            if (cityId >= nextCityId)
            {
                nextCityId = cityId + 1;
            }
        }

        BuildDefinedConnections(cities, roads, warn);
        world.Cities = cities;
        SetupInitialOwnershipAndOfficers(world);
    }

    private static void BuildDefinedConnections(List<CityData> cities, string? json, Action<string> warn, bool terrainOnly = false)
    {
        if (!terrainOnly)
        {
            foreach (var city in cities)
            {
                city.ConnectedCityIds.Clear();
                city.RoadTerrains.Clear();
            }
        }

        if (json == null)
        {
            warn($"Map roads file missing: {MapRoadsPath}");
            return;
        }

        MapRoadDocument? roadDoc;
        try
        {
            roadDoc = JsonSerializer.Deserialize<MapRoadDocument>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            warn($"Map roads file could not be parsed: {MapRoadsPath} ({ex.Message})");
            return;
        }

        if (roadDoc?.Roads == null || roadDoc.Roads.Count == 0)
        {
            warn($"Map roads file contains no road entries: {MapRoadsPath}");
            return;
        }

        var cityByName = new Dictionary<string, CityData>(StringComparer.Ordinal);
        foreach (var city in cities)
        {
            RegisterCityRoadName(cityByName, city.NameZhHant, city);
            RegisterCityRoadName(cityByName, city.Name, city);
        }

        foreach (var road in roadDoc.Roads)
        {
            var node1 = road.Node1.Trim();
            var node2 = road.Node2.Trim();
            if (string.IsNullOrWhiteSpace(node1) || string.IsNullOrWhiteSpace(node2))
            {
                continue;
            }

            if (!cityByName.TryGetValue(node1, out var cityA))
            {
                warn($"Map road references unknown city: {node1}");
                continue;
            }

            if (!cityByName.TryGetValue(node2, out var cityB))
            {
                warn($"Map road references unknown city: {node2}");
                continue;
            }

            if (!terrainOnly) AddBidirectionalConnection(cityA, cityB);
            if (!cityA.ConnectedCityIds.Contains(cityB.Id) || !cityB.ConnectedCityIds.Contains(cityA.Id)) continue;
            cityA.RoadTerrains[cityB.Id] = cityB.RoadTerrains[cityA.Id] = road.Terrain;
        }
    }

    private static void AddBidirectionalConnection(CityData a, CityData b)
    {
        if (!a.ConnectedCityIds.Contains(b.Id))
        {
            a.ConnectedCityIds.Add(b.Id);
        }

        if (!b.ConnectedCityIds.Contains(a.Id))
        {
            b.ConnectedCityIds.Add(a.Id);
        }
    }

    private static void SetupInitialOwnershipAndOfficers(WorldState world)
    {
        foreach (var city in world.Cities)
        {
            city.OwnerFactionId = 0;
            city.OfficerIds.Clear();
        }

        foreach (var officer in world.Officers)
        {
            officer.CityId = 0;
        }

        ApplyCityStarts(world, world.CityStarts);
        foreach (var city in world.Cities)
        {
            city.EnsureTroopTypesInitialized();
        }

        foreach (var faction in world.Factions)
        {
            faction.OfficerIds.Clear();
        }

        ApplyFactionStarts(world, world.FactionStarts);
        EnsureFactionRulersAssigned(world);
        FreeOfficerMovement.InitializeLocations(world);
    }

    private static void NormalizeLoadedWorld(WorldState world)
    {
        world.Cities ??= new List<CityData>();
        // Saves embed the map coordinates. Leave relocated or custom cities alone.
        if (world.GetCity(9) is { MapX: 705, MapY: 362 } luoyang &&
            (luoyang.NameZhHant == "洛陽" || luoyang.NameEn == "Luoyang" || luoyang.Name == "洛陽"))
        {
            luoyang.MapX = 751;
            luoyang.MapY = 352;
        }
        world.Officers ??= new List<OfficerData>();
        world.Items ??= new List<ItemData>();
        world.Factions ??= new List<FactionData>();
        world.DiplomacyRelations ??= new List<DiplomacyRelationData>();
        world.CityStarts ??= new List<CityStartData>();
        world.FactionStarts ??= new List<FactionStartData>();
        world.PendingCommands ??= new List<PendingCommandData>();
        world.InternalAffairsSchedules ??= new List<InternalAffairsScheduleData>();
        world.CityIntelRecords ??= new List<WorldState.CityIntelData>();
        world.OfficerIntelRecords ??= new List<WorldState.OfficerIntelData>();
        world.OfficerAffectionRecords ??= new List<WorldState.OfficerAffectionData>();
        world.CovertOfficerRecords ??= new List<WorldState.CovertOfficerData>();
        world.PendingSuccessionRecords ??= new List<WorldState.PendingSuccessionData>();
        world.PendingCapturedOfficerRecords ??= new List<WorldState.PendingCapturedOfficerData>();
        world.MonthlyReports ??= new();
        world.BattleReports ??= new List<WorldState.BattleReportData>();
        foreach (var report in world.BattleReports)
        {
            report.OfficerRecords ??= new();
            report.ParticipantContributions ??= new List<WorldState.BattleParticipantContributionData>();
        }
        world.ActiveBattleCampaigns ??= new List<ActiveBattleCampaignData>();
        world.PrewarAllianceRequests ??= new List<PrewarAllianceRequestData>();

        foreach (var campaign in world.ActiveBattleCampaigns)
        {
            campaign.OfficerRecords ??= new();
            campaign.Teams ??= new List<CampaignBattleTeamData>();
            campaign.Participants ??= new List<BattleParticipantData>();
            campaign.Reinforcements ??= new List<ReinforcementOrderData>();
            campaign.Invitations ??= new List<BattleInvitationData>();
            foreach (var reinforcement in campaign.Reinforcements)
            {
                reinforcement.Teams ??= new List<CampaignBattleTeamData>();
            }
        }

        foreach (var city in world.Cities)
        {
            city.OfficerIds ??= new List<int>();
            city.ConnectedCityIds ??= new List<int>();
            city.ResourceDeposits ??= new List<CityResourceDepositData>();
            city.EnsureTroopTypesInitialized();
        }

        EnsureCityResourceDeposits(world);

        foreach (var faction in world.Factions)
            faction.OfficerIds ??= new List<int>();

        foreach (var officer in world.Officers)
        {
            OfficerAppointmentRules.NormalizeOfficer(officer);
            if (officer.IsDead)
                OfficerAvailabilityRules.ClearInactiveOfficerState(world, officer);
            // Older campaign settlements could leave a captured governor or
            // chancellor holding office. A captive cannot serve an appointment.
            if (officer.CaptiveFactionId > 0)
                officer.Appointments.Clear();
        }

        foreach (var faction in world.Factions)
        {
            if (world.GetOfficer(faction.ChancellorOfficerId)?.CaptiveFactionId > 0)
                faction.ChancellorOfficerId = 0;
            if (world.GetOfficer(faction.ChiefStrategistOfficerId)?.CaptiveFactionId > 0)
                faction.ChiefStrategistOfficerId = 0;
            var chief = world.GetOfficer(faction.ChiefStrategistOfficerId);
            if (chief != null && faction.OfficerIds.Contains(chief.Id))
                OfficerAppointmentRules.RemoveAppointment(chief, OfficerAppointmentRules.Strategist);
        }

        EnsureFactionRulersAssigned(world);
    }

    private static void RegisterCityRoadName(Dictionary<string, CityData> cityByName, string name, CityData city)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var trimmedName = name.Trim();
        if (!cityByName.ContainsKey(trimmedName))
        {
            cityByName[trimmedName] = city;
        }
    }

    private static string ResolveWritablePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        return path.StartsWith("user://", System.StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("res://", System.StringComparison.OrdinalIgnoreCase)
            ? ProjectSettings.GlobalizePath(path)
            : Path.GetFullPath(path);
    }

    internal static IReadOnlyList<OfficerData> LoadGalleryRoster()
    {
        var raw = FileAccess.GetFileAsString(DefaultOfficerDataPath);
        return JsonSerializer.Deserialize<OfficerDatasetDocument>(raw, JsonOptions)?.Characters
            ?? new List<OfficerData>();
    }

    private static void LoadOfficerData(WorldState world, string scenarioPath)
    {
        var officerDataPath = ResolveOfficerDataPath(world, scenarioPath);
        if (string.IsNullOrWhiteSpace(officerDataPath) || !FileAccess.FileExists(officerDataPath))
        {
            GD.PushWarning($"Officer dataset missing for story: {world.StoryId}");
            return;
        }

        using var file = FileAccess.Open(officerDataPath, FileAccess.ModeFlags.Read);
        ApplyOfficerData(world, file.GetAsText(), officerDataPath, message => GD.PushWarning(message));
    }

    private static void ApplyOfficerData(WorldState world, string raw, string officerDataPath, Action<string> warn)
    {
        var document = JsonSerializer.Deserialize<OfficerDatasetDocument>(raw, JsonOptions);
        if (document?.Characters == null || document.Characters.Count == 0)
        {
            warn($"Officer dataset could not be parsed: {officerDataPath}");
            return;
        }

        world.Officers = document.Characters;
        foreach (var officer in world.Officers)
        {
            if (world.InitialDeadOfficerIds?.Contains(officer.Id) == true) officer.IsDead = true;
            if (world.InitialOfficerLoyalty?.TryGetValue(officer.Id, out int loyalty) == true)
                officer.Loyalty = Math.Clamp(loyalty, 0, 100);
            OfficerAppointmentRules.NormalizeOfficer(officer);
        }
        world.InitialOfficerLoyalty = null;
        world.InitialDeadOfficerIds = null;
    }

    // Officer relationships are development-authored reference data. Save
    // files keep campaign state, but refresh this field for every load so data
    // edits apply to existing development saves too.
    private static void RefreshOfficerRelationshipData(WorldState world)
    {
        var officerDataPath = ResolveOfficerDataPath(world, string.Empty);
        if (string.IsNullOrWhiteSpace(officerDataPath) || !FileAccess.FileExists(officerDataPath))
        {
            return;
        }

        using var file = FileAccess.Open(officerDataPath, FileAccess.ModeFlags.Read);
        var document = JsonSerializer.Deserialize<OfficerDatasetDocument>(file.GetAsText(), JsonOptions);
        if (document?.Characters == null || document.Characters.Count == 0)
        {
            GD.PushWarning($"Officer relationship data could not be parsed: {officerDataPath}");
            return;
        }

        RefreshOfficerReferences(world, document.Characters);
    }

    internal static void RefreshOfficerReferences(WorldState world, IEnumerable<OfficerData> references)
    {
        var byId = references
            .GroupBy(officer => officer.Id)
            .ToDictionary(group => group.Key, group => group.Last());
        foreach (var officer in world.Officers)
        {
            if (officer.IsCustomRuler || !byId.TryGetValue(officer.Id, out var reference)) continue;
            // Story 1 used two IDs for Lady Bian. Keep #173's campaign progress
            // and references intact when replacing the duplicate with Lady Wu.
            if (world.StoryId == "yellow_turban_rebellion" && officer.Id == 173 &&
                officer.NameZhHant == "卞氏" && reference.NameZhHant == "吳夫人")
            {
                officer.NameZhHant = reference.NameZhHant;
                if (officer.Name == "Bianshi") officer.Name = reference.Name;
                if (officer.BirthYear == 161) officer.BirthYear = reference.BirthYear;
            }
            officer.HistoricalDeathYear = reference.HistoricalDeathYear;
            officer.RelationshipType = new Dictionary<string, string>(reference.RelationshipType);
            // Only repair known Story 1 mislabels, preserving custom names and campaign attributes.
            if (world.StoryId != "yellow_turban_rebellion" || officer.NameZhHant != reference.NameZhHant) continue;
            if ((officer.Id, officer.Name) is (138, "Yan Wen") or (209 or 210, "Yan Gang"))
                officer.Name = reference.Name;
            if (officer.Sex == "Male" && officer.Id is 125 or 126 or 145 or 149 or 150 or 173 or 174)
                officer.Sex = reference.Sex;
        }
        foreach (var renamed in world.Officers.Where(o => o.IsRenamedRuler))
            if (byId.TryGetValue(renamed.Id, out var original))
                OfficerRelationshipRules.RebindName(world, original, renamed.NameZhHant);
    }

    private static string ResolveOfficerDataPath(WorldState world, string scenarioPath)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(world.StoryId))
        {
            candidates.Add($"{OfficerDataDirectoryPath}/officer_{world.StoryId}.json");
        }

        var scenarioFileName = Path.GetFileNameWithoutExtension(scenarioPath);
        if (!string.IsNullOrWhiteSpace(scenarioFileName))
        {
            candidates.Add($"{OfficerDataDirectoryPath}/officer_{scenarioFileName}.json");
        }

        candidates.Add(DefaultOfficerDataPath);

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (FileAccess.FileExists(candidate))
            {
                return candidate;
            }
        }

        return string.Empty;
    }

    private static void ApplyCityStarts(WorldState world, List<CityStartData> cityStarts)
    {
        foreach (var cityStart in cityStarts)
        {
            var city = world.GetCity(cityStart.CityId);
            if (city == null)
            {
                continue;
            }

            city.OwnerFactionId = cityStart.OwnerFactionId;
            city.Gold = cityStart.Gold;
            city.Food = cityStart.Food;
            city.Horses = cityStart.Horses;
            city.Wood = Math.Max(0, cityStart.Wood);
            city.Metal = Math.Max(0, cityStart.Metal);
            city.Stone = Math.Max(0, cityStart.Stone);
            city.Parts = Math.Clamp(cityStart.Parts, 0, MarketRules.GetCapacity(city, MarketProductType.Parts));
            city.PartsProgress = ConstructionRules.IsAtMaximumLevel(city, ConstructionProjectType.Parts) ? 0 :
                Math.Clamp(cityStart.PartsProgress, 0, ConstructionRules.GetRequiredPointsForNextValue(ConstructionProjectType.Parts, city.Parts));
            city.Population = cityStart.Population > 0 ? cityStart.Population : city.Population;
            city.Troops = cityStart.Troops;
            city.InfantryTroops = cityStart.InfantryTroops;
            city.SpearmanTroops = cityStart.SpearmanTroops;
            city.CavalryTroops = cityStart.CavalryTroops;
            city.ArcherTroops = cityStart.ArcherTroops;
            city.CrossbowTroops = cityStart.CrossbowTroops;
            city.SiegeTroops = cityStart.SiegeTroops;
            city.BowWorkshopLevel = cityStart.BowWorkshopLevel;
            city.BowWorkshopProgress = cityStart.BowWorkshopProgress;
            city.MarketLevel = Math.Clamp(cityStart.MarketLevel, 0, ConstructionRules.GetMaximumLevel(ConstructionProjectType.Market));
            city.MarketProgress = city.MarketLevel > 0 ? 0 : Math.Max(0, cityStart.MarketProgress);
            city.SiegeWorkshopLevel = cityStart.SiegeWorkshopLevel;
            city.SiegeWorkshopProgress = cityStart.SiegeWorkshopProgress;
            city.HorsePastureLevel = cityStart.HorsePastureLevel;
            city.HorsePastureProgress = cityStart.HorsePastureProgress;
            city.ResourceDepotLevel = cityStart.ResourceDepotLevel;
            city.ResourceDepotProgress = cityStart.ResourceDepotProgress;
            city.GranaryLevel = cityStart.GranaryLevel;
            city.GranaryProgress = cityStart.GranaryProgress;
            city.HorseStableLevel = cityStart.HorseStableLevel;
            city.HorseStableProgress = cityStart.HorseStableProgress;
            city.RamCount = cityStart.RamCount;
            city.RamProgress = cityStart.RamProgress;
            city.CatapultCount = cityStart.CatapultCount;
            city.CatapultProgress = cityStart.CatapultProgress;
            city.LadderCount = cityStart.LadderCount;
            city.LadderProgress = cityStart.LadderProgress;
            city.SupplyCartCount = cityStart.SupplyCartCount;
            city.SupplyCartProgress = cityStart.SupplyCartProgress;
            city.HasBowWorkshop = cityStart.HasBowWorkshop;
            city.HasSiegeWorkshop = cityStart.HasSiegeWorkshop;
            if (cityStart.ResourceDeposits?.Count > 0)
            {
                city.ResourceDeposits = cityStart.ResourceDeposits;
            }
            city.EnsureTroopTypesInitialized();

            foreach (var officerId in cityStart.OfficerIds)
            {
                if (!IsOfficerOldEnoughToJoin(world, officerId))
                {
                    continue;
                }

                AssignOfficerToCity(world, officerId, city.Id);
            }
        }
    }

    private static void EnsureCityResourceDeposits(WorldState world)
    {
        foreach (var city in world.Cities)
        {
            ResourceRules.EnsureCityDeposits(city);
        }
    }

    private static void ApplyFactionStarts(WorldState world, List<FactionStartData> factionStarts)
    {
        foreach (var factionStart in factionStarts)
        {
            var faction = world.GetFaction(factionStart.FactionId);
            if (faction == null)
            {
                continue;
            }

            foreach (var cityId in factionStart.CityIds)
            {
                var city = world.GetCity(cityId);
                if (city != null)
                {
                    city.OwnerFactionId = factionStart.FactionId;
                }
            }

            var primaryCityId = factionStart.CityIds.Count > 0 ? factionStart.CityIds[0] : 0;
            var officerIds = new List<int>(factionStart.OfficerIds);
            if (faction.RulerOfficerId > 0 && !officerIds.Contains(faction.RulerOfficerId))
            {
                officerIds.Insert(0, faction.RulerOfficerId);
            }

            foreach (var officerId in officerIds)
            {
                if (!IsOfficerOldEnoughToJoin(world, officerId))
                {
                    continue;
                }

                if (!faction.OfficerIds.Contains(officerId))
                {
                    faction.OfficerIds.Add(officerId);
                }

                var officer = world.GetOfficer(officerId);
                if (officer == null)
                {
                    continue;
                }

                if (primaryCityId > 0)
                {
                    var officerCity = world.GetCity(officer.CityId);
                    var isInFactionCity = officerCity != null && factionStart.CityIds.Contains(officerCity.Id);
                    if (!isInFactionCity)
                    {
                        AssignOfficerToCity(world, officerId, primaryCityId);
                    }
                }
            }
        }
    }

    private static void AssignOfficerToCity(WorldState world, int officerId, int cityId)
    {
        var officer = world.GetOfficer(officerId);
        var targetCity = world.GetCity(cityId);
        if (officer == null || targetCity == null)
        {
            return;
        }

        if (officer.CityId > 0)
        {
            var oldCity = world.GetCity(officer.CityId);
            if (oldCity != null)
            {
                oldCity.OfficerIds.Remove(officerId);
            }
        }

        officer.CityId = cityId;
        if (!targetCity.OfficerIds.Contains(officerId))
        {
            targetCity.OfficerIds.Add(officerId);
        }
    }

    private static bool IsOfficerOldEnoughToJoin(WorldState world, int officerId)
    {
        var officer = world.GetOfficer(officerId);
        if (officer == null)
        {
            return false;
        }

        if (!officer.IsAliveIn(world.Year))
        {
            return false;
        }

        if (officer.BirthYear <= 0)
        {
            return true;
        }

        return world.Year - officer.BirthYear >= MinimumOfficerJoinAge;
    }

    private static void EnsureFactionRulersAssigned(WorldState world)
    {
        foreach (var faction in world.Factions)
        {
            if (faction.VacatedByOfficerId > 0 || world.GetPendingSuccession(faction.Id) != null) continue;
            if (world.GetOfficer(faction.RulerOfficerId) is { } ruler && !ruler.IsAliveIn(world.Year))
                faction.RulerOfficerId = 0;
            if (faction.RulerOfficerId <= 0)
            {
                var fallbackRuler = FindFactionRulerOfficer(world, faction);
                if (fallbackRuler != null)
                {
                    faction.RulerOfficerId = fallbackRuler.Id;
                }
            }

            if (faction.RulerOfficerId <= 0)
            {
                continue;
            }

            if (!faction.OfficerIds.Contains(faction.RulerOfficerId))
            {
                faction.OfficerIds.Add(faction.RulerOfficerId);
            }

            if (faction.ChancellorOfficerId > 0 && !faction.OfficerIds.Contains(faction.ChancellorOfficerId))
            {
                faction.ChancellorOfficerId = 0;
            }

            if (faction.ChiefStrategistOfficerId > 0 && !faction.OfficerIds.Contains(faction.ChiefStrategistOfficerId))
            {
                faction.ChiefStrategistOfficerId = 0;
            }

            SyncFactionLordAppointment(world, faction);
        }

        foreach (var officer in world.Officers)
        {
            if (world.Factions.Any(faction => faction.RulerOfficerId == officer.Id))
            {
                continue;
            }

            OfficerAppointmentRules.RemoveAppointment(officer, OfficerAppointmentRules.Lord);
        }
    }

    private static OfficerData? FindFactionRulerOfficer(WorldState world, FactionData faction)
    {
        foreach (var officerId in faction.OfficerIds)
        {
            var officer = world.GetOfficer(officerId);
            if (officer != null && officer.IsAliveIn(world.Year) && OfficerAppointmentRules.HasAppointment(officer, OfficerAppointmentRules.Lord))
            {
                return officer;
            }
        }

        foreach (var officerId in faction.OfficerIds)
        {
            var officer = world.GetOfficer(officerId);
            if (officer != null && officer.IsAliveIn(world.Year) && IsLegacyRulerRole(officer.Role))
            {
                return officer;
            }
        }

        return null;
    }

    private static void SyncFactionLordAppointment(WorldState world, FactionData faction)
    {
        foreach (var officerId in faction.OfficerIds)
        {
            var officer = world.GetOfficer(officerId);
            if (officer == null)
            {
                continue;
            }

            if (officer.Id == faction.RulerOfficerId)
            {
                OfficerAppointmentRules.AddAppointment(officer, OfficerAppointmentRules.Lord);
                continue;
            }

            OfficerAppointmentRules.RemoveAppointment(officer, OfficerAppointmentRules.Lord);
        }
    }

    private static bool IsLegacyRulerRole(string role)
    {
        return role.Equals("Lord", System.StringComparison.OrdinalIgnoreCase) ||
               role.Equals("Ruler", System.StringComparison.OrdinalIgnoreCase);
    }

    private static CityData? FindCityByName(List<CityData> cities, string nameEn)
    {
        foreach (var city in cities)
        {
            if (city.NameEn.Equals(nameEn, System.StringComparison.OrdinalIgnoreCase) ||
                city.Name.Equals(nameEn, System.StringComparison.OrdinalIgnoreCase))
            {
                return city;
            }
        }

        return null;
    }

    private static string ExtractMapCityName(string rawName)
    {
        var index = rawName.IndexOf(" (", System.StringComparison.Ordinal);
        if (index <= 0)
        {
            return rawName.Trim();
        }

        return rawName[..index].Trim();
    }

    private sealed class MapLocationDocument
    {
        [JsonPropertyName("map_metadata")]
        public MapMetadata? MapMetadata { get; set; }

        [JsonPropertyName("locations")]
        public List<MapLocationEntry> Locations { get; set; } = new();

        [JsonPropertyName("cities")]
        public List<MapLocationEntry> Cities { get; set; } = new();
    }

    private sealed class MapRoadDocument
    {
        [JsonPropertyName("roads")]
        public List<MapRoadEntry> Roads { get; set; } = new();
    }

    private sealed class MapMetadata
    {
        [JsonPropertyName("map_border_x")]
        public float MapBorderX { get; set; }

        [JsonPropertyName("map_border_y")]
        public float MapBorderY { get; set; }
    }

    private sealed class OfficerDatasetDocument
    {
        public List<OfficerData> Characters { get; set; } = new();
    }

    private sealed class MapLocationEntry
    {
        public CityStartingBonus? StartingBonus { get; set; }
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string NameChi { get; set; } = string.Empty;
        public float X { get; set; }
        public float Y { get; set; }
    }

    private sealed class MapRoadEntry
    {
        public RoadTerrain Terrain { get; set; }

        [JsonPropertyName("node1")]
        public string Node1 { get; set; } = string.Empty;

        [JsonPropertyName("node2")]
        public string Node2 { get; set; } = string.Empty;
    }
}
