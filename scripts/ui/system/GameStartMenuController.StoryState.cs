using Godot;
using System;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static bool EarlierStoryEvent(string key, string id, int date, bool chapter) =>
        chapter ? StoryContent.Current.Events.Any(e => e.Id == key && e.Year * 12 + e.Month < date) :
        key != id && StoryEventRules.Events.Any(d => d.Key.EventId == key && d.Key.Year * 12 + d.Key.Month < date);

    private static void ShowStoryState(Control panel, LocalizationService t, string id, int date, bool choice,
        StoryOdds? odds, StoryStateRules? initial, System.Action<StoryStateRules?> save, System.Action back,
        bool lineOnly = false, bool chapter = false, StoryEventRules.Choice[]? options = null,
        StoryAnswer? answer = null, Action<StoryAnswer?>? link = null)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var all = (initial?.All ?? []).ToList();
        var any = (initial?.Any ?? []).ToList();
        var changes = (initial?.Changes ?? []).ToList();
        var earlier = StoryEventRules.Events.Select(d => d.Key).Where(e => EarlierStoryEvent(e.EventId, id, date, chapter))
            .OrderBy(e => e.Year).ThenBy(e => e.Month).ToArray();
        var form = Add(panel, new VBoxContainer { Name = "StoryStateForm" });
        form.AddThemeConstantOverride("separation", 12);
        var top = Row(form);
        LabelOf(top, L("劇情變數與事件旗標", "Story variables and flags"), 25).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var cancel = Action(top, "StateCancel", L("取消", "Cancel"));
        var apply = Action(top, "StateApply", L("套用至規則", "Apply to rules"));
        LabelOf(form, L("本戰局各勢力共用。變數初值為 0，旗標預設關閉。跨事件條件可引用較早月份的事件。",
            "Campaign-wide. Variables start at 0 and flags start off. Event checks use earlier months."));
        if (!chapter && options != null)
        {
            var row = Row(form);
            LabelOf(row, L("選擇後", "On selection"));
            var decision = Picker(row, "StateDecision");
            decision.AddItem(L("依設定跳轉，保留事件決策", "Follow jump and leave event pending"));
            decision.AddItem(L("結束並接受主選項", "End and accept"));
            decision.AddItem(L("結束並拒絕事件", "End and decline"));
            foreach (var o in options) decision.AddItem(L("結束並執行　", "End and choose    ") + o.Title(zh));
            StoryAnswer?[] links = [null, new(true), new(false), ..options.Select(o => new StoryAnswer(true, o.Id))];
            decision.Select(Array.IndexOf(links, answer));
            decision.ItemSelected += n => answer = links[n];
        }
        var tools = Row(form);
        var addAll = Action(tools, "StateAllAdd", L("新增全部成立", "Add AND"));
        var addAny = Action(tools, "StateAnyAdd", L("新增任一成立", "Add OR"));
        var addChange = Action(tools, "StateChangeAdd", L("新增狀態變更", "Add change"));
        addChange.Visible = !lineOnly;
        var scroll = Add(form, new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
        var rows = Add(scroll, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        rows.AddThemeConstantOverride("separation", 10);
        var status = LabelOf(form, "");
        LineEdit Key(Control row, string name, string value) => Add(row, new LineEdit { Name = name, Text = value,
            PlaceholderText = L("名稱（區分大小寫）", "Case-sensitive key"), MaxLength = 48,
            CustomMinimumSize = new(210, 40), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        SpinBox Value(Control row, string name, int value)
        {
            var input = Number(row, name, int.MinValue, int.MaxValue);
            input.CustomMinimumSize = new(180, 40);
            input.Value = value;
            return input;
        }
        OptionButton EnumField<T>(Control row, string name, T current, Func<T, bool>? allowed = null) where T : struct, Enum
        {
            var field = Picker(row, name);
            foreach (var item in Enum.GetValues<T>())
            {
                field.AddItem(StoryStateRules.Label(item, zh), Convert.ToInt32(item));
                if (allowed != null && !allowed(item)) field.SetItemDisabled(field.ItemCount - 1, true);
            }
            field.Select(field.GetItemIndex(Convert.ToInt32(current)));
            return field;
        }
        void Draw()
        {
            foreach (var node in rows.GetChildren()) { rows.RemoveChild(node); node.QueueFree(); }
            status.Text = L("名稱限 1–48 個文字、數字、底線、點或連字號。狀態變更依序執行一次。",
                "Use 1–48 letters, digits, underscores, dots or hyphens. Changes run once in order.");
            addAll.Disabled = all.Count >= StoryStateRules.Limit;
            addAny.Disabled = any.Count >= StoryStateRules.Limit;
            addChange.Disabled = changes.Count >= StoryStateRules.Limit;
            foreach (bool required in new[] { true, false })
            {
                var tests = required ? all : any;
                LabelOf(rows, required ? L("全部成立　AND", "All conditions") : L("任一成立　OR", "Any condition"), 20);
                foreach (int i in Enumerable.Range(0, tests.Count))
                {
                    var test = tests[i];
                    string prefix = required ? "StateAll" : "StateAny";
                    var row = Row(rows);
                    var kind = EnumField(row, prefix + "Kind" + i, test.Kind,
                        k => earlier.Length != 0 || k <= StoryCheckKind.FlagOff);
                    kind.ItemSelected += _ =>
                    {
                        var next = tests[i] with { Kind = (StoryCheckKind)kind.GetSelectedId() };
                        tests[i] = next with { Key = next.Event == test.Event ? tests[i].Key : next.Event ? earlier[0].EventId : "" };
                        Draw();
                    };
                    if (test.Event)
                    {
                        var source = Picker(row, prefix + "Event" + i);
                        foreach (var e in earlier)
                            source.AddItem($"{e.Year}.{e.Month:00}   {t.T("story." + e.EventId)}   ·   {e.EventId}");
                        source.Select(Array.FindIndex(earlier, e => e.EventId == test.Key));
                        source.ItemSelected += n => tests[i] = tests[i] with { Key = earlier[(int)n].EventId };
                    }
                    else
                    {
                        var name = Key(row, prefix + "Key" + i, test.Key);
                        name.TextChanged += s => tests[i] = tests[i] with { Key = s };
                        if (test.Kind == StoryCheckKind.Variable)
                        {
                            var op = Picker(row, prefix + "Op" + i);
                            foreach (var comparison in Enum.GetValues<StoryEventPolicy.Comparison>())
                                op.AddItem(StoryEventPolicy.Symbol(comparison), (int)comparison);
                            op.Select((int)test.Op);
                            op.ItemSelected += n => tests[i] = tests[i] with { Op = (StoryEventPolicy.Comparison)n };
                            Value(row, prefix + "Value" + i, test.Value).ValueChanged += n => tests[i] = tests[i] with { Value = (int)n };
                        }
                    }
                    Action(row, prefix + "Remove" + i, L("移除", "Remove")).Pressed += () => { tests.RemoveAt(i); Draw(); };
                }
            }
            if (!lineOnly) LabelOf(rows, link == null ? L("決策後變更", "Changes after decision") :
                L("選擇後變更（後續對話立即生效）", "Changes visible to subsequent lines"), 20);
            foreach (int i in Enumerable.Range(0, changes.Count))
            {
                var change = changes[i];
                var row = Row(rows);
                var when = EnumField(row, "StateWhen" + i, change.When, k =>
                    k == StoryWhen.Selected || (k == StoryWhen.Declined ? !choice : odds != null));
                when.ItemSelected += n => { changes[i] = changes[i] with { When = (StoryWhen)n, Result = null }; Draw(); };
                if (change.When is StoryWhen.Success or StoryWhen.Failure && (odds?.Weights != null || change.Result != null))
                {
                    var result = Picker(row, "StateResult" + i);
                    bool won = change.When == StoryWhen.Success;
                    result.AddItem(L("整組", "Entire group"));
                    result.SetItemMetadata(0, "");
                    if (odds?.Weights is { } weights)
                    {
                        result.AddItem(StoryWeights.Standard(won, zh));
                        result.SetItemMetadata(1, StoryWeights.Normal);
                        foreach (var r in weights.Results.Where(r => r.Success == won))
                        {
                            result.AddItem(r.Title(zh));
                            result.SetItemMetadata(result.ItemCount - 1, r.Id);
                        }
                    }
                    result.Select(Enumerable.Range(0, result.ItemCount).FirstOrDefault(n =>
                        result.GetItemMetadata(n).AsString() == (change.Result ?? ""), -1));
                    result.ItemSelected += n => changes[i] = changes[i] with {
                        Result = n == 0 ? null : result.GetItemMetadata((int)n).AsString() };
                }
                var action = EnumField(row, "StateAction" + i, change.Action);
                action.ItemSelected += n => { changes[i] = changes[i] with { Action = (StoryWrite)n }; Draw(); };
                Key(row, "StateKey" + i, change.Key).TextChanged += s => changes[i] = changes[i] with { Key = s };
                if (change.Action is StoryWrite.Add or StoryWrite.Set)
                    Value(row, "StateValue" + i, change.Value).ValueChanged += n => changes[i] = changes[i] with { Value = (int)n };
                var up = Action(row, "StateUp" + i, L("上移", "Up"));
                up.CustomMinimumSize = new(75, 40);
                up.Disabled = i == 0;
                up.Pressed += () => { (changes[i - 1], changes[i]) = (changes[i], changes[i - 1]); Draw(); };
                Action(row, "StateRemove" + i, L("移除", "Remove")).Pressed += () => { changes.RemoveAt(i); Draw(); };
            }
        }
        addAll.Pressed += () => { all.Add(new(StoryCheckKind.Variable, "")); Draw(); };
        addAny.Pressed += () => { any.Add(new(StoryCheckKind.Variable, "")); Draw(); };
        addChange.Pressed += () =>
        {
            changes.Add(new(StoryWrite.Set, ""));
            Draw();
            scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, int.MaxValue);
        };
        void Close() { form.Hide(); form.QueueFree(); back(); }
        cancel.Pressed += Close;
        apply.Pressed += () =>
        {
            var state = new StoryStateRules(all.ToArray(), any.ToArray(), changes.ToArray());
            if (!state.Valid(odds, choice, key => earlier.Any(e => e.EventId == key)))
            {
                status.Text = L("請檢查名稱、前置事件及機率結果。", "Check keys, earlier events and outcomes.");
                return;
            }
            link?.Invoke(answer);
            save(all.Count + any.Count + changes.Count == 0 ? null : state);
            Close();
        };
        Draw();
    }
}
