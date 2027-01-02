using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Battle;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController : CanvasLayer
{
    private readonly OptionButton _atlasCity = new() { Name="AtlasCity", SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
    private readonly OptionButton _fieldMap = new() { Name="FieldMap", SizeFlagsHorizontal=Control.SizeFlags.ExpandFill, FitToLongestItem=false };
    private readonly PanelContainer _fieldHistory = new() { Name="FieldHistory", Visible=false };
    private readonly Label _historyTitle = new() { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
    private readonly Label _historySource = new();
    private readonly Label _historyBody = new() { Name="FieldHistoryBody", AutowrapMode=TextServer.AutowrapMode.WordSmart };
    private readonly Label _historyDesign = new() { AutowrapMode=TextServer.AutowrapMode.WordSmart };
    private readonly OptionButton _fieldDirection = new() { Name="FieldDirection", SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
    private readonly OptionButton _siegeCity = new() { Name="SiegeCity", SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
    private readonly OptionButton _siegeSize = new() { Name="SiegeSize", SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
    private readonly OptionButton _siegeDirection = new() { Name="SiegeDirection", SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
    private int _regionalTier = 2;

    private void UpdateSiegeSize()
    {
        bool capital = _siegeCity.GetSelectedId() == 9;
        if (!_siegeSize.Disabled && _siegeSize.Selected >= 0) _regionalTier = _siegeSize.Selected;
        _siegeSize.Select(capital ? 4 : _regionalTier);
        _siegeSize.Disabled = capital;
        _siegeSize.TooltipText = capital ? _siegeCity.GetItemTooltip(_siegeCity.Selected) : "";
    }
    private readonly Button _siegeStart = new() { Name="SiegeStart", SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
    private readonly Button _atlasStart = new() { Name="AtlasStart", SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };

    public sealed record ScenarioEntry(string Path);

    private sealed class PortraitMappingEntry
    {
        [JsonPropertyName("charId")]
        public int CharId { get; set; }

        [JsonPropertyName("x")]
        public float X { get; set; }

        [JsonPropertyName("y")]
        public float Y { get; set; }

        [JsonPropertyName("width")]
        public float Width { get; set; }

        [JsonPropertyName("height")]
        public float Height { get; set; }
    }

    private enum MenuScreen
    {
        Main,
        Story,
        Lord,
        Load
    }

    private LocalizationService? _localization;
    private StoryAudioOptions? _storyAudio;
    private MapWeatherOption? _mapWeather;
    private OptionTabs? _optionTabs;
    private WorldRepository? _worldRepository;
    private IReadOnlyList<ScenarioEntry> _scenarioEntries = Array.Empty<ScenarioEntry>();
    private readonly Dictionary<string, WorldState> _scenarioPreviewCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, Texture2D> _portraitTextures = new();
    private bool _languageSignalConnected;
    private string _selectedScenarioPath = string.Empty;
    private int _selectedLordFactionId = -1;
    private int _selectedLoadSlotIndex;

    private Control? _root;
    private Label? _titleLabel;
    private Label? _statusLabel;
    private VBoxContainer? _mainMenuPanel;
    private VBoxContainer? _storyPanel;
    private VBoxContainer? _lordPanel;
    private VBoxContainer? _loadPanel;
    private Button? _startGameButton;
    private Button? _loadGameButton;
    private Button? _battlePrototypeButton;
    private Button? _optionButton;
    private ColorRect? _battlePrototypeDialogBackdrop;
    private CenterContainer? _battlePrototypeDialogCenter;
    private Label? _battlePrototypeDialogTitleLabel;
    private Label _battleGuide = null!;
    private Label _fieldTitle = null!;
    private Label _siegeTitle = null!;
    private Button? _battlePrototypeDialogCloseButton;
    private Button? _storyConfirmButton;
    private Button? _storyBackButton;
    private ItemList? _storyList;
    private CheckBox _historicalMode = null!, _nonHistoricalMode = null!;
    private Label _modeLabel = null!, _modeHint = null!;
    private CampaignMode SelectedMode => _historicalMode.ButtonPressed ? CampaignMode.Historical : CampaignMode.NonHistorical;
    internal StoryPreferences StoryOptions { get; private set; } = StoryPreferences.Full;
    private readonly Button _storySettings = new() { Name = "NewStorySettings" };
    private RichTextLabel? _storySummaryLabel;
    private Label? _storySectionLabel;
    private Label? _lordSectionLabel;
    private Label? _loadSectionLabel;
    private Label? _selectedStoryLabel;
    private ItemList? _lordList;
    private TextureRect? _lordPortraitRect;
    private Label? _lordPortraitPlaceholderLabel;
    private RichTextLabel? _lordSummaryLabel;
    private RichTextLabel _territory = null!;
    private LordPreviewMap _previewMap = null!;
    private Button? _lordConfirmButton;
    private Button? _lordBackButton;
    private ItemList? _loadSlotList;
    private GridContainer? _loadSummaryGrid;
    private readonly List<Label> _loadSummaryCells = new();
    private Button? _loadConfirmButton;
    private Button? _loadBackButton;
    private ColorRect? _optionDialogBackdrop;
    private CenterContainer? _optionDialogCenter;
    private Label? _optionDialogTitleLabel;
    private Button? _optionLanguageButton;
    private Button? _bgmToggleButton;
    private HSlider? _bgmVolumeSlider;
    private Label? _bgmVolumeValueLabel;
    private Button? _sfxToggleButton;
    private HSlider? _sfxVolumeSlider;
    private Label? _sfxVolumeValueLabel;
    private Button? _optionDialogCloseButton;

    public event Action<string, int, CampaignMode>? StartGameConfirmed;
    public event Action<int>? LoadGameConfirmed;
    public event Action<string>? BattleRequested;

    public override void _Ready()
    {
        _root = GetNodeOrNull<Control>("Root");
        _titleLabel = GetNodeOrNull<Label>("Root/CenterContainer/MenuPanel/MenuRoot/TitleLabel");
        _statusLabel = GetNodeOrNull<Label>("Root/CenterContainer/MenuPanel/MenuRoot/StatusLabel");
        _mainMenuPanel = GetNodeOrNull<VBoxContainer>("Root/CenterContainer/MenuPanel/MenuRoot/MainMenuPanel");
        _storyPanel = GetNodeOrNull<VBoxContainer>("Root/CenterContainer/MenuPanel/MenuRoot/StoryPanel");
        _lordPanel = GetNodeOrNull<VBoxContainer>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel");
        _loadPanel = GetNodeOrNull<VBoxContainer>("Root/CenterContainer/MenuPanel/MenuRoot/LoadPanel");
        _startGameButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/MainMenuPanel/StartGameButton");
        _loadGameButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/MainMenuPanel/LoadGameButton");
        _battlePrototypeButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/MainMenuPanel/BattlePrototypeButton");
        _optionButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/MainMenuPanel/OptionButton");
        _galleryButton = GetNode<Button>("Root/CenterContainer/MenuPanel/MenuRoot/MainMenuPanel/GalleryButton");
        _galleryButton.Pressed += OpenGallery;
        ApplyButtonTheme(_galleryButton);
        var fame = _mainMenuPanel!.GetNode<Button>("HallOfFameButton");
        ApplyButtonTheme(fame);
        fame.Pressed += OpenHallOfFame;
        var archive = _mainMenuPanel!.GetNode<Button>("StoryGalleryButton");
        ApplyButtonTheme(archive);
        archive.Pressed += () =>
        {
            var menu = GetNode<Control>("Root/CenterContainer");
            menu.Hide();
            StoryGallery.Open(_root!, _localization!, StoryArchive.Load(), BuildOfficerPortraitTexture, true, menu.Show);
        };
        var editor = _mainMenuPanel!.GetNode<Button>("StoryEditorButton");
        editor.Pressed += OpenStoryEditor;
        ApplyButtonTheme(editor);
        var exit = _mainMenuPanel.GetNode<Button>("ExitGameButton");
        ApplyButtonTheme(exit);
        exit.Pressed += () => MenuConfirmation.Open(_root!, _localization!, "ui.exit_game", ApplyButtonTheme, () => GetTree().Quit());
        _battlePrototypeDialogBackdrop = GetNodeOrNull<ColorRect>("Root/BattlePrototypeDialogBackdrop");
        _battlePrototypeDialogCenter = GetNodeOrNull<CenterContainer>("Root/BattlePrototypeDialogCenter");
        var battleMenu = GetNode<VBoxContainer>("Root/BattlePrototypeDialogCenter/BattlePrototypeDialogPanel/BattlePrototypeDialogRoot");
        _battleGuide = battleMenu.GetNode<Label>("Guide");
        _fieldTitle = battleMenu.GetNode<Label>("FieldsTitle");
        _siegeTitle = battleMenu.GetNode<Label>("SiegesTitle");
        _battlePrototypeDialogTitleLabel = battleMenu.GetNode<Label>("BattlePrototypeDialogTitleLabel");
        _battlePrototypeDialogCloseButton = battleMenu.GetNode<Button>("BattlePrototypeDialogCloseButton");
        var atlas = new HBoxContainer();
        battleMenu.AddChild(atlas);
        battleMenu.MoveChild(atlas, _siegeTitle.GetIndex());
        atlas.AddChild(_atlasCity);
        atlas.AddChild(_fieldMap);
        atlas.AddChild(_fieldDirection);
        atlas.AddChild(_atlasStart);
        BuildFieldHistory(battleMenu);
        _fieldMap.ItemSelected += _ => UpdateFieldHistory();
        ApplyButtonTheme(_atlasStart);
        _atlasCity.ItemSelected += _ => UpdateFieldMaps();
        _atlasStart.Pressed += () =>
        {
            var map = SelectedMap;
            var suffix = map == FieldAtlas.DefaultMap ? "" : ":" + map;
            OnBattlePrototypeVariantSelected($"FIELD_CITY{_atlasCity.GetSelectedId()}{suffix}_{(_fieldDirection.Selected == 1 ? "NW" : "NE")}");
        };
        var siege = new HBoxContainer();
        battleMenu.AddChild(siege);
        battleMenu.MoveChild(siege, _battlePrototypeDialogCloseButton.GetIndex());
        siege.AddChild(_siegeCity);
        siege.AddChild(_siegeSize);
        siege.AddChild(_siegeDirection);
        siege.AddChild(_siegeStart);
        foreach (var picker in new[] { _atlasCity, _fieldMap, _fieldDirection, _siegeCity, _siegeSize, _siegeDirection })
        {
            picker.CustomMinimumSize = new Vector2(0, 46);
            picker.GetPopup().MaxSize = new Vector2I(0, 450);
        }
        _siegeCity.ItemSelected += _ => UpdateSiegeSize();
        ApplyButtonTheme(_siegeStart);
        _siegeStart.Pressed += () => OnBattlePrototypeVariantSelected($"SIEGE_{_siegeCity.GetSelectedId()}_{_siegeSize.Selected}_{(_siegeDirection.Selected == 1 ? "NW" : "NE")}");
        battleMenu.AddChild(_surfaceButton);
        battleMenu.MoveChild(_surfaceButton, _battlePrototypeDialogCloseButton.GetIndex());
        ApplyButtonTheme(_surfaceButton);
        _surfaceButton.Pressed += OpenSurfaces;
        _storySectionLabel = GetNodeOrNull<Label>("Root/CenterContainer/MenuPanel/MenuRoot/StoryPanel/StoryLabel");
        _storyList = GetNodeOrNull<ItemList>("Root/CenterContainer/MenuPanel/MenuRoot/StoryPanel/StoryList");
        var modes = GetNode<HBoxContainer>("Root/CenterContainer/MenuPanel/MenuRoot/StoryPanel/ModeRow");
        _modeLabel = modes.GetNode<Label>("ModeLabel");
        _modeHint = modes.GetNode<Label>("../ModeHint");
        _historicalMode = modes.GetNode<CheckBox>("HistoricalMode");
        _nonHistoricalMode = modes.GetNode<CheckBox>("NonHistoricalMode");
        _historicalMode.ButtonGroup = _nonHistoricalMode.ButtonGroup = new ButtonGroup();
        _nonHistoricalMode.ButtonPressed = true;
        _historicalMode.Pressed += RefreshMode;
        _nonHistoricalMode.Pressed += RefreshMode;
        modes.AddChild(_storySettings);
        _storySettings.Pressed += () => StoryPreferencesDialog.Open(_root!, _localization!, StoryOptions, value =>
        {
            StoryOptions = value;
            RefreshMode();
        });
        _storySummaryLabel = GetNodeOrNull<RichTextLabel>("Root/CenterContainer/MenuPanel/MenuRoot/StoryPanel/StorySummaryLabel");
        _storyBackButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/StoryPanel/StoryButtonRow/StoryBackButton");
        _storyConfirmButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/StoryPanel/StoryButtonRow/StoryConfirmButton");
        _lordSectionLabel = GetNodeOrNull<Label>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel/Header/LordLabel");
        _selectedStoryLabel = GetNodeOrNull<Label>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel/Header/SelectedStoryLabel");
        _lordList = GetNodeOrNull<ItemList>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel/Body/Details/LordList");
        _lordPortraitRect = GetNodeOrNull<TextureRect>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel/Body/Details/LordInfoRow/LordPortraitPanel/LordPortraitCenter/LordPortraitRect");
        _lordPortraitPlaceholderLabel = GetNodeOrNull<Label>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel/Body/Details/LordInfoRow/LordPortraitPanel/LordPortraitCenter/LordPortraitPlaceholder");
        _lordSummaryLabel = GetNodeOrNull<RichTextLabel>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel/Body/Details/LordInfoRow/LordSummaryLabel");
        var body = GetNode<HBoxContainer>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel/Body");
        _territory = body.GetNode<RichTextLabel>("Details/Territory");
        _previewMap = new LordPreviewMap { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddChild(_previewMap);
        _previewMap.FactionSelected += SelectFactionFromMap;
        _previewMap.VacantCitySelected += SelectVacantStart;
        _customButton = body.GetNode<Button>("../LordButtonRow/CustomRulerButton");
        _customButton.Pressed += OpenCustomRuler;
        ApplyButtonTheme(_customButton);
        _lordBackButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel/LordButtonRow/LordBackButton");
        _lordConfirmButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/LordPanel/LordButtonRow/LordConfirmButton");
        _loadSectionLabel = GetNodeOrNull<Label>("Root/CenterContainer/MenuPanel/MenuRoot/LoadPanel/LoadLabel");
        _loadSlotList = GetNodeOrNull<ItemList>("Root/CenterContainer/MenuPanel/MenuRoot/LoadPanel/LoadSlotList");
        _loadSummaryGrid = GetNodeOrNull<GridContainer>("Root/CenterContainer/MenuPanel/MenuRoot/LoadPanel/LoadSummaryGrid");
        EnsureLoadSummaryGrid();
        _loadBackButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/LoadPanel/LoadButtonRow/LoadBackButton");
        _loadConfirmButton = GetNodeOrNull<Button>("Root/CenterContainer/MenuPanel/MenuRoot/LoadPanel/LoadButtonRow/LoadConfirmButton");
        _optionDialogBackdrop = GetNodeOrNull<ColorRect>("Root/OptionDialogBackdrop");
        _optionDialogCenter = GetNodeOrNull<CenterContainer>("Root/OptionDialogCenter");
        _optionDialogTitleLabel = GetNodeOrNull<Label>("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/OptionDialogTitleLabel");
        _optionLanguageButton = GetNodeOrNull<Button>("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/OptionLanguageButton");
        _bgmToggleButton = GetNodeOrNull<Button>("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/BgmAudioRow/BgmToggleButton");
        _bgmVolumeSlider = GetNodeOrNull<HSlider>("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/BgmAudioRow/BgmVolumeSlider");
        _bgmVolumeValueLabel = GetNodeOrNull<Label>("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/BgmAudioRow/BgmVolumeValueLabel");
        _sfxToggleButton = GetNodeOrNull<Button>("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/SfxAudioRow/SfxToggleButton");
        _sfxVolumeSlider = GetNodeOrNull<HSlider>("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/SfxAudioRow/SfxVolumeSlider");
        _sfxVolumeValueLabel = GetNodeOrNull<Label>("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/SfxAudioRow/SfxVolumeValueLabel");
        _storyAudio = new(_sfxToggleButton!.GetParent(), ApplyButtonTheme, RefreshText);
        _mapWeather = new(GetNode("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/MapDisplayRow"), ApplyButtonTheme, RefreshText);
        _optionTabs = new(_optionLanguageButton!.GetParent<VBoxContainer>(), ApplyButtonTheme, RefreshText, true);
        _optionDialogCloseButton = GetNodeOrNull<Button>("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot/OptionDialogCloseButton");

        ConnectSignals();
        ApplyTheme();
        LoadPortraitData();
        Hide();
    }

    public void Initialize(LocalizationService localization, WorldRepository worldRepository, IReadOnlyList<ScenarioEntry> scenarioEntries)
    {
        if (_localization != null && _languageSignalConnected)
        {
            _localization.LanguageChanged -= OnLanguageChanged;
            _languageSignalConnected = false;
        }

        _localization = localization;
        _worldRepository = worldRepository;
        _scenarioEntries = scenarioEntries;
        _scenarioPreviewCache.Clear();

        _localization.LanguageChanged += OnLanguageChanged;
        _languageSignalConnected = true;
        RefreshText();
        PopulateStoryList();
    }

    public override void _ExitTree()
    {
        if (_localization != null && _languageSignalConnected)
        {
            _localization.LanguageChanged -= OnLanguageChanged;
            _languageSignalConnected = false;
        }
    }

    public void ShowMainMenu()
    {
        RefreshText();
        SetVisibleScreen(MenuScreen.Main);
        Visible = true;
    }

    public void HideMenu()
    {
        Visible = false;
    }

    private void ConnectSignals()
    {
        if (_startGameButton != null)
        {
            _startGameButton.Pressed += OnStartGamePressed;
        }

        if (_loadGameButton != null)
        {
            _loadGameButton.Pressed += OnLoadGamePressed;
        }

        if (_battlePrototypeButton != null)
        {
            _battlePrototypeButton.Pressed += OnBattlePrototypePressed;
        }

        if (_battlePrototypeDialogCloseButton != null)
        {
            _battlePrototypeDialogCloseButton.Pressed += HideBattlePrototypeDialog;
        }

        if (_optionButton != null)
        {
            _optionButton.Pressed += OnOptionPressed;
        }

        if (_storyList != null)
        {
            _storyList.ItemSelected += OnStorySelected;
        }

        if (_storyBackButton != null)
        {
            _storyBackButton.Pressed += () => SetVisibleScreen(MenuScreen.Main);
        }

        if (_storyConfirmButton != null)
        {
            _storyConfirmButton.Pressed += OnStoryConfirmPressed;
        }

        if (_lordList != null)
        {
            _lordList.ItemSelected += OnLordSelected;
        }

        if (_lordBackButton != null)
        {
            _lordBackButton.Pressed += () =>
            {
                if (_returnToWorkshop != null) LeaveRulerWorkshop();
                else if (_customForm != null) CloseCustomRuler();
                else SetVisibleScreen(MenuScreen.Story);
            };
        }

        if (_lordConfirmButton != null)
        {
            _lordConfirmButton.Pressed += OnLordConfirmPressed;
        }

        if (_loadSlotList != null)
        {
            _loadSlotList.ItemSelected += OnLoadSlotSelected;
        }

        if (_loadBackButton != null)
        {
            _loadBackButton.Pressed += () => SetVisibleScreen(MenuScreen.Main);
        }

        if (_loadConfirmButton != null)
        {
            _loadConfirmButton.Pressed += OnLoadConfirmPressed;
        }

        if (_optionLanguageButton != null)
        {
            _optionLanguageButton.Pressed += OnOptionLanguagePressed;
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

        if (_optionDialogCloseButton != null)
        {
            _optionDialogCloseButton.Pressed += HideOptionDialog;
        }
    }

    private void ApplyTheme()
    {
        var panel = GetNodeOrNull<PanelContainer>("Root/CenterContainer/MenuPanel");
        if (panel != null)
        {
            panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.08f, 0.08f, 0.1f, 0.94f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                BorderColor = new Color(0.58f, 0.46f, 0.28f, 0.96f),
                CornerRadiusTopLeft = 10,
                CornerRadiusTopRight = 10,
                CornerRadiusBottomLeft = 10,
                CornerRadiusBottomRight = 10,
                ContentMarginLeft = 18.0f,
                ContentMarginTop = 18.0f,
                ContentMarginRight = 18.0f,
                ContentMarginBottom = 18.0f
            });
        }

        var optionDialogPanel = GetNodeOrNull<PanelContainer>("Root/OptionDialogCenter/OptionDialogPanel");
        if (optionDialogPanel != null)
        {
            optionDialogPanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.08f, 0.08f, 0.1f, 0.96f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                BorderColor = new Color(0.58f, 0.46f, 0.28f, 0.98f),
                CornerRadiusTopLeft = 10,
                CornerRadiusTopRight = 10,
                CornerRadiusBottomLeft = 10,
                CornerRadiusBottomRight = 10,
                ContentMarginLeft = 18.0f,
                ContentMarginTop = 18.0f,
                ContentMarginRight = 18.0f,
                ContentMarginBottom = 18.0f
            });
        }

        var battlePrototypeDialogPanel = GetNodeOrNull<PanelContainer>("Root/BattlePrototypeDialogCenter/BattlePrototypeDialogPanel");
        if (battlePrototypeDialogPanel != null)
        {
            battlePrototypeDialogPanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.08f, 0.08f, 0.1f, 0.96f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                BorderColor = new Color(0.58f, 0.46f, 0.28f, 0.98f),
                CornerRadiusTopLeft = 10,
                CornerRadiusTopRight = 10,
                CornerRadiusBottomLeft = 10,
                CornerRadiusBottomRight = 10,
                ContentMarginLeft = 18.0f,
                ContentMarginTop = 18.0f,
                ContentMarginRight = 18.0f,
                ContentMarginBottom = 18.0f
            });
        }

        foreach (var button in new[] { _startGameButton, _loadGameButton, _battlePrototypeButton, _optionButton, _battlePrototypeDialogCloseButton, _storyConfirmButton, _storyBackButton, _lordConfirmButton, _lordBackButton, _loadConfirmButton, _loadBackButton, _optionLanguageButton, _bgmToggleButton, _sfxToggleButton, _optionDialogCloseButton })
        {
            ApplyButtonTheme(button);
        }

        foreach (var list in new[] { _storyList, _lordList, _loadSlotList })
        {
            ApplyItemListTheme(list);
        }
    }

    private static void ApplyButtonTheme(Button? button)
    {
        if (button == null)
        {
            return;
        }

        var normal = new StyleBoxFlat
        {
            BgColor = new Color(0.82f, 0.74f, 0.56f, 1.0f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            BorderColor = new Color(0.45f, 0.35f, 0.2f, 1.0f),
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6
        };
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = new Color(0.9f, 0.82f, 0.64f, 1.0f);
        var pressed = (StyleBoxFlat)normal.Duplicate();
        pressed.BgColor = new Color(0.72f, 0.62f, 0.43f, 1.0f);
        var disabled = (StyleBoxFlat)normal.Duplicate();
        disabled.BgColor = new Color(0.34f, 0.33f, 0.31f, 0.94f);
        disabled.BorderColor = new Color(0.42f, 0.39f, 0.34f, 1.0f);

        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("disabled", disabled);
        button.AddThemeColorOverride("font_color", new Color(0.16f, 0.12f, 0.08f, 1.0f));
        button.AddThemeColorOverride("font_hover_color", new Color(0.16f, 0.12f, 0.08f, 1.0f));
        button.AddThemeColorOverride("font_pressed_color", Colors.White);
        button.AddThemeColorOverride("font_disabled_color", new Color(0.7f, 0.68f, 0.64f, 1.0f));
    }

    private static void ApplyItemListTheme(ItemList? itemList)
    {
        if (itemList == null)
        {
            return;
        }

        var panel = new StyleBoxFlat
        {
            BgColor = new Color(0.1f, 0.1f, 0.12f, 0.92f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            BorderColor = new Color(0.48f, 0.39f, 0.24f, 0.92f)
        };
        var selected = new StyleBoxFlat
        {
            BgColor = new Color(0.46f, 0.38f, 0.24f, 0.94f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.62f, 0.5f, 0.3f, 1.0f)
        };

        itemList.AddThemeStyleboxOverride("panel", panel);
        itemList.AddThemeStyleboxOverride("focus", panel);
        itemList.AddThemeStyleboxOverride("selected", selected);
        itemList.AddThemeColorOverride("font_color", new Color(0.94f, 0.9f, 0.84f, 1.0f));
        itemList.AddThemeColorOverride("font_selected_color", Colors.White);
        itemList.AddThemeColorOverride("guide_color", new Color(0.44f, 0.37f, 0.25f, 0.5f));
    }

    private void RefreshText()
    {
        if (_localization == null)
        {
            return;
        }

        if (_titleLabel != null)
        {
            _titleLabel.Text = _localization.T("ui.main_menu");
        }

        if (_startGameButton != null)
        {
            _startGameButton.Text = _localization.T("ui.start_game");
        }

        if (_loadGameButton != null)
        {
            _loadGameButton.Text = _localization.T("ui.load_game");
        }

        _galleryButton.Text = _localization.T("ui.gallery");
        _mainMenuPanel!.GetNode<Button>("ExitGameButton").Text = _localization.T("ui.exit_game");
        _mainMenuPanel!.GetNode<Button>("StoryGalleryButton").Text = _localization.T("gallery.stories");
        _mainMenuPanel.GetNode<Button>("HallOfFameButton").Text = _localization.T("fame.title");
        _mainMenuPanel!.GetNode<Button>("StoryEditorButton").Text = _localization.IsTraditionalChinese ? "遊戲編輯器" : "Game Editor";
        if (_battlePrototypeButton != null)
            _battlePrototypeButton.Text = _localization.T("ui.prototype_battle");
        if (_battlePrototypeDialogTitleLabel != null)
            _battlePrototypeDialogTitleLabel.Text = _localization.T("ui.choose_battle_mode");
        _battleGuide.Text = _localization.T("ui.drill_guide");
        _fieldTitle.Text = _localization.T("ui.drill_fields");
        _siegeTitle.Text = _localization.T("ui.drill_sieges");

        _surfaceButton.Text = _localization.T("ui.surface.title");
        _atlasStart.Text = _localization.T("ui.field.atlas.start");
        var selected = _atlasCity.Selected;
        _atlasCity.Clear();
        for (int id = 1; id <= 48; id++)
        {
            var key = "ui.field." + FieldAtlas.Key(id);
            bool multiple = FieldAtlas.Options(id).Skip(1).Any();
            _atlasCity.AddItem($"{id:00}  " + _localization.T(multiple ? $"ui.siege.city{id}" : key + ".title"), id);
            if (!multiple) _atlasCity.SetItemTooltip(_atlasCity.ItemCount - 1, _localization.T(key + ".hint"));
        }
        _atlasCity.Select(selected < 0 ? _atlasCity.GetItemIndex(9) : selected);
        UpdateFieldMaps(SelectedMap);
        int siegeIndex = _siegeCity.Selected, sizeIndex = _siegeSize.Selected;
        _siegeCity.Clear();
        _siegeSize.Clear();
        for (int city = 1; city <= 48; city++)
        {
            _siegeCity.AddItem($"{city:00}  " + _localization.T($"ui.siege.city{city}"), city);
            _siegeCity.SetItemTooltip(_siegeCity.ItemCount-1, _localization.T($"ui.siege.hint{city}"));
        }
        for (int tier = 0; tier < 5; tier++) _siegeSize.AddItem(_localization.T($"ui.siege.tier{tier}"));
        _siegeCity.Select(siegeIndex < 0 ? _siegeCity.GetItemIndex(9) : siegeIndex);
        _siegeSize.Select(sizeIndex < 0 ? _regionalTier : sizeIndex);
        UpdateSiegeSize();
        foreach (var picker in new[] { _fieldDirection, _siegeDirection })
        {
            int direction = picker.Selected;
            picker.Clear();
            picker.AddItem(_localization.T("ui.siege.facing.ne"));
            picker.AddItem(_localization.T("ui.siege.facing.nw"));
            picker.Select(Math.Max(0, direction));
        }
        _siegeStart.Text = _localization.T("ui.siege.start");

        if (_battlePrototypeDialogCloseButton != null)
        {
            _battlePrototypeDialogCloseButton.Text = _localization.T("ui.back");
        }

        if (_optionButton != null)
        {
            _optionButton.Text = _localization.T("ui.option");
        }

        _modeLabel.Text = _localization.T("mode.label");
        _historicalMode.Text = _localization.T(CampaignMode.Historical.LabelKey());
        _nonHistoricalMode.Text = _localization.T(CampaignMode.NonHistorical.LabelKey());
        RefreshMode();
        if (_storySectionLabel != null)
        {
            _storySectionLabel.Text = _localization.T("ui.select_story");
        }

        if (_storyBackButton != null)
        {
            _storyBackButton.Text = _localization.T("ui.back");
        }

        if (_storyConfirmButton != null)
        {
            _storyConfirmButton.Text = _localization.T("ui.confirm_story");
        }

        if (_lordSectionLabel != null)
        {
            _lordSectionLabel.Text = _localization.T("ui.select_lord");
        }

        if (_lordBackButton != null)
        {
            _customButton.Text = _localization.T("custom.title");
            _lordBackButton.Text = _localization.T("ui.back");
        }

        if (_lordConfirmButton != null)
        {
            _lordConfirmButton.Text = _localization.T("ui.start_campaign");
        }

        if (_loadSectionLabel != null)
        {
            _loadSectionLabel.Text = _localization.T("ui.load_game");
        }

        if (_loadBackButton != null)
        {
            _loadBackButton.Text = _localization.T("ui.back");
        }

        if (_loadConfirmButton != null)
        {
            _loadConfirmButton.Text = _localization.T("ui.load");
        }

        if (_optionDialogTitleLabel != null)
        {
            _optionDialogTitleLabel.Text = _localization.T("ui.options");
        }

        if (_optionLanguageButton != null)
        {
            _optionLanguageButton.Text = _localization.T("ui.option_language_toggle");
        }

        var settings = OptionSettingsStore.LoadOrDefault();

        _storyAudio?.Refresh(_localization, settings.StoryAudio, settings.BgmEnabled, settings.SfxEnabled);
        _mapWeather?.Refresh(_localization, settings);
        _optionTabs?.Refresh(_localization, settings);
        if (_bgmToggleButton != null)
        {
            _bgmToggleButton.Text = BuildAudioToggleButtonText(_localization.T("ui.bgm_volume"), settings.BgmEnabled);
        }

        if (_bgmVolumeSlider != null)
        {
            _bgmVolumeSlider.SetValueNoSignal(Math.Round(settings.BgmVolume * 100.0f));
            _bgmVolumeSlider.Editable = settings.BgmEnabled;
            _bgmVolumeSlider.TooltipText = _localization.T("ui.bgm_volume");
        }

        if (_bgmVolumeValueLabel != null)
        {
            _bgmVolumeValueLabel.Text = $"{Math.Round(settings.BgmVolume * 100.0f)}%";
        }

        if (_sfxToggleButton != null)
        {
            _sfxToggleButton.Text = BuildAudioToggleButtonText(_localization.T("ui.sfx_volume"), settings.SfxEnabled);
        }

        if (_sfxVolumeSlider != null)
        {
            _sfxVolumeSlider.SetValueNoSignal(Math.Round(settings.SfxVolume * 100.0f));
            _sfxVolumeSlider.Editable = settings.SfxEnabled;
            _sfxVolumeSlider.TooltipText = _localization.T("ui.sfx_volume");
        }

        if (_sfxVolumeValueLabel != null)
        {
            _sfxVolumeValueLabel.Text = $"{Math.Round(settings.SfxVolume * 100.0f)}%";
        }

        if (_optionDialogCloseButton != null)
        {
            _optionDialogCloseButton.Text = _localization.T("ui.close");
        }

        if (_mainMenuPanel?.Visible == true)
        {
            SetStatusText(_localization.T("ui.main_menu_hint"));
        }

        RefreshStorySummary();
        RefreshLordSummary();
        RefreshLoadSummary();
    }

    private void OnLanguageChanged()
    {
        // A hidden menu must not activate its cached preview over the live campaign.
        if (!Visible) return;
        string selected = _selectedScenarioPath;
        RefreshText();
        PopulateStoryList();
        if (_storyList != null && !string.IsNullOrEmpty(selected))
            for (int i = 0; i < _storyList.ItemCount; i++)
                if (_storyList.GetItemMetadata(i).AsString() == selected)
                {
                    _storyList.Select(i);
                    OnStorySelected(i);
                    break;
                }
        if (_lordPanel?.Visible == true && !string.IsNullOrWhiteSpace(_selectedScenarioPath))
        {
            PopulateLordList(_selectedScenarioPath);
        }
        if (_loadPanel?.Visible == true)
        {
            PopulateLoadSlotList();
        }
    }

    private void RefreshMode()
    {
        _storySettings.Visible = SelectedMode == CampaignMode.Historical;
        _storySettings.Text = (_localization!.IsTraditionalChinese ? "劇情設定 · " : "Story · ") +
            StoryPreferencesDialog.Title(StoryOptions, _localization.IsTraditionalChinese);
        _modeHint.Text = _localization!.T(SelectedMode.LabelKey() + "_hint");
        RefreshStorySummary();
    }

    internal void OpenAfterDefeat(bool load)
    {
        if (load) OnLoadGamePressed();
        else OnStartGamePressed();
    }

    private void OnStartGamePressed()
    {
        PopulateStoryList();
        SetVisibleScreen(MenuScreen.Story);
    }

    private void OnLoadGamePressed()
    {
        PopulateLoadSlotList();
        SetVisibleScreen(MenuScreen.Load);
    }

    private void OnOptionPressed()
    {
        ShowOptionDialog();
    }

    private void OnBattlePrototypePressed()
    {
        ShowBattlePrototypeDialog();
    }

    private string SelectedMap => _fieldMap.Selected < 0 ? FieldAtlas.DefaultMap :
        _fieldMap.GetItemMetadata(_fieldMap.Selected).AsString();

    private void UpdateFieldMaps(string preferred = FieldAtlas.DefaultMap)
    {
        _fieldMap.Clear();
        int fallback = 0, selected = -1;
        foreach (var map in FieldAtlas.Options(_atlasCity.GetSelectedId()))
        {
            int index = _fieldMap.ItemCount;
            var key = map.TitleKey ?? (map.Id == FieldAtlas.DefaultMap ? "ui.field.map.default" : null);
            var title = key == null ? map.Id : _localization!.T(key);
            _fieldMap.AddItem(title);
            _fieldMap.SetItemMetadata(index, map.Id);
            var hint = map.TitleKey == null ? title : _localization!.T(map.TitleKey+".hint");
            _fieldMap.SetItemTooltip(index, string.IsNullOrEmpty(hint) || hint==map.TitleKey+".hint" ? title : hint);
            if (map.Id == FieldAtlas.DefaultMap) fallback = index;
            if (map.Id == preferred) selected = index;
        }
        _fieldMap.Select(selected < 0 ? fallback : selected);
        _fieldMap.Visible = _fieldMap.ItemCount > 1;
        UpdateFieldHistory();
    }

    private void BuildFieldHistory(VBoxContainer menu)
    {
        menu.AddChild(_fieldHistory);
        menu.MoveChild(_fieldHistory, _siegeTitle.GetIndex());
        _fieldHistory.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("252322"), BorderColor = new Color("c99a50"), BorderWidthLeft = 3,
            ContentMarginLeft = 15, ContentMarginRight = 14, ContentMarginTop = 9, ContentMarginBottom = 9
        });
        var text = new VBoxContainer();
        var heading = new HBoxContainer();
        _fieldHistory.AddChild(text);
        text.AddChild(heading);
        heading.AddChild(_historyTitle);
        heading.AddChild(_historySource);
        text.AddChild(_historyBody);
        text.AddChild(_historyDesign);
        _historySource.VerticalAlignment = VerticalAlignment.Center;
        foreach (var (label, size, color) in new[] {
            (_historyTitle,19,"f3cc83"), (_historySource,15,"d4bc93"),
            (_historyBody,18,"f1e9d7"), (_historyDesign,16,"cfc4af") })
        {
            label.AddThemeFontSizeOverride("font_size",size);
            label.AddThemeColorOverride("font_color",new Color(color));
        }
    }

    private void UpdateFieldHistory()
    {
        var key = FieldAtlas.Options(_atlasCity.GetSelectedId()).FirstOrDefault(m => m.Id == SelectedMap)?.HistoryKey;
        _fieldHistory.Visible = !string.IsNullOrEmpty(key);
        if (!_fieldHistory.Visible) return;
        _historyTitle.Text = _localization!.T(key+".title");
        _historySource.Text = _localization.T(key+".source");
        _historyBody.Text = _localization.T(key+".body");
        _historyDesign.Text = _localization.T(key+".design");
    }

    private static (int Field, string Map, int FieldDirection, int Siege, int Tier, int Direction)? _lastDrill;

    internal void ReopenDrills()
    {
        if (_lastDrill is {} last)
        {
            _atlasCity.Select(_atlasCity.GetItemIndex(last.Field));
            UpdateFieldMaps(last.Map);
            _fieldDirection.Select(last.FieldDirection);
            _siegeCity.Select(_siegeCity.GetItemIndex(last.Siege));
            _regionalTier = last.Tier;
            _siegeSize.Select(last.Tier);
            UpdateSiegeSize();
            _siegeDirection.Select(last.Direction);
        }
        ShowBattlePrototypeDialog();
    }

    private void OnBattlePrototypeVariantSelected(string variant)
    {
        _lastDrill = (_atlasCity.GetSelectedId(), SelectedMap, _fieldDirection.Selected, _siegeCity.GetSelectedId(),
            _siegeSize.Disabled ? _regionalTier : _siegeSize.Selected, _siegeDirection.Selected);
        HideBattlePrototypeDialog();
        BattleRequested?.Invoke(variant);
    }

    private void OnOptionLanguagePressed()
    {
        if (_localization == null)
        {
            return;
        }

        _localization.ToggleLanguage();
        SaveCurrentLanguageSetting();
    }

    private void OnBgmTogglePressed()
    {
        var settings = OptionSettingsStore.LoadOrDefault();
        settings.BgmEnabled = !settings.BgmEnabled;
        OptionSettingsStore.Save(settings);
        ApplyAudioSettings(settings);
        RefreshText();
    }

    private void OnSfxTogglePressed()
    {
        var settings = OptionSettingsStore.LoadOrDefault();
        settings.SfxEnabled = !settings.SfxEnabled;
        OptionSettingsStore.Save(settings);
        ApplyAudioSettings(settings);
        RefreshText();
    }

    private void OnBgmVolumeChanged(double value)
    {
        var settings = OptionSettingsStore.LoadOrDefault();
        settings.BgmVolume = Mathf.Clamp((float)(value / 100.0), 0.0f, 1.0f);
        OptionSettingsStore.Save(settings);
        ApplyAudioSettings(settings);
        RefreshText();
    }

    private void OnSfxVolumeChanged(double value)
    {
        var settings = OptionSettingsStore.LoadOrDefault();
        settings.SfxVolume = Mathf.Clamp((float)(value / 100.0), 0.0f, 1.0f);
        OptionSettingsStore.Save(settings);
        ApplyAudioSettings(settings);
        RefreshText();
    }

    private void PopulateStoryList()
    {
        if (_storyList == null || _worldRepository == null || _localization == null)
        {
            return;
        }

        _storyList.Clear();
        _selectedScenarioPath = string.Empty;

        for (var index = 0; index < _scenarioEntries.Count; index += 1)
        {
            var path = _scenarioEntries[index].Path;
            var world = LoadScenarioPreview(path);
            if (world == null)
            {
                continue;
            }

            var text = GetStoryDisplayName(world);
            _storyList.AddItem(text);
            _storyList.SetItemMetadata(_storyList.ItemCount - 1, path);
        }

        if (_storyList.ItemCount > 0)
        {
            _storyList.Select(0);
            OnStorySelected(0);
        }
        else
        {
            RefreshStorySummary();
        }
    }

    private void OnStorySelected(long index)
    {
        if (_storyList == null || index < 0 || index >= _storyList.ItemCount)
        {
            return;
        }

        _selectedScenarioPath = _storyList.GetItemMetadata((int)index).AsString();
        RefreshStorySummary();
        if (_storyConfirmButton != null)
        {
            _storyConfirmButton.Disabled = string.IsNullOrWhiteSpace(_selectedScenarioPath);
        }
    }

    private void OnStoryConfirmPressed()
    {
        if (string.IsNullOrWhiteSpace(_selectedScenarioPath))
        {
            return;
        }

        PopulateLordList(_selectedScenarioPath);
        SetVisibleScreen(MenuScreen.Lord);
    }

    private void PopulateLordList(string scenarioPath)
    {
        if (_lordList == null || _localization == null)
        {
            return;
        }

        _selectedLordFactionId = -1;
        if (_lordConfirmButton != null) _lordConfirmButton.Disabled = true;
        _lordList.Clear();
        var world = LoadScenarioPreview(scenarioPath);
        if (world == null)
        {
            RefreshLordSummary();
            return;
        }

        if (_selectedStoryLabel != null)
        {
            var title = GetStoryDisplayName(world) + " · " + _localization.T(world.Mode.LabelKey());
            _selectedStoryLabel.Text = _localization.Format("fmt.preview_story", title, world.Year, world.Month);
        }

        foreach (var faction in world.Factions)
        {
            var cityCount = 0;
            foreach (var city in world.Cities)
            {
                if (city.OwnerFactionId == faction.Id)
                {
                    cityCount += 1;
                }
            }

            var text = _localization.Format("fmt.lord_list_item",
                _localization.GetFactionName(world, faction.Id),
                cityCount,
                faction.OfficerIds.Count);
            var color = ThreeKingdom.Map.MapController.GetFactionColor(world, faction.Id);
            _lordList.AddItem(text, new GradientTexture2D
            {
                Width = 14, Height = 14, Gradient = new Gradient { Colors = new[] { color, color } }
            });
            _lordList.SetItemMetadata(_lordList.ItemCount - 1, faction.Id);
        }

        if (_lordList.ItemCount > 0)
        {
            _lordList.Select(0);
            OnLordSelected(0);
        }
        else
        {
            RefreshLordSummary();
        }
    }

    private void SelectFactionFromMap(int id)
    {
        if (_customForm != null)
        {
            SelectCustomTarget(false, id);
            return;
        }
        if (_lordList == null) return;
        for (int i = 0; i < _lordList.ItemCount; i++)
        {
            if (_lordList.GetItemMetadata(i).AsInt32() != id) continue;
            _lordList.Select(i);
            _lordList.EnsureCurrentIsVisible();
            OnLordSelected(i);
            return;
        }
    }

    private void OnLordSelected(long index)
    {
        if (_lordList == null || index < 0 || index >= _lordList.ItemCount)
        {
            return;
        }

        _selectedLordFactionId = _lordList.GetItemMetadata((int)index).AsInt32();
        RefreshLordSummary();
        if (_lordConfirmButton != null)
        {
            _lordConfirmButton.Disabled = _selectedLordFactionId <= 0 || string.IsNullOrWhiteSpace(_selectedScenarioPath);
        }
    }

    private void OnLordConfirmPressed()
    {
        if (_customForm != null)
        {
            ConfirmCustomRuler();
            return;
        }
        if (string.IsNullOrWhiteSpace(_selectedScenarioPath) || _selectedLordFactionId <= 0)
        {
            return;
        }

        StartGameConfirmed?.Invoke(_selectedScenarioPath, _selectedLordFactionId, SelectedMode);
    }

    private void PopulateLoadSlotList()
    {
        if (_loadSlotList == null || _worldRepository == null)
        {
            return;
        }

        _loadSlotList.Clear();
        _selectedLoadSlotIndex = 0;

        for (var slotNumber = 1; slotNumber <= SaveSlotSettings.Count; slotNumber += 1)
        {
            var summary = _worldRepository.LoadSaveSlotSummary(BuildSaveSlotPath(slotNumber), slotNumber);
            _loadSlotList.AddItem(BuildSaveSlotListText(summary));
            _loadSlotList.SetItemMetadata(_loadSlotList.ItemCount - 1, slotNumber);
        }

        if (_loadSlotList.ItemCount > 0)
        {
            _loadSlotList.Select(0);
            OnLoadSlotSelected(0);
        }
        else
        {
            RefreshLoadSummary();
        }
    }

    private void OnLoadSlotSelected(long index)
    {
        if (_loadSlotList == null || index < 0 || index >= _loadSlotList.ItemCount)
        {
            return;
        }

        _selectedLoadSlotIndex = (int)index;
        RefreshLoadSummary();
    }

    private void OnLoadConfirmPressed()
    {
        if (_loadSlotList == null || _worldRepository == null)
        {
            return;
        }

        var slotNumber = _selectedLoadSlotIndex + 1;
        var summary = _worldRepository.LoadSaveSlotSummary(BuildSaveSlotPath(slotNumber), slotNumber);
        if (!summary.CanLoad)
        {
            return;
        }

        LoadGameConfirmed?.Invoke(slotNumber);
    }

    private void RefreshStorySummary()
    {
        if (_storySummaryLabel == null || _localization == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_selectedScenarioPath))
        {
            _storySummaryLabel.Text = _localization.T("ui.select_story_hint");
            return;
        }

        var world = LoadScenarioPreview(_selectedScenarioPath);
        if (world == null)
        {
            _storySummaryLabel.Text = _localization.T("ui.story_load_failed");
            return;
        }

        _storySummaryLabel.Text = _localization.Format(
            "fmt.story_summary",
            GetStoryDisplayName(world),
            world.Year,
            world.Month,
            world.Factions.Count);
    }

    private void RefreshLordSummary()
    {
        if (_lordSummaryLabel == null || _localization == null)
        {
            return;
        }

        var world = string.IsNullOrWhiteSpace(_selectedScenarioPath) ? null : LoadScenarioPreview(_selectedScenarioPath);
        if (world == null || _selectedLordFactionId <= 0 || world.GetFaction(_selectedLordFactionId) is not { } faction)
        {
            RefreshLordPortrait(null, string.Empty);
            _lordSummaryLabel.Text = _localization.T("ui.select_lord_hint");
            _territory.Text = "";
            _previewMap.ShowSelection(null, _localization, -1, -1);
            return;
        }

        var preview = LordPreview.Create(world, faction);
        _previewMap.ShowSelection(world, _localization, faction.Id, preview.MainCity?.Id ?? -1);
        var ruler = world.GetOfficer(faction.RulerOfficerId);
        var rulerName = ruler == null ? _localization.T("ui.unknown") : _localization.GetOfficerName(ruler);
        RefreshLordPortrait(ruler, rulerName);
        var stars = new string('★', preview.Difficulty) + new string('☆', 5 - preview.Difficulty);
        _lordSummaryLabel.Text = _localization.Format("fmt.preview_summary",
            rulerName, preview.MainCity == null ? "—" : _localization.GetCityName(preview.MainCity),
            preview.Cities.Length, faction.OfficerIds.Count, preview.Troops, preview.Gold, preview.Food, stars);
        _lordSummaryLabel.TooltipText = _localization.T("ui.preview_difficulty");
        string Join(IEnumerable<string> names) =>
            string.Join(_localization.IsTraditionalChinese ? "、" : ", ", names.DefaultIfEmpty("—"));
        _territory.Text = _localization.Format("fmt.preview_territory",
            Join(preview.Cities.Select(_localization.GetCityName)),
            Join(preview.KeyOfficers.Select(_localization.GetOfficerName)),
            Join(preview.Neighbors.Select(id => _localization.GetFactionName(world, id))), preview.VacantCities);
        _territory.ScrollToLine(0);
    }

    private void RefreshLoadSummary()
    {
        if (_loadSummaryGrid == null || _worldRepository == null)
        {
            return;
        }

        var slotNumber = _selectedLoadSlotIndex + 1;
        var summary = _worldRepository.LoadSaveSlotSummary(BuildSaveSlotPath(slotNumber), slotNumber);
        PopulateLoadSummaryGrid(summary);
        if (_loadConfirmButton != null)
        {
            _loadConfirmButton.Disabled = !summary.CanLoad;
        }
    }

    private void EnsureLoadSummaryGrid()
    {
        if (_loadSummaryGrid == null || _loadSummaryCells.Count > 0)
        {
            return;
        }

        for (var index = 0; index < 10; index += 1)
        {
            var cell = new Label
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            _loadSummaryGrid.AddChild(cell);
            _loadSummaryCells.Add(cell);
        }
    }

    private void PopulateLoadSummaryGrid(SaveSlotSummary summary)
    {
        EnsureLoadSummaryGrid();
        if (_loadSummaryCells.Count == 0 || _localization == null)
        {
            return;
        }

        var rows = new List<(string Left, string Right)>();
        if (summary.Incompatible)
        {
            rows.Add((_localization.T("mode.incompatible"), string.Empty));
        }
        else if (!summary.Exists)
        {
            rows.Add((_localization.T("fmt.save_slot_empty_summary"), string.Empty));
        }
        else
        {
            var storyName = _localization.IsTraditionalChinese
                ? (!string.IsNullOrWhiteSpace(summary.StoryNameZhHant) ? summary.StoryNameZhHant : summary.StoryNameEn)
                : (!string.IsNullOrWhiteSpace(summary.StoryNameEn) ? summary.StoryNameEn : summary.StoryNameZhHant);
            var description = string.IsNullOrWhiteSpace(summary.Description) ? _localization.T("ui.no_description") : summary.Description;
            var ruler = GetSaveBattleName(summary.PlayerRulerNameZhHant, summary.PlayerRulerNameEn);
            if (string.IsNullOrWhiteSpace(ruler)) ruler = _localization.T("ui.unknown");
            rows.Add((_localization.Format("fmt.save_slot_field", summary.SlotIndex), _localization.Format("fmt.save_type_field", GetSaveSlotTypeText(summary))));
            rows.Add((_localization.Format("fmt.save_story_field", storyName), _localization.Format("fmt.save_progress_field", summary.Year, summary.Month)));
            rows.Add((_localization.Format("fmt.save_description_field", description), _localization.Format("fmt.save_time_field", FormatSavedTime(summary.SavedAtUtc))));

            if (summary.IsCampaignBattleSave)
            {
                rows.Add((_localization.Format("fmt.save_attacker_field", GetSaveBattleName(summary.BattleAttackerNameZhHant, summary.BattleAttackerNameEn)), _localization.Format("fmt.save_defender_field", GetSaveBattleName(summary.BattleDefenderNameZhHant, summary.BattleDefenderNameEn))));
                rows.Add((_localization.Format("fmt.save_location_field", GetSaveBattleName(summary.BattleLocationNameZhHant, summary.BattleLocationNameEn)), _localization.Format("fmt.save_player_ruler_field", ruler)));
            }
            else
            {
                rows.Add((_localization.Format("fmt.save_player_ruler_field", ruler), string.Empty));
            }
        }

        for (var index = 0; index < _loadSummaryCells.Count; index += 1)
        {
            var row = index / 2;
            _loadSummaryCells[index].Text = row < rows.Count
                ? (index % 2 == 0 ? rows[row].Left : rows[row].Right)
                : string.Empty;
        }
    }

    private void SetVisibleScreen(MenuScreen screen)
    {
        if (_customForm != null) CloseCustomRuler();
        CloseGallery();
        HideOptionDialog();
        HideBattlePrototypeDialog();

        bool choosingLord = screen == MenuScreen.Lord;
        GetNode<PanelContainer>("Root/CenterContainer/MenuPanel").CustomMinimumSize =
            choosingLord ? new Vector2(1360, 850) : new Vector2(720, 560);
        if (_titleLabel != null) _titleLabel.Visible = !choosingLord;
        if (_statusLabel != null) _statusLabel.Visible = !choosingLord;

        if (_mainMenuPanel != null)
        {
            _mainMenuPanel.Visible = screen == MenuScreen.Main;
        }

        if (_storyPanel != null)
        {
            _storyPanel.Visible = screen == MenuScreen.Story;
        }

        if (_lordPanel != null)
        {
            _lordPanel.Visible = screen == MenuScreen.Lord;
        }

        if (_loadPanel != null)
        {
            _loadPanel.Visible = screen == MenuScreen.Load;
        }

        if (_localization == null)
        {
            return;
        }

        var statusKey = screen switch
        {
            MenuScreen.Main => "ui.main_menu_hint",
            MenuScreen.Story => "ui.select_story_hint",
            MenuScreen.Lord => "ui.select_lord_hint",
            MenuScreen.Load => "ui.load_game_hint",
            _ => "ui.main_menu_hint"
        };
        SetStatusText(_localization.T(statusKey));
    }

    private void SetStatusText(string text)
    {
        if (_statusLabel != null)
        {
            _statusLabel.Text = text;
        }
    }

    private void ShowOptionDialog()
    {
        RefreshText();
        if (_optionDialogBackdrop != null)
        {
            _optionDialogBackdrop.Visible = true;
        }

        if (_optionDialogCenter != null)
        {
            _optionDialogCenter.Visible = true;
        }
    }

    private void HideOptionDialog()
    {
        if (_optionDialogBackdrop != null)
        {
            _optionDialogBackdrop.Visible = false;
        }

        if (_optionDialogCenter != null)
        {
            _optionDialogCenter.Visible = false;
        }
    }

    private void ShowBattlePrototypeDialog()
    {
        if (_battlePrototypeDialogBackdrop != null)
        {
            _battlePrototypeDialogBackdrop.Visible = true;
        }

        if (_battlePrototypeDialogCenter != null)
        {
            _battlePrototypeDialogCenter.Visible = true;
        }
    }

    private void HideBattlePrototypeDialog()
    {
        if (_battlePrototypeDialogBackdrop != null)
        {
            _battlePrototypeDialogBackdrop.Visible = false;
        }

        if (_battlePrototypeDialogCenter != null)
        {
            _battlePrototypeDialogCenter.Visible = false;
        }
    }

    private void SaveCurrentLanguageSetting()
    {
        if (_localization == null)
        {
            return;
        }

        var settings = OptionSettingsStore.LoadOrDefault();
        settings.Language = _localization.CurrentLanguage;
        OptionSettingsStore.Save(settings);
    }

    private void ApplyAudioSettings(OptionSettingsData settings)
    {
        GameAudioController.Instance?.SetBgmEnabled(settings.BgmEnabled);
        GameAudioController.Instance?.SetSfxEnabled(settings.SfxEnabled);
        GameAudioController.Instance?.SetBgmVolume(settings.BgmVolume);
        GameAudioController.Instance?.SetSfxVolume(settings.SfxVolume);
        SetBusMute(settings.SfxEnabled, "Sfx", "SFX");
    }

    private string BuildAudioToggleButtonText(string label, bool enabled)
    {
        var onText = _localization?.T("ui.on") ?? "On";
        var offText = _localization?.T("ui.off") ?? "Off";
        return $"{label}: {(enabled ? onText : offText)}";
    }

    private static void SetBusMute(bool enabled, params string[] busNames)
    {
        foreach (var busName in busNames)
        {
            var busIndex = AudioServer.GetBusIndex(busName);
            if (busIndex >= 0)
            {
                AudioServer.SetBusMute(busIndex, !enabled);
            }
        }
    }

    private WorldState? LoadScenarioPreview(string path)
    {
        if (_worldRepository == null)
        {
            return null;
        }

        if (_scenarioPreviewCache.TryGetValue(path, out var cached) && cached.Mode == SelectedMode)
        {
            StoryContent.Select(cached.StoryId, _localization);
            return cached;
        }

        var world = _worldRepository.LoadScenario(path, SelectedMode);
        if (world != null)
        {
            _scenarioPreviewCache[path] = world;
        }

        return world;
    }

    private string GetStoryDisplayName(WorldState world)
    {
        if (_localization == null)
        {
            return world.StoryNameZhHant;
        }

        return _localization.IsTraditionalChinese
            ? (!string.IsNullOrWhiteSpace(world.StoryNameZhHant) ? world.StoryNameZhHant : world.StoryNameEn)
            : (!string.IsNullOrWhiteSpace(world.StoryNameEn) ? world.StoryNameEn : world.StoryNameZhHant);
    }

    private string BuildSaveSlotPath(int slotNumber)
    {
        return SaveSlotSettings.GetPath(slotNumber);
    }

    private string BuildSaveSlotListText(SaveSlotSummary summary)
    {
        if (_localization == null)
        {
            return $"Slot {summary.SlotIndex}";
        }

        if (summary.Incompatible)
            return _localization.Format("fmt.save_slot_prefix", summary.SlotIndex) + " " + _localization.T("mode.incompatible");
        var description = !summary.Exists
            ? _localization.T("ui.empty")
            : (string.IsNullOrWhiteSpace(summary.Description) ? _localization.T("ui.no_description") : summary.Description);
        if (!summary.Exists)
        {
            return $"{_localization.Format("fmt.save_slot_prefix", summary.SlotIndex)} {description}";
        }

        var saveType = summary.Exists ? GetSaveSlotTypeText(summary) : string.Empty;
        return _localization.Format("fmt.save_slot_list_item", _localization.Format("fmt.save_slot_prefix", summary.SlotIndex), saveType, description);
    }

    private string BuildSaveSlotSummaryText(SaveSlotSummary summary)
    {
        if (_localization == null)
        {
            return string.Empty;
        }

        if (summary.Incompatible) return _localization.T("mode.incompatible");
        if (!summary.Exists)
        {
            return _localization.T("fmt.save_slot_empty_summary");
        }

        var storyName = _localization.IsTraditionalChinese
            ? (!string.IsNullOrWhiteSpace(summary.StoryNameZhHant) ? summary.StoryNameZhHant : summary.StoryNameEn)
            : (!string.IsNullOrWhiteSpace(summary.StoryNameEn) ? summary.StoryNameEn : summary.StoryNameZhHant);
        var description = string.IsNullOrWhiteSpace(summary.Description) ? _localization.T("ui.no_description") : summary.Description;
        var text = _localization.Format(
            "fmt.save_slot_summary_table",
            summary.SlotIndex,
            GetSaveSlotTypeText(summary),
            EscapeBbcodeText(description),
            EscapeBbcodeText(storyName),
            FormatSavedTime(summary.SavedAtUtc),
            summary.Year,
            summary.Month,
            EscapeBbcodeText(GetSaveBattleName(summary.PlayerRulerNameZhHant, summary.PlayerRulerNameEn)));
        return summary.IsCampaignBattleSave
            ? text + "\n" + _localization.Format(
                "fmt.save_slot_campaign_battle_table",
                EscapeBbcodeText(GetSaveBattleName(summary.BattleAttackerNameZhHant, summary.BattleAttackerNameEn)),
                EscapeBbcodeText(GetSaveBattleName(summary.BattleDefenderNameZhHant, summary.BattleDefenderNameEn)),
                EscapeBbcodeText(GetSaveBattleName(summary.BattleLocationNameZhHant, summary.BattleLocationNameEn)))
            : text;
    }

    private static string EscapeBbcodeText(string value) => value.Replace("[", "[lb]");

    private string GetSaveBattleName(string zhHant, string english) =>
        _localization?.IsTraditionalChinese != false
            ? (!string.IsNullOrWhiteSpace(zhHant) ? zhHant : english)
            : (!string.IsNullOrWhiteSpace(english) ? english : zhHant);

    private string GetSaveSlotTypeText(SaveSlotSummary summary)
    {
        var key = summary.IsCampaignBattleSave ? "ui.save_type_campaign_battle" : "ui.save_type_gameplay";
        return _localization == null ? key : _localization.T(key) + " · " + _localization.T(summary.Mode.LabelKey());
    }

    private string FormatSavedTime(string savedAtUtc)
    {
        if (DateTime.TryParse(savedAtUtc, out var dateTime))
        {
            return dateTime.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        }

        return _localization?.T("ui.unknown") ?? "Unknown";
    }

    private void RefreshLordPortrait(OfficerData? ruler, string rulerName)
    {
        if (_lordPortraitRect != null)
        {
            _lordPortraitRect.Texture = ruler != null ? BuildOfficerPortraitTexture(ruler.Id) : null;
        }

        if (_lordPortraitPlaceholderLabel != null)
        {
            var hasPortrait = _lordPortraitRect?.Texture != null;
            _lordPortraitPlaceholderLabel.Visible = !hasPortrait;
            _lordPortraitPlaceholderLabel.Text = string.IsNullOrWhiteSpace(rulerName)
                ? "Portrait"
                : $"Portrait\n{rulerName}";
        }
    }

    private void LoadPortraitData()
    {
        _portraitTextures.Clear();
        foreach (var portraitSource in OfficerPortraitSheets.All())
        {
            var portraitSheetTexture = ResourceLoader.Load<Texture2D>(portraitSource.SheetPath);
            if (portraitSheetTexture == null || !FileAccess.FileExists(portraitSource.MappingPath))
            {
                continue;
            }

            using var file = FileAccess.Open(portraitSource.MappingPath, FileAccess.ModeFlags.Read);
            var rawText = file.GetAsText();
            if (string.IsNullOrWhiteSpace(rawText))
            {
                continue;
            }

            var parsedEntries = JsonSerializer.Deserialize<List<PortraitMappingEntry>>(rawText);
            if (parsedEntries == null)
            {
                continue;
            }

            foreach (var entry in parsedEntries.Where(static entry => entry.CharId > 0 && entry.Width > 0 && entry.Height > 0))
            {
                _portraitTextures[entry.CharId] = new AtlasTexture
                {
                    Atlas = portraitSheetTexture,
                    Region = new Rect2(entry.X, entry.Y, entry.Width, entry.Height)
                };
            }
        }
    }

    private Texture2D? BuildOfficerPortraitTexture(int officerId)
    {
        return _portraitTextures.TryGetValue(officerId, out var portraitTexture)
            ? portraitTexture
            : null;
    }
}
