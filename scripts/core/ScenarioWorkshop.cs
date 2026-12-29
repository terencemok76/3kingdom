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
    private static string Path => StoryMods.WorkshopPath("yellow-turban");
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
        if (world.StoryId != StoryContent.Current.Scenario || Read() is not { } profile || profile.Values.Count == 0) return;
        foreach (var entry in Entries(world, null))
        foreach (var field in entry.Fields)
            if (profile.Values.TryGetValue(entry.Id + "/" + field.Key, out int n) && n >= field.Min && n <= field.Max)
                field.Apply(n);
    }

    internal static IEnumerable<Entry> Entries(WorldState w, LocalizationService? t, StoryContent.Pack? pack = null)
    {
        pack ??= StoryContent.Current;
        if (pack.Rules.Loyalty is { } loyalty)
        {
            Field Setting(string key, string zh, string en, int value, int min, int max) =>
                new(key, zh, en, value, min, max, n => w.OfficerDecisionSettings["loyalty/" + key] = n);
            yield return new("Rules", "rules/loyalty", t?.IsTraditionalChinese == true ? "忠誠、離心與叛變" : "Loyalty and defection",
                Setting("Months", "離心月數門檻", "Months wavering", loyalty.Months, 2, 120),
                Setting("PointsPerStep", "每點忠誠所需關係分", "Score per loyalty point", loyalty.PointsPerStep, 1, 50),
                Setting("MaxChange", "每月增減上限", "Monthly cap", loyalty.MaxChange, 0, 10),
                Setting("MinimumPull", "轉投所需關係分", "Minimum appeal", loyalty.MinimumPull, 1, 50),
                Setting("ReactionThreshold", "同僚反應門檻", "Peer threshold", loyalty.ReactionThreshold, 1, 50),
                Setting("Chain", "同僚忠誠增減", "Peer impact", loyalty.Chain, 0, 20));
        }
        if (pack.Rules.OfficerDecisions is { } policy)
            foreach (var entry in OfficerDecisions.Entries(w, policy, t?.IsTraditionalChinese == true))
                yield return entry;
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
                new("Combat", "戰鬥", "Combat", o.Combat, 0, 100, n => o.Combat = n),
                new("Temperament", "人際性格", "Temperament", (int)o.Temperament, 0, Enum.GetValues<OfficerTemperament>().Length - 1,
                    n => o.Temperament = (OfficerTemperament)n, typeof(OfficerTemperament)),
                new("ActionPersonality", "行動性格", "Action personality", (int)o.ActionPersonality, 0, Enum.GetValues<OfficerActionPersonality>().Length - 1,
                    n => o.ActionPersonality = (OfficerActionPersonality)n, typeof(OfficerActionPersonality)));
        foreach (var q in pack.Quests.Where(QuestWorkshop.General))
            yield return new("Quest", "quest/" + q.Id, t?.T("quest." + q.Id) ?? q.Id,
                new("Months", "任務期限（月）", "Duration (months)", q.Months, 1, 120, n => w.TaskMonths[q.Id] = n),
                new("Reward", "獎勵金", "Gold reward", q.Reward, 0, 99999, n => w.TaskRewards[q.Id] = n));
        foreach (string id in pack.Edicts.Orders.Where(o => !o.Resistance).Select(o => o.Id).Prepend(EdictRules.Grain)
                     .Concat(new[] { DynamicEdicts.Defend, DynamicEdicts.Secure, DynamicEdicts.Stock, DynamicEdicts.Aid }).Distinct())
            yield return new("Edict", "edict/" + id, t?.T("quest." + id) ?? id,
                new Field("Reply", "回覆期限（月）", "Reply window (months)", pack.Edicts.ReplyMonths, 1, 12, n => w.EdictReplyMonths[id] = n));
    }
}
