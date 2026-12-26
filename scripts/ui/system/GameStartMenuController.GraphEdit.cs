using Godot;
using System;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using Branch = ThreeKingdom.Core.StoryEventRules.Branch;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowGraphEdit(Control panel, WorldState world, LocalizationService t, StoryGraphEdits history,
        string focus, string key, string? source, bool create, System.Action<string?> done)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var form = Add(panel, new VBoxContainer { Name = "GraphEditForm" });
        form.AddThemeConstantOverride("separation", 18);
        var header = Row(form);
        var heading = LabelOf(header, "", 25);
        heading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        heading.ClipText = true;
        var cancel = Action(header, "GraphEditCancel", L("取消", "Cancel"));
        var help = LabelOf(form, "", 18);
        help.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        OptionButton Choice(string name, string label)
        {
            var row = Row(form);
            LabelOf(row, label).CustomMinimumSize = new(210, 0);
            return Picker(row, name);
        }
        void Option(OptionButton field, string label, string? id, string? selected)
        {
            field.AddItem(label);
            field.SetItemMetadata(field.ItemCount - 1, id ?? "");
            if (id == selected) field.Select(field.ItemCount - 1);
        }
        string? Id(OptionButton field) => field.GetItemMetadata(field.Selected).AsString() is { Length: > 0 } id ? id : null;
        string target = key[(key.IndexOf('/') + 1)..];
        System.Action submit;
        string result;
        if (key.StartsWith("quest/", StringComparison.Ordinal))
        {
            var q = QuestRules.Spec(target)!;
            heading.Text = L("一般任務前置　", "Quest prerequisite    ") + t.T("quest." + target);
            help.Text = L("完成所選任務後才會解鎖。選擇「無前置任務」可移除連線。", "Unlock after completing the selected quest. Select None to unlink.");
            var prior = Choice("GraphQuestPrior", L("前置任務", "Requires"));
            string? proposed = source?[6..] ?? q.Requires;
            Option(prior, L("無前置任務", "None"), null, proposed);
            foreach (var task in QuestRules.Catalog.Where(x => QuestWorkshop.General(x) && x.Id != target))
                Option(prior, t.T("quest." + task.Id) + "    ·    " + task.Id, task.Id, proposed);
            submit = () => history.SaveQuest(focus, target, Id(prior));
            result = key;
        }
        else
        {
            var edit = create ? history.Copy(target, true) : StoryGraphEdits.Event(target);
            bool custom = edit.Id != edit.Template;
            var route = StoryWorkshop.Routing(edit);
            if (source?.StartsWith("template/", StringComparison.Ordinal) == true)
            {
                var template = StoryGraphEdits.Event(source[9..]);
                route = route with { Task = StoryWorkshop.Routing(template).Task };
                edit = edit with { Target = template.Target };
            }
            else if (source?.StartsWith("chapter/", StringComparison.Ordinal) == true)
                route = route with { Chapter = source[8..] };
            else if (source?.StartsWith("event/", StringComparison.Ordinal) == true && route.Parent != source[6..])
                route = route with { Parent = source[6..], Path = Branch.Accepted };
            else if (source?.StartsWith("quest/", StringComparison.Ordinal) == true)
                route = route with { Parent = StoryLinks.Source(source[6..]), Path = Branch.Success };

            heading.Text = (create ? L("新增事件　", "New event    ") : L("編輯事件與分支　", "Edit event and branch    ")) +
                t.T("story." + target);
            help.Text = create ? L("複製焦點事件的對話與規則。選「無前置事件」可建立獨立事件。儲存後可從流程圖前往對話頁細改。",
                "Copy the focused event's dialogue and rules. Choose No parent for a standalone event. Edit dialogue after saving.") :
                L("所屬章節用於分類。選「無前置事件」可解除分支。資料包事件保留日期與任務種類。",
                  "Chapters group events. Choose No parent to unlink. Pack events retain their dates and quest types.");
            var names = Row(form);
            LabelOf(names, L("事件名稱", "Title")).CustomMinimumSize = new(210, 0);
            string original = StoryWorkshop.Read(edit, t, t.CurrentLanguage).Title;
            var title = Add(names, new LineEdit { Name = "GraphTitle", MaxLength = 50,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Text = (create ? L("後續 · ", "Next · ") : "") + original });
            var timing = Row(form);
            LabelOf(timing, L("觸發年月", "Date")).CustomMinimumSize = new(210, 0);
            var year = Number(timing, "GraphYear", 1, 999);
            var month = Number(timing, "GraphMonth", 1, 12);
            year.Value = edit.Year;
            month.Value = edit.Month;
            year.Editable = month.Editable = custom;
            LabelOf(timing, t.GetFactionName(world, edit.Faction) + "    " +
                (world.GetCity(edit.City) is { } city ? t.GetCityName(city) : "#" + edit.City));
            var chapter = Choice("GraphGroup", L("所屬章節", "Chapter"));
            Option(chapter, L("無章節", "None"), null, route.Chapter);
            foreach (var c in StoryRules.Chapters)
                Option(chapter, t.T("chapter." + c.Id) + "    ·    " + c.Id, c.Id, route.Chapter);
            var parent = Choice("GraphParent", L("前置事件", "Parent event"));
            Option(parent, L("無前置事件", "No parent"), null, route.Parent);
            foreach (var d in StoryEventRules.Events.Where(d => d.Key.FactionId == edit.Faction && d.Key.EventId != edit.Id))
            {
                var e = d.Key;
                Option(parent, $"{e.Year}.{e.Month:00}    {t.T("story." + e.EventId)}    ·    {e.EventId}", e.EventId, route.Parent);
            }
            var condition = Choice("GraphCondition", L("觸發條件", "Trigger"));
            void Conditions(Branch preferred)
            {
                condition.Clear();
                void Path(Branch path, string label)
                {
                    condition.AddItem(label, (int)path);
                    if (preferred == path) condition.Select(condition.ItemCount - 1);
                }
                condition.Disabled = Id(parent) == null;
                if (Id(parent) is not { } id) { Path(Branch.Start, L("起點", "Start")); return; }
                Path(Branch.Accepted, L("接受", "Accepted"));
                Path(Branch.Declined, L("拒絕", "Declined"));
                if (StoryLinks.Tasks(id).Length == 0) return;
                Path(Branch.Success, L("任務完成", "Quest completed"));
                Path(Branch.Setback, L("任務失敗或放棄", "Quest failed or abandoned"));
            }
            Conditions(route.Path);
            parent.ItemSelected += _ => Conditions(Branch.Accepted);
            var task = Choice("GraphTask", L("接受後啟動任務", "Quest on acceptance"));
            Option(task, L("無任務", "None"), null, route.Task);
            foreach (var link in StoryLinks.OriginalQuests)
                Option(task, t.T("quest." + link.Quest) + "    ·    " + link.Quest, link.Quest, route.Task);
            task.Disabled = !custom;
            var goal = Row(form);
            LabelOf(goal, L("任務目標增量", "Target increase")).CustomMinimumSize = new(210, 0);
            var amount = Number(goal, "GraphGoal", 1, 100);
            amount.Value = edit.Target;
            goal.Visible = route.Task != null;
            task.ItemSelected += _ =>
            {
                goal.Visible = Id(task) != null;
                if (Id(task) is { } id) amount.Value = QuestRules.Spec(id)!.Target;
            };
            submit = () => history.SaveEvent(focus, edit with { Year = (int)year.Value, Month = (int)month.Value,
                Target = (int)amount.Value, Branch = new(Id(chapter), Id(parent), (Branch)condition.GetSelectedId(), Id(task)) }, title.Text);
            result = "event/" + edit.Id;
        }
        var status = LabelOf(form, L("儲存會立即更新 JSON。可在本次流程圖內復原或重做。", "Save updates JSON. Undo and redo are available during this graph session."));
        status.Name = "GraphEditStatus";
        status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        status.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var save = Action(form, "GraphEditSave", L("儲存至流程圖", "Save to graph"));
        void Finish(string? key) { form.Hide(); form.QueueFree(); done(key); }
        cancel.Pressed += () => Finish(null);
        save.Pressed += () =>
        {
            try { submit(); }
            catch (Exception ex) { status.Text = L("未儲存　", "Not saved    ") + ex.Message; return; }
            Finish(result);
        };
    }
}
