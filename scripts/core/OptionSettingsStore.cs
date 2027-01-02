using System.IO;
using System.Text.Json;
using Godot;
using ThreeKingdom.Map;

namespace ThreeKingdom.Core;

public enum StoryVoiceMode { Off = 0, Cantonese = 2, English = 3, Mandarin = 5 }
public enum MapQuality { High, Medium, Low }

public sealed class StoryAudioSettings
{
    public StoryVoiceMode Voice { get; set; }
    public float VoiceVolume { get; set; } = 0.85f;
    public bool MusicEnabled { get; set; } = true;
    public float MusicVolume { get; set; } = 1;
    public bool AmbienceEnabled { get; set; } = true;
    public float AmbienceVolume { get; set; } = 0.4f;
}

public sealed class OptionSettingsData
{
    public StoryAudioSettings StoryAudio { get; set; } = new();
    public GameLanguage Language { get; set; } = GameLanguage.TraditionalChinese;
    public bool BgmEnabled { get; set; } = true;
    public bool SfxEnabled { get; set; } = true;
    public bool MapWeatherEnabled { get; set; } = true;
    public MapQuality MapQuality { get; set; } = MapQuality.High;
    public float BgmVolume { get; set; } = 1.0f;
    public float SfxVolume { get; set; } = 1.0f;
    public bool AiDecisionDebugEnabled { get; set; }
    public bool MonthlyEconomyReportEnabled { get; set; } = true;
    public MapPresentationSpeed MapPresentationSpeed { get; set; } = MapPresentationSpeed.Normal;
    public bool LeftPanelMinimized { get; set; }
    public float LeftPanelX { get; set; } = 10.0f;
    public float LeftPanelY { get; set; } = 70.0f;
    public float LeftPanelWidth { get; set; } = 320.0f;
    public float LeftPanelHeight { get; set; } = 790.0f;
    public float TopBarX { get; set; } = 10.0f;
    public float TopBarY { get; set; } = 10.0f;
    public bool LogPanelMinimized { get; set; }
    public float LogPanelX { get; set; } = 1005.0f;
    public float LogPanelY { get; set; } = 375.0f;
    public float LogPanelWidth { get; set; } = 360.0f;
    public float LogPanelHeight { get; set; } = 400.0f;
}

public static class OptionSettingsStore
{
    public const string OptionSettingsPath = "user://settings/options.json";

    public static OptionSettingsData LoadOrDefault()
    {
        var resolvedPath = ProjectSettings.GlobalizePath(OptionSettingsPath);
        if (!File.Exists(resolvedPath))
        {
            return new OptionSettingsData();
        }

        var json = File.ReadAllText(resolvedPath);
        var settings = JsonSerializer.Deserialize<OptionSettingsData>(json) ?? new();
        settings.StoryAudio ??= new();
        if (!System.Enum.IsDefined(settings.MapQuality)) settings.MapQuality = MapQuality.High;
        // Legacy Auto (1) and Files only (4) followed the saved interface language.
        if ((int)settings.StoryAudio.Voice is 1 or 4)
            settings.StoryAudio.Voice = settings.Language == GameLanguage.English
                ? StoryVoiceMode.English : StoryVoiceMode.Cantonese;
        return settings;
    }

    public static void Save(OptionSettingsData settings)
    {
        var resolvedPath = ProjectSettings.GlobalizePath(OptionSettingsPath);
        var directory = Path.GetDirectoryName(resolvedPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(resolvedPath, JsonSerializer.Serialize(settings));
    }
}
