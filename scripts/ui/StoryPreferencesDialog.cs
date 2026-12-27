using System;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal static class StoryPreferencesDialog
{
    internal static string Title(StoryPreferences value, bool zh) =>
        value == StoryPreferences.Full ? (zh ? "完整體驗" : "Full") :
        value == StoryPreferences.Free ? (zh ? "自由劇情" : "Free story") :
        value == StoryPreferences.Strategy ? (zh ? "純策略" : "Strategy") : (zh ? "自訂" : "Custom");

    internal static void Open(Control parent, LocalizationService t, StoryPreferences initial, Action<StoryPreferences> apply)
    {
        if (parent.HasNode("StoryPreferences")) return;
        bool zh = t.IsTraditionalChinese;
        var cover = new ColorRect { Name = "StoryPreferences", Color = new Color("08090be0"),
            MouseFilter = Control.MouseFilterEnum.Stop, MouseForcePassScrollEvents = false };
        parent.AddChild(cover);
        cover.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer { Size = new(800, 580) };
        cover.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color("24232a"),
            BorderColor = new Color("b69961"), BorderWidthTop = 3, ContentMarginTop = 24, ContentMarginBottom = 24,
            ContentMarginLeft = 32, ContentMarginRight = 32 });
        var body = new VBoxContainer();
        panel.AddChild(body);
        body.AddThemeConstantOverride("separation", 16);
        var title = new Label { Modulate = new Color("ffdc93") };
        title.AddThemeFontSizeOverride("font_size", 25);
        body.AddChild(title);
        var presets = new HBoxContainer();
        body.AddChild(presets);
        var grid = new GridContainer { Columns = 2 };
        body.AddChild(grid);
        var hint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, Modulate = new Color("ecd7ad") };
        body.AddChild(hint);
        var footer = new HBoxContainer();
        body.AddChild(footer);
        var checks = new CheckBox[7];
        string[] names = zh ? ["歷史劇情演出", "親自決定劇情選項", "個人專屬使命", "一般及事件任務請求", "任務追蹤及預警", "朝廷詔令請求", "委託 AI 執行劇情目標與詔令"] :
            ["Story scenes", "Make story decisions", "Personal missions", "General and event quests", "Tracker and warnings", "Court requests", "Delegate objectives and edicts"];
        StoryPreferences Read() => new(checks[0].ButtonPressed, checks[1].ButtonPressed, checks[2].ButtonPressed,
            checks[3].ButtonPressed, checks[4].ButtonPressed, checks[5].ButtonPressed, checks[6].ButtonPressed);
        void Refresh()
        {
            var value = Read();
            title.Text = (zh ? "史實模式　·　" : "Historical campaign  ·  ") + Title(value, zh);
            hint.Text = value.Decisions ? (zh ? "劇情選擇仍會影響資源與局勢。後續劇情會依選擇及城池發展延續。" :
                "Choices still affect resources. Decisions and city development shape later events.") :
                (zh ? "君主將依性格自動決策，可能消耗金糧。自創君主未選立場時採中立，略過演出。" :
                "Your ruler decides automatically and may spend resources. New custom rulers default to neutrality. Scenes are skipped.");
            hint.Text += zh ? "\n關閉請求會暫停相關任務與詔令。進行中的事件任務改由局勢決定後續，重新開啟也不再發獎。"
                : "\nDisabled tasks and orders pause. Active event quests permanently become story outcomes without rewards.";
            if (value.DelegateObjectives)
                hint.Text += zh ? "\n回合結束時可派員辦理內政、賑濟、徵兵、購馬及進獻糧草，會動用金糧。只履行已接詔令，不代為開戰。" :
                    "\nAt turn end, officers may spend resources on development, relief, recruits, horses and grain offerings. Accepted orders only. No automatic attacks.";
        }
        void Select(StoryPreferences value)
        {
            bool[] flags = [value.Scenes, value.Decisions, value.Missions, value.Requests, value.Alerts, value.Edicts, value.DelegateObjectives];
            for (int i = 0; i < checks.Length; i++) checks[i].SetPressedNoSignal(flags[i]);
            Refresh();
        }
        for (int i = 0; i < checks.Length; i++)
        {
            var check = checks[i] = new CheckBox { Text = names[i], Name = "StoryFlag" + i,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new(0, 40) };
            grid.AddChild(check);
            check.Toggled += on =>
            {
                if (check == checks[1] && !on) checks[0].SetPressedNoSignal(false);
                if (check == checks[0] && on) checks[1].SetPressedNoSignal(true);
                Refresh();
            };
        }
        void ButtonFor(Control row, string name, string caption, Action action)
        {
            var button = new Button { Name = name, Text = caption, CustomMinimumSize = new(0, 44),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            row.AddChild(button);
            button.Pressed += action;
        }
        ButtonFor(presets, "StoryFull", Title(StoryPreferences.Full, zh), () => Select(StoryPreferences.Full));
        ButtonFor(presets, "StoryFree", Title(StoryPreferences.Free, zh), () => Select(StoryPreferences.Free));
        ButtonFor(presets, "StoryStrategy", Title(StoryPreferences.Strategy, zh), () => Select(StoryPreferences.Strategy));
        ButtonFor(footer, "StorySettingsCancel", zh ? "取消" : "Cancel", cover.QueueFree);
        ButtonFor(footer, "StorySettingsApply", zh ? "套用" : "Apply", () =>
        {
            var value = Read();
            cover.QueueFree();
            apply(value);
        });
        Select(initial);
    }
}
