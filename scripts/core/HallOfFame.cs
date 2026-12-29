using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal enum FameGroup { Standard, Mod, Debug, Test }

internal sealed record FameEntry(int Version, Guid Id, DateTimeOffset Finished, string StoryId,
    string StoryZh, string StoryEn, bool Defeat, FameGroup Group, CampaignResult Zh, CampaignResult En,
    CampaignMerit? Merit = null, StyleReport? Style = null, Historian? Verdict = null)
{
    public int? Score => Merit?.Total;
    public string? Grade => Merit?.Grade;
    internal CampaignResult For(LocalizationService t) => t.IsTraditionalChinese ? Zh : En;
    internal string Story(LocalizationService t) => t.IsTraditionalChinese ? StoryZh : StoryEn;
}

internal static class HallOfFame
{
    internal static string Root => Godot.ProjectSettings.GlobalizePath("user://hall-of-fame");

    internal static FameEntry Create(WorldState world, UnificationEnding ending, bool defeat)
    {
        var h = world.History!;
        var group = h.Automated ? FameGroup.Test : h.ModId.Length > 0 ? FameGroup.Mod :
            h.DebugRun ? FameGroup.Debug : FameGroup.Standard;
        var entry = new FameEntry(1, h.CampaignId, DateTimeOffset.UtcNow, world.StoryId, world.StoryNameZhHant,
            world.StoryNameEn, defeat, group, ending.Zh, ending.En,
            CampaignMerit.Calculate(world, ending.Zh, defeat), StyleReport.Analyze(h.Decisions));
        bool unresolved = h.Opening is { } start && world.BattleReports.Any(b => b.IncompleteSettlement &&
            (b.AttackerFactionId == start.PlayerId || b.DefenderFactionId == start.PlayerId));
        return entry with { Verdict = Historian.Assess(entry, h, unresolved) };
    }

    // Rename only after the entire entry and timeline have been written. First ending wins.
    internal static bool Save(string root, FameEntry entry, CampaignHistory history, CampaignBook? book = null)
    {
        string folder = Path.Combine(root, entry.Group.ToString());
        string path = Path.Combine(folder, $"{entry.Id:N}.json");
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(folder);
            bool upgrade = File.Exists(path);
            if (upgrade)
            {
                var first = Read(path, entry.Group);
                if (first == null || first.Id != entry.Id) return false;
                // Only fill a pre-D record on a matching ending. Preserve its timestamp and timeline.
                if (first.Merit != null || entry.Merit == null || first.Defeat != entry.Defeat ||
                    first.StoryId != entry.StoryId || first.Zh != entry.Zh || first.En != entry.En) return true;
                entry = first with { Merit = entry.Merit };
            }
            try
            {
                using (var stream = File.Create(temp))
                {
                    if (upgrade)
                    {
                        using var original = JsonDocument.Parse(File.ReadAllBytes(path));
                        if (!original.RootElement.TryGetProperty("History", out var timeline)) return false;
                        JsonSerializer.Serialize(stream, new { Entry = entry, History = timeline });
                    }
                    else JsonSerializer.Serialize(stream, new { Entry = entry, History = history, Book = book });
                    stream.Flush(true);
                }
                File.Move(temp, path, overwrite: upgrade);
                return true;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    // Skip the potentially large monthly timeline while browsing.
    private sealed record Header(FameEntry? Entry);
    private sealed record Archive(FameEntry? Entry, CampaignHistory? History, CampaignBook? Book);

    internal static CampaignBook ReadBook(string root, FameEntry entry, LocalizationService text)
    {
        try
        {
            using var file = File.OpenRead(Path.Combine(root, entry.Group.ToString(), $"{entry.Id:N}.json"));
            var data = JsonSerializer.Deserialize<Archive>(file);
            if (data?.Entry?.Id == entry.Id && data.Entry.Group == entry.Group)
            {
                if (data.Book is { Rows: not null } book && book.Rows.All(r => r != null && r.Kind != null &&
                    r.Zh != null && r.En != null))
                    return book with { Timeline = data.History?.CampaignId == entry.Id ? data.History : null };
                if (data.History is { Months: not null } history && history.CampaignId == entry.Id &&
                    history.Months.All(m => m?.CityOwners != null) && history.Opening is not { CityOwners: null } &&
                    history.Changes?.All(c => c?.Totals != null) == true && history.QuickBattles?.All(q => q != null) == true &&
                    history.Falls?.All(f => f != null) == true && history.Missions?.All(m => m != null) == true)
                    return CampaignBook.Build(entry, history, text);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        return CampaignBook.Build(entry, null, text);
    }
    private static FameEntry? Read(string path, FameGroup group)
    {
        using var stream = File.OpenRead(path);
        var entry = JsonSerializer.Deserialize<Header>(stream)?.Entry;
        return entry is { Version: 1, Zh: not null, En: not null, StoryZh: not null, StoryEn: not null }
            && entry.Merit is not { Valid: false } && entry.Group == group && entry.Id != Guid.Empty &&
            Path.GetFileNameWithoutExtension(path) == entry.Id.ToString("N") ? entry : null;
    }

    internal static bool Delete(string root, FameEntry entry)
    {
        if (entry.Id == Guid.Empty || !Enum.IsDefined(entry.Group)) return false;
        string path = Path.Combine(root, entry.Group.ToString(), $"{entry.Id:N}.json");
        try
        {
            // The record may have changed since the player opened the list.
            if (Read(path, entry.Group) != entry) return false;
            File.Delete(path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    internal static List<FameEntry> Load(string root, FameGroup group, out int skipped)
    {
        skipped = 0;
        var entries = new List<FameEntry>();
        string folder = Path.Combine(root, group.ToString());
        if (!Directory.Exists(folder)) return entries;
        try
        {
            foreach (string path in Directory.EnumerateFiles(folder, "*.json"))
            {
                try
                {
                    if (Read(path, group) is { } entry) entries.Add(entry);
                    else skipped++;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { skipped++; }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { skipped++; }
        return entries;
    }
}
