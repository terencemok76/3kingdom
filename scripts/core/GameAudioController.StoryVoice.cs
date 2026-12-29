using Godot;
using System;
using System.IO;
using System.Linq;

namespace ThreeKingdom.Core;

public partial class GameAudioController
{
    private AudioStreamPlayer? _voice, _lineEffect;

    private void InitializeStoryVoice()
    {
        _voice = new() { Name = "StoryVoicePlayer", ProcessMode = ProcessModeEnum.Always };
        _lineEffect = new() { Name = "StoryEffectPlayer", ProcessMode = ProcessModeEnum.Always };
        AddChild(_voice);
        AddChild(_lineEffect);
    }

    internal static string? StoryClipName(string? key, int line)
    {
        if (key is not { Length: > 6 and <= 160 } || line is < 1 or > 999 ||
            !(key.StartsWith("chapter.", StringComparison.Ordinal) || key.StartsWith("event.", StringComparison.Ordinal)) ||
            key.EndsWith('.') || key.Contains("..") ||
            key.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-' or '.'))) return null;
        return $"{key}.{line:000}";
    }

    private static AudioStream? LoadLineClip(string folder, string? stem)
    {
        if (stem == null) return null;
        string[] roots = Guid.TryParseExact(StoryMods.Active, "N", out _)
            ? new[] { $"user://mods/library/{StoryMods.Active}/", "user://mods/" } : new[] { "user://mods/" };
        foreach (string root in roots)
        foreach (var ext in new[] { ".ogg", ".mp3", ".wav" })
        {
            string path = $"{root}{folder}/{stem}{ext}";
            if (!Godot.FileAccess.FileExists(path)) continue;
            try
            {
                var file = new FileInfo(ProjectSettings.GlobalizePath(path));
                if (file.Length is <= 0 or > 16777216 || file.LinkTarget != null) continue;
                AudioStream? clip = ext switch
                {
                    ".ogg" => AudioStreamOggVorbis.LoadFromFile(path),
                    ".mp3" => AudioStreamMP3.LoadFromFile(path),
                    _ => AudioStreamWav.LoadFromFile(path)
                };
                if (clip == null || clip.GetLength() <= 0) continue;
                if (clip is AudioStreamOggVorbis ogg) ogg.Loop = false;
                if (clip is AudioStreamMP3 mp3) mp3.Loop = false;
                if (clip is AudioStreamWav wav) wav.LoopMode = AudioStreamWav.LoopModeEnum.Disabled;
                return clip;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                GD.PushWarning($"Story clip unavailable: {stem}");
            }
        }
        return null;
    }

    internal bool Speaking(Node owner) => ReferenceEquals(owner, _storyOwner) && _voice?.Playing == true;

    internal static string? StoryVoiceCaption(string? key, int line)
    {
        if (key == null || StoryClipName(key, line) == null) return null;
        if (key.StartsWith("chapter.", StringComparison.Ordinal))
            return line switch { 1 => key + ".intro", 2 => key + ".speech", _ => null };
        string dialogue = "dialogue." + key["event.".Length..];
        return line switch { 1 => dialogue + ".intro", 2 => dialogue + ".report", 3 => dialogue + ".reply", _ => null };
    }

    private static AudioStream? BundledVoice(LocalizationService? text, string? key, int line, string lang,
        string words, string? alternate)
    {
        if (text == null || StoryMods.Active.Length != 0 || StoryVoiceCaption(key, line) is not { } caption) return null;
        // Only play the original performance when the corresponding script still matches.
        string original = text.Original(lang == "en" ? GameLanguage.English : GameLanguage.TraditionalChinese, caption);
        if (original == caption || (original != words && original != alternate)) return null;
        string path = $"res://assets/story/voice/{lang}/{caption}.{lang}.ogg";
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<AudioStreamOggVorbis>(path) : null;
    }

    internal void PlayStoryLine(Node owner, string? key, int line, string words, string? alternate = null,
        LocalizationService? text = null)
    {
        if (!ReferenceEquals(owner, _storyOwner) || _voice == null || _lineEffect == null) return;
        _voice.Stop();
        _lineEffect.Stop();
        var stem = StoryClipName(key, line);
        if (AmbienceGain > 0 && LoadLineClip("sfx", stem) is { } effect)
        {
            _lineEffect.Stream = effect;
            _lineEffect.VolumeDb = GainDb(AmbienceGain);
            _lineEffect.Play();
        }
        var mode = _storyAudio.Voice;
        var volume = Mathf.Clamp(_storyAudio.VoiceVolume, 0, 1);
        if (mode == StoryVoiceMode.Off || !Enum.IsDefined(mode) || volume <= 0) return;
        string lang = mode switch
        {
            StoryVoiceMode.Cantonese => "can",
            StoryVoiceMode.Mandarin => "chi",
            StoryVoiceMode.English => "en",
            _ => throw new InvalidOperationException()
        };
        var clip = LoadLineClip(lang == "can" ? "voice/yue" : "voice/" + lang, stem)
            ?? BundledVoice(text, key, line, lang, words, alternate);
        if (clip == null) return;
        _voice.Stream = clip;
        _voice.VolumeDb = GainDb(volume);
        _voice.Play();
    }
}
