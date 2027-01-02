using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

internal sealed class OptionDialogController : FloatingOverlayController
{
    private readonly SystemUiContext _context;
    private readonly System.Action _showSaveLoadDialog;
    private Button? _saveLoadButton;
    private Button? _languageButton;
    private Button? _godModeButton;
    private Button? _aiDecisionDebugButton;
    private Button? _monthlyEconomyReportButton;
    private Button? _mapPresentationSpeedButton;
    private Button? _bgmToggleButton;
    private Button? _sfxToggleButton;
    private StoryAudioOptions? _storyAudio;
    private MapWeatherOption? _mapWeather;
    private OptionTabs? _tabs;
    private HSlider? _bgmVolumeSlider;
    private Label? _bgmVolumeValueLabel;
    private HSlider? _sfxVolumeSlider;
    private Label? _sfxVolumeValueLabel;
    private Button? _saveSettingsButton;
    private Button? _restoreLayoutButton;
    private Button? _returnMainMenuButton;
    private bool _signalsConnected;
    protected override Vector2 MinimumOverlaySize => new(540.0f, 430.0f);

    public OptionDialogController(SystemUiContext context, System.Action showSaveLoadDialog)
        : base(context, "res://scenes/ui/system/OptionDialog.tscn")
    {
        _context = context;
        _showSaveLoadDialog = showSaveLoadDialog;
    }

    public void Initialize()
    {
        InitializeOverlay();
    }

    public void Hide() => HideOverlay();

    public void Show()
    {
        RefreshText();
        ShowOverlay();
    }

    public void RefreshText()
    {
        if (!EnsureOverlayReady())
        {
            return;
        }

        SetOverlayTitleText(_context.GetOptionDialogTitle());
        if (_context.Localization is { } t)
        {
            var settings = OptionSettingsStore.LoadOrDefault();
            _mapWeather?.Refresh(t, settings);
            _tabs?.Refresh(t, settings);
            _storyAudio?.Refresh(t, settings.StoryAudio, _context.BgmEnabled, _context.SfxEnabled);
        }

        if (_saveLoadButton != null)
        {
            _saveLoadButton.Text = _context.GetOptionSaveLoadButtonText();
        }

        if (_languageButton != null)
        {
            _languageButton.Text = _context.GetOptionLanguageButtonText();
        }

        if (_godModeButton != null)
        {
            _godModeButton.Text = _context.GetOptionGodModeButtonText();
        }
        if (_aiDecisionDebugButton != null)
        {
            _aiDecisionDebugButton.Text = _context.GetOptionAiDecisionDebugButtonText();
        }
        if (_monthlyEconomyReportButton != null)
        {
            _monthlyEconomyReportButton.Text = _context.GetOptionMonthlyEconomyReportButtonText();
        }
        if (_mapPresentationSpeedButton != null)
        {
            _mapPresentationSpeedButton.Text = _context.GetOptionMapPresentationSpeedButtonText();
        }

        if (_bgmToggleButton != null)
        {
            _bgmToggleButton.Text = _context.GetAudioToggleButtonText(true, _context.BgmEnabled);
        }

        if (_sfxToggleButton != null)
        {
            _sfxToggleButton.Text = _context.GetAudioToggleButtonText(false, _context.SfxEnabled);
        }

        if (_bgmVolumeSlider != null)
        {
            _bgmVolumeSlider.SetValueNoSignal(System.Math.Round(_context.BgmVolume * 100.0f));
            _bgmVolumeSlider.Editable = _context.BgmEnabled;
            _bgmVolumeSlider.TooltipText = _context.GetBgmVolumeLabelText();
        }

        if (_bgmVolumeValueLabel != null)
        {
            _bgmVolumeValueLabel.Text = $"{System.Math.Round(_context.BgmVolume * 100.0f)}%";
        }

        if (_sfxVolumeSlider != null)
        {
            _sfxVolumeSlider.SetValueNoSignal(System.Math.Round(_context.SfxVolume * 100.0f));
            _sfxVolumeSlider.Editable = _context.SfxEnabled;
            _sfxVolumeSlider.TooltipText = _context.GetSfxVolumeLabelText();
        }

        if (_sfxVolumeValueLabel != null)
        {
            _sfxVolumeValueLabel.Text = $"{System.Math.Round(_context.SfxVolume * 100.0f)}%";
        }

        if (_saveSettingsButton != null)
        {
            _saveSettingsButton.Text = _context.GetSaveSettingsButtonText();
        }

        if (_restoreLayoutButton != null)
        {
            _restoreLayoutButton.Text = _context.GetRestoreLayoutButtonText();
        }
        if (_returnMainMenuButton != null && _context.Localization is { } text)
            _returnMainMenuButton.Text = text.T("ui.return_main_menu");
    }

