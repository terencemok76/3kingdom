using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class EdictWorkshop
{
    internal static readonly string[] Triggers = { "date", "protector", "unclaimed", "besieged", "lowGrain" };
    private static string Path => StoryMods.WorkshopPath("edict");
    private static Dictionary<string, EdictDesign> _edits = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    internal static bool LoadFailed { get; private set; }
    internal static bool Custom(string id) => id.StartsWith("decree_", StringComparison.Ordinal);
    internal static bool Edited(string id) => _edits.ContainsKey(id);
    internal static IEnumerable<EdictDesign> Originals => StoryContent.Current.Edicts.Decrees ?? Array.Empty<EdictDesign>();
    internal static IEnumerable<EdictDesign> Decrees => Originals.Where(d => !Edited(d.Id))
        .Concat(_edits.Values.Where(d => Custom(d.Id)));
    internal static EdictDesign? Find(string id) => _edits.GetValueOrDefault(id) ?? Originals.FirstOrDefault(d => d.Id == id);
    internal static QuestRules.Task? BuiltIn(string id) => StoryContent.Current.Edicts.Emergencies.FirstOrDefault(q => q.Id == id)
        ?? QuestRules.Originals.FirstOrDefault(q => q.Id == id && EdictRules.IsOrder(id));
    internal static QuestRules.Task Task(EdictDesign d, string id) =>
        new(id, "court", d.Months, d.Gold, Target: d.Target, Metric: d.Metric, Difficulty: d.Difficulty);
    internal static bool Valid(EdictDesign d, StoryContent.Pack? pack = null)
    {
        static bool Text(string value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl);
        static bool Words(EdictWords? w) => w == null || Text(w.Title, 50) && Text(w.Body, 220);
        if (!Text(d.Id, 80) || d.Id.Contains("__") || !d.Id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') ||
            d.ReplyMonths is < 1 or > 12 || d.Months is < 1 or > 120 || d.Gold is < 0 or > 1000000 ||
            d.Difficulty is < 1 or > 5 || d.AcceptFavor is < 0 or > 100 || d.CompletedFavor is < 0 or > 100 ||
            d.CompletedMerit is < 0 or > 1000000 || d.DeclinedFavor is < -100 or > 0 || d.FailedFavor is < -100 or > 0 ||
            d.DeclinedPrestige is < -10000 or > 0 || d.FailedPrestige is < -10000 or > 0 ||
            !Words(d.Zh) || !Words(d.En)) return false;
        if (!Custom(d.Id))
        {
            pack ??= StoryContent.Current;
            var task = pack.Edicts.Emergencies.FirstOrDefault(q => q.Id == d.Id) ??
                pack.Edicts.Orders.FirstOrDefault(o => o.Id == d.Id && !o.Resistance)?.Task ??
                pack.Quests.FirstOrDefault(q => q.Id == EdictRules.Grain && q.Id == d.Id);
            return task != null && d.Metric == (task.Metric ?? task.Id) && d.Target == task.Target;
        }
        return d.Id.Length > 7 && d.Year is >= 1 and <= 999 && d.Month is >= 1 and <= 12 && d.Faction >= 0 &&
            Triggers.Contains(d.Trigger) && QuestWorkshop.Metrics.Contains(d.Metric) && d.Target >= 1 &&
            d.Target <= QuestWorkshop.MaxTarget(d.Metric) && (d.Zh != null || d.En != null);
    }
    internal static void Load()
    {
        try
        {
            var list = File.Exists(Path) ? JsonSerializer.Deserialize<EdictDesign[]>(File.ReadAllText(Path), Json)
                ?? throw new InvalidDataException() : Array.Empty<EdictDesign>();
            if (list.Any(d => !Valid(d))) throw new InvalidDataException("Invalid decree");
            _edits = list.ToDictionary(d => d.Id);
            LoadFailed = false;
        }
        catch (Exception ex)
        {
            _edits = new();
            LoadFailed = true;
            GD.PushWarning("Cannot load edict workshop: " + ex.Message);
        }
    }
    internal static void Save(string id, EdictDesign? edit)
    {
        if (LoadFailed || edit != null && (edit.Id != id || !Valid(edit))) throw new InvalidDataException(id);
        var next = new Dictionary<string, EdictDesign>(_edits);
        if (edit == null) next.Remove(id);
        else next[id] = edit;
        File.WriteAllText(Path + ".tmp", JsonSerializer.Serialize(next.Values, Json));
        File.Move(Path + ".tmp", Path, true);
        _edits = next;
    }
    internal static string TriggerLabel(string condition, bool zh) => condition switch
    {
        "protector" => zh ? "收詔勢力控制皇帝所在城" : "Recipient controls the imperial seat",
        "unclaimed" => zh ? "皇帝所在城無主" : "Imperial seat unclaimed",
        "besieged" => zh ? "皇帝所在城被圍" : "Imperial seat besieged",
        "lowGrain" => zh ? "御倉不足一個月用糧" : "Court has less than a month of grain",
        _ => zh ? "達到指定年月" : "On or after date"
    };
    internal static void Collect(WorldState world, int faction)
    {
        if (world.StoryId != StoryContent.Current.Scenario || world.ImperialCourt is not { Emperor: not null } court ||
            world.GetCity(court.SeatCityId) is not { } seat || !EdictRules.Eligible(world, faction)) return;
        foreach (var d in Decrees)
        {
            if (d.Faction != 0 && d.Faction != faction || QuestRules.Date(world) < d.Year * 12 + d.Month - 1 ||
                EdictRules.Find(world, faction, d.Id) != null) continue;
            bool match = d.Trigger switch
            {
                "protector" => seat.OwnerFactionId == faction,
                "unclaimed" => seat.OwnerFactionId <= 0,
                "besieged" => CityDisruption.Get(world, seat).Besieged,
                "lowGrain" => court.Granary < court.MonthlyFoodCost,
                _ => d.Trigger == "date"
            };
            if (match && CourtOfficeRules.RewardCity(world, world.GetFaction(faction)!) is { } home)
                EdictRules.IssueOrder(world, faction, d.Id, home.Id);
        }
    }
    internal static EdictWords? Words(EdictDesign d, bool zh) => (zh ? d.Zh : d.En) ?? d.Zh ?? d.En;
    internal static string Goal(LocalizationService t, EdictDesign d) => QuestWorkshop.Metrics.Contains(d.Metric)
        ? QuestWorkshop.Objective(d.Metric, d.Target, t.IsTraditionalChinese)
        : t.Format("edict.goal." + d.Metric, d.Target);
    internal static string Objective(LocalizationService t, ImperialEdict e)
    {
        if (e.Design is not { } d) return t.T("quest.desc." + DynamicEdicts.Key(e.Id));
        return Goal(t, d) + "    ·    " + t.Format("quest.duration", d.Months);
    }
    internal static string Title(LocalizationService t, ImperialEdict e) =>
        e.Design is { } d && Words(d, t.IsTraditionalChinese) is { } w ? w.Title : t.T("quest." + DynamicEdicts.Key(e.Id));
    internal static string Effects(EdictDesign d, bool zh, int? score = null, int? prestige = null)
    {
        var bonus = StoryContent.Current.Rewards[d.Difficulty - 1];
        return zh ?
            $"奉詔 好感 +{d.AcceptFavor}，不可放棄。完成 好感 +{d.CompletedFavor}、功績 +{d.CompletedMerit}、金錢 +{d.Gold}、積分 +{score ?? bonus.Score}、聲望 +{prestige ?? bonus.Prestige}。\n失敗 好感 {d.FailedFavor}、聲望 {d.FailedPrestige}。拒詔或逾期 好感 {d.DeclinedFavor}、聲望 {d.DeclinedPrestige}。" :
            $"Accept +{d.AcceptFavor} favor, cannot abandon. Complete +{d.CompletedFavor} favor, +{d.CompletedMerit} merit, +{d.Gold} gold, +{score ?? bonus.Score} score, +{prestige ?? bonus.Prestige} prestige.\nFail {d.FailedFavor} favor, {d.FailedPrestige} prestige. Refuse or ignore {d.DeclinedFavor} favor, {d.DeclinedPrestige} prestige.";
    }
}
