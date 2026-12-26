using Godot;
using System;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using Stat = ThreeKingdom.Core.StoryEventPolicy.Stat;
using Comparison = ThreeKingdom.Core.StoryEventPolicy.Comparison;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowOdds(Control panel, CityData city, bool zh, StoryOdds? initial, StoryEventRules.Terms success,
        System.Action<StoryOdds?> save, System.Action back)
    {
        string L(string a, string b) => zh ? a : b;
        var rules = (initial?.Rules ?? []).ToList();
        var weights = initial?.Weights;
        var form = Add(panel, new VBoxContainer { Name = "OddsForm" });
        form.AddThemeConstantOverride("separation", 14);
        var header = Row(form);
        var heading = LabelOf(header, L("決策成功率與結果", "Decision outcomes"), 25);
        heading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var disable = Action(header, "OddsDisable", L("取消機率判定", "Disable roll"));
        var cancel = Action(header, "OddsCancel", L("取消", "Cancel"));
        var apply = Action(header, "OddsApply", L("套用至規則", "Apply to rules"));
        var edit = Action(header, "OddsWeights", L("多重結果", "Weights"));
        var baseRow = Row(form);
        LabelOf(baseRow, L("基礎成功率（%）", "Base success (%)"));
        var rate = Number(baseRow, "OddsPercent", 0, 100);
        rate.Value = initial?.Percent ?? 100;
        LabelOf(baseRow, L("點數 1–100，小於或等於成功率時成功。", "Roll 1–100. A roll at or below the chance succeeds."));
        LabelOf(form, L("成功時採用上一頁的效果並啟動任務。失敗時只套用下列變化，正數增加，負數扣除。",
            "Success applies the previous effects and starts the quest. Failure uses only these changes. Positive adds, negative deducts."));
        var failure = Row(form);
        LabelOf(failure, L("失敗效果", "Failure"), 21);
        SpinBox Delta(Stat stat, int value, int max)
        {
            LabelOf(failure, StoryEventPolicy.Label(stat, zh));
            var field = Number(failure, "Odds" + stat, -max, max);
            field.CustomMinimumSize = new(150, 42);
            field.Value = value;
            return field;
        }
        var food = Delta(Stat.Food, -(initial?.Failure.Food ?? 0), 10000000);
        var gold = Delta(Stat.Gold, -(initial?.Failure.Gold ?? 0), 10000000);
        var loyalty = Delta(Stat.Loyalty, initial?.Failure.Loyalty ?? 0, 100);
        var defense = Delta(Stat.Defense, initial?.Failure.Defense ?? 0, 100);
        var toolbar = Row(form);
        var info = LabelOf(toolbar, L("由上而下採用第一個符合的成功率，皆不符合時用基礎值。",
            "The first matching rule sets the chance. Otherwise use the base rate."));
        info.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var add = Action(toolbar, "OddsAdd", L("新增條件", "Add condition"));
        var scroll = Add(form, new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
        var rows = Add(scroll, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var preview = LabelOf(form, "", 19);
        preview.Name = "OddsPreview";
        preview.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        StoryOdds Read() => new((int)rate.Value, new(-(int)food.Value, -(int)gold.Value,
            (int)loyalty.Value, (int)defense.Value), rules.ToArray(), weights);
        void Update()
        {
            int match = rules.FindIndex(r => r.When.Matches(city));
            string source = match < 0 ? L("基礎值", "Base") : L($"條件 {match + 1}", $"Rule {match + 1}");
            preview.Text = L("開局城市試算　", "Starting city    ") + source + "    " + Read().Preview(city, zh);
            edit.Text = L("多重結果", "Weights") + (weights == null ? "" : $" ({weights.Results.Length + 2})");
            edit.TooltipText = weights?.Describe(Read().Chance(city), zh, city) ?? "";
        }
        edit.Pressed += () =>
        {
            form.Hide();
            ShowWeights(panel, city, zh, Read(), success, value => { weights = value; Update(); }, form.Show);
        };
        void Draw()
        {
            foreach (var node in rows.GetChildren()) { rows.RemoveChild(node); node.QueueFree(); }
            add.Disabled = rules.Count >= StoryEventPolicy.Limit;
            foreach (int i in Enumerable.Range(0, rules.Count))
            {
                var rule = rules[i];
                var row = Row(rows);
                LabelOf(row, (i + 1).ToString());
                var field = Picker(row, "OddsField" + i);
                foreach (var stat in Enum.GetValues<Stat>()) field.AddItem(StoryEventPolicy.Label(stat, zh), (int)stat);
                field.Select((int)rule.When.Field);
                var op = Picker(row, "OddsOp" + i);
                foreach (var test in Enum.GetValues<Comparison>()) op.AddItem(StoryEventPolicy.Symbol(test), (int)test);
                op.Select((int)rule.When.Op);
                var value = Number(row, "OddsValue" + i, 0, StoryEventPolicy.Maximum(rule.When.Field));
                value.CustomMinimumSize = new(165, 40);
                value.Value = rule.When.Value;
                LabelOf(row, L("成功率（%）", "Chance (%)"));
                var percent = Number(row, "OddsRate" + i, 0, 100);
                percent.Value = rule.Percent;
                void Change()
                {
                    var stat = (Stat)field.GetSelectedId();
                    value.MaxValue = StoryEventPolicy.Maximum(stat);
                    rules[i] = new(new(stat, (Comparison)op.GetSelectedId(), (int)value.Value), (int)percent.Value);
                    Update();
                }
                field.ItemSelected += _ => Change();
                op.ItemSelected += _ => Change();
                value.ValueChanged += _ => Change();
                percent.ValueChanged += _ => Change();
                var up = Action(row, "OddsUp" + i, L("上移", "Up"));
                up.Disabled = i == 0;
                up.Pressed += () => { (rules[i - 1], rules[i]) = (rules[i], rules[i - 1]); Draw(); };
                Action(row, "OddsRemove" + i, L("移除", "Remove")).Pressed += () => { rules.RemoveAt(i); Draw(); };
            }
            Update();
        }
        add.Pressed += () =>
        {
            rules.Add(new(new(Stat.Food, Comparison.AtLeast, 0), (int)rate.Value));
            Draw();
            scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, int.MaxValue);
        };
        foreach (var spin in new[] { rate, food, gold, loyalty, defense }) spin.ValueChanged += _ => Update();
        void Close() { form.Hide(); form.QueueFree(); back(); }
        disable.Pressed += () => { save(null); Close(); };
        cancel.Pressed += Close;
        apply.Pressed += () => { save(Read()); Close(); };
        Draw();
    }
}
