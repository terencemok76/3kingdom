using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryArchive
{
    private static string Folder => ProjectSettings.GlobalizePath(Profile);
    private static string Profile = "user://story-gallery-v1";
#if DEBUG
    internal static void UseTestProfile(string path) => Profile = path;
#endif
    private static string Filename(Guid id) => Path.Combine(Folder, id.ToString("N") + ".json");
    private static readonly HashSet<Guid> Retry = new();

    internal static void Capture(WorldState world, int viewer, string sceneId, StoryDialogue.Scene scene,
        LocalizationService t, StoryEventRecord? entry = null)
    {
        if (scene.Lines.Length == 0 || StoryRules.Find(world, viewer, sceneId) is not { Seen: true } progress ||
            world.StoryRecordings.Any(r => r.Scene == sceneId && r.Viewer == viewer && r.Scenario == world.StoryId &&
                (entry == null || r.Year == entry.Year && r.Month == entry.Month))) return;
        int Portrait(int id) => id > 0 ? world.GetOfficer(id)?.EffectivePortraitId ?? 0 : 0;
        var key = entry == null ? "chapter." + sceneId : "story." + entry.EventId;
        if (entry == null && scene.AudioKey.StartsWith(key + ".", StringComparison.Ordinal)) key = scene.AudioKey;
        var recording = new StoryRecording(Guid.NewGuid(), world.StoryId, sceneId, entry?.EventId, viewer,
            t.GetFactionName(world, viewer), entry?.Year ?? progress.Year, entry?.Month ?? progress.Month, t.T(key), (int)scene.Picture,
            scene.Illustration, scene.Ruler, scene.Adviser, Portrait(scene.Ruler), Portrait(scene.Adviser),
            scene.Lines.Select(l => new StorySpeech(l.OfficerId, l.Speaker, l.Text, Portrait(l.OfficerId), l.Direction,
                l.AudioLine, l.Alternate)).ToArray(),
            entry == null ? "" : t.T(key + ".accept"), t.T("story.decline"))
            { Decision = entry?.Status, Bgm = scene.Bgm, AudioKey = scene.AudioKey };
        if (scene.OrderAtEnd && progress.Replies?.FirstOrDefault() is { } order)
            recording.Effect = order.Label;
        world.StoryRecordings.Add(recording);
        Publish(recording);
    }

    internal static void Restore(WorldState world, int player)
    {
        foreach (var r in world.StoryRecordings)
            if (Valid(r) && r.Scenario == world.StoryId && r.Viewer == player &&
                StoryRules.Find(world, player, r.Scene)?.Seen == true && !File.Exists(Filename(r.Id)))
                Publish(r);
    }

    // Only update results when they actually change. Opening an earlier save must not erase later results.
    internal static void Sync(WorldState world, LocalizationService text)
    {
        foreach (var r in world.StoryRecordings)
        {
            bool changed = Retry.Contains(r.Id);
            if (r.Scene == StoryRules.Expedition && world.ImperialCourt?.Edicts.FirstOrDefault(e =>
                e.FactionId == r.Viewer && ExpeditionOrders.For(e.Id) != null) is { } order)
            {
                string summary = text.T("quest." + order.Id) + "  ·  " + EdictRules.Message(text, order);
                if (r.Effect != summary) { r.Effect = summary; changed = true; }
            }
            if (r.Scene == StoryRules.Proclamation && world.CustomStance is { } decision &&
                decision.FactionId == r.Viewer && r.Effect.Length == 0)
            {
                r.Effect = text.T("stance." + decision.Choice) + "   ·   " +
                    ImperialCourtRules.StanceEffect(world, text, decision.Choice);
                changed = true;
            }
            if (r.Event != null && world.StoryEvents.FirstOrDefault(e => e.EventId == r.Event &&
                e.StoryId == r.Scenario && e.FactionId == r.Viewer && e.Year == r.Year && e.Month == r.Month) is { } e)
            {
                if (e.Status != r.Decision)
                {
                    r.Decision = e.Status;
                    r.ChoiceId = e.ChoiceId;
                    if (e.Status == StoryEventStatus.Accepted)
                        r.Effect = StoryEventPolicy.Recorded(e, text.IsTraditionalChinese);
                    changed = true;
                }
            }
            if (r.Event == null || r.Decision == StoryEventStatus.Accepted)
            {
                var results = world.Quests.Where(q => q.FactionId == r.Viewer && (r.Event == null
                    ? FactionMissions.For(q.Id)?.Chapter == r.Scene ||
                        (r.Scene == StoryRules.Expedition && ExpeditionOrders.For(q.Id) != null)
                    : StoryLinks.Source(q.Id) == r.Event || r.Quests.Any(old => old.Id == q.Id)))
                    .Select(q => new RecordedQuest(q.Id, r.Quests.FirstOrDefault(old => old.Id == q.Id)?.Title ??
                        text.T("quest." + q.Id), q.Status, q.Current, q.Goal, q.Reward, q.ScoreEarned, q.PrestigeEarned)).ToArray();
                if (!results.SequenceEqual(r.Quests)) { r.Quests = results; changed = true; }
            }
            if (changed) Publish(r);
        }
    }

    internal static bool Valid(StoryRecording? r) => r is { Lines.Length: > 0, Quests: not null } &&
        r.Id != Guid.Empty && !string.IsNullOrWhiteSpace(r.Scene) && r.Lines.Select((l, i) => l is { Name: not null, Text: not null } &&
            (l.Direction is not { } d || (d.Backdrop == null || Enum.IsDefined((StoryDialogue.Background)d.Backdrop.Value)) &&
            (d.Illustration == null || d.Illustration >= 0 && d.Illustration <= StoryDialogue.Illustrations.Length) &&
            (d.Bgm == null || StoryMusic.Valid(d.Bgm)) && StoryPerformance.Forward(d.Next, i + 1, r.Lines.Length) &&
            (d.Choices == null || d.Choices.Length is >= 2 and <= 4 && d.Choices.All(j => j?.Label != null &&
                StoryPerformance.Forward(j.To, i + 1, r.Lines.Length))))).All(valid => valid) &&
        r.Quests.All(q => q != null) && !string.IsNullOrEmpty(r.Title) &&
        Enum.IsDefined((StoryDialogue.Background)r.Backdrop) && r.Illustration >= 0 &&
        r.Illustration <= StoryDialogue.Illustrations.Length;

    private static void Publish(StoryRecording r)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string path = Filename(r.Id);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(r));
            File.Move(path + ".tmp", path, true);
            Retry.Remove(r.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (Retry.Add(r.Id)) GD.PushWarning("Story gallery: " + ex.Message);
        }
    }

    internal static List<StoryRecording> Load()
    {
        var items = new List<StoryRecording>();
        try
        {
            if (!Directory.Exists(Folder)) return items;
            foreach (var file in Directory.EnumerateFiles(Folder, "*.json"))
            {
                try
                {
                    var r = JsonSerializer.Deserialize<StoryRecording>(File.ReadAllText(file));
                    if (Valid(r) && Path.GetFileNameWithoutExtension(file) == r!.Id.ToString("N")) items.Add(r);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
                {
                    GD.PushWarning("Story gallery entry: " + ex.Message);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning("Story gallery: " + ex.Message);
        }
        return items;
    }
}
