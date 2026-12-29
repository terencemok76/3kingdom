using Godot;
using System.Collections.Generic;

namespace ThreeKingdom.Core;

public partial class GameAudioController : Node
{
    private const int GameplaySfxVoiceCount = 6;
    private const string DefaultBgmPath = "res://assets/bgm/bgm_main_menu_01.ogg";
    private const string SecondaryBgmPath = "res://assets/bgm/bgm_main_menu_02.ogg";
    private const string WorldMapBgmPath = "res://assets/bgm/bgm_world_map_01.ogg";
    private const string SecondaryWorldMapBgmPath = "res://assets/bgm/bgm_world_map_02.ogg";
    private const string BattleBgmPath = "res://assets/bgm/bgm_battle_01.ogg";
    private const string SecondaryBattleBgmPath = "res://assets/bgm/bgm_battle_02.ogg";
    private const string VictoryBgmPath = "res://assets/bgm/bgm_victory_01.ogg";
    private const string DefeatBgmPath = "res://assets/bgm/bgm_defeat_01.ogg";
    private const string ClickSfxPath = "res://assets/sfx/menu/click_sound.ogg";
    private const string ClickCitySfxPath = "res://assets/sfx/menu/click_city_sound.ogg";

    public static GameAudioController? Instance { get; private set; }

    private static readonly string[] MainMenuBgmPaths =
    {
        DefaultBgmPath,
        SecondaryBgmPath
    };

    private static readonly string[] BattleBgmPaths =
    {
        BattleBgmPath,
        SecondaryBattleBgmPath
    };

    private static readonly string[] WorldMapBgmPaths =
    {
        WorldMapBgmPath,
        SecondaryWorldMapBgmPath
    };

    private static readonly string[] VictoryBgmPaths = { VictoryBgmPath };
    private static readonly string[] DefeatBgmPaths = { DefeatBgmPath };

    private string[] _bgmPaths = MainMenuBgmPaths;
    private AudioStreamPlayer? _bgmPlayer;
    private AudioStreamPlayer? _storyPlayer;
    private Node? _storyOwner;
    private bool _inheritMusic;
    private StoryAudioSettings _storyAudio = new();
    private AudioStreamPlayer? _wind;
    private AudioStreamPlayer? _cue;
    private StoryDialogue.Background? _backdrop;
    private AudioStreamPlayer? _sfxPlayer;
    private AudioStreamPlayer? _citySfxPlayer;
    private AudioStreamPlayer? _eventSfxPlayer;
    private readonly List<AudioStreamPlayer> _gameplaySfxPlayers = new();
    private readonly Dictionary<string, AudioStream> _gameplaySfxCache = new();
    private int _nextGameplaySfxPlayerIndex;
    private int _currentBgmIndex;
    private bool _bgmEnabled = true;
    private bool _sfxEnabled = true;
    private float _bgmVolume = 1.0f;
    private float _sfxVolume = 1.0f;

