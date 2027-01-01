using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace ThreeKingdom.Battle;

internal static class FieldAtlas
{
    private const string Prefix = "res://scenes/battle/maps/field/NE/";
    private static readonly Dictionary<int,string> Originals = new()
    {
        [4]="Jinyang", [5]="Ye", [9]="Luoyang", [17]="Xiapi",
        [22]="Jianye", [29]="Hanzhong", [30]="Xiangyang", [31]="Jiangling"
    };
    internal static bool IsNew(int id) => id is >= 1 and <= 48 && !Originals.ContainsKey(id);
    internal static IEnumerable<int> Cities => Enumerable.Range(1,48).Where(IsNew);
    internal static string Key(int id) => IsNew(id) ? $"City{id:00}" : Originals.GetValueOrDefault(id,"Luoyang");
    internal const string LuoyangEast = "res://scenes/battle/maps/field/NE/Luoyang.tscn";
    internal const string LuoyangWest = "res://scenes/battle/maps/field/NW/Luoyang.tscn";
    internal static string PathFor(int id) => Prefix + Key(id) + ".tscn";
    private static readonly Dictionary<string,int> SceneIds = Cities.ToDictionary(PathFor);
    private const string WestPrefix = "res://scenes/battle/maps/field/NW/";
    internal static bool IsWest(string path) => path.StartsWith(WestPrefix,StringComparison.Ordinal);
    internal static string Original(string path) =>
        IsWest(path) ? Prefix + path[WestPrefix.Length..] : path;
    internal static int IdFromScene(string path) => SceneIds.GetValueOrDefault(Original(path));
    internal static string DrillPath(int id, bool west) => (west ? WestPrefix : Prefix) + Key(id) + ".tscn";
    internal static int DrillCity(string variant)
    {
        if (variant.EndsWith("_NW",StringComparison.Ordinal) || variant.EndsWith("_NE",StringComparison.Ordinal))
            variant = variant[..^3];
        return variant.StartsWith("FIELD_CITY",StringComparison.Ordinal) && int.TryParse(variant["FIELD_CITY".Length..],out var id)
            && id is >= 1 and <= 48 ? id : 0;
    }

    internal const string CapitalEast = "res://scenes/battle/maps/siege/NE/Capital/Luoyang.tscn";
    internal const string CapitalWest = "res://scenes/battle/maps/siege/NW/Capital/Luoyang.tscn";
    internal static string SiegePath(bool west, int city = 0) => city == 9
        ? (west ? CapitalWest : CapitalEast) : west
        ? "res://scenes/battle/BattleSceneNorthWest.tscn" : "res://scenes/battle/BattleScene.tscn";

    internal static string Resolve(int city, BattleScenarioType type, string? snapshot)
    {
        if (type != BattleScenarioType.FieldBattle)
            return SiegePath(city % 2 == 0, type == BattleScenarioType.SiegeAssault ? city : 0);
        if (string.IsNullOrWhiteSpace(snapshot)) return PathFor(city);
        // Before BF8 these battles used the Luoyang grid, including its deployment zones.
        try
        {
            using var doc = JsonDocument.Parse(snapshot);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                (!IsNew(city) || doc.RootElement.TryGetProperty("FieldCityId",out var value) &&
                value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int saved) && saved == city))
                return DrillPath(city, doc.RootElement.TryGetProperty("FieldWest",out var west) &&
                    west.ValueKind==JsonValueKind.True);
        }
        catch (JsonException) { /* The snapshot loader handles invalid saves. */ }
        return IsNew(city) ? PathFor(9) : PathFor(city);
    }
}
