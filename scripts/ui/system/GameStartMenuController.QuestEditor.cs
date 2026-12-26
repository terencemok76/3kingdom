using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowQuestForm(Control panel, WorldState world, LocalizationService text,
        QuestRules.Task? original, string? follow, System.Action<string?> finish)
    {
        bool zh = text.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        string id = original?.Id ?? "quest_" + Guid.NewGuid().ToString("N");
        var prior = QuestWorkshop.Find(id);
        bool custom = !QuestRules.Originals.Any(q => q.Id == id);
        var form = Add(panel, new VBoxContainer { Name = "QuestForm" });
        form.AddThemeConstantOverride("separation", 18);
        var header = Row(form);
        LabelOf(header, original == null ? L("新增一般任務", "New general quest") : L("編輯一般任務", "Edit general quest"), 26);
        var identity = LabelOf(header, id, 16);
        identity.ClipText = true;
        identity.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var back = Action(header, "QuestBack", L("返回任務", "Back"));
        var columns = Row(form);
        columns.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        VBoxContainer Column()
        {
            var column = Add(columns, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            column.AddThemeConstantOverride("separation", 14);
            return column;
        }
        var left = Column();
        var right = Column();
        LabelOf(left, L("任務名稱", "Title"), 21);
        var title = Add(left, new LineEdit { Name = "QuestTitle", MaxLength = 50, CustomMinimumSize = new(0, 44),
            Text = original == null ? "" : text.T("quest." + id), PlaceholderText = L("最多 50 字", "Up to 50 characters") });
        LabelOf(left, L("任務說明", "Description"), 21);
        var description = Add(left, new TextEdit { Name = "QuestDescription", WrapMode = TextEdit.LineWrappingMode.Boundary,
            Text = original == null ? "" : text.T("quest.desc." + id), PlaceholderText = L("請填寫任務背景或達成方式", "Describe the quest."),
            CustomMinimumSize = new(0, 120), SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        var count = LabelOf(left, "", 16);
        LabelOf(left, L("任務分類", "Category"));
        var category = Picker(left, "QuestCategory");
        foreach (string key in QuestWorkshop.Categories) category.AddItem(text.T("quest." + key));
        category.Select(original == null ? 0 : Array.IndexOf(QuestWorkshop.Categories, original.Category));
        LabelOf(left, L("前置任務", "Prerequisite"));
        var requires = Picker(left, "QuestRequires");
        requires.AddItem(L("無　·　直接開放", "None · available immediately"));
        var tasks = QuestRules.Catalog.Where(QuestWorkshop.General).ToDictionary(q => q.Id);
        bool DependsOnCurrent(QuestRules.Task candidate)
        {
            while (candidate.Id != id)
            {
                if (candidate.Requires == null) return false;
                candidate = tasks[candidate.Requires];
            }
            return true;
        }
        foreach (var q in tasks.Values.Where(q => !DependsOnCurrent(q)))
        {
            requires.AddItem(text.T("quest." + q.Id) + "    ·    " + q.Id);
            int i = requires.ItemCount - 1;
            requires.SetItemMetadata(i, q.Id);
            if (q.Id == (follow ?? original?.Requires)) requires.Select(i);
        }
        string? Parent() => requires.Selected > 0 ? requires.GetItemMetadata(requires.Selected).AsString() : null;
        LabelOf(right, L("達成條件", "Objective"), 21);
        var line = Row(right);
        var metric = Picker(line, "QuestMetric");
        foreach (var key in QuestWorkshop.Metrics) metric.AddItem(QuestWorkshop.Label(key, zh));
        metric.Select(original == null ? 0 : Array.IndexOf(QuestWorkshop.Metrics, original.Metric ?? original.Id));
        string Metric() => QuestWorkshop.Metrics[metric.Selected];
        LabelOf(line, L("增加", "Increase"));
        var target = Number(line, "QuestTarget", 1, QuestWorkshop.MaxTarget(Metric()));
        target.CustomMinimumSize = new(160, 44);
        target.Value = original?.Target ?? 1;
        var timing = Row(right);
        LabelOf(timing, L("期限（月）", "Months"));
        var months = Number(timing, "QuestMonths", 1, 120);
        months.Value = original == null ? 6 : QuestRules.Duration(world, original);
        LabelOf(timing, L("獎勵金", "Gold"));
        var reward = Number(timing, "QuestGold", 0, 1000000);
        reward.CustomMinimumSize = new(160, 44);
        reward.Value = original == null ? 0 : prior == null ? world.TaskRewards.GetValueOrDefault(id, original.Reward) : original.Reward;
        var stars = Row(right);
        LabelOf(stars, L("難度", "Difficulty"));
        var difficulty = Picker(stars, "QuestDifficulty");
        for (int i = 1; i <= StoryContent.Current.Rewards.Length; i++)
        {
            var r = StoryContent.Current.Rewards[i - 1];
            difficulty.AddItem(new string('★', i) + L($"    積分 +{r.Score}　聲望 +{r.Prestige}", $"    Score +{r.Score}    Prestige +{r.Prestige}"));
        }
        difficulty.Select((original?.Difficulty ?? 1) - 1);
        Add(right, new HSeparator());
        LabelOf(right, L("任務預覽", "Preview"), 21);
        var preview = Add(right, new RichTextLabel { Name = "QuestEditorPreview", SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        preview.AddThemeFontSizeOverride("normal_font_size", 20);
        preview.AddThemeConstantOverride("line_separation", 7);
        var bottom = Row(form);
        var status = LabelOf(bottom, "", 17);
        status.Name = "QuestEditorStatus";
        status.ClipText = true;
        status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var reset = Action(bottom, "QuestReset", custom ? L("刪除任務", "Delete quest") : L("還原任務", "Restore"));
        reset.Visible = prior != null;
        var save = Action(bottom, "QuestSave", L("儲存任務", "Save quest"));
        string Body() => description.Text.Trim().ReplaceLineEndings(" ");
        QuestRules.Task Draft() => new(id, QuestWorkshop.Categories[category.Selected], (int)months.Value,
            (int)reward.Value, Parent(), (int)target.Value, Metric(), difficulty.Selected + 1);
        object Snapshot() => (title.Text, description.Text, Draft());
        object initial = Snapshot();
        void Update()
        {
            target.MaxValue = QuestWorkshop.MaxTarget(Metric());
            target.Editable = Metric() != "victory";
            var q = Draft();
            var bonus = StoryContent.Current.Rewards[q.Difficulty - 1];
            count.Text = $"{Body().Length} / 300";
            save.Disabled = title.Text.Trim().Length == 0 || Body().Length is 0 or > 300;
            var chain = new List<string>();
            for (var p = q.Requires; p != null; p = tasks[p].Requires) chain.Add(text.T("quest." + p));
            chain.Reverse();
            chain.Add(title.Text.Trim().Length == 0 ? L("新任務", "New quest") : title.Text.Trim());
            preview.Text = string.Join("   →   ", chain) + "\n\n" + (Body().Length == 0 ? "" : Body() + "\n\n") +
                QuestWorkshop.Objective(Metric(), q.Target, zh) + "\n" + text.Format("quest.duration", q.Months) +
                "\n" + text.Format("ach.reward", q.Reward, bonus.Score, bonus.Prestige);
            status.Text = save.Disabled ? L("請填寫名稱及 1 至 300 字的說明。", "Enter a title and 1–300 characters of description.") :
                L("目標以接取時的數值為基準。修改目標後請同步檢查任務說明。", "Targets use values at acceptance. Review the description after changing the goal.");
        }
        title.TextChanged += _ => Update();
        description.TextChanged += Update;
        description.TextSet += Update;
        foreach (var field in new[] { metric, category, difficulty, requires }) field.ItemSelected += _ => Update();
        foreach (var field in new[] { target, months, reward }) field.ValueChanged += _ => Update();
        Update();
        void Close(string? result) { form.Hide(); form.QueueFree(); finish(result); }
        var dialog = new ConfirmationDialog { Name = "QuestConfirm", Title = L("任務編輯", "Quest editor"),
            OkButtonText = L("確認", "Confirm"), CancelButtonText = L("取消", "Cancel") };
        form.AddChild(dialog);
        bool removing = false;
        back.Pressed += () =>
        {
            if (initial.Equals(Snapshot())) { Close(null); return; }
            removing = false;
            dialog.DialogText = L("放棄未儲存的任務修改？", "Discard unsaved changes?");
            dialog.PopupCentered();
        };
        reset.Pressed += () =>
        {
            if (custom && tasks.Values.FirstOrDefault(t => t.Requires == id) is { } child)
            {
                status.Text = L("請先解除後續任務的關聯　", "Unlink the dependent quest first    ") + text.T("quest." + child.Id);
                return;
            }
            removing = true;
            dialog.DialogText = custom ? L("確定刪除此任務？進行中的同名任務將失效。", "Delete this quest? Active instances will expire.") :
                L("還原此任務的所有語言、目標及獎勵設定？", "Restore all languages, goals and rewards?");
            dialog.PopupCentered();
        };
        void Persist(bool remove)
        {
            var words = new QuestWorkshop.Words(title.Text.Trim(), Body());
            try { QuestWorkshop.Save(id, remove ? null : new(Draft(), zh ? words : prior?.Zh, zh ? prior?.En : words)); }
            catch (Exception ex)
            {
                GD.PushWarning(ex.Message);
                status.Text = L("未儲存。請檢查前置任務是否循環、欄位或檔案權限。", "Not saved. Check prerequisites, fields and file access.");
                return;
            }
            Close(id);
        }
        dialog.Confirmed += () => { if (removing) Persist(true); else Close(null); };
        save.Pressed += () => Persist(false);
    }
}
