using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class QuestWorkshop
{
    internal sealed record Words(string Title, string Description);
    internal sealed record Edit(QuestRules.Task Task, Words? Zh, Words? En);
    internal static readonly string[] Metrics = { "farm", "commerce", "defense", "food", "gold", "troops",
        "horses", "officers", "expand", "victory" };
    internal static readonly string[] Categories = { "realm", "officer", "battle" };
    private static Dictionary<string, Edit> _edits = new();
    private static string Path => StoryMods.WorkshopPath("quest");
    internal static bool LoadFailed { get; private set; }
    internal static Edit? Find(string id) => _edits.GetValueOrDefault(id);
    internal static bool General(QuestRules.Task task) => Categories.Contains(task.Category);
    internal static int MaxTarget(string metric) => metric switch
    {
        "victory" => 1, "farm" or "commerce" or "defense" => 100, _ => 1000000
    };
    internal static string Label(string metric, bool zh) => metric switch
    {
        "farm" => zh ? "農業" : "Agriculture", "commerce" => zh ? "商業" : "Commerce",
        "defense" => zh ? "城防" : "Defense", "food" => zh ? "糧食" : "Food",
        "gold" => zh ? "金錢" : "Gold", "troops" => zh ? "兵力" : "Troops",
        "horses" => zh ? "馬匹" : "Horses", "officers" => zh ? "勢力武將數" : "Faction officers",
        "expand" => zh ? "持有城池數" : "Cities held", "victory" => zh ? "戰役勝利" : "Battle victory",
        _ => metric
    };
    internal static string Objective(string metric, int target, bool zh)
    {
        if (metric == "victory") return zh ? "接取後贏得一場有結算戰報的戰役" : "Win one settled battle after accepting";
        string scope = metric is "expand" or "officers" ? "" : zh ? "指定城市　" : "Assigned city    ";
        string cap = MaxTarget(metric) == 100 ? (zh ? "（上限 100）" : " (cap 100)") : "";
        return $"{scope}{Label(metric, zh)} +{target}{cap}";
    }

    internal static bool ValidChain(IEnumerable<QuestRules.Task> source)
    {
        var tasks = source.ToDictionary(q => q.Id);
        var done = new HashSet<string>();
        foreach (var q in tasks.Values)
        {
            if (!General(q) || !Metrics.Contains(q.Metric ?? q.Id) || q.Months is < 1 or > 120 ||
                q.Reward is < 0 or > 1000000 || q.Difficulty is < 1 or > 5 ||
                q.Target < 1 || q.Target > MaxTarget(q.Metric ?? q.Id)) return false;
            var chain = new HashSet<string>();
            for (string? id = q.Id; id != null && !done.Contains(id);)
            {
                if (!chain.Add(id) || !tasks.TryGetValue(id, out var step)) return false;
                id = step.Requires;
            }
            done.UnionWith(chain);
        }
        return true;
    }

    internal static string? Translation(GameLanguage language, string key)
    {
        if (!key.StartsWith("quest.", StringComparison.Ordinal)) return null;
        bool desc = key.StartsWith("quest.desc.", StringComparison.Ordinal);
        string id = key[(desc ? 11 : 6)..];
        if (Find(id) is not { } edit) return null;
        var words = language == GameLanguage.TraditionalChinese ? edit.Zh : edit.En;
        if (words == null && !QuestRules.Originals.Any(q => q.Id == id)) words = edit.Zh ?? edit.En;
        return desc ? words?.Description : words?.Title;
    }

    internal static void Load()
    {
        try
        {
            Install(File.Exists(Path) ? JsonSerializer.Deserialize<Edit[]>(File.ReadAllText(Path))
                ?? throw new InvalidDataException() : Array.Empty<Edit>(), false);
            LoadFailed = false;
        }
        catch (Exception ex)
        {
            Install(Array.Empty<Edit>(), false);
            LoadFailed = true;
            GD.PushWarning("Cannot load quest workshop: " + ex.Message);
        }
    }
    internal static void Save(string id, Edit? edit)
    {
        if (LoadFailed || edit != null && edit.Task.Id != id) throw new InvalidDataException(id);
        var entries = new Dictionary<string, Edit>(_edits);
        if (edit == null) entries.Remove(id);
        else entries[id] = edit;
        Install(entries.Values.ToArray(), true);
    }

    internal static QuestRules.Task[] Merge(QuestRules.Task[] source) =>
        source.Select(q => Find(q.Id)?.Task ?? q)
            .Concat(_edits.Values.Where(e => !source.Any(q => q.Id == e.Task.Id)).Select(e => e.Task)).ToArray();

    internal static void Install(Edit[] edits, bool save, StoryContent.Pack? validateOnly = null)
    {
        var entries = edits.ToDictionary(e => e.Task.Id);
        var pack = validateOnly ?? StoryContent.Current;
        var tasks = pack.Quests.Where(General).ToDictionary(q => q.Id);
        foreach (var e in edits)
        {
            string id = e.Task.Id;
            if (!tasks.ContainsKey(id) && (!id.StartsWith("quest_", StringComparison.Ordinal) ||
                !Guid.TryParseExact(id[6..], "N", out _) || pack.Quests.Any(q => q.Id == id) ||
                pack.Missions.Any(m => m.Task.Id == id) || pack.Edicts.Orders.Any(o => o.Id == id) || pack.Edicts.Emergencies.Any(q => q.Id == id))) throw new InvalidDataException(id);
            if (e.Zh == null && e.En == null) throw new InvalidDataException(id);
            foreach (var words in new[] { e.Zh, e.En })
                if (words != null && (string.IsNullOrWhiteSpace(words.Title) || words.Title.Length > 50 ||
                    string.IsNullOrWhiteSpace(words.Description) || words.Description.Length > 300 ||
                    words.Title.Any(char.IsControl) || words.Description.Any(char.IsControl))) throw new InvalidDataException(id);
            tasks[id] = e.Task;
        }
        if (!ValidChain(tasks.Values)) throw new InvalidDataException("Invalid quest or prerequisite chain");
        if (validateOnly != null) return;
        if (save)
        {
            File.WriteAllText(Path + ".tmp", JsonSerializer.Serialize(edits, new JsonSerializerOptions
            {
                WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }));
            File.Move(Path + ".tmp", Path, true);
        }
        _edits = entries;
        QuestRules.RefreshCatalog();
    }
}
