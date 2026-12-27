using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Keys are the same page/id identifiers as the editor catalog. The graph is rebuilt on entry.
internal sealed class StoryGraph
{
    internal sealed record Vertex(string Key, string Title, string Kind, string Detail,
        string? Parent, string Relation, string? Chapter = null, bool Warning = false);
    internal sealed record Placement(Vertex Node, int Column, float Row);
    internal Dictionary<string, Vertex> Nodes { get; } = new();
    private readonly ILookup<string?, Vertex> _children;

    internal StoryGraph(WorldState world, LocalizationService t)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        string Faction(int faction) => t.GetFactionName(world, faction);
        string Date(int year, int month) => $"{year}.{month:00}";
        string chapter = L("章節", "Chapter"), story = L("事件", "Event");
        string quest = L("任務", "Quest"), edict = L("詔書", "Edict");
        void Add(Vertex v) => Nodes.Add(v.Key, v);
        foreach (var c in StoryRules.Chapters.OrderBy(c => c.Year).ThenBy(c => c.Month))
            Add(new("chapter/" + c.Id, t.T("chapter." + c.Id), chapter,
                Date(c.Year, c.Month) + "   " + Faction(c.Faction), null, ""));
        foreach (var d in StoryEventRules.Events.OrderBy(d => d.Key.Year).ThenBy(d => d.Key.Month))
        {
            var e = d.Key;
            string? owner = StoryLinks.Chapter(e.EventId) is { } id ? "chapter/" + id : null;
            string? parent = d.RequiredQuest != null ? "quest/" + d.RequiredQuest :
                d.ParentChoice != null ? $"choice/{d.Parent}/{d.ParentChoice}" :
                d.Parent != null ? "event/" + d.Parent : owner;
            Add(new("event/" + e.EventId, t.T("story." + e.EventId), story,
                Date(e.Year, e.Month) + "   " + Faction(e.FactionId) + (d.Schedule == null ? "" : "   " + d.Schedule.Describe(zh)) +
                    (d.Targets == null ? "" : "   " + d.Targets.Describe(zh)) +
                    (d.Group == null ? "" : "   " + d.Group.Describe(zh)) +
                    (d.Odds == null ? "" : "   " + d.Odds.Summary(zh)) +
                    (d.State == null ? "" : "\n" + d.State.Describe(zh)),
                parent, StoryDiagnostics.Branch(d, zh), owner,
                !StoryDiagnostics.Possible(d.Conditions)));
            foreach (var c in d.Choices ?? [])
                Add(new($"choice/{e.EventId}/{c.Id}", c.Title(zh), L("選項", "Choice"),
                    StoryEventPolicy.Describe(c.Effect, zh) + (c.Odds == null ? "" : "   " + c.Odds.Summary(zh)) +
                        (c.State == null ? "" : "\n" + c.State.Describe(zh)),
                    "event/" + e.EventId, L("選擇", "Choose"), owner,
                    !StoryDiagnostics.Possible(c.Conditions)));
        }
        var policy = StoryContent.Current.Edicts;
        const string triggers = "edict/triggers";
        Add(new(triggers, L("頒詔條件與優先順序", "Issuance priority"), L("朝廷", "Court"),
            L("徵糧、緊急及自訂詔書", "Grain, crises and custom orders"), null, ""));
        foreach (var q in QuestRules.Catalog.Concat(policy.Emergencies))
        {
            var route = ExpeditionOrders.For(q.Id);
            var mission = FactionMissions.For(q.Id);
            bool order = q.Id == EdictRules.Grain || route is { Resistance: false } || policy.Emergencies.Any(x => x.Id == q.Id);
            string? parent = null;
            string relation = "";
            if (StoryLinks.Source(q.Id) is { } source)
            {
                parent = StoryLinks.ChoiceForQuest(q.Id) is { } token ? $"choice/{source}/{token}" : "event/" + source;
                relation = StoryEventRules.OddsFor(source, StoryLinks.ChoiceForQuest(q.Id)) == null
                    ? L("接受", "Accept") : L("決策成功", "Decision succeeded");
            }
            else if (route != null)
            {
                parent = route.Guard != null ? "event/" + StoryContent.Current.Rules.ExpeditionDecision : "chapter/" + StoryRules.Expedition;
                relation = route.Guard switch
                {
                    StoryEventStatus.Accepted => L("接受", "Accept"),
                    StoryEventStatus.Declined => L("拒絕", "Decline"),
                    _ => route.Stance is { } stance ? t.T("stance." + stance) : Faction(route.Faction)
                };
            }
            else if (mission != null)
            {
                if (mission.Stance is { } stance && mission.Stage == 2)
                {
                    parent = "quest/" + RulerStanceRules.Step(stance, 1).Task.Id;
                    relation = L("完成前置", "Prerequisite");
                }
                else
                {
                    parent = "chapter/" + mission.Chapter;
                    relation = mission.Successor ? L("首次繼任", "First succession") :
                        mission.Stance is { } choice ? t.T("stance." + choice) : Faction(mission.Faction);
                }
            }
            else if (order)
            {
                parent = triggers;
                relation = q.Id == EdictRules.Grain ? Date(policy.GrainYear, policy.GrainMonth) : L("緊急", "Emergency");
            }
            else if (q.Requires != null)
            {
                parent = "quest/" + q.Requires;
                relation = L("完成前置", "Prerequisite");
            }
            int months = order ? EdictWorkshop.Find(q.Id)?.Months ?? q.Months :
                QuestWorkshop.General(q) ? QuestRules.Duration(world, q) : q.Months;
            Add(new((order ? "edict/" : "quest/") + q.Id, t.T("quest." + q.Id), order ? edict : quest,
                t.Format("quest.duration", months), parent, relation));
        }
        foreach (var d in EdictWorkshop.Decrees)
            Add(new("edict/" + d.Id, EdictWorkshop.Words(d, zh)!.Title, edict,
                Date(d.Year, d.Month) + "   " + EdictWorkshop.TriggerLabel(d.Trigger, zh), triggers,
                d.Faction == 0 ? L("合資格勢力", "Eligible") : Faction(d.Faction)));
        _children = Nodes.Values.ToLookup(v => v.Parent);
    }

    // Keep a bounded neighbourhood even for long MOD chains. Sibling branches occupy disjoint rows.
    internal List<Placement> Layout(string key)
    {
        var result = new List<Placement>();
        var focus = Nodes[key];
        var parent = focus.Parent == null ? null : Nodes.GetValueOrDefault(focus.Parent);
        int row = 0;
        float Place(Vertex node, int column, int remaining)
        {
            int first = row;
            if (remaining > 0)
                foreach (var child in _children[node.Key]) Place(child, column + 1, remaining - 1);
            if (first == row) row++;
            float middle = first + Math.Min(1.5f, (row - first - 1) / 2f);
            result.Add(new(node, column, middle));
            return middle;
        }
        float y = Place(focus, parent == null ? 0 : 1, 2);
        if (parent != null) result.Add(new(parent, 0, y));
        return result;
    }
}
