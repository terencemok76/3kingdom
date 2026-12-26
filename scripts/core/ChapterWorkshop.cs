using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class ChapterWorkshop
{
    internal sealed record Words(string Title, string Intro, string Speech);
    internal sealed record Edit(StoryRules.Chapter Chapter, Words? Zh, Words? En, string? Bgm = null,
        StoryPerformance? Performance = null);
    private static string Path => StoryMods.WorkshopPath("chapter");
    private static Dictionary<string, Edit> _edits = new();
    private static Dictionary<(GameLanguage, string), string> _words = new();
    internal static bool LoadFailed { get; private set; }
    internal static string? Translation(GameLanguage language, string key) => _words.GetValueOrDefault((language, key));
    internal static Edit? Find(string id) => _edits.GetValueOrDefault(id);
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
            GD.PushWarning("Cannot load chapter workshop: " + ex.Message);
        }
    }

    internal static void Save(string id, Edit? edit)
    {
        if (LoadFailed || edit != null && edit.Chapter.Id != id) throw new InvalidDataException(id);
        var entries = new Dictionary<string, Edit>(_edits);
        if (edit == null && !StoryRules.Originals.Any(c => c.Id == id) &&
            (StoryWorkshop.LoadFailed || StoryEventRules.Events.Any(e => StoryLinks.Chapter(e.Key.EventId) == id)))
            throw new InvalidOperationException("Chapter has linked events.");
        if (edit == null) entries.Remove(id);
        else entries[id] = edit;
        Install(entries.Values.ToArray(), true);
    }

    internal static void Install(Edit[] edits, bool save, StoryContent.Pack? validateOnly = null)
    {
        var entries = edits.ToDictionary(e => e.Chapter.Id);
        var pack = validateOnly ?? StoryContent.Current;
        var originals = pack.Chapters.Select(c => new StoryRules.Chapter(c.Id, pack.Scenario, c.Year, c.Month,
            c.Faction, c.Speaker, c.Background, c.Illustration, c.RequireLandOf)).ToArray();
        var chapters = originals.ToList();
        var words = new Dictionary<(GameLanguage, string), string>();
        foreach (var e in edits)
        {
            var c = e.Chapter;
            int index = Array.FindIndex(originals, item => item.Id == c.Id);
            if (e.Bgm != null && !StoryMusic.Valid(e.Bgm) || c.Scenario != pack.Scenario || !Enum.IsDefined(c.Background) ||
                c.Illustration < 0 || c.Illustration > StoryDialogue.Illustrations.Length ||
                e.Performance?.Valid(true, null, earlier: id => pack.Events.Any(a => a.Id == id &&
                    a.Year * 12 + a.Month < c.Year * 12 + c.Month)) == false || (e.Zh == null && e.En == null))
                throw new InvalidDataException(c.Id);
            if (index >= 0)
            {
                var original = originals[index];
                chapters[index] = original with { Background = c.Background, Illustration = c.Illustration };
            }
            else
            {
                var rules = pack.Rules;
                if (!c.Id.StartsWith("chapter_", StringComparison.Ordinal) || !Guid.TryParseExact(c.Id[8..], "N", out _) ||
                    pack.Events.Any(x => x.Id == c.Id) || c.RequireLandOf != 0 ||
                    c.Faction <= 0 || c.Speaker <= 0 || c.Year is < 1 or > 999 || c.Month is < 1 or > 12 ||
                    c.Year * 12 + c.Month < rules.FirstCopyYear * 12 + rules.FirstCopyMonth)
                    throw new InvalidDataException(c.Id);
                chapters.Add(c);
            }
            foreach (var lang in Enum.GetValues<GameLanguage>())
            {
                var copy = lang == GameLanguage.TraditionalChinese ? e.Zh : e.En;
                if (copy == null && index >= 0) continue;
                copy ??= (e.Zh ?? e.En)!;
                if (string.IsNullOrWhiteSpace(copy.Title) || copy.Title.Length > 50 || copy.Title.Any(char.IsControl) ||
                    !ValidLines(copy.Intro) || !ValidLines(copy.Speech)) throw new InvalidDataException(c.Id);
                string key = "chapter." + c.Id;
                words[(lang, key)] = copy.Title;
                words[(lang, key + ".intro")] = copy.Intro;
                words[(lang, key + ".speech")] = copy.Speech;
            }
        }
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
        _words = words;
        StoryRules.Chapters = chapters.ToArray();
    }

    internal static bool ValidLines(string value) => !string.IsNullOrWhiteSpace(value) &&
        value.Split('\n') is { Length: <= 8 } lines &&
        lines.All(s => !string.IsNullOrWhiteSpace(s) && s.Length <= 220 && !s.Any(char.IsControl));
}
