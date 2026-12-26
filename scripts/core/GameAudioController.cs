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
            if (_storyOwner != null && _storyPlayer.Stream != null)
            {
                _storyPlayer.Play();
                ApplyBgmState();
            }
        };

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
        _bgmPlayer.Play();
    }

    internal bool BeginStoryMusic(Node owner, string track)
    {
        if (_storyPlayer == null || track == "") return true;
        var stream = StoryMusic.Load(track);
        if (stream == null && track != "silent") return false;
        _storyOwner = owner;
        _storyPlayer.Stop();
        _storyPlayer.Stream = stream;
        if (stream != null) _storyPlayer.Play();
        ApplyBgmState();
        return true;
    }

    internal void EndStoryMusic(Node owner)
    {
        if (!ReferenceEquals(_storyOwner, owner) || _storyPlayer == null) return;
        _storyOwner = null;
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

        _bgmPlayer.StreamPaused = !_bgmEnabled || _storyOwner != null;
        _bgmPlayer.VolumeDb = _bgmEnabled ? Mathf.LinearToDb(Mathf.Max(_bgmVolume, 0.0001f)) : -80.0f;
        if (_storyPlayer != null)
        {
            _storyPlayer.StreamPaused = !_bgmEnabled;
            _storyPlayer.VolumeDb = _bgmPlayer.VolumeDb;
        }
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
