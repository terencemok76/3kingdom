using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ThreeKingdom.Data;

namespace ThreeKingdom.Battle;

internal static class FieldAtlas
{
    private const string Root = "res://scenes/battle/maps/cities/";
    internal const string DefaultMap = "01_Default";
    internal sealed record FieldMap(string Id, bool Enabled, int Weight = 1, string? TitleKey = null,
        string? HistoryKey = null);
    private sealed record CityMaps(int CityId,string CityKey,string SceneKey,FieldMap[] FieldMaps,string[] SiegeSizes)
    {
        public string Folder => $"{Root}{CityId:00}_{CityKey}/";
        public string Field(string map) => Folder+"field/"+map+"/";
    }

    // Embed the authoring manifests so exports and the standalone harness use the same index.
    private static readonly Dictionary<int,CityMaps> Index = LoadIndex();
    private static Dictionary<int,CityMaps> LoadIndex()
    {
        var assembly=typeof(FieldAtlas).Assembly;
        var result=new Dictionary<int,CityMaps>();
        var options=new JsonSerializerOptions { PropertyNamingPolicy=JsonNamingPolicy.CamelCase };
        foreach(var name in assembly.GetManifestResourceNames().Where(n=>n.EndsWith(".battlefield.json",StringComparison.Ordinal)))
        {
            using var stream=assembly.GetManifestResourceStream(name)!;
            var entry=JsonSerializer.Deserialize<CityMaps>(stream,options) ?? throw new InvalidOperationException(name);
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (entry.FieldMaps == null || entry.FieldMaps.Any(m => string.IsNullOrEmpty(m.Id) ||
                m.Id.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_' && c != '-') ||
                !ids.Add(m.Id) || m.Weight < 0) ||
                !entry.FieldMaps.Any(m => m.Enabled && m.Id == DefaultMap))
                throw new InvalidOperationException($"Invalid fieldMaps in {name}");
            result.Add(entry.CityId,entry);
        }
        if(!Enumerable.Range(1,48).All(result.ContainsKey)) throw new InvalidOperationException("Missing battlefield.json");
        return result;
    }
    // Only the forty BF8 cities wrote FieldCityId. Preserve earlier snapshot semantics.
    internal static bool IsNew(int id) => Index.TryGetValue(id,out var city) && city.SceneKey.StartsWith("City",StringComparison.Ordinal);
    internal static IEnumerable<int> Cities => Enumerable.Range(1,48).Where(IsNew);
    internal static string Key(int id) => Index.GetValueOrDefault(id,Index[9]).SceneKey;
    internal static string LuoyangEast => DrillPath(9,false);
    internal static string LuoyangWest => DrillPath(9,true);
    internal static string PathFor(int id) => DrillPath(id,false);
    private static readonly Dictionary<string,(int City,string Map)> Scenes = Index.Values
        .SelectMany(city => city.FieldMaps.Select(map => (Path:city.Field(map.Id)+"NE.tscn", City:city.CityId, Map:map.Id)))
        .ToDictionary(s => s.Path, s => (s.City,s.Map), StringComparer.Ordinal);
    internal static bool IsWest(string path) => path.StartsWith(Root,StringComparison.Ordinal) &&
        path.Contains("/field/",StringComparison.Ordinal) && path.EndsWith("/NW.tscn",StringComparison.Ordinal);
    internal static string Original(string path) =>
        IsWest(path) ? path[..^7]+"NE.tscn" : path;
    internal static int SceneCity(string path) => Scenes.GetValueOrDefault(Original(path)).City;
    internal static string MapId(string path) => Scenes.GetValueOrDefault(Original(path)).Map ?? "";
    internal static string? HistoryKey(string path) => SceneOption(path)?.HistoryKey;
    internal static string? SceneTitleKey(string path) => SceneOption(path)?.TitleKey;
    private static FieldMap? SceneOption(string path)
    {
        var scene = Scenes.GetValueOrDefault(Original(path));
        return Index.TryGetValue(scene.City, out var city)
            ? city.FieldMaps.FirstOrDefault(m => m.Id == scene.Map) : null;
    }
    internal static int IdFromScene(string path)
    {
        int city = SceneCity(path);
        return IsNew(city) ? city : 0;
    }
    internal static IEnumerable<FieldMap> Options(int city) => Index[city].FieldMaps.Where(m => m.Enabled);
    internal static string DrillPath(int id, bool west, string? mapId = null)
    {
        var city = Index.GetValueOrDefault(id,Index[9]);
        var map = city.FieldMaps.FirstOrDefault(m => m.Enabled && m.Id == mapId);
        return city.Field(map?.Id ?? DefaultMap) + Facing(west);
    }

    internal static string PickMap(ActiveBattleCampaignData campaign)
    {
        if (campaign.Stage != CampaignStage.FieldBattle || !Index.ContainsKey(campaign.TargetCityId)) return "";
        // A separate seed keeps tactical and strategic random streams unchanged.
        int seed = unchecked((((campaign.StartedYear * 12 + campaign.StartedMonth) * 53 +
            campaign.SourceCityId) * 53 + campaign.TargetCityId) * 397 + campaign.Id);
        return PickWeighted(Index[campaign.TargetCityId].FieldMaps,seed);
    }

