using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowEdictForm(Control panel, WorldState world, LocalizationService text, string? selected,
        Dictionary<string, int> legacy, System.Action<string?> finish)
    {
        bool zh = text.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        string id = selected ?? "decree_" + Guid.NewGuid().ToString("N");
        bool custom = EdictWorkshop.Custom(id);
        var original = EdictWorkshop.BuiltIn(id);
        var policy = StoryContent.Current.Edicts;
        var d = EdictWorkshop.Find(id) ?? new EdictDesign(id, policy.GrainYear, policy.GrainMonth, 0, "date",
            original?.Metric ?? original?.Id ?? "farm", original?.Target ?? 1,
            legacy.GetValueOrDefault("edict/" + id + "/Reply", policy.ReplyMonths), original?.Months ?? 6,
            original?.Reward ?? 0, original?.Difficulty ?? 4, policy.AcceptFavor, policy.CompletedFavor, policy.CompletedMerit,
            policy.DeclinedFavor, policy.DeclinedPrestige, policy.FailedFavor, policy.FailedPrestige);
        var words = EdictWorkshop.Words(d, zh);
        var form = Add(panel, new VBoxContainer { Name = "EdictForm" });
        form.AddThemeConstantOverride("separation", 14);
        var header = Row(form);
        LabelOf(header, selected == null ? L("新增皇帝詔書", "New imperial edict") : L("編輯皇帝詔書", "Edit imperial edict"), 25);
        var identity = LabelOf(header, id, 16);
        identity.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        identity.ClipText = true;
        var close = Action(header, "EdictBack", L("返回詔書", "Back"));
        var columns = Row(form);
        columns.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        VBoxContainer Column()
        {
            var column = Add(columns, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            column.AddThemeConstantOverride("separation", 12);
            return column;
        }
        var left = Column();
        var right = Column();
        SpinBox Numeric(Control row, string label, string name, int min, int max, int current)
        {
            LabelOf(row, label);
            var n = Number(row, "Edict" + name, min, max);
            n.CustomMinimumSize = new(max >= 1000000 ? 150 : 104, 40);
            n.Value = current;
            return n;
        }
        LabelOf(left, L("詔書名稱", "Title"), 20);
        var title = Add(left, new LineEdit { Name = "EdictTitle", MaxLength = 50, Editable = custom,
            Text = custom ? words?.Title ?? "" : text.T("quest." + id), CustomMinimumSize = new(0, 40) });
        var scriptHeader = Row(left);
        LabelOf(scriptHeader, L("詔書內容", "Decree"), 20).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var count = LabelOf(scriptHeader, "", 16);
        var body = Add(left, new TextEdit { Name = "EdictBody", WrapMode = TextEdit.LineWrappingMode.Boundary,
            Text = custom ? words?.Body ?? "" : EdictWorkshop.Goal(text, d), Editable = custom,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, CustomMinimumSize = new(0, 105) });
        var timing = Row(left);
        timing.Visible = custom;
        var year = Numeric(timing, L("最早年份", "Earliest year"), "Year", 1, 999, d.Year);
        var month = Numeric(timing, L("月份", "Month"), "Month", 1, 12, d.Month);
        var who = Row(left);
        who.Visible = custom;
        LabelOf(who, L("接收勢力", "Recipient"));
        var receiver = Picker(who, "EdictFaction");
        receiver.AddItem(L("所有合資格玩家勢力", "Any eligible player faction"), 0);
        foreach (var faction in world.Factions.Where(f => f.RulerOfficerId > 0 && f.Id != StoryContent.Current.Rules.RebelFaction))
            receiver.AddItem(text.GetFactionName(world, faction.Id), faction.Id);
        receiver.Select(receiver.GetItemIndex(d.Faction));
        var when = Row(left);
        when.Visible = custom;
        LabelOf(when, L("頒詔條件", "Trigger"));
        var trigger = Picker(when, "EdictTrigger");
        foreach (var value in EdictWorkshop.Triggers) trigger.AddItem(EdictWorkshop.TriggerLabel(value, zh));
        trigger.Select(Array.IndexOf(EdictWorkshop.Triggers, d.Trigger));
        var goal = Row(left);
        goal.Visible = custom;
        LabelOf(goal, L("奉詔目標", "Objective"));
        var metric = Picker(goal, "EdictMetric");
        foreach (string value in QuestWorkshop.Metrics) metric.AddItem(QuestWorkshop.Label(value, zh));
        metric.Select(custom ? Array.IndexOf(QuestWorkshop.Metrics, d.Metric) : 0);
        var target = Numeric(goal, L("增加", "Increase"), "Target", 1, 1000000, d.Target);
        var note = LabelOf(left, custom ? L("每個合資格玩家勢力只頒發一次。城市目標以頒詔時指定的城池為準。",
            "Issued once per eligible player faction. City objectives use the city assigned at issuance.") :
            L("原有詔書保留專屬頒發條件、文字與目標。可調整期限和獎懲。", "Existing orders retain their trigger, text and objective. Edit deadlines and consequences here."), 16);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        LabelOf(right, L("回覆與執行", "Deadlines and acceptance"), 21);
        var duration = Row(right);
        var reply = Numeric(duration, L("回覆（月）", "Reply (mo)"), "Reply", 1, 12, d.ReplyMonths);
        var months = Numeric(duration, L("執行（月）", "Task (mo)"), "Months", 1, 120, d.Months);
        var accept = Numeric(Row(right), L("奉詔好感", "Acceptance favor"), "AcceptFavor", 0, 100, d.AcceptFavor);
        LabelOf(right, L("完成獎勵", "Completion rewards"), 21);
        var success = Row(right);
        var favor = Numeric(success, L("好感", "Favor"), "Favor", 0, 100, d.CompletedFavor);
        var merit = Numeric(success, L("功績", "Merit"), "Merit", 0, 1000000, d.CompletedMerit);
        var gold = Numeric(success, L("金錢", "Gold"), "Gold", 0, 1000000, d.Gold);
        var tier = Row(right);
        LabelOf(tier, L("難度", "Difficulty"));
        var difficulty = Picker(tier, "EdictDifficulty");
        foreach (var bonus in StoryContent.Current.Rewards)
            difficulty.AddItem(new string('★', difficulty.ItemCount + 1) +
                L($"　積分 +{bonus.Score}　聲望 +{bonus.Prestige}", $"   Score +{bonus.Score}   Prestige +{bonus.Prestige}"));
        difficulty.Select(d.Difficulty - 1);
        LabelOf(right, L("拒詔、逾期與失敗", "Refusal, overdue reply and failure"), 21);
        var decline = Row(right);
        var refusal = Numeric(decline, L("拒詔或逾期　好感", "Refusal / overdue favor"), "Refusal", -100, 0, d.DeclinedFavor);
        var refusalPrestige = Numeric(decline, L("聲望", "Prestige"), "RefusalPrestige", -10000, 0, d.DeclinedPrestige);
        var failure = Row(right);
        var failed = Numeric(failure, L("奉詔後失敗　好感", "Failure favor"), "Failure", -100, 0, d.FailedFavor);
        var failedPrestige = Numeric(failure, L("聲望", "Prestige"), "FailurePrestige", -10000, 0, d.FailedPrestige);
        Add(right, new HSeparator());
        var preview = Add(right, new RichTextLabel { Name = "EdictPreview", SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        preview.AddThemeFontSizeOverride("normal_font_size", 18);
        preview.AddThemeConstantOverride("line_separation", 6);
        var bottom = Row(form);
        var status = LabelOf(bottom, "", 17);
        status.ClipText = true;
        status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        bool delete = custom && !EdictWorkshop.Originals.Any(e => e.Id == id);
        var reset = Action(bottom, "EdictReset", delete ? L("刪除詔書", "Delete") : L("還原詔書", "Restore"));
        reset.Visible = EdictWorkshop.Edited(id);
        var save = Action(bottom, "EdictSave", L("儲存詔書", "Save edict"));
        EdictDesign Draft()
        {
            var copy = new EdictWords(title.Text.Trim(), body.Text.Trim().ReplaceLineEndings(" "));
            return d with { Year = (int)year.Value, Month = (int)month.Value, Faction = receiver.GetSelectedId(),
                Trigger = EdictWorkshop.Triggers[trigger.Selected], Metric = custom ? QuestWorkshop.Metrics[metric.Selected] : d.Metric,
                Target = custom ? (int)target.Value : d.Target, ReplyMonths = (int)reply.Value, Months = (int)months.Value,
                Gold = (int)gold.Value, Difficulty = difficulty.Selected + 1, AcceptFavor = (int)accept.Value,
                CompletedFavor = (int)favor.Value, CompletedMerit = (int)merit.Value, DeclinedFavor = (int)refusal.Value,
                DeclinedPrestige = (int)refusalPrestige.Value, FailedFavor = (int)failed.Value, FailedPrestige = (int)failedPrestige.Value,
                Zh = custom && zh ? copy : d.Zh, En = custom && !zh ? copy : d.En };
        }
        void Update()
        {
            if (custom)
            {
                target.MaxValue = QuestWorkshop.MaxTarget(QuestWorkshop.Metrics[metric.Selected]);
                target.Editable = target.MaxValue > 1;
            }
            var order = Draft();
            count.Text = custom ? $"{body.Text.Trim().Length} / 220" : "";
            save.Disabled = !EdictWorkshop.Valid(order);
            status.Text = save.Disabled ? L("請填寫名稱及 1 至 220 字的詔書，並確認接收勢力。", "Enter a title, 1–220 characters and a valid recipient.") :
                L("已頒發的詔書保留頒發時的條款。", "Issued edicts keep their original terms.");
            preview.Text = (custom ? QuestWorkshop.Objective(order.Metric, order.Target, zh) + "\n" : "") +
                EdictWorkshop.Effects(order, zh);
        }
        foreach (var spin in new[] { year, month, target, reply, months, accept, favor, merit, gold, refusal, refusalPrestige, failed, failedPrestige })
            spin.ValueChanged += _ => Update();
        foreach (var picker in new[] { metric, difficulty, trigger, receiver }) picker.ItemSelected += _ => Update();
        title.TextChanged += _ => Update();
        body.TextChanged += Update;
        body.TextSet += Update;
        Update();
        var initial = Draft();
        void Close(string? result) { form.Hide(); form.QueueFree(); finish(result); }
        void Persist(bool remove)
        {
            try { EdictWorkshop.Save(id, remove ? null : Draft()); }
            catch (Exception ex)
            {
                GD.PushWarning(ex.Message);
                status.Text = L("未儲存。請檢查詔書內容及檔案權限。", "Save failed. Check the decree and file access.");
                return;
            }
            Close(id);
        }
        var dialog = new ConfirmationDialog { Name = "EdictEditorConfirm", Title = L("皇帝詔書", "Imperial edict"),
            OkButtonText = L("確認", "Confirm"), CancelButtonText = L("取消", "Cancel") };
        form.AddChild(dialog);
        bool removing = false;
        close.Pressed += () =>
        {
            if (Draft() == initial) { Close(null); return; }
            removing = false;
            dialog.DialogText = L("放棄未儲存的詔書修改？", "Discard unsaved edits?");
            dialog.PopupCentered();
        };
        reset.Pressed += () =>
        {
            removing = true;
            dialog.DialogText = delete ? L("刪除此自訂詔書？", "Delete this edict?") : L("還原此詔書的所有設定？", "Restore all settings for this edict?");
            dialog.PopupCentered();
        };
        dialog.Confirmed += () => { if (removing) Persist(true); else Close(null); };
        save.Pressed += () => Persist(false);
    }
}
