using System;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Map;

namespace ThreeKingdom.UI;

// Preserve existing scene paths and signal bindings when changing pages.
internal sealed class OptionTabs
{
    private readonly Button[] _tabs = new Button[3];
    private readonly Control[][] _pages;
    private readonly Label _graphicsNote;
    private readonly Button? _monthly, _speed;

    internal OptionTabs(VBoxContainer root, Action<Button> style, Action refresh, bool startMenu)
    {
        var bar = new HBoxContainer { Name = "OptionTabs" };
        bar.AddThemeConstantOverride("separation", 8);
        root.AddChild(bar);
        root.MoveChild(bar, root.GetNode(startMenu ? "OptionLanguageButton" : "SaveLoadButton").GetIndex());
        if (startMenu)
        {
            _monthly = AddSetting("MonthlyEconomyReportButton", s => s.MonthlyEconomyReportEnabled = !s.MonthlyEconomyReportEnabled);
            _speed = AddSetting("MapPresentationSpeedButton", s => s.MapPresentationSpeed = NextSpeed(s.MapPresentationSpeed));
        }
        else
        {
            root.AddChild(new Control { Name = "OptionSpacer", SizeFlagsVertical = Control.SizeFlags.ExpandFill });
            foreach (string name in new[] { "SaveLoadButton", "SaveSettingsButton", "ReturnMainMenuButton" })
                root.MoveChild(root.GetNode(name), -1);
        }
        _graphicsNote = new Label
        {
            Name = "GraphicsNote", AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _graphicsNote.AddThemeColorOverride("font_color", new Color("e1d3b7"));
        root.AddChild(_graphicsNote);
        root.MoveChild(_graphicsNote, root.GetNode("MapDisplayRow").GetIndex() + 1);
        Control Row(string name) => root.GetNode<Control>(name);
        _pages =
        [
            startMenu ? [Row("MapDisplayRow"), _graphicsNote]
                      : [Row("MapDisplayRow"), _graphicsNote, Row("RestoreLayoutButton")],
            [Row("BgmAudioRow"), Row("SfxAudioRow"), Row("StoryBgmAudioRow"),
                Row("StoryAmbienceAudioRow"), Row("StoryVoiceAudioRow")],
            startMenu ? [Row("OptionLanguageButton"), Row("MonthlyEconomyReportButton"), Row("MapPresentationSpeedButton")]
                      : [Row("LanguageButton"), Row("GodModeButton"), Row("AiDecisionDebugButton"),
                         Row("MonthlyEconomyReportButton"), Row("MapPresentationSpeedButton")]
        ];
        var group = new ButtonGroup();
        var selected = new StyleBoxFlat { BgColor = new Color("e7c77c") };
        selected.SetCornerRadiusAll(4);
        var normal = new StyleBoxFlat { BgColor = new Color("211e1a"), BorderColor = new Color("856437") };
        normal.SetBorderWidthAll(1);
        normal.SetCornerRadiusAll(4);
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = new Color("48361f");
        string[] names = ["GraphicsTab", "SoundTab", "GameplayTab"];
        for (int i = 0; i < names.Length; i++)
        {
            int page = i;
            var tab = new Button
            {
                Name = names[i], ToggleMode = true, ButtonGroup = group,
                CustomMinimumSize = new Vector2(0, 36), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            bar.AddChild(tab);
            tab.AddThemeStyleboxOverride("normal", normal);
            tab.AddThemeStyleboxOverride("hover", hover);
            tab.AddThemeStyleboxOverride("pressed", selected);
            tab.AddThemeStyleboxOverride("hover_pressed", selected);
            tab.AddThemeColorOverride("font_color", new Color("ebd5a3"));
            tab.AddThemeColorOverride("font_hover_color", Colors.White);
            tab.AddThemeColorOverride("font_pressed_color", new Color("251a0c"));
            tab.AddThemeColorOverride("font_hover_pressed_color", new Color("251a0c"));
            tab.Pressed += () => Select(page);
            _tabs[i] = tab;
        }
        _tabs[0].ButtonPressed = true;
        Select(0);

        Button AddSetting(string name, Action<OptionSettingsData> change)
        {
            var button = new Button { Name = name, CustomMinimumSize = new Vector2(0, 42) };
            root.AddChild(button);
            root.MoveChild(button, root.GetNode("MapDisplayRow").GetIndex());
            style(button);
            button.Pressed += () =>
            {
                var options = OptionSettingsStore.LoadOrDefault();
                change(options);
                OptionSettingsStore.Save(options);
                refresh();
            };
            return button;
        }
    }

    internal static MapPresentationSpeed NextSpeed(MapPresentationSpeed speed) => speed switch
    {
        MapPresentationSpeed.Normal => MapPresentationSpeed.Fast,
        MapPresentationSpeed.Fast => MapPresentationSpeed.Skip,
        _ => MapPresentationSpeed.Normal
    };

    private void Select(int page)
    {
        for (int i = 0; i < _pages.Length; i++)
            foreach (var control in _pages[i])
                control.Visible = i == page;
    }

    internal void Refresh(LocalizationService t, OptionSettingsData settings)
    {
        _tabs[0].Text = t.T("ui.tab_graphics");
        _tabs[1].Text = t.T("ui.tab_sound");
        _tabs[2].Text = t.T("ui.tab_gameplay");
        _graphicsNote.Text = t.T("ui.graphics_guide") + "\n\n" + t.T(settings.MapQuality == MapQuality.Low
            ? "ui.map_weather_low" : "ui.map_weather_hint");
        if (_monthly == null || _speed == null) return;
        _monthly.Text = t.Format("fmt.option_monthly_report", t.T("ui.option_monthly_report"),
            t.T(settings.MonthlyEconomyReportEnabled ? "ui.on" : "ui.off"));
        _speed.Text = t.Format("fmt.option_map_presentation_speed", t.T("ui.option_map_presentation_speed"),
            t.T(settings.MapPresentationSpeed switch
            {
                MapPresentationSpeed.Fast => "ui.map_presentation_speed_fast",
                MapPresentationSpeed.Skip => "ui.map_presentation_speed_skip",
                _ => "ui.map_presentation_speed_normal"
            }));
    }
}
