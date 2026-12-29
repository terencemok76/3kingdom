using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// One active campaign at a time. Each scenario retains its own immutable base pack.
internal static class StoryContent
{
    internal sealed record Rules(string OpeningChapter, string ExpeditionChapter, string ExpeditionDecision,
        int CourtFaction, int RebelFaction, int FirstCopyYear, int FirstCopyMonth,
        int AiLoyaltyBelow, int AiDefenseBelow, int AiFoodReserve, int AiGoldReserve, OfficerDecisions.Policy? OfficerDecisions = null,
        OfficerLoyalty.Policy? Loyalty = null);
    internal sealed record Chapter(string Id, int Year, int Month, int Faction, int Speaker,
        StoryDialogue.Background Background, int Illustration, int RequireLandOf = 0, string Bgm = "", StoryPerformance? Performance = null,
        bool FollowRuler = false, bool Chronicle = false, Dictionary<string, int>? VariantIllustrations = null);
    internal sealed record LimitedPlan(string Label, string En);
    internal sealed record Event(string Id, int Version, int Year, int Month, int Faction, int Ruler, int City,
        string Chapter, StoryEventRules.Terms Effect, StoryDialogue.Background Background, int Adviser,
        int Illustration, string? Parent = null, StoryEventRules.Branch Path = StoryEventRules.Branch.Start,
        string? RequiredQuest = null, string? Quest = null, string Bgm = "", StoryEventPolicy.Conditions? Conditions = null,
        StoryEventRules.Choice[]? Choices = null, string? ParentChoice = null, StoryOdds? Odds = null, string? ParentResult = null,
        StoryStateRules? State = null, StorySchedule? Schedule = null, StoryGroup? Group = null, StoryTargets? Targets = null,
        StoryPerformance? Performance = null, StoryAiPreference? MainAi = null, bool FollowRuler = false, LimitedPlan? Limited = null);
    internal enum Recipient { Protector, Neighbor, Other }
    internal enum Condition { Unclaimed, Besieged, LowGrain, BelowTarget }
    internal sealed record Trigger(string Id, Recipient Recipient, Condition[]? All = null, Condition[]? Any = null);
    internal sealed record Reward(int Score, int Prestige);
    internal sealed record Rank(int Minimum, string Grade);
    internal sealed record Edicts(int GrainYear, int GrainMonth, int ReplyMonths, int Cooldown, int AcceptFavor,
        int CompletedFavor, int CompletedMerit, int FailedFavor, int FailedPrestige, int DeclinedFavor,
        int DeclinedPrestige, ExpeditionOrders.Route[] Orders, QuestRules.Task[] Emergencies, Trigger[] Triggers,
        EdictDesign[]? Decrees = null);
    internal sealed record Translation(string ZhHant, string En);
    internal sealed record Pack(int Version, string Scenario, Rules Rules, Chapter[] Chapters, Event[] Events,
        QuestRules.Task[] Quests, FactionMissions.Route[] Missions, Edicts Edicts, Dictionary<string, Translation> Translations,
        Reward[] Rewards, Rank[] Ranks, OpeningDeployment.Plan[] Openings)
    {
        public Chapter[] HistoricalEvents { get; init; } = [];
        internal Dictionary<string, Event> Dialogue => _dialogue ??= Events.ToDictionary(e => e.Id);
        private Dictionary<string, Event>? _dialogue;
        internal IEnumerable<Chapter> Calendar => Chapters.Concat(HistoricalEvents).OrderBy(c => c.Year).ThenBy(c => c.Month);
    }
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };
    private static Pack? _current;
    internal static string Source { get; private set; } = "StoryPack.json";
    internal static Pack Current => _current ??= Bundled();
    internal const string Second = "dong_zhuo_tyranny";
    internal const string SecondPath = "res://data/scenarios/story2_scenario.json";
    internal const string Third = "rival_warlords";
    internal const string ThirdPath = "res://data/scenarios/story3_scenario.json";
    internal const string Fourth = "battle_of_guandu";
    internal const string FourthPath = "res://data/scenarios/story4_scenario.json";
    internal const string Fifth = "longzhong_plan";
    internal const string FifthPath = "res://data/scenarios/story5_scenario.json";
    internal const string Sixth = "battle_of_red_cliffs";
    internal const string SixthPath = "res://data/scenarios/story6_scenario.json";
    internal const string Seventh = "three_kingdoms";
    internal const string SeventhPath = "res://data/scenarios/story7_scenario.json";
    private static readonly Dictionary<string, (Pack Pack, string Source)> Packs = new();
    private static Pack Bundled(string resource = "StoryPack.json")
    {
        using var stream = typeof(StoryContent).Assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    internal static void Initialize()
    {
        if (Packs.Count != 0) return;
        if (StoryMods.Start() is { } managed)
            Packs[managed.Scenario] = (managed, $"user://mods/library/{StoryMods.Next}/story.json");
        foreach (string file in new[] { "user://mods/story.json", "res://data/story/story1/story.json",
                     "res://data/story/story2/story.json", "res://data/story/story3/story.json",
                     "res://data/story/story4/story.json", "res://data/story/story5/story.json", "res://data/story/story6/story.json",
                     "res://data/story/story7/story.json" })
        {
            if (!Godot.FileAccess.FileExists(file)) continue;
            try
            {
                var pack = Parse(Godot.FileAccess.GetFileAsString(file));
                Packs.TryAdd(pack.Scenario, (pack, file));
            }
            catch (Exception e) when (e is InvalidDataException or JsonException or NullReferenceException)
            {
                Godot.GD.PushWarning($"Skipping {file}: {e.Message}");
            }
        }
        Select("yellow_turban_rebellion", null);
    }

    internal static void Select(string scenario, LocalizationService? text)
    {
        if (scenario is not ("yellow_turban_rebellion" or Second or Third or Fourth or Fifth or Sixth or Seventh)) return;
        if (!Packs.TryGetValue(scenario, out var selected))
        {
            string resource = scenario switch
            {
                Seventh => "StoryPack7.json",
                Sixth => "StoryPack6.json",
                Fifth => "StoryPack5.json",
                Fourth => "StoryPack4.json", Third => "StoryPack3.json",
                Second => "StoryPack2.json", _ => "StoryPack.json"
            };
            Packs[scenario] = selected = (Bundled(resource), resource);
        }
        if (ReferenceEquals(_current, selected.Pack)) return;
        (_current, Source) = selected;
        StoryRules.ResetCalendar();
        StoryEventRules.ResetDefinitions();
        QuestRules.ResetTasks();
        StoryLinks.ResetLinks();
        if (text != null) StoryWorkshop.Load(text);
    }

    internal static Pack Parse(string json)
    {
        var p = JsonSerializer.Deserialize<Pack>(json, Options) ?? throw new InvalidDataException("Empty pack");
        static void Require(bool valid, string field)
        {
            if (!valid) throw new InvalidDataException("Invalid story data: " + field);
        }
        static bool Date(int y, int m) => y is >= 1 and <= 999 && m is >= 1 and <= 12;
        static bool Id(string id) => !string.IsNullOrWhiteSpace(id) && !id.Contains("__") &&
            id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
        var rules = p.Rules;
        var edicts = p.Edicts;
        Require(p.Version == 1 && Id(p.Scenario) && p.Events.Length > 0 &&
            Date(rules.FirstCopyYear, rules.FirstCopyMonth) && Date(edicts.GrainYear, edicts.GrainMonth) &&
            edicts.ReplyMonths is >= 1 and <= 12 && edicts.Cooldown is >= 0 and <= 1200 &&
            rules.CourtFaction > 0 && rules.RebelFaction > 0 && rules.CourtFaction != rules.RebelFaction &&
            rules.AiLoyaltyBelow is >= 0 and <= 101 && rules.AiDefenseBelow is >= 0 and <= 101 &&
            edicts.CompletedMerit is >= 0 and <= 1000000 && edicts.AcceptFavor is >= 0 and <= 100 &&
            edicts.CompletedFavor is >= 0 and <= 100 && edicts.FailedFavor is >= -100 and <= 0 &&
            edicts.DeclinedFavor is >= -100 and <= 0 && edicts.FailedPrestige is >= -10000 and <= 0 &&
            edicts.DeclinedPrestige is >= -10000 and <= 0 &&
            rules.AiFoodReserve is >= 0 and <= 10000000 && rules.AiGoldReserve is >= 0 and <= 10000000,
            "version, dates or rules");
        Require(rules.OfficerDecisions?.Valid() != false, "officer decision rules");
        Require(rules.Loyalty == null || rules.OfficerDecisions != null && rules.Loyalty.Valid(), "loyalty rules");
        Require(p.Rewards.Length == 5 && p.Rewards.All(r => r is { Score: >= 0 and <= 1000000, Prestige: >= 0 and <= 10000 }) &&
            p.Ranks.Length > 0 && p.Ranks.All(r => r != null && Id(r.Grade)) && p.Ranks[0].Minimum == 0 &&
            p.Ranks.Zip(p.Ranks.Skip(1)).All(r => r.First.Minimum < r.Second.Minimum), "reward table");
        Require(!p.Chapters.Contains(null!) && !p.HistoricalEvents.Contains(null!) && !p.Events.Contains(null!) && !p.Quests.Contains(null!) &&
            !p.Missions.Contains(null!) && !edicts.Orders.Contains(null!) && !edicts.Emergencies.Contains(null!) &&
            p.Translations.Values.All(v => v != null), "null entry");
        Require(p.Openings.All(o => o != null && Id(o.Id) && Date(o.Year, o.Month) && o.Version > 0 &&
            o.Faction > 0 && o.Ruler > 0 && o.Seat > 0 && o.First > 0 && o.Second > 0 && o.Seat != o.First &&
            o.First != o.Second && o.Infantry is > 0 and <= 1000000 && o.FoodCost is >= 0 and <= 1000000) &&
            p.Openings.DistinctBy(o => o.Faction).Count() == p.Openings.Length &&
            p.Openings.DistinctBy(o => o.Id).Count() == p.Openings.Length, "opening plans");
        var chapters = new HashSet<string>();
        foreach (var c in p.Calendar)
            Require(Id(c.Id) && chapters.Add(c.Id) && Date(c.Year, c.Month) && c.Faction > 0 && c.Speaker > 0 &&
                (!c.Chronicle || YellowTurbanChronicle.Supports(p.Scenario, c.Id) ||
                    DongZhuoChronicle.Supports(p.Scenario, c.Id) || RivalChronicle.Supports(p.Scenario, c.Id) ||
                    GuanduChronicle.Supports(p.Scenario, c.Id) || LongzhongChronicle.Supports(p.Scenario, c.Id) ||
                    ThreeKingdomsChronicle.Supports(p.Scenario, c.Id) ||
                    RedCliffsChronicle.Supports(p.Scenario, c.Id)) &&
                (c.VariantIllustrations == null || c.Chronicle && c.VariantIllustrations.All(pair =>
                    Id(pair.Key) && p.Translations.ContainsKey($"chapter.{c.Id}.{pair.Key}.intro") &&
                    pair.Value >= 0 && pair.Value <= StoryDialogue.Illustrations.Length)) &&
                c.Illustration >= 0 && c.Illustration <= StoryDialogue.Illustrations.Length && StoryMusic.Valid(c.Bgm) && c.Performance?.Valid(true, null, earlier:
                    id => p.Events.Any(a => a.Id == id && a.Year * 12 + a.Month < c.Year * 12 + c.Month)) != false, c.Id);
        Require(chapters.Contains(rules.OpeningChapter) && chapters.Contains(rules.ExpeditionChapter) &&
            p.Events.Any(e => e.Id == rules.ExpeditionDecision), "chapter links");
        var tasks = new HashSet<string>();
        foreach (var q in p.Quests.Concat(p.Missions.Select(m => m.Task))
                     .Concat(edicts.Orders.Select(o => o.Task)).Concat(edicts.Emergencies))
            Require(Id(q.Id) && tasks.Add(q.Id) && q.Months is >= 1 and <= 120 && q.Target is > 0 and <= 1000000 &&
                q.Reward is >= 0 and <= 1000000 && q.Difficulty is >= 1 and <= 5 &&
                ((q.Metric ?? q.Id) is "farm" or "defense" or "officers" or "expand" or "victory" or "troops" or
                    "horses" or "commerce" or "food" or "gold" or "against_court" or "against_yellow" or EdictRules.Grain or
                    DynamicEdicts.Secure or DynamicEdicts.Defend or DynamicEdicts.Stock or DynamicEdicts.Aid ||
                    q.Metric == "stability" && p.Missions.Any(m => m.Task == q && m.FollowRuler &&
                        m.Faction == 0 && m.Ruler == 0 && m.Stance == null && m.Stage == 0 &&
                        q.Category == "history" && q.Target <= q.Months)), q.Id);
        Require(p.Missions.Count(m => m.Successor) <= 1, "duplicate succession mission");
        Require(p.Quests.Any(q => q.Id == EdictRules.Grain) &&
            p.Quests.All(q => q.Requires == null || tasks.Contains(q.Requires)) &&
            p.Missions.All(m => chapters.Contains(m.Chapter)), "quest references");
        foreach (var stance in Enum.GetValues<RulerStance>())
            foreach (int stage in new[] { 1, 2 })
                Require(p.Missions.Count(m => m.Stance == stance && m.Stage == stage) == 1, $"stance {stance}/{stage}");
        Require(edicts.Orders.All(o => o.Faction == 0 ? o.Stance != null && o.Guard == null :
                o.Faction > 0 && o.Stance == null) &&
            edicts.Orders.GroupBy(o => (o.Faction, o.Stance)).All(g =>
            g.Count() == 1 || g.All(o => o.Guard != null) && g.Select(o => o.Guard).Distinct().Count() == g.Count()),
            "ambiguous expedition");
        Require(edicts.Triggers.All(t => t != null && t.All is not { Length: 0 } && t.Any is not { Length: 0 } &&
                (t.All != null || t.Any != null)) &&
            edicts.Triggers.Length == edicts.Emergencies.Length &&
            edicts.Emergencies.All(q => q.Metric == q.Id && edicts.Triggers.Any(t => t.Id == q.Id)), "edict triggers");
        Require(edicts.Emergencies.Select(q => q.Id).ToHashSet().SetEquals(new[] {
            DynamicEdicts.Defend, DynamicEdicts.Secure, DynamicEdicts.Stock, DynamicEdicts.Aid }), "emergencies");
        var events = new HashSet<string>();
        var links = new HashSet<string>();
        foreach (var e in p.Events)
        {
            Require(Id(e.Id) && events.Add(e.Id) && !chapters.Contains(e.Id) && e.Version > 0 &&
                Date(e.Year, e.Month) && chapters.Contains(e.Chapter) && e.City > 0 && e.Ruler > 0 && e.Faction > 0 &&
                e.Illustration >= 0 && e.Illustration <= StoryDialogue.Illustrations.Length && StoryMusic.Valid(e.Bgm) &&
                e.MainAi?.Valid(null) != false &&
                (e.Limited == null || new[] { e.Limited.Label, e.Limited.En }.All(s =>
                    !string.IsNullOrWhiteSpace(s) && s.Length <= 32 && !s.Any(char.IsControl))) &&
                e.Targets?.Valid() != false && StoryEventPolicy.Valid(e.Effect, e.Conditions,
                    e.State?.HasAction != true && e.Targets?.HasEffect != true) && StoryOdds.Valid(e.Odds) &&
                e.Schedule?.Valid() != false && e.Group?.Valid() != false && e.Performance?.Valid(false, e.Targets, e.Choices,
                    id => p.Events.Any(a => a.Id == id && a.Year * 12 + a.Month < e.Year * 12 + e.Month)) != false, e.Id);
            if (e.Quest != null) Require(links.Add(e.Quest) &&
                p.Quests.Any(q => q.Id == e.Quest && q.Metric is "farm" or "defense"), e.Quest);
            StoryWorkshop.ValidateOptions(p, e.Id, e.Choices, e.ParentChoice, e.Path,
                p.Events.FirstOrDefault(a => a.Id == e.Parent)?.Choices, p.Events.FirstOrDefault(a => a.Id == e.Parent)?.Odds, e.ParentResult, e.Targets);
            Require(e.Targets?.ValidLinks(e.Odds, e.Choices, (source, n) => p.Events.FirstOrDefault(a =>
                a.Id == source && a.Faction == e.Faction && a.Year * 12 + a.Month < e.Year * 12 + e.Month) is { } earlier
                ? (earlier.Targets ?? new StoryTargets()).Slot(n) : null) != false, e.Id + " / targets");
            StoryStateRules.Validate(e.Id, e.State, e.Odds, e.Choices, id => p.Events.Any(a => a.Id == id &&
                a.Year * 12 + a.Month < e.Year * 12 + e.Month), e.Targets);
            if (e.Parent == null) Require(e.Path == StoryEventRules.Branch.Start && e.RequiredQuest == null, e.Id);
            else Require(p.Events.Any(a => a.Id == e.Parent && a.Faction == e.Faction &&
                a.Year * 12 + a.Month < e.Year * 12 + e.Month &&
                (e.Path is StoryEventRules.Branch.Declined or StoryEventRules.Branch.Accepted or
                    StoryEventRules.Branch.RollSuccess or StoryEventRules.Branch.RollFailure ? e.RequiredQuest == null :
                    e.Path is StoryEventRules.Branch.Success or StoryEventRules.Branch.Setback &&
                    (e.ParentChoice != null ? e.RequiredQuest == null : e.RequiredQuest != null && e.RequiredQuest == a.Quest))), e.Id + " parent");
        }
        Require(p.Quests.All(q => QuestWorkshop.General(q) ? !links.Contains(q.Id) && q.Id != EdictRules.Grain :
            q.Metric == null || links.Contains(q.Id)), "unlinked event quest");
        Require(QuestWorkshop.ValidChain(p.Quests.Where(QuestWorkshop.General)), "general quest chain");
        Require(!tasks.Concat(events).Any(EdictWorkshop.Custom) &&
            (edicts.Decrees ?? Array.Empty<EdictDesign>()).All(d => d?.Id != null && EdictWorkshop.Custom(d.Id) &&
                EdictWorkshop.Valid(d) && tasks.Add(d.Id) && !events.Contains(d.Id)), "custom decrees");
        return p;
    }
}
