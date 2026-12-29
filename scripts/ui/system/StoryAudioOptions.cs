using System;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

internal sealed class StoryAudioOptions
{
    private readonly record struct Row(Button Toggle, HSlider Slider, Label Value);
    private readonly Row _music;
    private readonly Row _ambience;
    private readonly Row _voice;

    internal StoryAudioOptions(Node template, Action<Button> style, Action refresh)
    {
        _music = AddRow("StoryBgm", 1, s => s.MusicEnabled = !s.MusicEnabled, (s, v) => s.MusicVolume = v);
        _ambience = AddRow("StoryAmbience", 2, s => s.AmbienceEnabled = !s.AmbienceEnabled, (s, v) => s.AmbienceVolume = v);
        _voice = AddRow("StoryVoice", 3, s => s.Voice = s.Voice switch
        {
            StoryVoiceMode.Off => StoryVoiceMode.Cantonese,
            StoryVoiceMode.Cantonese => StoryVoiceMode.Mandarin,
            StoryVoiceMode.Mandarin => StoryVoiceMode.English,
            _ => StoryVoiceMode.Off
        }, (s, v) => s.VoiceVolume = v);

        Row AddRow(string prefix, int offset, Action<StoryAudioSettings> toggle, Action<StoryAudioSettings, float> volume)
        {
            var row = template.Duplicate(0);
            row.Name = prefix + "AudioRow";
            var button = row.GetNode<Button>("SfxToggleButton");
            var slider = row.GetNode<HSlider>("SfxVolumeSlider");
            var label = row.GetNode<Label>("SfxVolumeValueLabel");
            button.Name = prefix + "ToggleButton";
            slider.Name = prefix + "VolumeSlider";
            label.Name = prefix + "VolumeValueLabel";
            var root = template.GetParent();
            root.AddChild(row);
            root.MoveChild(row, template.GetIndex() + offset);
            style(button);
            button.Pressed += () => Change(toggle);
            slider.ValueChanged += v => Change(s => volume(s, (float)v / 100));
            return new(button, slider, label);
        }

        void Change(Action<StoryAudioSettings> edit)
        {
            var options = OptionSettingsStore.LoadOrDefault();
            edit(options.StoryAudio);
            OptionSettingsStore.Save(options);
            GameAudioController.Instance?.SetStoryAudio(options.StoryAudio);
            refresh();
        }
    }

    internal void Refresh(LocalizationService t, StoryAudioSettings settings, bool bgm, bool sfx)
    {
        Update(_music, "ui.story_music", bgm, settings.MusicEnabled, settings.MusicVolume);
        Update(_ambience, "ui.story_ambience", sfx, settings.AmbienceEnabled, settings.AmbienceVolume);
        Update(_voice, "ui.story_voice", true, settings.Voice != StoryVoiceMode.Off, settings.VoiceVolume);
        _voice.Toggle.Text = t.T("ui.story_voice") + " " + t.T(settings.Voice switch
        {
            StoryVoiceMode.Cantonese => "ui.story_voice_yue",
            StoryVoiceMode.Mandarin => "ui.story_voice_chi",
            StoryVoiceMode.English => "ui.story_voice_en",
            _ => "ui.story_voice_off"
        });

        void Update(Row row, string key, bool master, bool enabled, float volume)
        {
            row.Toggle.Text = t.T(key) + " " + t.T(enabled ? "ui.on" : "ui.off");
            row.Toggle.Disabled = !master;
            row.Slider.Editable = master && enabled;
            row.Toggle.TooltipText = row.Slider.TooltipText = t.T(key + "_hint");
            row.Slider.SetValueNoSignal(Math.Round(volume * 100));
            row.Value.Text = $"{row.Slider.Value:0}%";
        }
    }
}
