using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Only data from known templates is executable. A copy gets a new identity and no parent.
internal static class StoryWorkshop
{
    internal sealed record Copy(string Title, string Intro, string Report, string Reply, string Body, string Accept);
    internal sealed record Edit(string Id, string Template, int Year, int Month, int Faction, int Ruler, int City,
        StoryDialogue.Background Background, int Illustration, int Target, Copy? Zh, Copy? En);
    private static Dictionary<string, Edit> _edits = new();
    private static Dictionary<(GameLanguage, string), string> _words = new();
    private static string Path => ProjectSettings.GlobalizePath("user://story-workshop-v1.json");
    internal static string? Translation(GameLanguage language, string key) => _words.GetValueOrDefault((language, key));
    internal static Edit? Find(string id) => _edits.GetValueOrDefault(id);
    internal static bool LoadFailed { get; private set; }

    internal static Edit Default(StoryEventRecord key) =>
        new(key.EventId, key.EventId, key.Year, key.Month, key.FactionId, key.RulerId, key.CityId,
            StoryDialogue.DefaultBackground(key.EventId), StoryDialogue.DefaultIllustration(key.EventId),
            StoryLinks.OriginalQuests.FirstOrDefault(x => x.Event == key.EventId) is { } link
                ? QuestRules.Originals.Single(q => q.Id == link.Quest).Target : 1, null, null);

    internal static Copy Read(Edit e, LocalizationService text, GameLanguage language)
    {
        if ((language == GameLanguage.TraditionalChinese ? e.Zh : e.En) is { } copy) return copy;
        if (e.Id != e.Template && (e.Zh ?? e.En) is { } fallback) return fallback;
        string Story(string suffix) => text.Original(language, "story." + e.Template + suffix);
        string Line(string suffix) => text.Original(language, "dialogue." + e.Template + suffix);
        return new(Story(""), Line(".intro"), Line(".report"), Line(".reply"), Story(".body"), Story(".accept"));
    }

    internal static void Load(LocalizationService text)
    {
        try
        {
            Apply(File.Exists(Path) ? JsonSerializer.Deserialize<Edit[]>(File.ReadAllText(Path))
                ?? throw new InvalidDataException() : Array.Empty<Edit>(), text, false);
            LoadFailed = false;
        }
        catch (Exception ex)
        {
            Apply(Array.Empty<Edit>(), text, false);
            LoadFailed = true;
            GD.PushWarning("Cannot load story workshop: " + ex.Message);
        }
    }

    internal static void Save(string id, Edit? edit, LocalizationService text)
    {
        if (LoadFailed) throw new InvalidDataException("story-workshop-v1.json");
        var list = _edits.Values.Where(x => x.Id != id).ToList();
        if (edit != null) list.Add(edit);
        Apply(list.ToArray(), text, true);
    }

    private static void Apply(Edit[] edits, LocalizationService text, bool persist)
    {
        var entries = edits.ToDictionary(x => x.Id);
        var words = new Dictionary<(GameLanguage, string), string>();
        var events = StoryEventRules.Originals.ToList();
        var tasks = QuestRules.Originals.ToList();
        var scenes = StoryLinks.OriginalScenes.ToList();
        var links = StoryLinks.OriginalQuests.ToList();
        foreach (var e in edits)
        {
            var source = StoryEventRules.Originals.Single(d => d.Key.EventId == e.Template);
            bool added = e.Id != e.Template;
            if (!Enum.IsDefined(e.Background) || e.Illustration < 0 || e.Illustration > StoryDialogue.Illustrations.Length ||
                e.Target is < 1 or > 100 || (e.Zh == null && e.En == null)) throw new InvalidDataException(e.Id);
            if (added)
            {
                if (!Regex.IsMatch(e.Id, @"\Acustom_[0-9a-f]{32}\z") || e.Month is < 1 or > 12 ||
                    e.Year is < 1 or > 999 || e.Year * 12 + e.Month <
                        StoryContent.Current.Rules.FirstCopyYear * 12 + StoryContent.Current.Rules.FirstCopyMonth ||
                    e.Faction <= 0 || e.City <= 0 || e.Ruler <= 0) throw new InvalidDataException(e.Id);
                events.Add(new(source.Key with { EventId = e.Id, Year = e.Year, Month = e.Month,
                    FactionId = e.Faction, RulerId = e.Ruler, CityId = e.City }, source.Effect));
            }
            if (added) scenes.Add(new(e.Id, null, e.Id));
            var linked = StoryLinks.OriginalQuests.FirstOrDefault(x => x.Event == e.Template);
            var task = QuestRules.Originals.SingleOrDefault(t => t.Id == linked?.Quest);
            string taskId = added ? "task_" + e.Id : task?.Id ?? "";
            if (task != null)
            {
                var updated = task with { Id = taskId, Target = e.Target };
                if (added)
                {
                    tasks.Add(updated);
                    links.Add(new(e.Id, taskId));
                }
                else tasks[tasks.IndexOf(task)] = updated;
            }
            foreach (var lang in Enum.GetValues<GameLanguage>())
            {
                var c = Read(e, text, lang);
                if (new[] { c.Title, c.Intro, c.Report, c.Reply, c.Body, c.Accept }.Any(string.IsNullOrWhiteSpace) ||
                    new[] { c.Title, c.Intro, c.Report, c.Reply, c.Body, c.Accept }.Any(s => s.Any(char.IsControl)) ||
                    c.Title.Length > 50 || c.Accept.Length > 32 || c.Body.Length > 300 ||
                    Math.Max(c.Intro.Length, Math.Max(c.Report.Length, c.Reply.Length)) > 220 ||
                    Regex.IsMatch(Regex.Replace(c.Body, @"\{[012]\}", ""), "[{}]"))
                    throw new InvalidDataException(e.Id);
                string key = "story." + e.Id, line = "dialogue." + e.Id;
                words[(lang, key)] = c.Title;
                words[(lang, key + ".body")] = c.Body;
                words[(lang, key + ".accept")] = c.Accept;
                words[(lang, key + ".effect")] = text.Original(lang, "story." + e.Template + ".effect");
                words[(lang, line + ".intro")] = c.Intro;
                words[(lang, line + ".report")] = c.Report;
                words[(lang, line + ".reply")] = c.Reply;
                if (task == null) continue;
                bool farm = task.Id == "ye_fields";
                bool zh = lang == GameLanguage.TraditionalChinese;
                words[(lang, "quest." + taskId)] = added ? c.Title : text.Original(lang, "quest." + task.Id);
                words[(lang, "quest.desc." + taskId)] = zh ?
                    $"在指定城市將{(farm ? "農業" : "城防")}提高 {e.Target} 點，最高計至 100。" :
                    $"Raise {(farm ? "agriculture" : "defense")} in the target city by {e.Target}, up to 100.";
            }
        }
        if (persist)
        {
            File.WriteAllText(Path + ".tmp", JsonSerializer.Serialize(edits, new JsonSerializerOptions
            {
                WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }));
            File.Move(Path + ".tmp", Path, true);
        }
        _edits = entries;
        _words = words;
        StoryLinks.Install(events.ToArray(), tasks.ToArray(), scenes.ToArray(), links.ToArray());
    }
}
