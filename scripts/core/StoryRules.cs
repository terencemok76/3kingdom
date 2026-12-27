using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// A chapter is witnessed by the player, regardless of which faction owns the linked decisions.
internal static class StoryRules
{
    internal sealed record Chapter(string Id, string Scenario, int Year, int Month, int Faction, int Speaker,
        StoryDialogue.Background Background, int Illustration, int RequireLandOf = 0);
    internal static string Proclamation => StoryContent.Current.Rules.OpeningChapter;
    internal static string Expedition => StoryContent.Current.Rules.ExpeditionChapter;
    internal static readonly Chapter[] Originals = StoryContent.Current.Chapters.Select(c =>
        new Chapter(c.Id, StoryContent.Current.Scenario, c.Year, c.Month, c.Faction, c.Speaker,
            c.Background, c.Illustration, c.RequireLandOf)).ToArray();
    internal static Chapter[] Chapters { get; set; } = Originals;

    internal static int CurrentRuler(WorldState world, int faction, int original)
    {
        int id = world.GetFaction(faction)?.RulerOfficerId ?? 0;
        return world.GetOfficer(id) is { IsCustomRuler: false, CaptiveFactionId: <= 0 } ? id : original;
    }

    private static Chapter Bind(WorldState world, Chapter chapter) =>
        StoryContent.Current.Chapters.Any(c => c.Id == chapter.Id && c.FollowRuler &&
            c.Faction == chapter.Faction && c.Speaker == chapter.Speaker)
        ? chapter with { Speaker = CurrentRuler(world, chapter.Faction, chapter.Speaker) } : chapter;

    private static bool CanShow(WorldState world, Chapter chapter) =>
        world.Mode == CampaignMode.Historical && world.StoryId == chapter.Scenario &&
        (chapter.RequireLandOf == 0 || world.Cities.Any(c => c.OwnerFactionId == chapter.RequireLandOf)) &&
        world.GetFaction(chapter.Faction) is { } faction && faction.RulerOfficerId == chapter.Speaker &&
        faction.OfficerIds.Contains(chapter.Speaker) && world.Cities.Any(c => c.OwnerFactionId == chapter.Faction) &&
        world.GetOfficer(chapter.Speaker) is { CaptiveFactionId: <= 0 } speaker && speaker.IsAliveIn(world.Year);

    internal static StoryProgress? Find(WorldState world, int viewer, string scene) =>
        world.Stories.FirstOrDefault(p => p.ScenarioId == world.StoryId && p.ViewerFactionId == viewer && p.SceneId == scene);

    internal static void Collect(WorldState world)
    {
        if (world.Factions.FirstOrDefault(f => f.IsPlayer) is not { } viewer) return;
        foreach (var chapter in Chapters.Select(c => Bind(world, c)))
            if (world.Year == chapter.Year && world.Month == chapter.Month && CanShow(world, chapter) &&
                Find(world, viewer.Id, chapter.Id) == null)
                world.Stories.Add(new(world.StoryId, chapter.Id, viewer.Id, world.Year, world.Month));
    }

    internal static Chapter? Pending(WorldState world, int viewer)
    {
        if (world.Stories.Count == 0 || world.GetFaction(viewer)?.IsPlayer != true ||
            world.GetPendingSuccession(viewer) != null) return null;
        return Chapters.Select(c => Bind(world, c)).FirstOrDefault(c => Find(world, viewer, c.Id) is { Seen: false } p &&
            p.Year == c.Year && p.Month == c.Month && CanShow(world, c));
    }

    internal static void Finish(WorldState world, int viewer, Chapter chapter, StoryConversation? conversation = null)
    {
        if (Pending(world, viewer) == chapter && Find(world, viewer, chapter.Id) is { } progress)
        {
            progress.Seen = true;
            if (conversation?.Owns(world, null) == true)
            {
                progress.Replies = conversation.Replies;
                if (conversation.Apply(world)) StoryEventRules.DialogueChanged(world);
            }
        }
    }

    internal static void FinishDialogue(WorldState world, StoryEventRecord entry, string scene, StoryConversation? conversation = null)
    {
        if (world.GetFaction(entry.FactionId)?.IsPlayer != true ||
            StoryLinks.Dialogue(entry.EventId) != scene || !world.StoryEvents.Any(e => ReferenceEquals(e, entry))) return;
        bool commit = !entry.DialogueSeen && entry.Status == StoryEventStatus.Pending &&
            conversation is { Answer: null } && conversation.Owns(world, entry) && StoryEventRules.Offer(world, entry) != null;
        entry.DialogueSeen = true;
        if (Find(world, entry.FactionId, scene) == null)
            world.Stories.Add(new(world.StoryId, scene, entry.FactionId, entry.Year, entry.Month) { Seen = true });
        if (commit)
        {
            entry.Replies = conversation!.Replies;
            if (conversation.Apply(world)) StoryEventRules.DialogueChanged(world);
        }
    }
}
