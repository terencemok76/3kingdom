using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Narrative context never requires the player to watch a scene before simulation can run.
internal static class StoryLinks
{
    internal sealed record SceneLink(string Event, string? Chapter, string? Dialogue);
    internal sealed record QuestLink(string Event, string Quest, string? ChoiceId = null);
    internal static SceneLink[] OriginalScenes { get; private set; } = Scenes();
    internal static QuestLink[] OriginalQuests { get; private set; } = Quests();
    internal static void ResetLinks()
    {
        _scenes = OriginalScenes = Scenes();
        _quests = OriginalQuests = Quests();
    }
    private static SceneLink[] Scenes() => StoryContent.Current.Events
        .Select(e => new SceneLink(e.Id, e.Chapter, e.Id)).ToArray();
    private static QuestLink[] Quests() => StoryContent.Current.Events.Where(e => e.Quest != null)
        .Select(e => new QuestLink(e.Id, e.Quest!)).ToArray();
    private static SceneLink[] _scenes = OriginalScenes;
    private static QuestLink[] _quests = OriginalQuests;
    internal static string? Dialogue(string id) => _scenes.FirstOrDefault(x => x.Event == id)?.Dialogue;
    internal static string? Chapter(string id) => _scenes.FirstOrDefault(x => x.Event == id)?.Chapter;
    internal static string? Source(string quest) => _quests.FirstOrDefault(x => x.Quest == quest)?.Event;
    internal static string? ChoiceForQuest(string id) => _quests.FirstOrDefault(x => x.Quest == id)?.ChoiceId;
    internal static QuestRules.Task[] Tasks(string id, string? choiceId = null) => _quests.Where(x => x.Event == id && x.ChoiceId == StoryEventRules.RouteChoice(choiceId))
        .Select(x => QuestRules.Catalog.Single(t => t.Id == x.Quest)).ToArray();

    internal static void OnAccepted(WorldState world, StoryEventRecord entry)
    {
        if (entry.Status != StoryEventStatus.Accepted || entry.OutcomeSuccess == false ||
            !world.StoryEvents.Any(e => ReferenceEquals(e, entry))) return;
        foreach (var task in Tasks(entry.EventId, entry.ChoiceId))
            if (StoryExperience.Allows(world, entry.FactionId, task.Id))
                QuestRules.StartTask(world, entry.FactionId, entry.CityId, task);
            else StoryExperience.Follow(world, entry, task);
    }

    internal static bool StillEligible(WorldState world, QuestProgress quest, string source) =>
        StoryEventRules.AcceptedAt(world, source, quest.FactionId, quest.CityId, ChoiceForQuest(quest.Id));

    internal static void Install(StoryEventRules.Definition[] events, QuestRules.Task[] tasks,
        SceneLink[] scenes, QuestLink[] quests, Action? beforeInstall = null,
        StoryContent.Pack? validateOnly = null, string[]? chapters = null)
    {
        var pack = validateOnly ?? StoryContent.Current;
        chapters ??= StoryRules.Chapters.Select(c => c.Id).ToArray();
        bool HasEvent(string id) => events.Any(d => d.Key.EventId == id);
        if (events.Select(d => d.Key.EventId).Distinct().Count() != events.Length ||
            tasks.Select(t => t.Id).Distinct().Count() != tasks.Length ||
            scenes.Select(x => x.Event).Distinct().Count() != scenes.Length ||
            quests.Select(x => x.Quest).Distinct().Count() != quests.Length ||
            scenes.Any(x => !HasEvent(x.Event) || x.Chapter != null && !chapters.Contains(x.Chapter)) ||
            quests.Any(x => !HasEvent(x.Event) || !tasks.Any(t => t.Id == x.Quest && t.Metric is "farm" or "defense")) ||
            tasks.Any(t => t.Metric != null && !QuestWorkshop.General(t) && !quests.Any(x => x.Quest == t.Id) && !pack.Missions.Any(m => m.Task.Id == t.Id) &&
                !pack.Edicts.Orders.Any(o => o.Id == t.Id)) ||
            pack.Edicts.Orders.Any(r => !tasks.Contains(r.Task) || quests.Any(x => x.Quest == r.Id)) ||
            pack.Missions.Any(r => !tasks.Contains(r.Task) || quests.Any(x => x.Quest == r.Task.Id) ||
                !chapters.Contains(r.Chapter)) ||
            events.Any(d => d.Parent == null ? d.Path != StoryEventRules.Branch.Start || d.RequiredQuest != null :
                !events.Any(p => p.Key.EventId == d.Parent && p.Key.FactionId == d.Key.FactionId &&
                    p.Key.Year * 12 + p.Key.Month < d.Key.Year * 12 + d.Key.Month) ||
                !(d.Path is StoryEventRules.Branch.Accepted or StoryEventRules.Branch.Declined or
                    StoryEventRules.Branch.RollSuccess or StoryEventRules.Branch.RollFailure ? d.RequiredQuest == null :
                    d.Path is StoryEventRules.Branch.Success or StoryEventRules.Branch.Setback &&
                    quests.Any(q => q.Event == d.Parent && q.ChoiceId == d.ParentChoice && q.Quest == d.RequiredQuest))))
            throw new InvalidOperationException("Invalid story, event or quest link.");
        if (validateOnly != null) return;
        beforeInstall?.Invoke();
        StoryEventRules.Events = events;
        QuestRules.Install(tasks);
        _scenes = scenes;
        _quests = quests;
    }
}
