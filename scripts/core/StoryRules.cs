using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// A chapter is witnessed by the player, regardless of which faction owns the linked decisions.
internal static class StoryRules
{
    internal sealed record Chapter(string Id, string Scenario, int Year, int Month, int Faction, int Speaker,
        StoryDialogue.Background Background, int Illustration, int RequireLandOf = 0)
    {
        internal string Variant { get; init; } = "";
        internal string ScriptKey => "chapter." + Id + (Variant.Length == 0 ? "" : "." + Variant);
    }
    internal static string Proclamation => StoryContent.Current.Rules.OpeningChapter;
    internal static string Expedition => StoryContent.Current.Rules.ExpeditionChapter;
    internal static bool IsHistoricalEvent(string id) => StoryContent.Current.HistoricalEvents.Any(c => c.Id == id);
    internal static Chapter[] Originals { get; private set; } = Calendar();
    internal static void ResetCalendar() => Chapters = Originals = Calendar();
    private static Chapter[] Calendar() => StoryContent.Current.Calendar.Select(c =>
        new Chapter(c.Id, StoryContent.Current.Scenario, c.Year, c.Month, c.Faction, c.Speaker,
            c.Background, c.Illustration, c.RequireLandOf)).ToArray();
    internal static Chapter[] Chapters { get; set; } = Originals;

    internal static int CurrentRuler(WorldState world, int faction, int original)
    {
        int id = world.GetFaction(faction)?.RulerOfficerId ?? 0;
        return world.GetOfficer(id) is { IsCustomRuler: false, CaptiveFactionId: <= 0 } ? id : original;
    }

    private static Chapter? Bind(WorldState world, Chapter chapter)
    {
        if (world.Mode != CampaignMode.Historical || world.StoryId != chapter.Scenario ||
            chapter.RequireLandOf != 0 && !world.Cities.Any(c => c.OwnerFactionId == chapter.RequireLandOf)) return null;
        var source = StoryContent.Current.Calendar.FirstOrDefault(c => c.Id == chapter.Id);
        if (source?.Chronicle == true)
        {
            var bound = ResolveChronicle(world, chapter);
            if (bound is { Variant.Length: > 0 } && source.VariantIllustrations != null &&
                source.VariantIllustrations.TryGetValue(bound.Variant, out int art))
                return bound with { Illustration = art };
            return bound;
        }
        if (source?.FollowRuler == true && source.Faction == chapter.Faction && source.Speaker == chapter.Speaker)
            chapter = chapter with { Speaker = CurrentRuler(world, chapter.Faction, chapter.Speaker) };
        if (chapter.Id == Expedition && chapter.Scenario == "yellow_turban_rebellion" &&
            chapter.Id == "three_armies" && world.GetCity(9)?.OwnerFactionId != chapter.Faction &&
            ChapterWorkshop.Find(chapter.Id) == null && StoryDialogue.ChapterPerformance(chapter.Id) == null)
            chapter = chapter with { Variant = "displaced", Illustration = 0, Background = StoryDialogue.Background.CommandTent };
        return world.GetFaction(chapter.Faction)?.RulerOfficerId == chapter.Speaker &&
            Available(world, chapter.Faction, chapter.Speaker) ? chapter : null;
    }

    private static Chapter? ResolveChronicle(WorldState world, Chapter chapter) =>
        chapter.Scenario switch
        {
            StoryContent.Seventh => ThreeKingdomsChronicle.Resolve(world, chapter),
            StoryContent.Sixth => RedCliffsChronicle.Resolve(world, chapter),
            StoryContent.Fifth => LongzhongChronicle.Resolve(world, chapter),
            StoryContent.Fourth => GuanduChronicle.Resolve(world, chapter),
            StoryContent.Third => RivalChronicle.Resolve(world, chapter),
            StoryContent.Second => DongZhuoChronicle.Resolve(world, chapter),
            _ => YellowTurbanChronicle.Resolve(world, chapter)
        };

    internal static bool Available(WorldState world, int faction, int actor) =>
        world.GetFaction(faction)?.OfficerIds.Contains(actor) == true && world.Cities.Any(c => c.OwnerFactionId == faction) &&
        world.GetOfficer(actor) is { CaptiveFactionId: <= 0 } speaker && speaker.IsAliveIn(world.Year);

    internal static StoryProgress? Find(WorldState world, int viewer, string scene) =>
        world.Stories.FirstOrDefault(p => p.ScenarioId == world.StoryId && p.ViewerFactionId == viewer && p.SceneId == scene);

    internal static string ReportKey(WorldState world, string id) =>
        Chapters.FirstOrDefault(c => c.Id == id) is { } chapter && Bind(world, chapter) is { } bound
            ? bound.ScriptKey : "chapter." + id;

    internal static void Collect(WorldState world)
    {
        if (world.Factions.FirstOrDefault(f => f.IsPlayer) is not { } viewer) return;
        if (world.Mode == CampaignMode.Historical && world.StoryId == StoryContent.Second)
            DongZhuoChronicle.AdvanceCourt(world);
        if (world.Mode == CampaignMode.Historical && world.StoryId == StoryContent.Third)
            RivalChronicle.AdvanceCourt(world);
        foreach (var chapter in Chapters)
            if (world.Year == chapter.Year && world.Month == chapter.Month &&
                Find(world, viewer.Id, chapter.Id) == null && Bind(world, chapter) is { } bound)
            {
                var progress = new StoryProgress(world.StoryId, chapter.Id, viewer.Id, world.Year, world.Month);
                world.Stories.Add(progress);
                if (world.StoryId == StoryContent.Seventh) ThreeKingdomsChronicle.Settle(world, bound, progress);
                if (world.StoryId == StoryContent.Sixth) RedCliffsChronicle.Settle(world, bound, progress);
                if (world.StoryId == StoryContent.Fifth) LongzhongChronicle.Settle(world, bound, progress);
                if (world.StoryId == StoryContent.Fourth) GuanduChronicle.Settle(world, bound);
            }
    }

    internal static Chapter? Pending(WorldState world, int viewer)
    {
        if (world.Stories.Count == 0 || world.GetFaction(viewer)?.IsPlayer != true ||
            world.GetPendingSuccession(viewer) != null) return null;
        return Chapters.Where(c => Find(world, viewer, c.Id) is { Seen: false } p &&
            p.Year == c.Year && p.Month == c.Month).Select(c => Bind(world, c)).FirstOrDefault(c => c != null);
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
