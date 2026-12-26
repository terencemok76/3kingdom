using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowWeights(Control panel, CityData city, bool zh, StoryOdds odds, StoryEventRules.Terms success,
        System.Action<StoryWeights?> save, System.Action back)
    {
        string L(string a, string b) => zh ? a : b;
        var items = (odds.Weights?.Results ?? []).ToList();
        var form = Add(panel, new VBoxContainer { Name = "WeightForm" });
        form.AddThemeConstantOverride("separation", 12);
        var header = Row(form);
        LabelOf(header, L("多重結果與權重", "Weighted outcomes"), 25).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var cancel = Action(header, "WeightsCancel", L("取消", "Cancel"));
        var apply = Action(header, "WeightsApply", L("套用至機率", "Apply"));
        int chance = odds.Chance(city);
        LabelOf(form, L($"開局試算　成功 {chance}%　失敗 {100 - chance}%　先判定成敗，再依組內權重抽取一項。只套用抽中的效果。",
            $"Preview    Success {chance}%    Failure {100 - chance}%    Roll success first, then choose one effect by weight within its group."));
        SpinBox Weight(Control row, string id, int value)
        {
            LabelOf(row, L("權重", "Weight"));
            var spin = Number(row, id, 1, StoryWeights.Maximum);
            spin.Value = value;
            return spin;
        }
        var labels = new List<Label>();
        SpinBox Standard(bool won, StoryEventRules.Terms effect, string name)
        {
            var row = Row(form);
            LabelOf(row, StoryWeights.Standard(won, zh), 20).CustomMinimumSize = new(180, 0);
            var spin = Weight(row, name, odds.Weights?.Base(won) ?? 9);
            var label = LabelOf(row, "");
            label.CustomMinimumSize = new(175, 0);
            labels.Add(label);
            LabelOf(row, StoryEventPolicy.Describe(effect, zh));
            return spin;
        }
        var win = Standard(true, success, "WeightSuccess");
        var loss = Standard(false, odds.Failure, "WeightFailure");
        var toolbar = Row(form);
        var great = Action(toolbar, "WeightGreat", L("新增大成功", "Great success"));
        var disaster = Action(toolbar, "WeightDisaster", L("新增大失敗", "Great failure"));
        var addWin = Action(toolbar, "WeightAddWin", L("新增成功結果", "Add success"));
        var addLoss = Action(toolbar, "WeightAddLoss", L("新增失敗結果", "Add failure"));
        LabelOf(form, L("新增時複製普通效果，請自訂變化。正數增加，負數扣除。刪除全部額外結果即可恢復兩種結果。",
            "New results copy the normal effect. Edit the changes below. Remove all extras for binary outcomes."), 16);
        var scroll = Add(form, new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
        var rows = Add(scroll, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        rows.AddThemeConstantOverride("separation", 16);
        var status = LabelOf(form, "");
        StoryWeights Read() => new((int)win.Value, (int)loss.Value, items.ToArray());
        void Refresh()
        {
            var data = Read();
            labels[0].Text = data.Probability(chance, true, data.Success);
            labels[1].Text = data.Probability(chance, false, data.Failure);
            for (int i = 0; i < items.Count; i++)
                labels[i + 2].Text = data.Probability(chance, items[i].Success, items[i].Weight);
            status.Text = L($"成功組總權重 {data.Total(true)}　失敗組總權重 {data.Total(false)}",
                $"Total success weight {data.Total(true)}    Total failure weight {data.Total(false)}");
        }
        void Draw()
        {
            foreach (var node in rows.GetChildren()) { rows.RemoveChild(node); node.QueueFree(); }
            labels.RemoveRange(2, labels.Count - 2);
            addWin.Disabled = addLoss.Disabled = items.Count >= StoryWeights.Limit;
            great.Disabled = addWin.Disabled || items.Any(r => r.Id == "great_success");
            disaster.Disabled = addLoss.Disabled || items.Any(r => r.Id == "great_failure");
            foreach (int i in Enumerable.Range(0, items.Count))
            {
                var item = items[i];
                var box = Add(rows, new VBoxContainer());
                var row = Row(box);
                LabelOf(row, item.Success ? L("成功組", "Success") : L("失敗組", "Failure"));
                var title = Add(row, new LineEdit { Name = "WeightTitle" + i, Text = item.Label, MaxLength = 32,
                    PlaceholderText = L("結果名稱", "Result name"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
                var en = Add(row, new LineEdit { Name = "WeightEnglish" + i, Text = item.En ?? "", MaxLength = 32,
                    PlaceholderText = L("英文（選填）", "English (optional)"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
                title.TextChanged += s => items[i] = items[i] with { Label = s };
                en.TextChanged += s => items[i] = items[i] with { En = string.IsNullOrWhiteSpace(s) ? null : s };
                var weight = Weight(row, "WeightValue" + i, item.Weight);
                weight.ValueChanged += n => { items[i] = items[i] with { Weight = (int)n }; Refresh(); };
                var actual = LabelOf(row, "");
                actual.CustomMinimumSize = new(125, 0);
                labels.Add(actual);
                Action(row, "WeightRemove" + i, L("移除", "Remove")).Pressed += () => { items.RemoveAt(i); Draw(); };
                var effects = Row(box);
                SpinBox Delta(StoryEventPolicy.Stat stat, int value, int max)
                {
                    LabelOf(effects, StoryEventPolicy.Label(stat, zh));
                    var input = Number(effects, "Weight" + stat + i, -max, max);
                    input.CustomMinimumSize = new(150, 40);
                    input.Value = value;
                    return input;
                }
                var food = Delta(StoryEventPolicy.Stat.Food, -item.Effect.Food, 10000000);
                var gold = Delta(StoryEventPolicy.Stat.Gold, -item.Effect.Gold, 10000000);
                var loyalty = Delta(StoryEventPolicy.Stat.Loyalty, item.Effect.Loyalty, 100);
                var defense = Delta(StoryEventPolicy.Stat.Defense, item.Effect.Defense, 100);
                foreach (var spin in new[] { food, gold, loyalty, defense })
                    spin.ValueChanged += _ => items[i] = items[i] with { Effect = new(-(int)food.Value,
                        -(int)gold.Value, (int)loyalty.Value, (int)defense.Value) };
            }
            Refresh();
        }
        void Insert(bool won, string? id = null, string label = "", string? en = null)
        {
            items.Add(new(id ?? Guid.NewGuid().ToString("N"), label, won, 1, won ? success : odds.Failure, en));
            Draw();
            scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, int.MaxValue);
        }
        great.Pressed += () => Insert(true, "great_success", "大成功", "Great success");
        disaster.Pressed += () => Insert(false, "great_failure", "大失敗", "Great failure");
        addWin.Pressed += () => Insert(true);
        addLoss.Pressed += () => Insert(false);
        win.ValueChanged += _ => Refresh();
        loss.ValueChanged += _ => Refresh();
        void Close() { form.Hide(); form.QueueFree(); back(); }
        cancel.Pressed += Close;
        apply.Pressed += () =>
        {
            var data = items.Count == 0 ? null : Read();
            if (data != null && !data.Valid())
            {
                status.Text = L("請填寫不重複的結果名稱。", "Enter unique names for all outcomes.");
                return;
            }
            save(data);
            Close();
        };
        Draw();
    }
}