    internal static string PickWeighted(FieldMap[] maps, int seed)
    {
        long total = 0;
        int count = 0;
        string only = DefaultMap;
        foreach (var map in maps)
        {
            if (!map.Enabled || map.Weight <= 0) continue;
            count++;
            only = map.Id;
            total += map.Weight;
        }
        if (count < 2) return only;
        long ticket = new Random(seed).NextInt64(total);
        foreach (var map in maps)
            if (map.Enabled && map.Weight > 0 && (ticket -= map.Weight) < 0) return map.Id;
        return DefaultMap;
    }
    private static string Facing(bool west) => west ? "NW.tscn" : "NE.tscn";
    internal static int DrillCity(string variant)
    {
        if (variant.EndsWith("_NW",StringComparison.Ordinal) || variant.EndsWith("_NE",StringComparison.Ordinal))
            variant = variant[..^3];
        int separator = variant.IndexOf(':');
        if (separator >= 0) variant = variant[..separator];
        return variant.StartsWith("FIELD_CITY",StringComparison.Ordinal) && int.TryParse(variant["FIELD_CITY".Length..],out var id)
            && id is >= 1 and <= 48 ? id : 0;
    }

    internal static string DrillScene(int city, string variant)
    {
        int split = variant.IndexOf(':');
        string? map = split >= 0 && split < variant.Length - 3 ? variant[(split+1)..^3] : null;
        return DrillPath(city, variant.EndsWith("_NW",StringComparison.OrdinalIgnoreCase), map);
    }

    internal static string SiegeMap(int id,int tier,bool west)
    {
        var city=Index[id];
        return city.Folder+"siege/"+city.SiegeSizes[id==9 ? 0 : tier]+"/"+Facing(west);
    }
    internal static string CapitalEast => SiegeMap(9,4,false);
    internal static string CapitalWest => SiegeMap(9,4,true);
    internal static bool IsCapital(string path) => path==CapitalEast || path==CapitalWest;
    internal static string SiegePath(bool west, int city = 0) => city == 9
        ? (west ? CapitalWest : CapitalEast) : west
        ? "res://scenes/battle/BattleSceneNorthWest.tscn" : "res://scenes/battle/BattleScene.tscn";

    private static string SavedField(int city, bool west, string? map)
    {
        // Retired maps can still be needed by existing campaigns.
        if (!string.IsNullOrEmpty(map) && map != DefaultMap && Index.TryGetValue(city,out var entry) &&
            entry.FieldMaps.Any(m => m.Id == map))
        {
            var path = entry.Field(map) + Facing(west);
            if (Godot.ResourceLoader.Exists(path)) return path;
        }
        return DrillPath(city, west);
    }

    internal static void RememberFieldFacing(ActiveBattleCampaignData campaign, string path)
    {
        if (campaign.Stage == CampaignStage.FieldBattle && SceneCity(path) != 0)
            campaign.FieldBattleWest = IsWest(path);
    }

    internal static string CampaignPath(ActiveBattleCampaignData campaign)
    {
        int city = campaign.TargetCityId;
        if (campaign.Stage != CampaignStage.FieldBattle)
            return SiegePath(campaign.FieldBattleWest ?? (city % 2 == 0), city);
        if (string.IsNullOrWhiteSpace(campaign.BattleSnapshotJson))
            return SavedField(city, campaign.FieldBattleWest ?? false, campaign.FieldMapId);
        return Resolve(city, BattleScenarioType.FieldBattle, campaign.BattleSnapshotJson);
    }

    internal static string Resolve(int city, BattleScenarioType type, string? snapshot, string? campaignMap = null)
    {
        if (type != BattleScenarioType.FieldBattle)
            return SiegePath(city % 2 == 0, type == BattleScenarioType.SiegeAssault ? city : 0);
        if (string.IsNullOrWhiteSpace(snapshot)) return SavedField(city,false,campaignMap);
        // Before BF8 these battles used the Luoyang grid, including its deployment zones.
        try
        {
            using var doc = JsonDocument.Parse(snapshot);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                (!IsNew(city) || doc.RootElement.TryGetProperty("FieldCityId",out var value) &&
                value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int saved) && saved == city))
            {
                var map = doc.RootElement.TryGetProperty("FieldMapId",out var savedMap) &&
                    savedMap.ValueKind == JsonValueKind.String ? savedMap.GetString() : DefaultMap;
                bool west = doc.RootElement.TryGetProperty("FieldWest",out var facing) &&
                    facing.ValueKind==JsonValueKind.True;
                return SavedField(city, west, map);
            }
        }
        catch (JsonException) { /* The snapshot loader handles invalid saves. */ }
        return IsNew(city) ? PathFor(9) : PathFor(city);
    }
}
