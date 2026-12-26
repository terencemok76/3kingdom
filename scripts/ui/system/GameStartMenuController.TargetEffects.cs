using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowTargetEffects(Control panel, bool zh, StoryTargets rule, StoryOdds? mainOdds,
        StoryEventRules.Choice[] choices, int selectedSlot, System.Action<StoryImpact[]?> done)
    {
        string L(string a, string b) => zh ? a : b;
        var items = (rule.Effects ?? []).ToList();
        var form = Add(panel, new VBoxContainer { Name = "ImpactForm" });
        form.AddThemeConstantOverride("separation", 14);
        var header = Row(form);
        LabelOf(header, L("進階劇情效果", "Advanced effects"), 25).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var cancel = Action(header, "ImpactCancel", L("取消", "Cancel"));
        var apply = Action(header, "ImpactApply", L("套用至對象", "Apply to targets"));
        var row = Row(form);
        var list = Picker(row, "ImpactList");
        var create = Action(row, "ImpactAdd", L("新增效果", "Add effect"));
        var delete = Action(row, "ImpactRemove", L("刪除效果", "Remove effect"));
        var fields = Add(form, new VBoxContainer());
        fields.AddThemeConstantOverride("separation", 14);
        OptionButton Field(string key, string title)
        {
            var line = Row(fields);
            LabelOf(line, title, 20).CustomMinimumSize = new(200, 0);
            return Picker(line, key);
        }
        var slot = Field("ImpactSlot", L("對象組別", "Target slot"));
        int count = 0;
        foreach (var s in rule.Slots) slot.AddItem($"#{++count}    " + s.DescribeSlot(zh));
        var choice = Field("ImpactChoice", L("決策", "Decision"));
        choice.AddItem(L("主選項", "Main choice"));
        foreach (var c in choices) choice.AddItem(c.Title(zh));
        var outcome = Field("ImpactOutcome", L("套用時機", "Outcome"));
        var paths = new List<(StoryWhen When, string? Result)>();
        void Paths()
        {
            paths.Clear();
            outcome.Clear();
            void Path(StoryWhen when, string? result = null, string? title = null)
            {
                paths.Add((when, result));
                outcome.AddItem(StoryStateRules.Label(when, zh) + (title == null ? "" : "    ·    " + title));
            }
            Path(StoryWhen.Success);
            Path(StoryWhen.Selected);
            if (choice.Selected == 0) Path(StoryWhen.Declined);
            var odds = choice.Selected == 0 ? mainOdds : choices[choice.Selected - 1].Odds;
            if (odds == null) return;
            Path(StoryWhen.Failure);
            if (odds.Weights is not { } weights) return;
            foreach (bool success in new[] { true, false })
            {
                var when = success ? StoryWhen.Success : StoryWhen.Failure;
                Path(when, StoryWeights.Normal, StoryWeights.Standard(success, zh));
                foreach (var r in weights.Results.Where(r => r.Success == success)) Path(when, r.Id, r.Title(zh));
            }
        }
        SpinBox Delta(Control line, string key, string title)
        {
            LabelOf(line, title, 18).CustomMinimumSize = new(200, 0);
            var spin = Number(line, key, -100, 100);
            spin.CustomMinimumSize = new(150, 42);
            return spin;
        }
        var people = Row(fields);
        var loyalty = Delta(people, "ImpactLoyalty", L("武將忠誠", "Officer loyalty"));
        var relation = Delta(people, "ImpactRelation", L("外交關係", "Relations"));
        var town = Row(fields);
        var popularity = Delta(town, "ImpactPopularity", L("城市民忠", "City popularity"));
        var defense = Delta(town, "ImpactDefense", L("城市防禦", "City defense"));
        var note = LabelOf(form, L("數值為增減量。同組符合的效果與原有對象變化相加。「選擇時」包含成功與失敗。",
            "Matching effects stack with slot changes. Selected includes both success and failure."), 18);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var hint = LabelOf(form, "", 19);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        bool loading = false;
        int index = 0;
        void Update()
        {
            if (loading || items.Count == 0) return;
            var s = rule.Slot(slot.Selected + 1)!;
            loyalty.Editable = s.Officer != StoryOfficer.None;
            relation.Editable = s.Faction != StoryFaction.None;
            if (!loyalty.Editable) loyalty.Value = 0;
            if (!relation.Editable) relation.Value = 0;
            var path = paths[outcome.Selected];
            var x = items[index] = new(slot.Selected + 1, path.When,
                choice.Selected == 0 ? null : choices[choice.Selected - 1].Id, path.Result,
                (int)loyalty.Value, (int)relation.Value, (int)popularity.Value, (int)defense.Value);
            string line = choice.GetItemText(choice.Selected) + "    " + x.Describe(zh);
            list.SetItemText(index, $"{index + 1}.    " + line);
            apply.Disabled = items.Any(a => a.Loyalty == 0 && a.Relation == 0 && a.Popularity == 0 && a.Defense == 0);
            hint.Text = apply.Disabled ? L("每項效果至少需要一個非零變化。", "Each effect needs a nonzero change.") : line;
        }
        void Load(int n)
        {
            loading = true;
            list.Clear();
            foreach (var x in items) list.AddItem((choices.FirstOrDefault(c => c.Id == x.Choice)?.Title(zh) ??
                L("主選項", "Main choice")) + "    " + x.Describe(zh));
            fields.Visible = items.Count > 0;
            delete.Disabled = list.Disabled = !fields.Visible;
            create.Disabled = items.Count >= StoryTargets.MaxEffects;
            apply.Disabled = false;
            hint.Text = L("按新增效果設定觸發時機與變化。", "Add an effect to set its outcome and changes.");
            if (fields.Visible)
            {
                index = System.Math.Clamp(n, 0, items.Count - 1);
                list.Select(index);
                var x = items[index];
                slot.Select(x.Slot - 1);
                choice.Select(System.Array.FindIndex(choices, c => c.Id == x.Choice) + 1);
                Paths();
                outcome.Select(System.Math.Max(0, paths.IndexOf((x.When, x.Result))));
                loyalty.Value = x.Loyalty; relation.Value = x.Relation;
                popularity.Value = x.Popularity; defense.Value = x.Defense;
            }
            loading = false;
            Update();
        }
        list.ItemSelected += n => Load((int)n);
        choice.ItemSelected += _ => { Paths(); outcome.Select(0); Update(); };
        slot.ItemSelected += _ => Update();
        outcome.ItemSelected += _ => Update();
        foreach (var spin in new[] { loyalty, relation, popularity, defense }) spin.ValueChanged += _ => Update();
        create.Pressed += () => { items.Add(new(selectedSlot)); Load(items.Count - 1); };
        delete.Pressed += () => { items.RemoveAt(index); Load(index); };
        void Close(StoryImpact[]? result) { form.Hide(); form.QueueFree(); done(result); }
        cancel.Pressed += () => Close(rule.Effects);
        apply.Pressed += () => Close(items.Count == 0 ? null : items.ToArray());
        Load(0);
    }
}
