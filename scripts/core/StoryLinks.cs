using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Narrative context never requires the player to watch a scene before simulation can run.
internal static class StoryLinks
{
    internal sealed record SceneLink(string Event, string? Chapter, string? Dialogue);
    internal sealed record QuestLink(string Event, string Quest);
    internal static readonly SceneLink[] OriginalScenes = StoryContent.Current.Events
        .Select(e => new SceneLink(e.Id, e.Chapter, e.Id)).ToArray();
    internal static readonly QuestLink[] OriginalQuests = StoryContent.Current.Events.Where(e => e.Quest != null)
        .Select(e => new QuestLink(e.Id, e.Quest!)).ToArray();
    private static SceneLink[] _scenes = OriginalScenes;
    private static QuestLink[] _quests = OriginalQuests;
    internal static string? Dialogue(string id) => _scenes.FirstOrDefault(x => x.Event == id)?.Dialogue;
    internal static string? Chapter(string id) => _scenes.FirstOrDefault(x => x.Event == id)?.Chapter;
    internal static string? Source(string quest) => _quests.FirstOrDefault(x => x.Quest == quest)?.Event;
    internal static QuestRules.Task[] Tasks(string id) => _quests.Where(x => x.Event == id)
        .Select(x => QuestRules.Catalog.Single(t => t.Id == x.Quest)).ToArray();

    internal static void OnAccepted(WorldState world, StoryEventRecord entry)
    {
        if (entry.Status != StoryEventStatus.Accepted || !world.StoryEvents.Any(e => ReferenceEquals(e, entry))) return;
        foreach (var task in Tasks(entry.EventId))
            QuestRules.StartTask(world, entry.FactionId, entry.CityId, task);
    }

    internal static bool StillEligible(WorldState world, QuestProgress quest, string source) =>
        StoryEventRules.AcceptedAt(world, source, quest.FactionId, quest.CityId);

    internal static void Install(StoryEventRules.Definition[] events, QuestRules.Task[] tasks,
        SceneLink[] scenes, QuestLink[] quests, Action? beforeInstall = null)
    {
        bool HasEvent(string id) => events.Any(d => d.Key.EventId == id);
        if (events.Select(d => d.Key.EventId).Distinct().Count() != events.Length ||
            tasks.Select(t => t.Id).Distinct().Count() != tasks.Length ||
            scenes.Select(x => x.Event).Distinct().Count() != scenes.Length ||
            quests.Select(x => x.Quest).Distinct().Count() != quests.Length ||
            scenes.Any(x => !HasEvent(x.Event) || x.Chapter != null && !StoryRules.Chapters.Any(c => c.Id == x.Chapter)) ||
            quests.Any(x => !HasEvent(x.Event) || !tasks.Any(t => t.Id == x.Quest && t.Metric is "farm" or "defense")) ||
            tasks.Any(t => t.Metric != null && !quests.Any(x => x.Quest == t.Id) && FactionMissions.For(t.Id) == null &&
                ExpeditionOrders.For(t.Id) == null) ||
            ExpeditionOrders.Routes.Any(r => !tasks.Contains(r.Task) || quests.Any(x => x.Quest == r.Id)) ||
            FactionMissions.Routes.Any(r => !tasks.Contains(r.Task) || quests.Any(x => x.Quest == r.Task.Id) ||
                !StoryRules.Chapters.Any(c => c.Id == r.Chapter)) ||
            events.Any(d => d.Parent == null ? d.Path != StoryEventRules.Branch.Start || d.RequiredQuest != null :
                !events.Any(p => p.Key.EventId == d.Parent && p.Key.FactionId == d.Key.FactionId &&
                    p.Key.Year * 12 + p.Key.Month < d.Key.Year * 12 + d.Key.Month) ||
                !(d.Path is StoryEventRules.Branch.Accepted or StoryEventRules.Branch.Declined ? d.RequiredQuest == null :
                    d.Path is StoryEventRules.Branch.Success or StoryEventRules.Branch.Setback &&
                    quests.Any(q => q.Event == d.Parent && q.Quest == d.RequiredQuest))))
            throw new InvalidOperationException("Invalid story, event or quest link.");
        beforeInstall?.Invoke();
        StoryEventRules.Events = events;
        QuestRules.Catalog = tasks;
        _scenes = scenes;
        _quests = quests;
    }
}
