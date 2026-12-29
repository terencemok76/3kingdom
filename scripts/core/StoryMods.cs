using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Only the selection changes while the game runs. Each installation owns its saved workshop files.
internal static class StoryMods
{
    internal sealed record Bundle(int ModVersion, string Name, StoryContent.Pack Story,
        StoryWorkshop.Edit[] Events, ChapterWorkshop.Edit[] Chapters, QuestWorkshop.Edit[] Quests,
        EdictDesign[] Edicts, Dictionary<string, int> Settings);
    internal sealed record Item(string Id, string Name);
    private static readonly JsonSerializerOptions Format = new(StoryContent.Options)
    {
        WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private static readonly JsonSerializerOptions Local = new() { PropertyNameCaseInsensitive = true, AllowDuplicateProperties = false };
    private static string Root => ProjectSettings.GlobalizePath("user://mods/");
    internal static string Exports => Path.Combine(Root, "exports");
    private static string Library => Path.Combine(Root, "library");
    private static string Selection => Path.Combine(Root, "selected.txt");
    private static string _activeId = "", _activeScenario = "";
    internal static string Active => _activeScenario == StoryContent.Current.Scenario ? _activeId : "";
    internal static string Next { get; private set; } = "";
    internal static string Error { get; private set; } = "";
    private const int Limit = 8 * 1024 * 1024;

    private static string Folder(string id) => Guid.TryParseExact(id, "N", out _)
        ? Path.Combine(Library, id) : throw new InvalidDataException("Invalid MOD ID");
    private static string FileFor(string folder, string kind) => Path.Combine(folder, kind + "-workshop-v1.json");
    private static string LocalKind(string kind) => StoryContent.Current.Scenario switch
    {
        StoryContent.Seventh => "story7-" + kind,
        StoryContent.Sixth => "story6-" + kind,
        StoryContent.Fifth => "story5-" + kind,
        StoryContent.Fourth => "story4-" + kind,
        StoryContent.Third => "story3-" + kind,
        StoryContent.Second => "story2-" + kind,
        _ => kind
    };
    internal static string WorkshopPath(string kind) => Active == "" ?
        FileFor(ProjectSettings.GlobalizePath("user://"), LocalKind(kind)) : FileFor(Folder(Active), kind);

    private static string Read(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length is <= 0 or > Limit) throw new InvalidDataException("Missing file or size outside 1 B – 8 MiB");
        return File.ReadAllText(path, new System.Text.UTF8Encoding(false, true));
    }

    internal static StoryContent.Pack? Start()
    {
        try
        {
            if (!File.Exists(Selection)) return null;
            var id = Read(Selection).Trim();
            if (id == "local") return null;
            var pack = StoryContent.Parse(Read(Path.Combine(Folder(id), "story.json")));
            _activeScenario = pack.Scenario;
            _activeId = Next = id;
            return pack;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            GD.PushWarning("MOD fallback: " + Error);
            return null;
        }
    }

    internal static Item[] Items()
    {
        Directory.CreateDirectory(Library);
        return Directory.EnumerateDirectories(Library).Select(Path.GetFileName)
            .Where(id => Guid.TryParseExact(id, "N", out _)).Select(id =>
            {
                try { return new Item(id!, Read(Path.Combine(Folder(id!), "name.txt"))); }
                catch (Exception) { return new Item(id!, "⚠ " + id); }
            }).OrderBy(m => m.Name).ThenBy(m => m.Id).ToArray();
    }

    private static void Validate(Bundle b, LocalizationService text, WorldState world)
    {
        if (b.ModVersion != 1 || string.IsNullOrWhiteSpace(b.Name) || b.Name.Length > 60 || b.Name.Any(char.IsControl) ||
            b.Story.Scenario != world.StoryId) throw new InvalidDataException("MOD version / name / scenario");
        var pack = StoryContent.Parse(JsonSerializer.Serialize(b.Story, Format));
        ChapterWorkshop.Install(b.Chapters, false, pack);
        QuestWorkshop.Install(b.Quests, false, pack);
        if (b.Edicts.Any(e => !EdictWorkshop.Valid(e, pack)) || b.Edicts.DistinctBy(e => e.Id).Count() != b.Edicts.Length)
            throw new InvalidDataException("Invalid or duplicate edict");
        var chapters = pack.Calendar.Select(c => c.Id).Concat(b.Chapters.Select(c => c.Chapter.Id)).Distinct().ToArray();
        StoryWorkshop.Apply(b.Events, text, false, pack, chapters);
        var fields = ScenarioWorkshop.Entries(world, null, pack).SelectMany(entry =>
            entry.Fields.Select(f => (Key: entry.Id + "/" + f.Key, Field: f))).ToDictionary(x => x.Key, x => x.Field);
        foreach (var (key, value) in b.Settings)
            if (!fields.TryGetValue(key, out var field) || value < field.Min || value > field.Max)
                throw new InvalidDataException("Invalid setting: " + key);
    }

