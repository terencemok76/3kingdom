using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowPerformance(Control panel, WorldState world, LocalizationService t, bool chapter,
        OptionButton backgrounds, OptionButton pictures, StoryTargets? targets, StoryPerformance? current, StoryCue[] fallback,
        string id, int date, StoryEventRules.Choice[] options,
        Action<StoryPerformance> save, Action back, Action<StoryPerformance> preview)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var lines = (current is { Lines.Length: > 0 } ? current.Lines : fallback).ToList();
        var form = Add(panel, new VBoxContainer { Name = "PerformanceForm" });
        form.AddThemeConstantOverride("separation", 10);
        var header = Row(form);
        LabelOf(header, L("段落演出", "Dialogue script"), 25).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var restore = Action(header, "ScriptRestore", L("使用原對白", "Use basic lines"));
        var play = Action(header, "ScriptPreview", L("預覽演出", "Preview"));
        var cancel = Action(header, "ScriptCancel", L("取消", "Cancel"));
        var apply = Action(header, "ScriptApply", L("套用至草稿", "Apply to draft"));
        var bar = Row(form);
        var list = Picker(bar, "ScriptList");
        var add = Action(bar, "ScriptAdd", L("新增", "Add"));
        var copy = Action(bar, "ScriptCopy", L("複製", "Copy"));
        var up = Action(bar, "ScriptUp", L("上移", "Up"));
        var down = Action(bar, "ScriptDown", L("下移", "Down"));
        var delete = Action(bar, "ScriptDelete", L("刪除", "Delete"));
        foreach (var b in new[] { add, copy, up, down, delete }) b.CustomMinimumSize = new(98, 42);
        var cast = Row(form);
        LabelOf(cast, L("發言角色", "Speaker"));
        var role = Picker(cast, "ScriptRole");
        foreach (var name in (zh ? "旁白|君主|指定武將|回報武將|對象武將 1|對象武將 2|對象武將 3|對象武將 4" :
            "Narrator|Ruler|Officer|Adviser|Target 1|Target 2|Target 3|Target 4").Split('|')) role.AddItem(name);
        role.SetItemDisabled(3, chapter);
        for (int n = 1; n <= 4; n++)
            role.SetItemDisabled(n + 3, chapter || targets?.Slot(n) is not { Officer: not StoryOfficer.None });
        var actor = Picker(cast, "ScriptOfficer");
        foreach (var o in world.Officers.Where(o => o.Id > 0).OrderBy(o => t.GetOfficerName(o)))
            actor.AddItem(t.GetOfficerName(o) + $"  #{o.Id}", o.Id);
        var side = Picker(cast, "ScriptSide");
        side.AddItem(L("左側出場", "Enter left"));
        side.AddItem(L("右側出場", "Enter right"));
        var exit = Picker(cast, "ScriptExit");
        foreach (var s in (zh ? "保留在場人物|左側退場|右側退場|雙方退場" :
            "Keep cast|Exit left|Exit right|Clear both").Split('|')) exit.AddItem(s);
        var art = Row(form);
        LabelOf(art, L("背景", "Backdrop"));
        var bg = Picker(art, "ScriptBackground");
        bg.AddItem(L("沿用上一段背景", "Keep backdrop"));
        for (int i = 0; i < backgrounds.ItemCount; i++) bg.AddItem(backgrounds.GetItemText(i));
        LabelOf(art, L("插畫", "Illustration"));
        var cg = Picker(art, "ScriptCG");
        cg.AddItem(L("自動", "Automatic"));
        for (int i = 0; i < pictures.ItemCount; i++) cg.AddItem(pictures.GetItemText(i));
        LabelOf(art, L("配樂", "BGM"));
        var music = Picker(art, "ScriptBgm");
        var tracks = new List<string?> { null, "", "silent" };
        music.AddItem(L("沿用上一段", "Keep previous"));
        music.AddItem(L("遊戲原配樂", "Game music"));
        music.AddItem(L("靜音", "Silence"));
        foreach (var file in StoryMusic.Tracks().Concat(lines.Select(c => c.Bgm).OfType<string>()).Distinct())
            if (!tracks.Contains(file)) { music.AddItem(file); tracks.Add(file); }
        LabelOf(form, L("台詞（每段最多 220 字）　先退場再安排發言人入場。英文留空會使用左欄文字。",
            "Up to 220 characters per line. Exits precede entrances. Blank English uses the first text."), 17);
        var words = Row(form);
        TextEdit TextBox(string name, string hint) => Add(words, new TextEdit { Name = name, PlaceholderText = hint,
            CustomMinimumSize = new(0, 116), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            WrapMode = TextEdit.LineWrappingMode.Boundary });
        var body = TextBox("ScriptText", L("台詞", "Default text"));
        var english = TextBox("ScriptEnglish", L("英文（選填）", "English (optional)"));
        var navigation = Row(form);
        LabelOf(navigation, L("段落結束", "After line"));
        var mode = Picker(navigation, "ScriptMode");
        mode.AddItem(L("依序或跳轉", "Continue or jump"));
        for (int i = 2; i <= 4; i++) mode.AddItem(L($"{i} 個對話選項", $"{i} dialogue options"));
        var next = Picker(navigation, "ScriptNext");
        var condition = Action(navigation, "ScriptCondition", L("段落條件", "Line conditions"));
        StoryStateRules? lineState = null;
        var states = new StoryStateRules?[4];
        var answers = new StoryAnswer?[4];
        var preferences = new StoryAiPreference?[4];
        var branches = Enumerable.Range(0, 4).Select(i =>
        {
            var row = Row(form);
            LabelOf(row, $"#{i + 1}");
            LineEdit Field(string id, string hint) => Add(row, new LineEdit { Name = id + i, MaxLength = 40,
                PlaceholderText = hint, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            return (Row: row, Label: Field("ScriptLabel", L("選項文字", "Label")),
                En: Field("ScriptAlt", L("英文（選填）", "English")), To: Picker(row, "ScriptTo" + i),
                Rule: Action(row, "ScriptRule" + i, ""));
        }).ToArray();
        var hint = LabelOf(form, "", 18);
        hint.Name = "ScriptHint";
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        int index = 0;
        bool loading = false;
        string Caption(int n) => $"{n + 1}.  {role.GetItemText((int)lines[n].Role)}    " + lines[n].Text;
        static string? Optional(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim().ReplaceLineEndings(" ").Replace('\t', ' ');
        StoryPerformance Draft() => new(lines.ToArray());
        void Update()
        {
            if (loading) return;
            actor.Disabled = role.Selected != (int)StoryRole.Officer;
            side.Disabled = role.Selected == 0;
            next.Visible = mode.Selected == 0;
            int count = mode.Selected == 0 ? 0 : mode.Selected + 1;
            condition.Text = L("段落條件", "Line conditions") + (lineState == null ? "" : " ✓");
            for (int j = 0; j < branches.Length; j++)
            {
                var b = branches[j];
                b.Row.Visible = j < count;
                b.Rule.Text = answers[j] != null ? L("已連結決策", "Decision ✓") :
                    L("條件與效果", "Rules") + (states[j] == null && preferences[j] == null ? "" : " ✓");
                b.To.Disabled = answers[j] != null;
                if (b.To.Disabled) b.To.Select(b.To.GetItemIndex(0));
            }
            lines[index] = new(Optional(body.Text) ?? "", (StoryRole)role.Selected, actor.Disabled ? 0 : actor.GetSelectedId(),
                side.Selected == 1, (exit.Selected & 1) != 0, (exit.Selected & 2) != 0,
                bg.Selected == 0 ? null : (StoryDialogue.Background)(bg.Selected - 1), cg.Selected == 0 ? null : cg.Selected - 1,
                tracks[music.Selected], count == 0 && next.Selected > 0 ? next.GetSelectedId() : null,
                count == 0 ? null : branches.Take(count).Select((b,i) => new StoryJump(b.Label.Text.Trim(),
                    b.To.GetSelectedId(), Optional(b.En.Text), states[i], answers[i], preferences[i])).ToArray(), Optional(english.Text), lineState);
            list.SetItemText(index, Caption(index));
            apply.Disabled = play.Disabled = !Draft().Valid(chapter, targets, options,
                key => EarlierStoryEvent(key, id, date, chapter));
            hint.Text = apply.Disabled ? L("請檢查台詞、角色、選項名稱、條件及決策連結。", "Check lines, speakers, unique labels, conditions and links.") :
                L("條件不符時略過該段或隱藏選項。預覽不會修改戰局。", "Failed conditions skip lines or hide options. Preview is temporary.");
        }
        void Load(int n)
        {
            loading = true;
            index = n;
            var cue = lines[n];
            lineState = cue.State;
            list.Clear();
            for (int i = 0; i < lines.Count; i++) list.AddItem(Caption(i));
            list.Select(n);
            add.Disabled = copy.Disabled = lines.Count >= StoryPerformance.Limit;
            delete.Disabled = lines.Count == 1;
            up.Disabled = n == 0; down.Disabled = n == lines.Count - 1;
            role.Select((int)cue.Role);
            actor.Select(cue.Officer > 0 ? actor.GetItemIndex(cue.Officer) : actor.ItemCount > 0 ? 0 : -1);
            side.Select(cue.Right ? 1 : 0);
            exit.Select((cue.ClearLeft ? 1 : 0) + (cue.ClearRight ? 2 : 0));
            bg.Select(cue.Background == null ? 0 : (int)cue.Background + 1);
            cg.Select((cue.Illustration ?? -1) + 1);
            music.Select(tracks.IndexOf(cue.Bgm));
            body.Text = cue.Text;
            english.Text = cue.En ?? "";
            mode.Select(cue.Choices == null ? 0 : cue.Choices.Length - 1);
            void Destinations(OptionButton field, int? to, bool linear)
            {
                field.Clear();
                if (linear) field.AddItem(L("下一段", "Next line"), 1000);
                field.AddItem(L("結束演出", "End scene"), 0);
                for (int i = n + 1; i < lines.Count; i++) field.AddItem(Caption(i), i + 1);
                field.Select(to == null ? 0 : field.GetItemIndex(to.Value));
            }
            Destinations(next, cue.Next, true);
            for (int i = 0; i < branches.Length; i++)
            {
                var jump = cue.Choices?.ElementAtOrDefault(i);
                states[i] = jump?.State;
                answers[i] = jump?.Decision;
                preferences[i] = jump?.Ai;
                var b = branches[i];
                b.Label.Text = jump?.Label ?? "";
                b.En.Text = jump?.En ?? "";
                Destinations(b.To, jump?.To ?? (n + 1 + i < lines.Count ? n + 2 + i : 0), false);
            }
            loading = false;
            Update();
        }
        void Reorder(int destination)
        {
            var order = Enumerable.Range(0, lines.Count).ToList();
            if (destination < 0) order.RemoveAt(index);
            else (order[index], order[destination]) = (order[destination], order[index]);
            int Map(int to)
            {
                if (to == 0) return 0;
                int mapped = order.IndexOf(to - 1);
                return mapped < 0 ? -1 : mapped + 1;
            }
            var changed = order.Select(n => lines[n] with {
                Next = lines[n].Next is int to ? Map(to) : null,
                Choices = lines[n].Choices?.Select(j => j with { To = Map(j.To) }).ToArray() }).ToList();
            if (changed.Where((c, i) => !StoryPerformance.Forward(c.Next, i + 1, changed.Count) ||
                c.Choices?.Any(j => !StoryPerformance.Forward(j.To, i + 1, changed.Count)) == true).Any())
            {
                hint.Text = L("此操作會破壞跳轉，請先調整引用該段的選項。", "Update jumps pointing to this line first.");
                return;
            }
            lines = changed;
            Load(destination < 0 ? Math.Min(index, lines.Count - 1) : destination);
        }
        foreach (var picker in new[] { role, actor, side, exit, bg, cg, music, mode, next }) picker.ItemSelected += _ => Update();
        foreach (var b in branches)
        {
            b.Label.TextChanged += _ => Update();
            b.En.TextChanged += _ => Update();
            b.To.ItemSelected += _ => Update();
        }
        condition.Pressed += () =>
        {
            form.Hide();
            ShowStoryState(panel, world, t, id, date, true, null, lineState, value => { lineState = value; Update(); },
                form.Show, lineOnly: true, chapter: chapter, targets: targets);
        };
        foreach (int i in Enumerable.Range(0, branches.Length))
            branches[i].Rule.Pressed += () =>
            {
                form.Hide();
                ShowStoryState(panel, world, t, id, date, true, null, states[i], value => { states[i] = value; Update(); },
                    form.Show, chapter: chapter, options: options, answer: answers[i], link: value => answers[i] = value, targets: targets,
                    ai: preferences[i], saveAi: value => preferences[i] = value);
            };
        body.TextChanged += Update;
        english.TextChanged += Update;
        list.ItemSelected += i => Load((int)i);
        add.Pressed += () => { lines.Add(new("")); Load(lines.Count - 1); };
        copy.Pressed += () => { lines.Add(lines[index] with { Next = null, Choices = null }); Load(lines.Count - 1); };
        up.Pressed += () => Reorder(index - 1);
        down.Pressed += () => Reorder(index + 1);
        delete.Pressed += () => Reorder(-1);
        void Close() { form.Hide(); form.QueueFree(); back(); }
        restore.Pressed += () => { save(new([])); Close(); };
        cancel.Pressed += Close;
        apply.Pressed += () => { save(Draft()); Close(); };
        play.Pressed += () => preview(Draft());
        Load(0);
    }
}
