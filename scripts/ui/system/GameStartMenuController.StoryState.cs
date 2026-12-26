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

    private static void ShowStoryState(Control panel, WorldState world, LocalizationService t, string id, int date, bool choice,
        StoryOdds? odds, StoryStateRules? initial, System.Action<StoryStateRules?> save, System.Action back,
        bool lineOnly = false, bool chapter = false, StoryEventRules.Choice[]? options = null,
        StoryAnswer? answer = null, Action<StoryAnswer?>? link = null, StoryTargets? targets = null,
        StoryAiPreference? ai = null, Action<StoryAiPreference?>? saveAi = null)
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
        LabelOf(top, L("劇情變數、旗標與武將關係", "Story state and officer bonds"), 25).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var cancel = Action(top, "StateCancel", L("取消", "Cancel"));
        var apply = Action(top, "StateApply", L("套用至規則", "Apply to rules"));
        LabelOf(form, L("本戰局各勢力共用。變數初值為 0，旗標預設關閉。跨事件條件可引用較早月份的事件。",
            "Campaign-wide. Variables start at 0 and flags start off. Event checks use earlier months."));
        LabelOf(form, L("武將關係只影響左方對右方的看法。好感度 −100 至 100，恩情及怨恨各 0 至 100，記憶也有方向。",
            "Bonds run from left to right. Affection −100 to 100. Gratitude and grudges 0 to 100. Memories follow the same direction."), 17);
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
            AiControls(form, "Reply", 0, zh, targets, ai, value => ai = value);
            LabelOf(form, L("AI 會選擇正分最高的可用回答。無正分時交回事件決策。",
                "AI takes the highest positive available reply. Otherwise it decides the event directly."), 17);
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
        var roster = world.Officers.Where(o => o.Id > 0).OrderBy(o => t.GetOfficerName(o)).ToArray();
        OptionButton Officer(Control row, string field, int selected, int? slot = null)
        {
            var picker = Picker(row, field);
            picker.AddItem(L("選擇武將", "Select officer"), 0);
            int chosen = 0;
            if (slot.HasValue && targets != null && !chapter)
                for (int n = 1; n <= StoryTargets.MaxSlots; n++)
                {
                    if (targets.Slot(n) is not { Officer: not StoryOfficer.None }) continue;
                    picker.AddItem(StoryStateRules.ActorLabel(0, n, zh), int.MaxValue - n);
                    picker.SetItemMetadata(picker.ItemCount - 1, n);
                    if (slot == n) chosen = picker.ItemCount - 1;
                }
            foreach (var o in roster)
            {
                picker.AddItem($"{t.GetOfficerName(o)}  #{o.Id}", o.Id);
                if (selected == o.Id) chosen = picker.ItemCount - 1;
            }
            picker.Select(chosen);
            return picker;
        }
        static int SlotOf(OptionButton picker) => picker.GetItemMetadata(picker.Selected) is { VariantType: Variant.Type.Int } meta ?
            meta.AsInt32() : 0;
        void PairRow(string prefix, int i, StoryPair pair, Action<StoryPair> update)
        {
            var row = Row(rows);
            LabelOf(row, L("關係方向", "Direction"));
            var from = Officer(row, prefix + "From" + i, pair.From);
            LabelOf(row, " → ");
            var to = Officer(row, prefix + "To" + i, pair.To);
            void Changed(long _) => update(new(from.GetSelectedId(), to.GetSelectedId()));
            from.ItemSelected += Changed;
            to.ItemSelected += Changed;
        }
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
                        k => earlier.Length != 0 || k <= StoryCheckKind.FlagOff || k >= StoryCheckKind.Affection);
                    kind.ItemSelected += _ =>
                    {
                        var next = tests[i] with { Kind = (StoryCheckKind)kind.GetSelectedId() };
                        tests[i] = next with {
                            Officer = next.Personal ? next.Officer : 0,
                            Slot = next.Personal ? next.Slot : 0,
                            Pair = !next.Personal && next.Kind >= StoryCheckKind.Affection ? next.Pair ?? new(0, 0) : null,
                            Value = next.Personal ? 0 : next.Value,
                            Key = next.Personal ? next.Kind is StoryCheckKind.Temperament or StoryCheckKind.ActionPersonality ? "Balanced" : "" :
                                next.Event ? test.Event ? next.Key : earlier[0].EventId :
                                test.Personal || test.Event || next.Kind >= StoryCheckKind.Affection && next.Numeric ? "" : next.Key };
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
                        if (test.Personal)
                        {
                            var person = Officer(row, prefix + "Officer" + i, test.Officer, test.Slot);
                            person.ItemSelected += _ => tests[i] = tests[i] with {
                                Slot = SlotOf(person), Officer = SlotOf(person) == 0 ? person.GetSelectedId() : 0 };
                            if (test.Kind == StoryCheckKind.ActionPersonality)
                            {
                                var type = Picker(row, prefix + "ActionPersonality" + i);
                                foreach (var v in Enum.GetValues<OfficerActionPersonality>())
                                    type.AddItem(OfficerDecisions.Label(v, zh), (int)v);
                                type.Select((int)Enum.Parse<OfficerActionPersonality>(test.Key));
                                type.ItemSelected += _ => tests[i] = tests[i] with { Key = ((OfficerActionPersonality)type.GetSelectedId()).ToString() };
                            }
                            if (test.Kind == StoryCheckKind.Temperament)
                            {
                                var type = Picker(row, prefix + "Temperament" + i);
                                foreach (var v in Enum.GetValues<OfficerTemperament>().Skip(1))
                                    type.AddItem(OfficerDecisions.Label(v, zh), (int)v);
                                type.Select(type.GetItemIndex((int)Enum.Parse<OfficerTemperament>(test.Key)));
                                type.ItemSelected += _ => tests[i] = tests[i] with { Key = ((OfficerTemperament)type.GetSelectedId()).ToString() };
                            }
                        }
                        else if (test.Pair == null || !test.Numeric)
                        {
                            var name = Key(row, prefix + "Key" + i, test.Key);
                            name.TextChanged += s => tests[i] = tests[i] with { Key = s };
                        }
                        if (test.Numeric)
                        {
                            var op = Picker(row, prefix + "Op" + i);
                            foreach (var comparison in Enum.GetValues<StoryEventPolicy.Comparison>())
                                op.AddItem(StoryEventPolicy.Symbol(comparison), (int)comparison);
                            op.Select((int)test.Op);
                            op.ItemSelected += n => tests[i] = tests[i] with { Op = (StoryEventPolicy.Comparison)n };
                            var input = Value(row, prefix + "Value" + i, test.Value);
                            if (test.Personal) { input.MinValue = 0; input.MaxValue = test.Kind == StoryCheckKind.Loyalty ? 100 : 120; }
                            input.ValueChanged += n => tests[i] = tests[i] with { Value = (int)n };
                        }
                    }
                    Action(row, prefix + "Remove" + i, L("移除", "Remove")).Pressed += () => { tests.RemoveAt(i); Draw(); };
                    if (test.Pair != null) PairRow(prefix, i, test.Pair, pair => tests[i] = tests[i] with { Pair = pair });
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
                action.ItemSelected += n =>
                {
                    var next = changes[i] with { Action = (StoryWrite)n };
                    changes[i] = next with {
                        Officer = next.Action == StoryWrite.AddLoyalty ? next.Officer : 0,
                        Slot = next.Action == StoryWrite.AddLoyalty ? next.Slot : 0,
                        Value = next.Action == StoryWrite.AddLoyalty ? Math.Clamp(next.Value, -100, 100) : next.Value,
                        Pair = next.Action is >= StoryWrite.AddAffection and <= StoryWrite.Forget ? next.Pair ?? new(0, 0) : null,
                        Key = next.Action >= StoryWrite.AddAffection && next.Numeric ? "" : next.Key };
                    Draw();
                };
                if (change.Action == StoryWrite.AddLoyalty)
                {
                    var person = Officer(row, "StateOfficer" + i, change.Officer, change.Slot);
                    person.ItemSelected += _ => changes[i] = changes[i] with {
                        Slot = SlotOf(person), Officer = SlotOf(person) == 0 ? person.GetSelectedId() : 0 };
                }
                else if (change.Pair == null || !change.Numeric)
                    Key(row, "StateKey" + i, change.Key).TextChanged += s => changes[i] = changes[i] with { Key = s };
                if (change.Numeric)
                {
                    var input = Value(row, "StateValue" + i, change.Value);
                    if (change.Action == StoryWrite.AddLoyalty) { input.MinValue = -100; input.MaxValue = 100; }
                    input.ValueChanged += n => changes[i] = changes[i] with { Value = (int)n };
                }
                var up = Action(row, "StateUp" + i, L("上移", "Up"));
                up.CustomMinimumSize = new(75, 40);
                up.Disabled = i == 0;
                up.Pressed += () => { (changes[i - 1], changes[i]) = (changes[i], changes[i - 1]); Draw(); };
                Action(row, "StateRemove" + i, L("移除", "Remove")).Pressed += () => { changes.RemoveAt(i); Draw(); };
                if (change.Pair != null) PairRow("State", i, change.Pair, pair => changes[i] = changes[i] with { Pair = pair });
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
            if (state.Officers.Any(n => n <= 0 || world.GetOfficer(n) == null))
            {
                status.Text = L("請為條件及效果選擇武將。", "Select an officer for each rule.");
                return;
            }
            if (state.Pairs.Any(p => !p.Exists(world)))
            {
                status.Text = L("每組關係須選擇兩名不同武將。", "Select two different officers for each bond.");
                return;
            }
            if (!state.Valid(odds, choice, key => earlier.Any(e => e.EventId == key), targets))
            {
                status.Text = L("請檢查名稱、前置事件及機率結果。", "Check keys, earlier events and outcomes.");
                return;
            }
            link?.Invoke(answer);
            saveAi?.Invoke(ai);
            save(all.Count + any.Count + changes.Count == 0 ? null : state);
            Close();
        };
        Draw();
    }
}