    private static Bundle Snapshot(string id, string name)
    {
        string folder = id == "" ? ProjectSettings.GlobalizePath("user://") : Folder(id);
        T Load<T>(string kind, T empty) where T : class
        {
            var path = FileFor(folder, id == "" ? LocalKind(kind) : kind);
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(Read(path), Local)
                ?? throw new InvalidDataException(kind) : empty;
        }
        var story = id == "" ? StoryContent.Current : StoryContent.Parse(Read(Path.Combine(folder, "story.json")));
        return new(1, name.Trim(), story, Load("story", Array.Empty<StoryWorkshop.Edit>()),
            Load("chapter", Array.Empty<ChapterWorkshop.Edit>()), Load("quest", Array.Empty<QuestWorkshop.Edit>()),
            Load("edict", Array.Empty<EdictDesign>()), Load("yellow-turban", new ScenarioWorkshop()).Values);
    }

    internal static Bundle Check(Item item, LocalizationService text, WorldState world)
    {
        var b = Snapshot(item.Id, item.Name);
        Validate(b, text, world);
        return b;
    }

    internal static string Export(string name, LocalizationService text, WorldState world)
    {
        var b = Check(new(Active, name), text, world);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(b, Format);
        if (bytes.Length > Limit) throw new InvalidDataException("MOD > 8 MiB");
        Directory.CreateDirectory(Exports);
        string path = Path.Combine(Exports, $"story-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}.json");
        using var output = new FileStream(path, FileMode.CreateNew, System.IO.FileAccess.Write);
        output.Write(bytes);
        return path;
    }

    internal static Item Import(string path, LocalizationService text, WorldState world)
    {
        if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("JSON only");
        var json = Read(path);
        using var doc = JsonDocument.Parse(json);
        var b = doc.RootElement.TryGetProperty("modVersion", out _)
            ? JsonSerializer.Deserialize<Bundle>(json, Format) ?? throw new InvalidDataException("Empty MOD")
            : new Bundle(1, Path.GetFileNameWithoutExtension(path), StoryContent.Parse(json), [], [], [], [], new());
        Validate(b, text, world);
        var item = new Item(Guid.NewGuid().ToString("N"), b.Name);
        var folder = Folder(item.Id);
        var stage = folder + ".tmp";
        Directory.CreateDirectory(stage);
        File.WriteAllText(Path.Combine(stage, "name.txt"), item.Name);
        File.WriteAllText(Path.Combine(stage, "story.json"), JsonSerializer.Serialize(b.Story, Format));
        File.WriteAllText(FileFor(stage, "story"), JsonSerializer.Serialize(b.Events));
        File.WriteAllText(FileFor(stage, "chapter"), JsonSerializer.Serialize(b.Chapters));
        File.WriteAllText(FileFor(stage, "quest"), JsonSerializer.Serialize(b.Quests));
        File.WriteAllText(FileFor(stage, "edict"), JsonSerializer.Serialize(b.Edicts));
        File.WriteAllText(FileFor(stage, "yellow-turban"), JsonSerializer.Serialize(new ScenarioWorkshop { Values = b.Settings }));
        Directory.Move(stage, folder);
        return item;
    }

    internal static void Select(Item? item, LocalizationService text, WorldState world)
    {
        if (item != null) Check(item, text, world);
        Directory.CreateDirectory(Root);
        File.WriteAllText(Selection + ".tmp", item?.Id ?? "local");
        File.Move(Selection + ".tmp", Selection, true);
        Next = item?.Id ?? "";
        Error = "";
    }
}
