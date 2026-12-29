using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using ThreeKingdom.Data;
using IOFile = System.IO.File;
using IODirectory = System.IO.Directory;
using IOPath = System.IO.Path;

namespace ThreeKingdom.Core;

public enum GameLanguage
{
    TraditionalChinese,
    English
}

public class LocalizationService
{
    private const string LocaleDirectoryPath = "res://data/localization";
    private const string LocaleFilePattern = "*.locale.json";

    private readonly Dictionary<string, LocaleTextEntry> _textTable = new(StringComparer.OrdinalIgnoreCase);

    public event Action? LanguageChanged;

    public GameLanguage CurrentLanguage { get; private set; } = GameLanguage.TraditionalChinese;

    public bool IsTraditionalChinese => CurrentLanguage == GameLanguage.TraditionalChinese;

    public void Load()
    {
        _textTable.Clear();
        foreach (var filePath in GetResourceLocaleFiles())
        {
            MergeLocaleFile(filePath);
        }
    }

    public void LoadFromFileSystem(string filePath)
    {
        _textTable.Clear();
        foreach (var path in GetFileSystemLocaleFiles(filePath))
        {
            MergeLocaleFileFromFileSystem(path);
        }
    }

    private static List<string> GetResourceLocaleFiles()
    {
        var files = new List<string>();
        var directory = DirAccess.Open(LocaleDirectoryPath);
        if (directory != null)
        {
            directory.ListDirBegin();
            while (true)
            {
                var fileName = directory.GetNext();
                if (string.IsNullOrEmpty(fileName))
                {
                    break;
                }

                if (directory.CurrentIsDir())
                {
                    continue;
                }

                if (!fileName.EndsWith(".locale.json", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                files.Add($"{LocaleDirectoryPath}/{fileName}");
            }

            directory.ListDirEnd();
        }

        files.Sort(StringComparer.OrdinalIgnoreCase);
        return files;
    }

    private static List<string> GetFileSystemLocaleFiles(string path)
    {
        var files = new List<string>();
        if (IODirectory.Exists(path))
        {
            files.AddRange(IODirectory.GetFiles(path, LocaleFilePattern).OrderBy(static x => x, StringComparer.OrdinalIgnoreCase));
            return files;
        }

        if (!IOFile.Exists(path))
        {
            return files;
        }

        files.Add(path);
        return files;
    }

    private void MergeLocaleFile(string filePath)
    {
        if (!FileAccess.FileExists(filePath))
        {
            GD.PushWarning($"Locale file missing: {filePath}");
            return;
        }

        using var file = FileAccess.Open(filePath, FileAccess.ModeFlags.Read);
        var json = file.GetAsText();
        MergeLocaleJson(json, filePath, true);
    }

    private void MergeLocaleFileFromFileSystem(string path)
    {
        if (!IOFile.Exists(path))
        {
            return;
        }

        var json = IOFile.ReadAllText(path);
        MergeLocaleJson(json, path, false);
    }

    private void MergeLocaleJson(string json, string source, bool pushGodotWarning)
    {
        var document = JsonSerializer.Deserialize<Dictionary<string, LocaleTextEntry>>(json);
        if (document == null)
        {
            if (pushGodotWarning)
            {
                GD.PushWarning($"Locale file could not be parsed: {source}");
            }

            return;
        }

        foreach (var pair in document)
        {
            _textTable[pair.Key] = pair.Value;
        }
    }

    public void ToggleLanguage()
    {
        SetLanguage(IsTraditionalChinese ? GameLanguage.English : GameLanguage.TraditionalChinese);
    }

    public void SetLanguage(GameLanguage language)
    {
        if (CurrentLanguage == language)
        {
            return;
        }

        CurrentLanguage = language;
        LanguageChanged?.Invoke();
    }

    public string GetDirectionName(CityDevelopmentDirection direction, GameLanguage? language = null) =>
        TForLanguage(language ?? CurrentLanguage, $"city_direction.{direction}");

    public string GetProductName(MarketProductType product, GameLanguage? language = null) =>
        TForLanguage(language ?? CurrentLanguage, $"product.{product.ToString().ToLowerInvariant()}");

    public string T(string key)
    {
        return TForLanguage(CurrentLanguage, key);
    }

    public string TForLanguage(GameLanguage language, string key)
    {
        if (StoryWorkshop.Translation(language, key) is { } custom) return custom;
        return Original(language, key);
    }

    internal string Original(GameLanguage language, string key)
    {
        if (StoryContent.Current.Translations.TryGetValue(key, out var entry))
            return language == GameLanguage.TraditionalChinese ? entry.ZhHant : entry.En;
        if (!_textTable.TryGetValue(key, out var textPair))
        {
            return key;
        }

        return language == GameLanguage.TraditionalChinese ? textPair.ZhHant : textPair.En;
    }

    public string Format(string key, params object[] args)
    {
        return string.Format(T(key), args);
    }

    public string FormatForLanguage(GameLanguage language, string key, params object[] args)
    {
        return string.Format(TForLanguage(language, key), args);
    }

    public string FormatYearMonth(int year, int month)
    {
        return Format("fmt.year_month", year, month);
    }

    public string FormatCityHeader(string cityName)
    {
        return Format("fmt.city_header", T("ui.city"), cityName);
    }

    public string FormatPlayerFaction(string factionName)
    {
        return Format("fmt.label_value", T("ui.player"), factionName);
    }

    public string FormatCityStats(CityData city, int freeOfficerCount = 0)
    {
        return
            $"{T("ui.gold")}: {city.Gold}\n" +
            $"{T("ui.food")}: {FormatStorageAmount(city, MarketProductType.Food)}\n" +
            $"{T("ui.horse")}: {FormatStorageAmount(city, MarketProductType.Horse)}\n" +
            $"{T("ui.population")}: {city.Population}\n" +
            $"{T("ui.troops")}: {city.Troops}\n" +
            $"{T("troop_type.infantry")}: {city.InfantryTroops}\n" +
            $"{T("troop_type.spearman")}: {city.SpearmanTroops}\n" +
            $"{T("troop_type.cavalry")}: {city.CavalryTroops}\n" +
            $"{T("troop_type.archer")}: {city.ArcherTroops}\n" +
            $"{T("troop_type.crossbow")}: {city.CrossbowTroops}\n" +
            $"{T("troop_type.engineer")}: {city.EngineerTroops}\n" +
            $"{T("ui.officers")}: {city.OfficerIds.Count}\n" +
            $"{T("ui.free_officers")}: {freeOfficerCount}\n" +
            $"{T("ui.farm")}: {city.Farm}\n" +
            $"{T("ui.commercial")}: {city.Commercial}\n" +
            $"{T("ui.disaster_prevention")}: {city.DisasterPrevention}\n" +
            $"{T("ui.bow_workshop")}: {FormatFacilityProgress(city, ConstructionProjectType.BowWorkshop)}\n" +
            $"{T("ui.siege_workshop")}: {FormatFacilityProgress(city, ConstructionProjectType.SiegeWorkshop)}\n" +
            $"{T("ui.horse_pasture")}: {FormatFacilityProgress(city, ConstructionProjectType.HorsePasture)}\n" +
            $"{T("ui.horse_stable")}: {FormatFacilityProgress(city, ConstructionProjectType.HorseStable)}\n" +
            $"{T("ui.granary")}: {FormatFacilityProgress(city, ConstructionProjectType.Granary)}\n" +
            $"{T("construction_project.market")}: {FormatFacilityProgress(city, ConstructionProjectType.Market)}\n" +
            $"{T("ui.resource_depot")}: {FormatFacilityProgress(city, ConstructionProjectType.ResourceDepot)}\n" +
            $"{T("siege_engine.ram")}: {city.RamCount}\n" +
            $"{T("siege_engine.catapult")}: {city.CatapultCount}\n" +
            $"{T("siege_engine.ladder")}: {city.LadderCount}\n" +
            $"{T("battle_equipment.supply_cart")}: {city.SupplyCartCount}\n" +
            $"{T("ui.defense")}: {city.Defense}\n" +
            $"{T("ui.loyalty")}: {city.Loyalty}";
    }

    public string FormatEmptyCityStats()
    {
        return
            $"{T("ui.gold")}: 0\n" +
            $"{T("ui.food")}: 0\n" +
            $"{T("ui.horse")}: 0\n" +
            $"{T("ui.population")}: 0\n" +
            $"{T("ui.troops")}: 0\n" +
            $"{T("troop_type.infantry")}: 0\n" +
            $"{T("troop_type.spearman")}: 0\n" +
            $"{T("troop_type.cavalry")}: 0\n" +
            $"{T("troop_type.archer")}: 0\n" +
            $"{T("troop_type.crossbow")}: 0\n" +
            $"{T("troop_type.engineer")}: 0\n" +
            $"{T("ui.officers")}: 0\n" +
            $"{T("ui.free_officers")}: 0\n" +
            $"{T("ui.farm")}: 0\n" +
            $"{T("ui.commercial")}: 0\n" +
            $"{T("ui.disaster_prevention")}: 0\n" +
            $"{T("ui.bow_workshop")}: {Format("fmt.facility_level_progress", 0, 0, ConstructionRules.GetRequiredPointsForNextLevel(0))}\n" +
            $"{T("ui.siege_workshop")}: {Format("fmt.facility_level_progress", 0, 0, ConstructionRules.GetRequiredPointsForNextLevel(0))}\n" +
            $"{T("ui.horse_pasture")}: {Format("fmt.facility_level_progress", 0, 0, ConstructionRules.GetRequiredPointsForNextLevel(0))}\n" +
            $"{T("ui.horse_stable")}: {Format("fmt.facility_level_progress", 0, 0, ConstructionRules.GetRequiredPointsForNextLevel(0))}\n" +
            $"{T("ui.granary")}: {Format("fmt.facility_level_progress", 0, 0, ConstructionRules.GetRequiredPointsForNextLevel(0))}\n" +
            $"{T("construction_project.market")}: {Format("fmt.facility_level_progress", 0, 0, ConstructionRules.GetRequiredPointsForNextLevel(0))}\n" +
            $"{T("ui.resource_depot")}: {Format("fmt.facility_level_progress", 0, 0, ConstructionRules.GetRequiredPointsForNextLevel(0))}\n" +
            $"{T("siege_engine.ram")}: 0\n" +
            $"{T("siege_engine.catapult")}: 0\n" +
            $"{T("siege_engine.ladder")}: 0\n" +
            $"{T("battle_equipment.supply_cart")}: 0\n" +
            $"{T("ui.defense")}: 0\n" +
            $"{T("ui.loyalty")}: 0";
    }

    public string FormatFacilityProgress(CityData city, ConstructionProjectType projectType)
    {
        var level = ConstructionRules.GetLevel(city, projectType);
        var health = StorageConditionRules.Health(city, projectType);
        if (health < 100) return $"Lv.{level} · {health}%";
        var progress = ConstructionRules.GetProgress(city, projectType);
        var required = ConstructionRules.GetRequiredPointsForNextLevel(level);
        return Format("fmt.facility_level_progress", level, progress, required);
    }

    public string FormatSiegeWorkshopEffects(int workshopLevel)
    {
        var level = Math.Clamp(workshopLevel, 0, ConstructionRules.MaximumSiegeWorkshopLevel);
        return Format(
            "fmt.siege_workshop_effects",
            level,
            ConstructionRules.GetSiegeWorkshopManufacturingBonusPercent(level),
            ConstructionRules.GetSiegeWorkshopDefenseRepairBonus(level),
            ConstructionRules.GetSiegeWorkshopDisasterPreventionBonus(level));
    }

    public string FormatSiegeWorkshopTooltip(CityData city)
    {
        var level = Math.Clamp(city.SiegeWorkshopLevel, 0, ConstructionRules.MaximumSiegeWorkshopLevel);
        if (level <= 0)
        {
            return T("ui.siege_workshop_unbuilt_tooltip");
        }

        if (ConstructionRules.IsAtMaximumLevel(city, ConstructionProjectType.SiegeWorkshop))
        {
            return $"{FormatSiegeWorkshopEffects(level)}\n{T("ui.siege_workshop_max_level")}";
        }

        return $"{FormatSiegeWorkshopEffects(level)}\n{Format("fmt.siege_workshop_next_effects", FormatSiegeWorkshopEffects(level + 1))}";
    }

    internal string StorageName(ConstructionProjectType project) => T(project switch
    {
        ConstructionProjectType.Granary => "ui.granary",
        ConstructionProjectType.HorseStable => "ui.horse_stable",
        ConstructionProjectType.ResourceDepot => "ui.resource_depot",
        ConstructionProjectType.HorsePasture => "construction_project.horse_pasture",
        ConstructionProjectType.BowWorkshop => "construction_project.bow_workshop",
        ConstructionProjectType.Market => "construction_project.market",
        ConstructionProjectType.SiegeWorkshop => "construction_project.siege_workshop",
        _ => "ui.none"
    });

    internal string FormatRepairAidDelivery(WorldState world, RepairAidDelivery delivery)
    {
        var source = world.GetCity(delivery.SourceCityId);
        var target = world.GetCity(delivery.TargetCityId);
        if (source == null || target == null) return string.Empty;
        var cargo = new List<string>();
        if (delivery.Wood > 0) cargo.Add($"{T("ui.wood")} {delivery.Wood}");
        if (delivery.Metal > 0) cargo.Add($"{T("ui.metal")} {delivery.Metal}");
        if (delivery.Stone > 0) cargo.Add($"{T("ui.stone")} {delivery.Stone}");
        return Format("fmt.monthly_repair_aid", GetCityName(source), GetCityName(target),
            StorageName(delivery.Project), T(delivery.Construction ? "ui.facility_aid_build" : delivery.Rebuild ? "ui.rebuild" : "ui.repair"),
            string.Join(IsTraditionalChinese ? "、" : ", ", cargo));
    }

    internal string StorageStatus(WorldState world, CityData city, ConstructionProjectType project)
    {
        var ruined = StorageConditionRules.Health(city, project) == 0;
        return T(StorageConditionRules.RepairState(world, city, project) switch
        {
            InternalAffairsScheduleState.Active => ruined ? "ui.storage_rebuild_in_progress" : "ui.storage_repair_in_progress",
            InternalAffairsScheduleState.Paused => ruined ? "ui.storage_rebuild_paused" : "ui.storage_repair_paused",
            _ => ruined ? "ui.rebuild" : "ui.repair"
        });
    }

    internal string FormatStorageLossAdvice(WorldState world, CityData city, MarketStorageLoss loss, string items)
    {
        var project = StorageConditionRules.LossAdviceTarget(world, city, loss);
        if (project == ConstructionProjectType.None && loss.Parts > 0)
            return Format("fmt.parts_loss_advice", GetCityName(city), items);
        if (project == ConstructionProjectType.None)
            return Format("fmt.monthly_advisor_storage_loss", GetCityName(city), items);

        var key = StorageConditionRules.RepairState(world, city, project) switch
        {
            InternalAffairsScheduleState.Active => "fmt.monthly_storage_scheduled",
            InternalAffairsScheduleState.Paused => "fmt.monthly_storage_paused",
            _ => "fmt.monthly_storage_restore"
        };
        return Format(key, GetCityName(city), items, StorageName(project),
            StorageConditionRules.Health(city, project), StorageStatus(world, city, project));
    }

    public string FormatFacilityTooltip(CityData city, ConstructionProjectType projectType)
    {
        var health = StorageConditionRules.Health(city, projectType);
        if (health < 100)
        {
            var cost = StorageConditionRules.Cost(city, projectType);
            return Format("fmt.storage_damage", health, T(health == 0 ? "ui.rebuild" : "ui.repair"), cost.Wood, cost.Metal, cost.Stone);
        }
        var level = Math.Max(0, ConstructionRules.GetLevel(city, projectType));
        if (level <= 0)
        {
            return T(projectType switch
            {
                ConstructionProjectType.BowWorkshop => "ui.bow_workshop_unbuilt_tooltip",
                ConstructionProjectType.Market => "ui.market_facility_effect",
                ConstructionProjectType.HorsePasture => "ui.horse_pasture_unbuilt_tooltip",
                ConstructionProjectType.HorseStable => "ui.horse_stable_unbuilt_tooltip",
                ConstructionProjectType.Granary => "ui.granary_unbuilt_tooltip",
                ConstructionProjectType.ResourceDepot => "ui.resource_depot_unbuilt_tooltip",
                _ => "ui.none"
            });
        }

        return projectType switch
        {
            ConstructionProjectType.BowWorkshop => $"{Format("fmt.bow_workshop_effects", level)}\n{T("ui.facility_max_level")}",
            ConstructionProjectType.Market => $"{T("ui.market_facility_effect")}\n{T("ui.facility_max_level")}",
            ConstructionProjectType.HorsePasture => ConstructionRules.IsAtMaximumLevel(city, projectType)
                ? $"{Format("fmt.horse_pasture_current_effect", level, level * 5)}\n{T("ui.facility_max_level")}"
                : Format("fmt.horse_pasture_effects", level, level * 5, level + 1, (level + 1) * 5),
            ConstructionProjectType.HorseStable => FormatStorageFacilityTooltip(city, projectType, T("ui.horse"), MarketProductType.Horse, 200),
            ConstructionProjectType.Granary => FormatStorageFacilityTooltip(city, projectType, T("ui.food"), MarketProductType.Food, 5000),
            ConstructionProjectType.ResourceDepot => FormatResourceDepotTooltip(city),
            _ => string.Empty
        };
    }

    private string FormatStorageFacilityTooltip(CityData city, ConstructionProjectType projectType, string productName, MarketProductType product, int capacityPerLevel)
    {
        var level = ConstructionRules.GetLevel(city, projectType);
        var currentCapacity = MarketRules.GetCapacity(city, product);
        return ConstructionRules.IsAtMaximumLevel(city, projectType)
            ? $"{Format("fmt.facility_storage_current_effect", level, productName, currentCapacity)}\n{T("ui.facility_max_level")}"
            : Format("fmt.facility_storage_effects", level, productName, currentCapacity, level + 1, currentCapacity + capacityPerLevel);
    }

    private string FormatResourceDepotTooltip(CityData city)
    {
        var level = ConstructionRules.GetLevel(city, ConstructionProjectType.ResourceDepot);
        var currentCapacity = MarketRules.GetCapacity(city, MarketProductType.Wood);
        return ConstructionRules.IsAtMaximumLevel(city, ConstructionProjectType.ResourceDepot)
            ? $"{Format("fmt.resource_depot_current_effect", level, currentCapacity)}\n{T("ui.facility_max_level")}"
            : Format("fmt.resource_depot_effects", level, currentCapacity, level + 1, currentCapacity + 500);
    }

    public string FormatStorageAmount(CityData city, MarketProductType product) =>
        Format("fmt.storage_amount", MarketRules.GetAmount(city, product), MarketRules.GetCapacity(city, product));

    public string FormatSiegeEngineProgress(CityData city, SiegeEngineType siegeEngineType)
    {
        var count = city.GetSiegeEngineCount(siegeEngineType);
        var progress = city.GetSiegeEngineProgress(siegeEngineType);
        var required = ConstructionRules.GetRequiredPointsForNextValue(
            siegeEngineType switch
            {
                SiegeEngineType.Ram => ConstructionProjectType.Ram,
                SiegeEngineType.Catapult => ConstructionProjectType.Catapult,
                SiegeEngineType.Ladder => ConstructionProjectType.Ladder,
                _ => ConstructionProjectType.None
            },
            count);
        return Format("fmt.facility_level_progress", count, progress, required);
    }

    public string FormatSupplyCartProgress(CityData city)
    {
        var required = ConstructionRules.GetRequiredPointsForNextValue(
            ConstructionProjectType.SupplyCart,
            city.SupplyCartCount);
        return Format("fmt.facility_level_progress", city.SupplyCartCount, city.SupplyCartProgress, required);
    }

    public string FormatOwnerLine(string ownerName)
    {
        return Format("fmt.label_value", T("ui.faction_owner"), ownerName);
    }

    public string GetItemName(ItemData item)
    {
        if (IsTraditionalChinese)
        {
            return !string.IsNullOrWhiteSpace(item.NameZhHant) ? item.NameZhHant : item.NameEn;
        }

        return !string.IsNullOrWhiteSpace(item.NameEn) ? item.NameEn : item.NameZhHant;
    }

    public string GetItemType(ItemData item)
    {
        var key = item.ItemType switch
        {
            ItemType.Weapon => "item_type.weapon",
            ItemType.Horse => "item_type.horse",
            ItemType.Book => "item_type.book",
            ItemType.Treasure => "item_type.treasure",
            _ => string.Empty
        };

        if (string.IsNullOrWhiteSpace(key))
        {
            return item.ItemType.ToString();
        }

        var localized = T(key);
        return string.Equals(localized, key, StringComparison.Ordinal) ? item.ItemType.ToString() : localized;
    }

    public string GetItemRarity(ItemData item)
    {
        var key = item.Rarity.ToLowerInvariant() switch
        {
            "common" => "item_rarity.common",
            "rare" => "item_rarity.rare",
            "epic" => "item_rarity.epic",
            _ => string.Empty
        };

        if (string.IsNullOrWhiteSpace(key))
        {
            return item.Rarity;
        }

        var localized = T(key);
        return string.Equals(localized, key, StringComparison.Ordinal) ? item.Rarity : localized;
    }

    public string FormatCitySelected(string cityName)
    {
        return Format("fmt.city_selected", cityName);
    }

    public string FormatAiCityAction(string factionName, string cityName, string actionMessage)
    {
        return Format("fmt.ai_city_action", factionName, cityName, actionMessage);
    }

    public string FormatMonthAdvanced(int year, int month)
    {
        return Format("fmt.month_advanced", year, month);
    }

    public string FormatFactionDestroyed(string factionName, string rulerName = "")
    {
        if (!string.IsNullOrWhiteSpace(rulerName))
        {
            return Format("fmt.faction_destroyed_ruler", rulerName);
        }

        return Format("fmt.faction_destroyed", factionName);
    }

    internal string GetLegacyCityName(string nameEn) =>
        _textTable.TryGetValue($"city.legacy.{nameEn}", out var entry) ? entry.ZhHant : nameEn;

    public string FormatRoadPreview(WorldState world, IReadOnlyList<int> route, int factionId)
    {
        if (route.Count < 2 || factionId <= 0 || world.GetCity(route[0]) is not { } from ||
            from.OwnerFactionId != factionId) return string.Empty;
        var lines = new List<string>
        {
            Format("fmt.road_route_preview", route.Count - 1, CaravanRoadRiskRules.MinimumEscortTroops)
        };
        for (var i = 1; i < route.Count; i++)
        {
            if (world.GetCity(route[i]) is not { } to || to.OwnerFactionId != from.OwnerFactionId ||
                !from.ConnectedCityIds.Contains(to.Id)) return string.Empty;
            var risk = CaravanRoadRiskRules.Assess(world, from, to);
            var conditions = Format("fmt.road_conditions", T($"ui.road_risk_{risk.Level.ToString().ToLowerInvariant()}"),
                T($"road.{risk.Terrain}"), risk.BorderThreats);
            lines.Add(Format("fmt.road_leg", GetCityName(from), GetCityName(to), conditions, risk.EncounterChancePercent));
            from = to;
        }
        return string.Join("\n", lines);
    }

    public string GetCityName(CityData city)
    {
        if (IsTraditionalChinese)
        {
            if (!string.IsNullOrWhiteSpace(city.NameZhHant))
            {
                return city.NameZhHant;
            }

            if (!string.IsNullOrWhiteSpace(city.Name))
            {
                return city.Name;
            }

            return city.NameEn;
        }

        if (!string.IsNullOrWhiteSpace(city.NameEn))
        {
            return city.NameEn;
        }

        if (!string.IsNullOrWhiteSpace(city.Name))
        {
            return city.Name;
        }

        return city.NameZhHant;
    }

    public string GetFactionName(WorldState world, int factionId)
    {
        if (factionId <= 0)
        {
            return T("ui.neutral");
        }

        var faction = world.GetFaction(factionId);
        if (faction == null)
        {
            return T("ui.unknown");
        }

        var ruler = world.GetOfficer(faction.RulerOfficerId);
        if (ruler != null)
        {
            return GetOfficerName(ruler);
        }

        var pendingSuccession = world.GetPendingSuccession(factionId);
        var previousRuler = pendingSuccession?.PreviousRulerOfficerId > 0
            ? world.GetOfficer(pendingSuccession.PreviousRulerOfficerId)
            : null;
        if (previousRuler != null)
        {
            return GetOfficerName(previousRuler);
        }

        var name = IsTraditionalChinese
            ? (!string.IsNullOrWhiteSpace(faction.NameZhHant) ? faction.NameZhHant : faction.NameEn)
            : (!string.IsNullOrWhiteSpace(faction.NameEn) ? faction.NameEn : faction.NameZhHant);
        var suffix = T("faction.army_suffix");
        return suffix.Length > 0 && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? name[..^suffix.Length] : name;
    }

    public string GetOfficerName(OfficerData officer) => GetOfficerName(officer, CurrentLanguage);

    internal string GetOfficerName(OfficerData officer, GameLanguage language)
    {
        if (language == GameLanguage.TraditionalChinese)
        {
            if (!string.IsNullOrWhiteSpace(officer.NameZhHant))
            {
                return officer.NameZhHant;
            }

            return officer.Name;
        }

        return !string.IsNullOrWhiteSpace(officer.Name) ? officer.Name : officer.NameZhHant;
    }

    public string GetOfficerRole(OfficerData officer)
    {
        var key = officer.Role.ToLowerInvariant() switch
        {
            "lord" => "role.lord",
            "general" => "role.general",
            "advisor" => "role.advisor",
            "common" => "role.common",
            _ => string.Empty
        };

        if (string.IsNullOrWhiteSpace(key))
        {
            return officer.Role;
        }

        var localized = T(key);
        return string.Equals(localized, key, StringComparison.Ordinal) ? officer.Role : localized;
    }

    public string GetAppointmentName(string appointment)
    {
        var key = appointment.ToLowerInvariant() switch
        {
            "lord" => "role.lord",
            "governor" => "role.governor",
            "strategist" => "role.strategist",
            "chancellor" => "ui.chancellor",
            "chiefstrategist" => "ui.chief_strategist",
            "grandgeneral" => "role.grand_general",
            "vanguardgeneral" => "role.vanguard_general",
            "reargeneral" => "role.rear_general",
            _ => string.Empty
        };

        if (string.IsNullOrWhiteSpace(key))
        {
            return appointment;
        }

        var localized = T(key);
        return string.Equals(localized, key, StringComparison.Ordinal) ? appointment : localized;
    }

    public string GetProgressionTitle(string titleKey)
    {
        if (string.IsNullOrWhiteSpace(titleKey))
        {
            return T("ui.none");
        }

        var localized = T(titleKey);
        return string.Equals(localized, titleKey, StringComparison.Ordinal) ? titleKey : localized;
    }

    public string GetOfficerStatus(WorldState world, OfficerData officer)
    {
        if (OfficerAvailabilityRules.IsTravelingWithLogistics(world, officer.Id))
        {
            return T("status.move");
        }

        foreach (var schedule in world.InternalAffairsSchedules)
        {
            if (schedule.State == InternalAffairsScheduleState.Active && schedule.OfficerId == officer.Id)
            {
                return T("status.internal_affairs");
            }
        }

        if (officer.LastAssignedYear != world.Year || officer.LastAssignedMonth != world.Month)
        {
            return T("status.idle");
        }

        var key = officer.LastAssignedCommand switch
        {
            CommandType.InternalAffairs => "status.internal_affairs",
            CommandType.Develop => "status.develop",
            CommandType.Recruit => "status.recruit",
            CommandType.Move => "status.move",
            CommandType.Search => "status.search",
            CommandType.CivilRelief => "status.civil_relief",
            CommandType.Diplomacy => "status.diplomacy",
            CommandType.Spy => "status.spy",
            CommandType.Attack => "status.attack",
            CommandType.ContactOfficer => "status.contact",
            _ => "status.idle"
        };

        return T(key);
    }

    private sealed class LocaleTextEntry
    {
        [JsonPropertyName("zhHant")]
        public string ZhHant { get; set; } = string.Empty;

        [JsonPropertyName("en")]
        public string En { get; set; } = string.Empty;
    }
}