    protected override void OnOverlayContentReady(VBoxContainer root)
    {
        _saveLoadButton = root.GetNodeOrNull<Button>("SaveLoadButton");
        _languageButton = root.GetNodeOrNull<Button>("LanguageButton");
        _godModeButton = root.GetNodeOrNull<Button>("GodModeButton");
        _aiDecisionDebugButton = root.GetNodeOrNull<Button>("AiDecisionDebugButton");
        _monthlyEconomyReportButton = root.GetNodeOrNull<Button>("MonthlyEconomyReportButton");
        _mapPresentationSpeedButton = root.GetNodeOrNull<Button>("MapPresentationSpeedButton");
        _bgmToggleButton = root.GetNodeOrNull<Button>("BgmAudioRow/BgmToggleButton");
        _sfxToggleButton = root.GetNodeOrNull<Button>("SfxAudioRow/SfxToggleButton");
        _bgmVolumeSlider = root.GetNodeOrNull<HSlider>("BgmAudioRow/BgmVolumeSlider");
        _bgmVolumeValueLabel = root.GetNodeOrNull<Label>("BgmAudioRow/BgmVolumeValueLabel");
        _sfxVolumeSlider = root.GetNodeOrNull<HSlider>("SfxAudioRow/SfxVolumeSlider");
        _sfxVolumeValueLabel = root.GetNodeOrNull<Label>("SfxAudioRow/SfxVolumeValueLabel");
        _saveSettingsButton = root.GetNodeOrNull<Button>("SaveSettingsButton");
        _restoreLayoutButton = root.GetNodeOrNull<Button>("RestoreLayoutButton");
        _returnMainMenuButton = root.GetNode<Button>("ReturnMainMenuButton");
        _storyAudio = new(root.GetNode("SfxAudioRow"), _context.ApplyButtonTheme, RefreshText);
        _mapWeather = new(root.GetNode("MapDisplayRow"), _context.ApplyButtonTheme, RefreshText, _context.SetMapDisplay);
        _tabs = new(root, _context.ApplyButtonTheme, RefreshText, false);

        ApplyButtonThemes();
        ConnectSignals();
    }

    private void ApplyButtonThemes()
    {
        foreach (var button in new[]
                 {
                     _saveLoadButton,
                     _languageButton,
                     _godModeButton,
                     _aiDecisionDebugButton,
                     _monthlyEconomyReportButton,
                     _mapPresentationSpeedButton,
                     _bgmToggleButton,
                     _sfxToggleButton,
                     _saveSettingsButton,
                     _restoreLayoutButton,
                     _returnMainMenuButton
                 })
        {
            if (button != null)
            {
                _context.ApplyButtonTheme(button);
            }
        }
    }

