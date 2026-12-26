using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using Branch = ThreeKingdom.Core.StoryEventRules.Branch;
using Settings = ThreeKingdom.Core.StoryEventPolicy.Settings;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static string? PathKey(string? choice, string? result) => result == null ? choice : choice + "/" + result;
    private static string? PathChoice(string? key) => key?.Split('/')[0] is { Length: > 0 } id ? id : null;
    private static string? PathResult(string? key) => key?.Split('/').ElementAtOrDefault(1);
    private static void FillPaths(OptionButton field, string? parent, Branch preferred, string? selected, bool zh)
    {
        field.Clear();
        field.Disabled = parent == null;
        string L(string a, string b) => zh ? a : b;
        void AddPath(Branch path, string label, string? token = null)
        {
            int index = field.ItemCount;
            field.AddItem(label, (int)path + (token == null ? 0 : 10 * (index + 1)));
            field.SetItemMetadata(index, token ?? "");
            if (path == preferred && token == selected) field.Select(index);
        }
        if (parent == null) { AddPath(Branch.Start, L("起點", "Start")); return; }
        void Outcomes(string prefix, string? token)
        {
            if (StoryEventRules.OddsFor(parent, token) is { } odds)
            {
                AddPath(Branch.RollSuccess, prefix + L("決策成功", "Decision succeeded"), token);
                AddPath(Branch.RollFailure, prefix + L("決策失敗", "Decision failed"), token);
                if (odds.Weights is { } weights)
                {
                    foreach (bool won in new[] { true, false })
                    {
                        var path = won ? Branch.RollSuccess : Branch.RollFailure;
                        AddPath(path, prefix + StoryWeights.Standard(won, zh), PathKey(token, StoryWeights.Normal));
                        foreach (var r in weights.Results.Where(r => r.Success == won))
                            AddPath(path, prefix + r.Title(zh), PathKey(token, r.Id));
                    }
                }
            }
            if (StoryLinks.Tasks(parent, token).Length == 0) return;
            AddPath(Branch.Success, prefix + L("任務完成", "Quest completed"), token);
            AddPath(Branch.Setback, prefix + L("任務失敗或放棄", "Failed or abandoned"), token);
        }
        AddPath(Branch.Accepted, L("接受", "Accepted"));
        AddPath(Branch.Declined, L("拒絕", "Declined"));
        Outcomes("", null);
        foreach (var c in StoryEventRules.Options(parent))
        {
            AddPath(Branch.Accepted, c.Title(zh), c.Id);
            Outcomes(c.Title(zh) + " · ", c.Id);
        }
    }

    private static void AiControls(Control box, string prefix, int i, bool zh, StoryTargets? targets,
        StoryAiPreference? initial, Action<StoryAiPreference?> save)
    {
        string L(string a, string b) => zh ? a : b;
        var aiRow = Row(box);
        LabelOf(aiRow, L("AI 依據", "AI actor"), 17);
        var actor = Picker(aiRow, prefix + "Actor" + i);
        actor.AddItem(L("君主", "Ruler"), 0);
        for (int n = 1; n <= StoryTargets.MaxSlots; n++)
            if (targets?.Slot(n) is { Officer: not StoryOfficer.None })
                actor.AddItem(StoryStateRules.ActorLabel(0, n, zh), n);
        var ai = initial ?? new StoryAiPreference();
        actor.Select(actor.GetItemIndex(ai.Slot));
        SpinBox Score(string field, string label, int initial, int cap = 100)
        {
            LabelOf(aiRow, label, 17);
            var input = Number(aiRow, prefix + field + i, -cap, cap);
            input.Value = initial;
            return input;
        }
        var balanced = Score("Balanced", L("平衡", "Balanced"), ai.Balanced);
        var grateful = Score("Grateful", L("重恩", "Grateful"), ai.Grateful);
        var vindictive = Score("Vindictive", L("記仇", "Vindictive"), ai.Vindictive);
        var pragmatic = Score("Pragmatic", L("務實", "Pragmatic"), ai.Pragmatic);
        var bond = Score("Bond", L("關係倍率", "Bond ×"), ai.BondWeight, 5);
        bond.Editable = ai.Slot > 0;
        aiRow = Row(box);
        LabelOf(aiRow, L("行動性格加分", "Action modifiers"), 17);
        var scores = ai.Action ?? new StoryActionScores();
        var actions = Enum.GetValues<OfficerActionPersonality>().ToDictionary(type => type, type =>
        {
            if (type == OfficerActionPersonality.Cautious) aiRow = Row(box);
            return Score("Action" + type, OfficerDecisions.Label(type, zh), scores.For(type));
        });
        int Points(OfficerActionPersonality type) => (int)actions[type].Value;
        void UpdateAi()
        {
            bond.Editable = actor.GetSelectedId() > 0;
            if (!bond.Editable) bond.Value = 0;
            var action = new StoryActionScores(Points(OfficerActionPersonality.Balanced), Points(OfficerActionPersonality.Reckless),
                Points(OfficerActionPersonality.Bold), Points(OfficerActionPersonality.Calm), Points(OfficerActionPersonality.Cautious),
                Points(OfficerActionPersonality.Conservative), Points(OfficerActionPersonality.Cunning));
            var preference = new StoryAiPreference(actor.GetSelectedId(), (int)balanced.Value, (int)grateful.Value,
                (int)vindictive.Value, (int)pragmatic.Value, (int)bond.Value, action == new StoryActionScores() ? null : action);
            save(preference == new StoryAiPreference() ? null : preference);
        }
        actor.ItemSelected += _ => UpdateAi();
        foreach (var input in new[] { balanced, grateful, vindictive, pragmatic, bond }.Concat(actions.Values))
            input.ValueChanged += _ => UpdateAi();
    }

    private static void ShowChoices(Control panel, LocalizationService t, StoryWorkshop.Edit draft,
        System.Action<StoryEventRules.Choice[]?> done, System.Action<System.Action, Settings, System.Action<Settings>, string?> rules)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var items = (draft.Choices ?? (draft.Id == draft.Template ? StoryEventRules.Options(draft.Id) : [])).ToList();
        var form = Add(panel, new VBoxContainer { Name = "ChoiceForm" });
        form.AddThemeConstantOverride("separation", 14);
        var header = Row(form);
        var heading = LabelOf(header, L("事件選項", "Event choices"), 25);
        heading.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var create = Action(header, "ChoiceAdd", L("新增選項", "Add choice"));
        var cancel = Action(header, "ChoiceCancel", L("取消", "Cancel"));
        var apply = Action(header, "ChoiceApply", L("套用至草稿", "Apply to draft"));
        LabelOf(form, L("保留接受與拒絕。可增設四個選項，儲存後可在後續事件指定選項及任務結果。",
            "Add up to four choices alongside accept and decline. Save before linking follow-up events."));
        LabelOf(form, L("AI 偏好分數越高越優先。0 沿用原判斷，負分略過。關係倍率使用對象對君主的關係分。",
            "Higher scores win. Zero keeps default logic. Negative scores skip. Bond uses the target's view of the ruler."), 17);
        var scroll = Add(form, new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
        var list = Add(scroll, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        list.AddThemeConstantOverride("separation", 14);
        var hint = LabelOf(form, "");
        var templates = StoryLinks.OriginalQuests;
        void Draw()
        {
            foreach (var child in list.GetChildren()) { list.RemoveChild(child); child.QueueFree(); }
            create.Disabled = items.Count >= 4;
            hint.Text = "";
            foreach (int i in Enumerable.Range(0, items.Count))
            {
                var c = items[i];
                var box = Add(list, new VBoxContainer());
                var row = Row(box);
                LabelOf(row, (i + 1).ToString());
                var title = Add(row, new LineEdit { Name = "ChoiceTitle" + i, MaxLength = 32,
                    Text = c.Label, PlaceholderText = L("選項名稱", "Choice name"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
                title.TextChanged += s => items[i] = items[i] with { Label = s };
                var en = Add(row, new LineEdit { Name = "ChoiceEnglish" + i, MaxLength = 32, Text = c.En ?? "",
                    PlaceholderText = L("英文（選填）", "English (optional)"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
                en.TextChanged += s => items[i] = items[i] with { En = string.IsNullOrWhiteSpace(s) ? null : s };
                var task = Picker(row, "ChoiceTask" + i);
                task.AddItem(L("無任務", "No quest"));
                foreach (var link in templates)
                {
                    task.AddItem(t.T("quest." + link.Quest));
                    if (link.Quest == c.Task) task.Select(task.ItemCount - 1);
                }
                var target = Add(row, new SpinBox { Name = "ChoiceTarget" + i, MinValue = 1, MaxValue = 100,
                    Value = c.Target, Editable = c.Task != null });
                target.ValueChanged += n => items[i] = items[i] with { Target = (int)n };
                task.ItemSelected += n =>
                {
                    items[i] = items[i] with { Task = n == 0 ? null : templates[(int)n - 1].Quest };
                    target.Editable = n != 0;
                };
                Action(row, "ChoicePolicy" + i, L("條件與效果", "Rules")).Pressed += () =>
                {
                    form.Hide();
                    rules(form.Show, new(c.Effect, c.Conditions, c.Odds, c.State), policy =>
                    {
                        items[i] = items[i] with { Effect = policy.Effect, Conditions = policy.Conditions, Odds = policy.Odds, State = policy.State };
                        Draw();
                        form.Show();
                    }, c.Id);
                };
                var remove = Action(row, "ChoiceDelete" + i, L("刪除", "Delete"));
                remove.Pressed += () => { items.RemoveAt(i); Draw(); };
                AiControls(box, "Choice", i, zh, draft.Targets, c.Ai, ai => items[i] = items[i] with { Ai = ai });
                var summary = LabelOf(box, StoryEventPolicy.Describe(c.Effect, zh) + "    " + StoryEventPolicy.Describe(c.Conditions, zh));
                summary.ClipText = true;
                if (c.Odds != null) summary.Text += "    " + c.Odds.Summary(zh);
                if (c.State != null) summary.Text += L("    變數與旗標", "    Story state");
                summary.TooltipText = summary.Text + (c.State == null ? "" : "\n" + c.State.Describe(zh));
                summary.Text = summary.Text.Replace("\n", "   ");
            }
        }
        create.Pressed += () =>
        {
            items.Add(new(Guid.NewGuid().ToString("N"), "", StoryWorkshop.PolicyFor(draft).Effect));
            Draw();
            scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, int.MaxValue);
        };
        void Close(StoryEventRules.Choice[]? result) { form.Hide(); form.QueueFree(); done(result); }
        cancel.Pressed += () => Close(null);
        apply.Pressed += () =>
        {
            var result = items.ToArray();
            try { StoryWorkshop.ValidateOptions(StoryContent.Current, draft.Id, result, null, Branch.Start, null, targets: draft.Targets); }
            catch (System.IO.InvalidDataException) { hint.Text = L("請填寫不重複的選項名稱。", "Enter unique choice names."); return; }
            if (StoryDialogue.EventPerformance(draft)?.Lines.SelectMany(c => c.Choices ?? [])
                .Any(j => j.Decision?.Choice is string key && !result.Any(c => c.Id == key)) == true)
            {
                hint.Text = L("請先解除段落演出中引用此選項的決策連結。", "Unlink this choice in the dialogue script first.");
                return;
            }
            if (draft.Targets?.Effects?.Any(x => x.Choice != null && !result.Any(c => c.Id == x.Choice)) == true)
            {
                hint.Text = L("請先移除引用此選項的進階效果。", "Remove target effects referencing the deleted choice first.");
                return;
            }
            if (StoryEventRules.Events.Any(d => d.Parent == draft.Id && d.ParentChoice != null &&
                !result.Any(c => c.Id == d.ParentChoice && (d.RequiredQuest == null || c.Task != null))))
            {
                hint.Text = L("後續事件仍引用此選項或任務，請先修改分支。", "Update dependent branches first.");
                return;
            }
            Close(result);
        };
        Draw();
    }
}
