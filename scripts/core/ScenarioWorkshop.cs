using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// The profile contains changes to starting conditions, never a live world.
internal sealed class ScenarioWorkshop
{
    public Dictionary<string, int> Values { get; set; } = new();
    public CustomRulerStart? Ruler { get; set; }
    private static string Path => ProjectSettings.GlobalizePath("user://yellow-turban-workshop-v1.json");
    internal sealed record Field(string Key, string Zh, string En, int Initial, int Min, int Max,
        Action<int> Apply, Type? Policy = null);
    internal sealed record Entry(string Page, string Id, string Label, params Field[] Fields);

    internal static ScenarioWorkshop? Read()
    {
        try
        {
            if (!File.Exists(Path)) return new();
            var data = JsonSerializer.Deserialize<ScenarioWorkshop>(File.ReadAllText(Path));
            return data?.Values == null || data.Ruler is { } r && (r.Name == null || r.StartingOfficers == null ||
                r.Relatives == null || r.Relatives.Any(k => k == null || k.Name == null)) ? null : data;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    internal bool Save()
    {
        try
        {
            File.WriteAllText(Path + ".tmp", JsonSerializer.Serialize(this));
            File.Move(Path + ".tmp", Path, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    internal static void Apply(WorldState world)
    {
        if (world.StoryId != "yellow_turban_rebellion" || Read() is not { } profile || profile.Values.Count == 0) return;
        foreach (var entry in Entries(world, null))
        foreach (var field in entry.Fields)
            if (profile.Values.TryGetValue(entry.Id + "/" + field.Key, out int n) && n >= field.Min && n <= field.Max)
                field.Apply(n);
    }

    internal static IEnumerable<Entry> Entries(WorldState w, LocalizationService? t)
    {
        if (w.ImperialCourt is { } court)
            yield return new("Scenario", "scenario", t?.IsTraditionalChinese == true ? w.StoryNameZhHant : w.StoryNameEn,
                new("Treasury", "朝廷初始金", "Starting treasury", court.Treasury, 0, 999999, n => court.Treasury = n),
                new("Granary", "朝廷初始糧", "Starting grain", court.Granary, 0, 999999, n => court.Granary = n),
                new("GoldCost", "朝廷每月用金", "Monthly gold cost", court.MonthlyGoldCost, 1, 9999, n => court.MonthlyGoldCost = n),
                new("FoodCost", "朝廷每月用糧", "Monthly grain cost", court.MonthlyFoodCost, 1, 9999, n => court.MonthlyFoodCost = n));
        foreach (var c in w.Cities.OrderBy(c => c.Id))
            yield return new("City", $"city/{c.Id}", t?.GetCityName(c) ?? c.Name,
                new("Gold", "金", "Gold", c.Gold, 0, 999999, n => c.Gold = n),
                new("Food", "糧", "Food", c.Food, 0, 999999, n => c.Food = n),
                new("Farm", "農業", "Agriculture", c.Farm, 0, 100, n => c.Farm = n),
                new("Trade", "商業", "Commerce", c.Commercial, 0, 100, n => c.Commercial = n),
                new("Defense", "城防", "Defense", c.Defense, 0, 100, n => c.Defense = n),
                new("Loyalty", "民忠", "Loyalty", c.Loyalty, 0, 100, n => c.Loyalty = n));
        foreach (var f in w.Factions.OrderBy(f => f.Id))
            yield return new("Faction", $"faction/{f.Id}", t?.GetFactionName(w, f.Id) ?? f.NameEn,
                new("Domestic", "內政方針", "Domestic policy", (int)f.DomesticPolicy, 0, Enum.GetValues<DomesticPolicy>().Length - 1,
                    n => f.DomesticPolicy = (DomesticPolicy)n, typeof(DomesticPolicy)),
                new("Foreign", "外交方針", "Foreign policy", (int)f.ForeignPolicy, 0, Enum.GetValues<ForeignPolicy>().Length - 1,
                    n => f.ForeignPolicy = (ForeignPolicy)n, typeof(ForeignPolicy)));
        foreach (var o in w.Officers.OrderBy(o => o.Id))
            yield return new("Officer", $"officer/{o.Id}", t?.GetOfficerName(o) ?? o.Name,
                new("Leadership", "統率", "Leadership", o.Leadership, 0, 100, n => o.Leadership = n),
                new("Strength", "武力", "Strength", o.Strength, 0, 100, n => o.Strength = n),
                new("Intelligence", "智力", "Intelligence", o.Intelligence, 0, 100, n => o.Intelligence = n),
                new("Politics", "政治", "Politics", o.Politics, 0, 100, n => o.Politics = n),
                new("Charm", "魅力", "Charm", o.Charm, 0, 100, n => o.Charm = n),
                new("Combat", "戰鬥", "Combat", o.Combat, 0, 100, n => o.Combat = n));
        foreach (var q in QuestRules.Originals.Where(q => q.Category is "realm" or "officer" or "battle" &&
                     FactionMissions.For(q.Id) == null && ExpeditionOrders.For(q.Id) == null))
            yield return new("Quest", "quest/" + q.Id, t?.T("quest." + q.Id) ?? q.Id,
                new("Months", "任務期限（月）", "Duration (months)", q.Months, 1, 120, n => w.TaskMonths[q.Id] = n),
                new("Reward", "獎勵金", "Gold reward", q.Reward, 0, 99999, n => w.TaskRewards[q.Id] = n));
        foreach (string id in QuestRules.Originals.Where(q => EdictRules.IsOrder(q.Id)).Select(q => q.Id)
                     .Concat(new[] { DynamicEdicts.Defend, DynamicEdicts.Secure, DynamicEdicts.Stock, DynamicEdicts.Aid }).Distinct())
            yield return new("Edict", "edict/" + id, t?.T("quest." + id) ?? id,
                new Field("Reply", "回覆期限（月）", "Reply window (months)", StoryContent.Current.Edicts.ReplyMonths, 1, 12, n => w.EdictReplyMonths[id] = n));
    }
}