    private void ConnectSignals()
    {
        if (_signalsConnected)
        {
            return;
        }

        if (_saveLoadButton != null)
        {
            _saveLoadButton.Pressed += OnSaveLoadPressed;
        }
        if (_languageButton != null)
        {
            _languageButton.Pressed += OnLanguagePressed;
        }
        if (_godModeButton != null)
        {
            _godModeButton.Pressed += OnGodModePressed;
        }
        if (_aiDecisionDebugButton != null)
        {
            _aiDecisionDebugButton.Pressed += OnAiDecisionDebugPressed;
        }
        if (_monthlyEconomyReportButton != null)
        {
            _monthlyEconomyReportButton.Pressed += OnMonthlyEconomyReportPressed;
        }
        if (_mapPresentationSpeedButton != null)
        {
            _mapPresentationSpeedButton.Pressed += OnMapPresentationSpeedPressed;
        }
        if (_bgmToggleButton != null)
        {
            _bgmToggleButton.Pressed += OnBgmTogglePressed;
        }
        if (_sfxToggleButton != null)
        {
            _sfxToggleButton.Pressed += OnSfxTogglePressed;
        }
        if (_bgmVolumeSlider != null)
        {
            _bgmVolumeSlider.ValueChanged += OnBgmVolumeChanged;
        }
        if (_sfxVolumeSlider != null)
        {
            _sfxVolumeSlider.ValueChanged += OnSfxVolumeChanged;
        }
        if (_saveSettingsButton != null)
        {
            _saveSettingsButton.Pressed += OnSaveSettingsPressed;
        }
        if (_restoreLayoutButton != null)
        {
            _restoreLayoutButton.Pressed += OnRestoreLayoutPressed;
        }
        if (_returnMainMenuButton != null)
            _returnMainMenuButton.Pressed += OnReturnMainMenuPressed;
        _signalsConnected = true;
    }

    private void OnReturnMainMenuPressed()
    {
        if (OverlayRoot == null || _context.Localization == null) return;
        MenuConfirmation.Open(OverlayRoot, _context.Localization, "ui.return_main_menu", _context.ApplyButtonTheme, () =>
        {
            Hide();
            _context.ReturnToMainMenu();
        });
    }

    private void OnSaveLoadPressed() => _showSaveLoadDialog();

    private void OnLanguagePressed()
    {
        _context.ToggleLanguage();
        RefreshText();
    }

    private void OnGodModePressed()
    {
        _context.ToggleGodMode();
        RefreshText();
    }

    private void OnAiDecisionDebugPressed()
    {
        _context.ToggleAiDecisionDebug();
        RefreshText();
    }

    private void OnMonthlyEconomyReportPressed()
    {
        _context.ToggleMonthlyEconomyReport();
        _context.SaveOptionSettings();
        RefreshText();
    }

    private void OnMapPresentationSpeedPressed()
    {
        _context.CycleMapPresentationSpeed();
        _context.SaveOptionSettings();
        RefreshText();
    }

    private void OnBgmTogglePressed()
    {
        _context.BgmEnabled = !_context.BgmEnabled;
        ApplyAudio();
    }

    private void OnSfxTogglePressed()
    {
        _context.SfxEnabled = !_context.SfxEnabled;
        ApplyAudio();
    }

    private void OnBgmVolumeChanged(double value)
    {
        _context.BgmVolume = (float)(value / 100.0);
        ApplyAudio();
    }

    private void OnSfxVolumeChanged(double value)
    {
        _context.SfxVolume = (float)(value / 100.0);
        ApplyAudio();
    }

    private void ApplyAudio()
    {
        _context.ApplyAudioSettings();
        _context.SaveOptionSettings();
        RefreshText();
    }

    private void OnSaveSettingsPressed()
    {
        _context.SaveOptionSettings();
        _context.AddLog(_context.GetOptionSettingsSavedMessage(), isPlayerRelated: true);
    }

    private void OnRestoreLayoutPressed()
    {
        _context.RestoreDefaultLayout();
        _context.SaveOptionSettings();
        RefreshText();
        _context.AddLog(_context.GetRestoreLayoutSavedMessage(), isPlayerRelated: true);
    }
}
