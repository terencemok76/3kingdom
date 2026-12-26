using System;
using System.Collections.Generic;
using System.Linq;

namespace ThreeKingdom.Core;

// One graph session. Each command writes exactly one workshop entry through its normal validator.
internal sealed class StoryGraphEdits(LocalizationService text, ThreeKingdom.Data.WorldState world)
{
    private sealed record Change(string Before, string After, Action Restore, Action Apply);
    private readonly Stack<Change> _undo = new(), _redo = new();
    internal bool CanUndo => _undo.Count > 0;
    internal bool CanRedo => _redo.Count > 0;
    internal bool Changed { get; private set; }
    private string L(string zh, string en) => text.IsTraditionalChinese ? zh : en;

    internal static StoryWorkshop.Edit Event(string id) => StoryWorkshop.Find(id) ??
        StoryWorkshop.Default(StoryEventRules.Events.Single(d => d.Key.EventId == id).Key);

    internal StoryWorkshop.Edit Copy(string source, bool follow)
    {
        var seed = Event(source);
        var rules = StoryContent.Current.Rules;
        int date = Math.Max(seed.Year * 12 + seed.Month - 1 + (follow ? 1 : 0),
            rules.FirstCopyYear * 12 + rules.FirstCopyMonth - 1);
        var branch = new StoryWorkshop.Route(StoryWorkshop.Routing(seed).Chapter, follow ? source : null,
            follow ? StoryEventRules.Branch.Accepted : StoryEventRules.Branch.Start, null);
        var copy = StoryWorkshop.Read(seed, text, text.CurrentLanguage);
        return seed with { Id = "custom_" + Guid.NewGuid().ToString("N"), Year = date / 12, Month = date % 12 + 1,
            Target = 1, Branch = branch, Zh = text.IsTraditionalChinese ? copy : null,
            En = text.IsTraditionalChinese ? null : copy };
    }

    internal void SaveEvent(string focus, StoryWorkshop.Edit edit, string title)
    {
        var prior = StoryWorkshop.Find(edit.Id);
        var route = StoryWorkshop.Routing(edit);
        var rules = StoryContent.Current.Rules;
        if (edit.Id != edit.Template && edit.Year * 12 + edit.Month < rules.FirstCopyYear * 12 + rules.FirstCopyMonth)
            throw new InvalidOperationException(L($"最早可用年月為 {rules.FirstCopyYear}.{rules.FirstCopyMonth:00}。",
                $"Earliest date is {rules.FirstCopyYear}.{rules.FirstCopyMonth:00}."));
        if (StoryEventRules.Events.Any(e => e.Parent == edit.Id &&
            e.Key.Year * 12 + e.Key.Month <= edit.Year * 12 + edit.Month))
            throw new InvalidOperationException(L("事件必須早於其後續分支。", "Event must precede its children."));
        if (route.Parent != null)
        {
            var parent = Event(route.Parent);
            if (parent.Faction != edit.Faction || parent.Year * 12 + parent.Month >= edit.Year * 12 + edit.Month)
                throw new InvalidOperationException(L("前置事件必須屬於同一勢力且早於此事件。", "The parent must be earlier and in the same faction."));
            if (route.Path is StoryEventRules.Branch.Success or StoryEventRules.Branch.Setback &&
                StoryLinks.Tasks(parent.Id, route.ParentChoice).Length == 0)
                throw new InvalidOperationException(L("前置事件沒有任務。", "The parent has no quest."));
        }
        if (route.Task == null && StoryEventRules.Events.Any(e => e.Parent == edit.Id && e.ParentChoice == null && e.RequiredQuest != null))
            throw new InvalidOperationException(L("仍有分支依賴此任務，請先調整後續條件。", "A branch still needs this quest."));
        if (edit.Year is < 1 or > 999 || edit.Month is < 1 or > 12 || string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException(L("請檢查名稱與日期。", "Check the name and date."));
        var words = StoryWorkshop.Read(edit, text, text.CurrentLanguage) with { Title = title.Trim() };
        var value = text.IsTraditionalChinese ? edit with { Zh = words } : edit with { En = words };
        Commit(new(focus, "event/" + edit.Id, () => StoryWorkshop.Save(edit.Id, prior, text),
            () => StoryWorkshop.Save(edit.Id, value, text)));
    }

    internal void SaveQuest(string focus, string id, string? parent)
    {
        var task = QuestRules.Catalog.Single(q => q.Id == id && QuestWorkshop.General(q));
        var prior = QuestWorkshop.Find(id);
        if (parent == task.Requires) throw new InvalidOperationException(L("前置任務沒有變更。", "Prerequisite unchanged."));
        var general = QuestRules.Catalog.Where(QuestWorkshop.General).ToDictionary(q => q.Id);
        for (var p = parent; p != null; p = general[p].Requires)
            if (p == id || !general.ContainsKey(p))
                throw new InvalidOperationException(L("不可循環連接或引用非一般任務。", "Invalid or cyclic quest link."));
        var words = new QuestWorkshop.Words(text.T("quest." + id), text.T("quest.desc." + id));
        var value = prior ?? new QuestWorkshop.Edit(task with { Months = QuestRules.Duration(world, task),
            Reward = world.TaskRewards.GetValueOrDefault(id, task.Reward) },
            text.IsTraditionalChinese ? words : null, text.IsTraditionalChinese ? null : words);
        value = value with { Task = value.Task with { Requires = parent } };
        Commit(new(focus, "quest/" + id, () => QuestWorkshop.Save(id, prior), () => QuestWorkshop.Save(id, value)));
    }

    private void Commit(Change change)
    {
        change.Apply();
        _undo.Push(change);
        _redo.Clear();
        Changed = true;
    }

    internal string Step(bool undo)
    {
        var from = undo ? _undo : _redo;
        var change = from.Peek();
        if (undo) change.Restore(); else change.Apply();
        (undo ? _redo : _undo).Push(from.Pop());
        return undo ? change.Before : change.After;
    }
}
