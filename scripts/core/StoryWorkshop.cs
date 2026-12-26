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
    internal sealed record Route(string? Chapter, string? Parent,
        [property: System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<StoryEventRules.Branch>))]
        StoryEventRules.Branch Path, string? Task, string? ParentChoice = null, string? ParentResult = null);
    internal sealed record Edit(string Id, string Template, int Year, int Month, int Faction, int Ruler, int City,
        StoryDialogue.Background Background, int Illustration, int Target, Copy? Zh, Copy? En, string? Bgm = null,
        Route? Branch = null, StoryEventPolicy.Settings? Policy = null, StoryEventRules.Choice[]? Choices = null,
        StorySchedule? Schedule = null, StoryGroup? Group = null, StoryTargets? Targets = null,
        StoryPerformance? Performance = null);
    internal static StoryEventPolicy.Settings PolicyFor(Edit edit, StoryContent.Pack? pack = null)
    {
        if (edit.Policy != null) return edit.Policy;
        var source = (pack ?? StoryContent.Current).Events.Single(e => e.Id == edit.Template);
        return new(source.Effect, source.Conditions, source.Odds, source.State);
    }
    internal static Route Routing(Edit edit, StoryContent.Pack? pack = null)
    {
        if (edit.Branch != null) return edit.Branch;
        var source = (pack ?? StoryContent.Current).Events.Single(e => e.Id == edit.Template);
        return edit.Id == edit.Template ? new(source.Chapter, source.Parent, source.Path, source.Quest, source.ParentChoice, source.ParentResult) :
            new(null, null, StoryEventRules.Branch.Start, source.Quest);
    }
    private static Dictionary<string, Edit> _edits = new();
    private static Dictionary<(GameLanguage, string), string> _words = new();
    private static string Path => StoryMods.WorkshopPath("story");
    internal static string? Translation(GameLanguage language, string key) =>
        _words.GetValueOrDefault((language, key)) ?? ChapterWorkshop.Translation(language, key) ?? QuestWorkshop.Translation(language, key);
    internal static Edit? Find(string id) => _edits.GetValueOrDefault(id);
    internal static bool LoadFailed { get; private set; }

    internal static Edit Default(StoryEventRecord key) =>
        new(key.EventId, key.EventId, key.Year, key.Month, key.FactionId, key.RulerId, key.CityId,
            StoryDialogue.DefaultBackground(key.EventId), StoryDialogue.DefaultIllustration(key.EventId),
            StoryLinks.OriginalQuests.FirstOrDefault(x => x.Event == key.EventId) is { } link
                ? QuestRules.Originals.Single(q => q.Id == link.Quest).Target : 1, null, null,
            Choices: StoryContent.Current.Events.Single(e => e.Id == key.EventId).Choices,
            Schedule: StoryContent.Current.Events.Single(e => e.Id == key.EventId).Schedule,
            Group: StoryContent.Current.Events.Single(e => e.Id == key.EventId).Group,
            Targets: StoryContent.Current.Events.Single(e => e.Id == key.EventId).Targets,
            Performance: StoryContent.Current.Events.Single(e => e.Id == key.EventId).Performance);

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
        ChapterWorkshop.Load();
        QuestWorkshop.Load();
        EdictWorkshop.Load();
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

    internal static void ValidateOptions(StoryContent.Pack pack, string id, StoryEventRules.Choice[]? options,
        string? selected, StoryEventRules.Branch path, StoryEventRules.Choice[]? parent, StoryOdds? parentOdds = null,
        string? result = null, StoryTargets? targets = null)
    {
        static bool Title(string? s) => !string.IsNullOrWhiteSpace(s) && s.Length <= 32 && !s.Any(char.IsControl);
        var ids = new HashSet<string>();
        var names = new HashSet<string>();
        var english = new HashSet<string>();
        if (options is { Length: > 4 } || (options ?? []).Any(c => c == null || !Regex.IsMatch(c.Id ?? "", @"\A[a-zA-Z0-9_]{1,48}\z") ||
            c.Ai?.Valid(targets) == false ||
            !ids.Add(c.Id!) || !Title(c.Label) || !Title(c.Title(false)) || !names.Add(c.Label.Trim()) || !english.Add(c.Title(false).Trim()) ||
            c.Target is < 1 or > 100 || c.Effect == null || !StoryEventPolicy.Valid(c.Effect, c.Conditions,
                c.State?.HasAction != true && targets?.HasEffectFor(c.Id) != true) || !StoryOdds.Valid(c.Odds) ||
            c.Task != null && !pack.Events.Any(e => e.Quest == c.Task))) throw new InvalidDataException(id);
        if (path is StoryEventRules.Branch.RollSuccess or StoryEventRules.Branch.RollFailure)
        {
            var odds = selected == null ? parentOdds : parent?.FirstOrDefault(c => c?.Id == selected)?.Odds;
            if (odds == null || result != null && (odds.Weights == null || result != StoryWeights.Normal &&
                odds.Weights.Results?.Any(r => r?.Id == result && r.Success == (path == StoryEventRules.Branch.RollSuccess)) != true))
                throw new InvalidDataException(id + " / odds");
            return;
        }
        if (result != null) throw new InvalidDataException(id + " / result");
        if (selected != null && (parent?.FirstOrDefault(c => c?.Id == selected) is not { } choice ||
            path != StoryEventRules.Branch.Accepted &&
            !(path is StoryEventRules.Branch.Success or StoryEventRules.Branch.Setback && choice.Task != null)))
            throw new InvalidDataException(id + " / " + selected);
    }

    internal static void Apply(Edit[] edits, LocalizationService text, bool persist,
        StoryContent.Pack? validateOnly = null, string[]? chapters = null)
    {
        var entries = edits.ToDictionary(x => x.Id);
        var words = new Dictionary<(GameLanguage, string), string>();
        var pack = validateOnly ?? StoryContent.Current;
        var originals = pack.Events.Select(e => new StoryEventRules.Definition(
            new(pack.Scenario, e.Id, e.Version, e.Year, e.Month, e.Faction, e.Ruler, e.City),
            e.Effect, e.Parent, e.Path, e.RequiredQuest, e.Conditions, e.Choices, e.ParentChoice, e.Odds, e.ParentResult, e.State, e.Schedule, e.Group, e.Targets)).ToArray();
        var events = originals.ToList();
        var tasks = pack.Quests.Concat(pack.Missions.Select(m => m.Task)).Concat(pack.Edicts.Orders.Select(o => o.Task)).ToList();
        var scenes = pack.Events.Select(e => new StoryLinks.SceneLink(e.Id, e.Chapter, e.Id)).ToList();
        var originalLinks = pack.Events.Where(e => e.Quest != null).Select(e => new StoryLinks.QuestLink(e.Id, e.Quest!)).ToArray();
        var links = originalLinks.ToList();
        foreach (var e in edits)
        {
            var source = originals.Single(d => d.Key.EventId == e.Template);
            bool added = e.Id != e.Template;
            if (e.Bgm != null && !StoryMusic.Valid(e.Bgm) || !Enum.IsDefined(e.Background) || e.Illustration < 0 || e.Illustration > StoryDialogue.Illustrations.Length ||
                e.Target is < 1 or > 100 || (e.Zh == null && e.En == null)) throw new InvalidDataException(e.Id);
            if (added)
            {
                if (!Regex.IsMatch(e.Id, @"\Acustom_[0-9a-f]{32}\z") || e.Month is < 1 or > 12 ||
                    e.Year is < 1 or > 999 || e.Year * 12 + e.Month <
                        pack.Rules.FirstCopyYear * 12 + pack.Rules.FirstCopyMonth ||
                    e.Faction <= 0 || e.City <= 0 || e.Ruler <= 0) throw new InvalidDataException(e.Id);
                events.Add(new(source.Key with { EventId = e.Id, Year = e.Year, Month = e.Month,
                    FactionId = e.Faction, RulerId = e.Ruler, CityId = e.City }, source.Effect));
            }
            var route = Routing(e, pack);
            scenes.RemoveAll(x => x.Event == e.Id);
            scenes.Add(new(e.Id, route.Chapter, e.Id));
            var linked = originalLinks.FirstOrDefault(x => x.Event == e.Template);
            if (!added && route.Task != linked?.Quest || route.Task != null &&
                !originalLinks.Any(x => x.Quest == route.Task)) throw new InvalidDataException(e.Id);
            var task = pack.Quests.SingleOrDefault(t => t.Id == route.Task);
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
                if (validateOnly != null && (lang == GameLanguage.TraditionalChinese ? e.Zh : e.En) == null) continue;
                var c = Read(e, text, lang);
                if (new[] { c.Title, c.Intro, c.Report, c.Reply, c.Body, c.Accept }.Any(string.IsNullOrWhiteSpace) ||
                    new[] { c.Title, c.Intro, c.Report, c.Reply, c.Body, c.Accept }.Any(s => s.Any(char.IsControl)) ||
                    c.Title.Length > 50 || c.Accept.Length > 32 || c.Body.Length > 300 ||
                    Math.Max(c.Intro.Length, Math.Max(c.Report.Length, c.Reply.Length)) > 220 ||
                    Regex.IsMatch(Regex.Replace(c.Body, StoryDialogue.FieldPattern, ""), "[{}]"))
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
                bool farm = task.Metric == "farm";
                bool zh = lang == GameLanguage.TraditionalChinese;
                words[(lang, "quest." + taskId)] = added ? c.Title : text.Original(lang, "quest." + task.Id);
                words[(lang, "quest.desc." + taskId)] = zh ?
                    $"在指定城市將{(farm ? "農業" : "城防")}提高 {e.Target} 點，最高計至 100。" :
                    $"Raise {(farm ? "agriculture" : "defense")} in the target city by {e.Target}, up to 100.";
            }
        }
        // Resolve links only after every custom task exists. Saved order need not be chronological.
        for (int i = 0; i < events.Count; i++)
        {
            var definition = events[i];
            if (!entries.TryGetValue(definition.Key.EventId, out var edit)) continue;
            var route = Routing(edit, pack);
            string? required = route.Path is StoryEventRules.Branch.Success or StoryEventRules.Branch.Setback
                ? links.SingleOrDefault(l => l.Event == route.Parent)?.Quest : null;
            var policy = PolicyFor(edit, pack);
            var targets = edit.Targets ?? definition.Targets;
            if (targets?.Valid() == false || !StoryEventPolicy.Valid(policy.Effect, policy.Conditions,
                policy.State?.HasAction != true && targets?.HasEffect != true) || !StoryOdds.Valid(policy.Odds))
                throw new InvalidDataException(edit.Id);
            events[i] = definition with { Parent = route.Parent, Path = route.Path, RequiredQuest = required,
                Effect = policy.Effect, Conditions = policy.Conditions, ParentChoice = route.ParentChoice,
                Choices = edit.Choices ?? definition.Choices, Odds = policy.Odds, ParentResult = route.ParentResult, State = policy.State,
                Schedule = edit.Schedule ?? definition.Schedule, Group = edit.Group ?? definition.Group, Targets = targets };
        }
        foreach (var d in events)
        {
            var id = d.Key.EventId;
            var performance = entries.GetValueOrDefault(id)?.Performance ?? pack.Events.FirstOrDefault(a => a.Id == id)?.Performance;
            if (performance?.Valid(false, d.Targets, d.Choices, source => events.Any(a => a.Key.EventId == source &&
                StorySchedule.Date(a.Key) < StorySchedule.Date(d.Key))) == false) throw new InvalidDataException(id + " / performance");
            if (d.Schedule?.Valid() == false) throw new InvalidDataException(id + " / schedule");
            if (d.Group?.Valid() == false) throw new InvalidDataException(id + " / group");
            var parent = events.FirstOrDefault(a => a.Key.EventId == d.Parent);
            ValidateOptions(pack, id, d.Choices, d.ParentChoice, d.Path, parent?.Choices, parent?.Odds, d.ParentResult, d.Targets);
            if (d.Targets?.ValidLinks(d.Odds, d.Choices, (source, n) => events.FirstOrDefault(a =>
                    a.Key.EventId == source && a.Key.FactionId == d.Key.FactionId &&
                    StorySchedule.Date(a.Key) < StorySchedule.Date(d.Key)) is { } earlier
                    ? (earlier.Targets ?? new StoryTargets()).Slot(n) : null) == false)
                throw new InvalidDataException(id + " / targets");
            StoryStateRules.Validate(id, d.State, d.Odds, d.Choices, source => events.Any(a => a.Key.EventId == source &&
                a.Key.Year * 12 + a.Key.Month < d.Key.Year * 12 + d.Key.Month), d.Targets);
            foreach (var option in d.Choices ?? [])
            {
                if (option.Task == null) continue;
                var taskId = $"task_choice_{id.Length}_{id}_{option.Id}";
                var task = pack.Quests.Single(q => q.Id == option.Task) with { Id = taskId, Target = option.Target };
                tasks.Add(task);
                links.Add(new(id, taskId, option.Id));
                foreach (var lang in Enum.GetValues<GameLanguage>())
                {
                    bool zh = lang == GameLanguage.TraditionalChinese;
                    words[(lang, "quest." + taskId)] = option.Title(zh);
                    words[(lang, "quest.desc." + taskId)] = QuestWorkshop.Objective(task.Metric!, task.Target, zh);
                }
            }
        }
        for (int i = 0; i < events.Count; i++)
        {
            var d = events[i];
            if (d.ParentChoice != null && d.Path is StoryEventRules.Branch.Success or StoryEventRules.Branch.Setback)
                events[i] = d with { RequiredQuest = links.Single(l => l.Event == d.Parent && l.ChoiceId == d.ParentChoice).Quest };
        }
        void Persist()
        {
            File.WriteAllText(Path + ".tmp", JsonSerializer.Serialize(edits, new JsonSerializerOptions
            {
                WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }));
            File.Move(Path + ".tmp", Path, true);
        }
        StoryLinks.Install(events.ToArray(), tasks.ToArray(), scenes.ToArray(), links.ToArray(), persist ? Persist : null, validateOnly, chapters);
        if (validateOnly != null) return;
        _edits = entries;
        _words = words;
    }
}