    public override void _Ready()
    {
        Instance = this;

        // Short headless runs can exit before the dummy mixer releases Ogg playback.
        if (DisplayServer.GetName() == "headless" && AudioServer.GetDriverName() == "Dummy"
            && !System.Array.Exists(OS.GetCmdlineUserArgs(), s => s == "--test-story-audio"))
            return;

        _bgmPlayer = new AudioStreamPlayer
        {
            Name = "BgmPlayer",
            Bus = "Master",
            ProcessMode = ProcessModeEnum.Always
        };
        _bgmPlayer.Finished += OnBgmFinished;
        AddChild(_bgmPlayer);
        _storyPlayer = new AudioStreamPlayer { Name = "StoryBgmPlayer", ProcessMode = ProcessModeEnum.Always };
        AddChild(_storyPlayer);
        _storyPlayer.Finished += () =>
        {
            if (_storyOwner != null) ApplyBgmState();
        };
        _wind = new AudioStreamPlayer { Name = "StoryAmbiencePlayer", ProcessMode = ProcessModeEnum.Always };
        _cue = new AudioStreamPlayer { Name = "StoryCuePlayer", ProcessMode = ProcessModeEnum.Always };
        AddChild(_wind);
        AddChild(_cue);
        InitializeStoryVoice();
        _wind.Finished += () => ApplyAmbience();

        _sfxPlayer = new AudioStreamPlayer
        {
            Name = "SfxPlayer",
            Bus = "Master",
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(_sfxPlayer);

        _citySfxPlayer = new AudioStreamPlayer
        {
            Name = "CitySfxPlayer",
            Bus = "Master",
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(_citySfxPlayer);

        _eventSfxPlayer = new AudioStreamPlayer
        {
            Name = "EventSfxPlayer",
            Bus = "Master",
            ProcessMode = ProcessModeEnum.Always
        };
        AddChild(_eventSfxPlayer);

        for (var index = 0; index < GameplaySfxVoiceCount; index++)
        {
            var gameplaySfxPlayer = new AudioStreamPlayer
            {
                Name = $"GameplaySfxPlayer{index + 1}",
                Bus = "Master",
                ProcessMode = ProcessModeEnum.Always
            };
            _gameplaySfxPlayers.Add(gameplaySfxPlayer);
            AddChild(gameplaySfxPlayer);
        }

        PlayCurrentBgm();
        LoadClickSfx();
        LoadCityClickSfx();
        ApplyBgmState();
        ApplySfxState();
    }

    public override void _ExitTree()
    {
        _voice?.Stop();
        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }

    public void SetBgmEnabled(bool enabled)
    {
        _bgmEnabled = enabled;
        ApplyBgmState();
    }

    public void SetSfxEnabled(bool enabled)
    {
        _sfxEnabled = enabled;
        ApplySfxState();
    }

    public void SetBgmVolume(float volume)
    {
        _bgmVolume = Mathf.Clamp(volume, 0.0f, 1.0f);
        ApplyBgmState();
    }

    public void SetSfxVolume(float volume)
    {
        _sfxVolume = Mathf.Clamp(volume, 0.0f, 1.0f);
        ApplySfxState();
    }

    public void PlayClickSfx()
    {
        if (!_sfxEnabled || _sfxPlayer?.Stream == null)
        {
            return;
        }

        _sfxPlayer.Play();
    }

    public void PlayCityClickSfx()
    {
        if (!_sfxEnabled || _citySfxPlayer?.Stream == null)
        {
            return;
        }

        _citySfxPlayer.Play();
    }

    public void PlayEventSfx(string resourcePath)
    {
        if (!_sfxEnabled || _eventSfxPlayer == null || string.IsNullOrWhiteSpace(resourcePath))
        {
            return;
        }

        var stream = ResourceLoader.Load<AudioStream>(resourcePath);
        if (stream == null)
        {
            GD.PushWarning($"Event SFX resource missing: {resourcePath}");
            return;
        }

        _eventSfxPlayer.Stream = stream;
        _eventSfxPlayer.Play();
    }

    public void PlayGameplaySfx(params string[] resourcePaths)
    {
        if (!_sfxEnabled || resourcePaths.Length == 0 || _gameplaySfxPlayers.Count == 0)
        {
            return;
        }

        var resourcePath = resourcePaths.Length == 1
            ? resourcePaths[0]
            : resourcePaths[(int)(GD.Randi() % (uint)resourcePaths.Length)];
        if (string.IsNullOrWhiteSpace(resourcePath))
        {
            return;
        }

        if (!_gameplaySfxCache.TryGetValue(resourcePath, out var stream))
        {
            stream = ResourceLoader.Load<AudioStream>(resourcePath);
            if (stream == null)
            {
                GD.PushWarning($"Gameplay SFX resource missing: {resourcePath}");
                return;
            }

            _gameplaySfxCache[resourcePath] = stream;
        }

        var player = GetAvailableGameplaySfxPlayer();
        player.Stream = stream;
        player.Play();
    }

    public void PlayMainMenuBgm()
    {
        SetBgmPlaylist(MainMenuBgmPaths);
    }

    public void PlayBattleBgm()
    {
        SetBgmPlaylist(BattleBgmPaths);
    }

    public void PlayGameplayBgm()
    {
        SetBgmPlaylist(WorldMapBgmPaths);
    }

    public void PlayBattleOutcomeBgm(bool playerWon)
    {
        SetBgmPlaylist(playerWon ? VictoryBgmPaths : DefeatBgmPaths);
    }

    public void StopBattleOutcomeBgm()
    {
        if ((ReferenceEquals(_bgmPaths, VictoryBgmPaths) || ReferenceEquals(_bgmPaths, DefeatBgmPaths)) &&
            _bgmPlayer != null)
        {
            _bgmPlayer.Stop();
        }
    }

    private void SetBgmPlaylist(string[] bgmPaths)
    {
        if (ReferenceEquals(_bgmPaths, bgmPaths) && _bgmPlayer?.Playing == true)
        {
            ApplyBgmState();
            return;
        }

        _bgmPaths = bgmPaths;
        _currentBgmIndex = 0;
        PlayCurrentBgm();
        ApplyBgmState();
    }

    private void OnBgmFinished()
    {
        _currentBgmIndex = (_currentBgmIndex + 1) % _bgmPaths.Length;
        PlayCurrentBgm();
        ApplyBgmState();
    }

    private void PlayCurrentBgm()
    {
        if (_bgmPlayer == null)
        {
            return;
        }

        var stream = ResourceLoader.Load<AudioStream>(_bgmPaths[_currentBgmIndex]);
        if (stream == null)
        {
            GD.PushWarning($"BGM resource missing: {_bgmPaths[_currentBgmIndex]}");
            return;
        }

        _bgmPlayer.Stream = stream;
        ApplyBgmState();
        _bgmPlayer.Play();
    }

    internal void SetStoryAudio(StoryAudioSettings settings)
    {
        if (_storyAudio.Voice != settings.Voice || settings.VoiceVolume <= 0) _voice?.Stop();
        _storyAudio = settings;
        if (_voice != null) _voice.VolumeDb = GainDb(Mathf.Clamp(settings.VoiceVolume, 0, 1));
        ApplyBgmState();
        ApplyAmbience();
    }

    internal bool BeginStoryMusic(Node owner, string track)
    {
        if (_storyPlayer == null) return true;
        var stream = StoryMusic.Load(track);
        bool missing = stream == null && track != "silent" && track != "";
        if (missing && ReferenceEquals(owner, _storyOwner)) return false;
        if (!ReferenceEquals(owner, _storyOwner)) ClearAmbience();
        _storyOwner = owner;
        _inheritMusic = track == "" || missing;
        _storyPlayer.Stop();
        _storyPlayer.Stream = stream;
        ApplyBgmState();
        return !missing;
    }

    internal void EndStoryAudio(Node owner)
    {
        if (!ReferenceEquals(_storyOwner, owner) || _storyPlayer == null) return;
        _storyOwner = null;
        ClearAmbience();
        _storyPlayer.Stop();
        _storyPlayer.Stream = null;
        ApplyBgmState();
    }

    private void ApplyBgmState()
    {
        if (_bgmPlayer == null)
        {
            return;
        }

        float master = _bgmEnabled ? _bgmVolume : 0;
        float music = _storyAudio.MusicEnabled ? master * Mathf.Clamp(_storyAudio.MusicVolume, 0, 1) : 0;
        float normal = _storyOwner == null ? master : _inheritMusic ? music : 0;
        _bgmPlayer.VolumeDb = GainDb(normal);
        _bgmPlayer.StreamPaused = normal <= 0;
        if (_storyPlayer != null)
        {
            _storyPlayer.VolumeDb = GainDb(music);
            if (music > 0 && _storyPlayer.Stream != null && !_storyPlayer.Playing)
                _storyPlayer.Play();
            _storyPlayer.StreamPaused = music <= 0;
        }
    }

    private static float GainDb(float gain) => gain > 0 ? Mathf.LinearToDb(gain) : -80;

    private void ClearAmbience()
    {
        _voice?.Stop();
        _lineEffect?.Stop();
        _backdrop = null;
        _wind?.Stop();
        _cue?.Stop();
    }

    internal void SetStoryBackdrop(Node owner, StoryDialogue.Background backdrop)
    {
        if (!ReferenceEquals(owner, _storyOwner) || _backdrop == backdrop || _cue == null) return;
        _backdrop = backdrop;
        _cue.Stop();
        ApplyAmbience();
        if (AmbienceGain <= 0) return;
        string? sound = backdrop switch
        {
            StoryDialogue.Background.Gate => "gate_open_1",
            StoryDialogue.Background.Battlefield => "cavalry_movement_1",
            StoryDialogue.Background.CommandTent or StoryDialogue.Background.Street => "infantry_movement_1",
            _ => null
        };
        if (sound == null) return;
        _cue.Stream = GD.Load<AudioStream>($"res://assets/sfx/battle/{sound}.ogg");
        if (_cue.Stream != null) _cue.Play();
    }

    private float AmbienceGain => _sfxEnabled && _storyAudio.AmbienceEnabled
        ? _sfxVolume * Mathf.Clamp(_storyAudio.AmbienceVolume, 0, 1) : 0;

    private void ApplyAmbience()
    {
        if (_lineEffect != null)
        {
            _lineEffect.VolumeDb = GainDb(AmbienceGain);
            if (AmbienceGain <= 0) _lineEffect.Stop();
        }
        if (_wind == null || _cue == null || _backdrop == null) return;
        if (AmbienceGain <= 0)
        {
            _wind.Stop();
            _cue.Stop();
            return;
        }
        bool indoors = _backdrop is StoryDialogue.Background.Palace or StoryDialogue.Background.Council
            or StoryDialogue.Background.Bedchamber or StoryDialogue.Background.Prison
            or StoryDialogue.Background.Granary or StoryDialogue.Background.ThroneHall;
        _cue.VolumeDb = GainDb(AmbienceGain);
        _wind.VolumeDb = GainDb(AmbienceGain * (indoors ? 0.15f : 0.55f));
        _wind.Stream ??= GD.Load<AudioStream>("res://assets/sfx/events/wind.ogg");
        if (_wind.Stream != null && !_wind.Playing) _wind.Play();
    }

    private void LoadClickSfx()
    {
        if (_sfxPlayer == null)
        {
            return;
        }

        var stream = ResourceLoader.Load<AudioStream>(ClickSfxPath);
        if (stream == null)
        {
            GD.PushWarning($"SFX resource missing: {ClickSfxPath}");
            return;
        }

        _sfxPlayer.Stream = stream;
    }

    private void LoadCityClickSfx()
    {
        if (_citySfxPlayer == null)
        {
            return;
        }

        var stream = ResourceLoader.Load<AudioStream>(ClickCitySfxPath);
        if (stream == null)
        {
            GD.PushWarning($"SFX resource missing: {ClickCitySfxPath}");
            return;
        }

        _citySfxPlayer.Stream = stream;
    }

    private void ApplySfxState()
    {
        ApplyAmbience();
        ApplySfxPlayerState(_sfxPlayer);
        ApplySfxPlayerState(_citySfxPlayer);
        ApplySfxPlayerState(_eventSfxPlayer);
        foreach (var gameplaySfxPlayer in _gameplaySfxPlayers)
        {
            ApplySfxPlayerState(gameplaySfxPlayer);
        }
    }

    private AudioStreamPlayer GetAvailableGameplaySfxPlayer()
    {
        foreach (var player in _gameplaySfxPlayers)
        {
            if (!player.Playing)
            {
                return player;
            }
        }

        var fallback = _gameplaySfxPlayers[_nextGameplaySfxPlayerIndex];
        _nextGameplaySfxPlayerIndex = (_nextGameplaySfxPlayerIndex + 1) % _gameplaySfxPlayers.Count;
        return fallback;
    }

    private void ApplySfxPlayerState(AudioStreamPlayer? player)
    {
        if (player == null)
        {
            return;
        }

        player.StreamPaused = !_sfxEnabled;
        player.VolumeDb = _sfxEnabled ? Mathf.LinearToDb(Mathf.Max(_sfxVolume, 0.0001f)) : -80.0f;
    }
}
