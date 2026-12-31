using Godot;
using System.Linq;
using ThreeKingdom.Battle;
using ThreeKingdom.Data;
using ThreeKingdom.Map;
using ThreeKingdom.UI;

namespace ThreeKingdom.Core;

public partial class GameBootstrap : Node
{
    internal static bool ReturnToDrills { get; set; }
    private const string DefaultScenarioPath = "res://data/scenarios/story1_scenario.json";
    private const string BattleNorthEastScenePath = "res://scenes/battle/BattleScene.tscn";
    private const string BattleNorthWestScenePath = "res://scenes/battle/BattleSceneNorthWest.tscn";
    private const string FieldBattleLuoyangScenePath = "res://scenes/battle/field/FieldBattleLuoyang.tscn";
    private const string FieldBattleHanzhongScenePath = "res://scenes/battle/field/FieldBattleHanzhong.tscn";
    private const string FieldBattleYeScenePath = "res://scenes/battle/field/FieldBattleYe.tscn";
    private const string FieldBattleJinyangScenePath = "res://scenes/battle/field/FieldBattleJinyang.tscn";
    private const string FieldBattleXiapiScenePath = "res://scenes/battle/field/FieldBattleXiapi.tscn";
    private const string FieldBattleJianyeScenePath = "res://scenes/battle/field/FieldBattleJianye.tscn";
    private const string FieldBattleXiangyangScenePath = "res://scenes/battle/field/FieldBattleXiangyang.tscn";
    private const string FieldBattleJianglingScenePath = "res://scenes/battle/field/FieldBattleJiangling.tscn";

    private readonly WorldRepository _worldRepository;
    private readonly TurnManager _turnManager = new();
    private readonly CommandResolver _commandResolver = new();
    private readonly CombatResolver _combatResolver = new();
    private readonly AiController _aiController = new();
    private readonly LocalizationService _localization = new();
    private GameAudioController? _audioController;
    private bool _mapHudSignalsConnected;

    public GameBootstrap()
    {
        StoryContent.Initialize();
        _worldRepository = new WorldRepository(localization: _localization);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        ScreenshotShortcut.HandleInput(this, @event);
    }

    public override void _Ready()
    {
        _localization.Load();
        StoryWorkshop.Load(_localization);
        var optionSettings = OptionSettingsStore.LoadOrDefault();
        _localization.SetLanguage(optionSettings.Language);
        _audioController = new GameAudioController();
        _audioController.SetBgmEnabled(optionSettings.BgmEnabled);
        _audioController.SetSfxEnabled(optionSettings.SfxEnabled);
        _audioController.SetBgmVolume(optionSettings.BgmVolume);
        _audioController.SetSfxVolume(optionSettings.SfxVolume);
        _audioController.SetStoryAudio(optionSettings.StoryAudio);
        AddChild(_audioController);

        var mapController = GetNodeOrNull<MapController>("MapScene");
        var hudController = GetNodeOrNull<HudController>("HUD");
        var startMenuController = GetNodeOrNull<GameStartMenuController>("GameStartMenu");
        if (mapController == null || hudController == null || startMenuController == null)
        {
            GD.PushError("Main scene bootstrap nodes are missing.");
            return;
        }

        mapController.Visible = false;
        hudController.Visible = false;

        startMenuController.Initialize(
            _localization,
            _worldRepository,
            new[]
            {
                new GameStartMenuController.ScenarioEntry(DefaultScenarioPath),
                new GameStartMenuController.ScenarioEntry(StoryContent.SecondPath),
                new GameStartMenuController.ScenarioEntry(StoryContent.ThirdPath),
                new GameStartMenuController.ScenarioEntry(StoryContent.FourthPath),
                new GameStartMenuController.ScenarioEntry(StoryContent.FifthPath),
                new GameStartMenuController.ScenarioEntry(StoryContent.SixthPath),
                new GameStartMenuController.ScenarioEntry(StoryContent.SeventhPath)
            });
        startMenuController.StartGameConfirmed += OnStartGameConfirmed;
        startMenuController.CustomGameConfirmed += BeginNewCampaign;
        startMenuController.LoadGameConfirmed += OnLoadGameConfirmed;
        startMenuController.BattleRequested += OnBattleRequested;
        bool reopenDrills = ReturnToDrills;
        ReturnToDrills = false;
        if (CampaignRuntimeContext.TryConsumeReturningWorld(out var returningWorld))
        {
            EnterGameplay(returningWorld, resumeSavedBattle: false);
            return;
        }

        startMenuController.ShowMainMenu();
        if (reopenDrills) startMenuController.ReopenDrills();
    }

    private void OnStartGameConfirmed(string scenarioPath, int factionId, CampaignMode mode)
    {
        var world = _worldRepository.LoadScenario(scenarioPath, mode);
        if (world == null)
        {
            GD.PushError($"Failed to load scenario: {scenarioPath}");
            return;
        }

        SetPlayerFaction(world, factionId);
        BeginNewCampaign(world);
    }

    private void BeginNewCampaign(WorldState world)
    {
        var menu = GetNode<GameStartMenuController>("GameStartMenu");
        world.StoryOptions = world.Mode == CampaignMode.Historical ? menu.StoryOptions : StoryPreferences.Full;
        OpeningDeployment.ResolveAi(world);
        menu.ChooseOpeningDeployment(world, () =>
        {
            CampaignHistory.Begin(world);
            EnterGameplay(world);
        });
    }

    private void OnLoadGameConfirmed(int slotNumber)
    {
        var document = _worldRepository.LoadSaveDocument(BuildSaveSlotPath(slotNumber));
        if (document?.World is not { } world)
        {
            GD.PushError($"Failed to load save slot {slotNumber}.");
            return;
        }

        EnterGameplay(world, resumeSavedBattle: document.IsCampaignBattleSave != false, campaignId: document.BattleCampaignId);
    }

    private void OnBattleRequested(string variant)
    {
        if (SiegeDrill(variant) is {} drill)
        {
            BattleSceneController.PendingLaunchOptions = drill;
            GetTree().ChangeSceneToFile(FieldAtlas.SiegePath(drill.DrillWest));
            return;
        }
        var (scenePath, scenarioType, useEditorAuthoredLayout) = variant.ToUpperInvariant() switch
        {
            "FIELD" or "FIELD_LUOYANG" => (FieldBattleLuoyangScenePath, BattleScenarioType.FieldBattle, true),
            "FIELD_HANZHONG" => (FieldBattleHanzhongScenePath, BattleScenarioType.FieldBattle, true),
            "FIELD_YE" => (FieldBattleYeScenePath, BattleScenarioType.FieldBattle, true),
            "FIELD_JINYANG" => (FieldBattleJinyangScenePath, BattleScenarioType.FieldBattle, true),
            "FIELD_XIAPI" => (FieldBattleXiapiScenePath, BattleScenarioType.FieldBattle, true),
            "FIELD_JIANYE" => (FieldBattleJianyeScenePath, BattleScenarioType.FieldBattle, true),
            "FIELD_XIANGYANG" => (FieldBattleXiangyangScenePath, BattleScenarioType.FieldBattle, true),
            "FIELD_JIANGLING" => (FieldBattleJianglingScenePath, BattleScenarioType.FieldBattle, true),
            var key when FieldAtlas.DrillCity(key) is > 0 and var id
                => (FieldAtlas.DrillPath(id, key.EndsWith("_NW", System.StringComparison.Ordinal)), BattleScenarioType.FieldBattle, true),
            "NE_SIEGE" => (BattleNorthEastScenePath, BattleScenarioType.SiegeAssault, true),
            "NE_MOAT" => (BattleNorthEastScenePath, BattleScenarioType.MoatSiegeBattle, true),
            "NW_SIEGE" => (BattleNorthWestScenePath, BattleScenarioType.SiegeAssault, true),
            "NW_MOAT" => (BattleNorthWestScenePath, BattleScenarioType.MoatSiegeBattle, true),
            _ => (BattleNorthEastScenePath, BattleScenarioType.SiegeAssault, true)
        };

        BattleSceneController.PendingLaunchOptions =
            new BattleSceneController.LaunchOptions(scenarioType, useEditorAuthoredLayout);
        GetTree().ChangeSceneToFile(scenePath);
    }

    internal static BattleSceneController.LaunchOptions? SiegeDrill(string variant)
    {
        var parts = variant.Split('_');
        if (parts.Length is not (3 or 4) || parts[0] != "SIEGE" ||
            !int.TryParse(parts[1], out int id) || id is < 1 or > 48 ||
            !int.TryParse(parts[2], out int tier) || tier is < 0 or > 4 ||
            parts.Length == 4 && parts[3] is not ("NE" or "NW")) return null;
        bool west = parts.Length == 4 ? parts[3] == "NW" : id % 2 == 0;
        return new(BattleScenarioType.SiegeAssault, true, DrillCity: id, DrillTier: id == 9 ? 4 : tier, DrillWest: west);
    }

    private void EnterGameplay(WorldState world, bool resumeSavedBattle = true, int campaignId = 0)
    {
        StoryContent.Select(world.StoryId, _localization);
        var mapController = GetNodeOrNull<MapController>("MapScene");
        var hudController = GetNodeOrNull<HudController>("HUD");
        var startMenuController = GetNodeOrNull<GameStartMenuController>("GameStartMenu");
        if (mapController == null || hudController == null || startMenuController == null)
        {
            GD.PushError("Gameplay nodes are missing.");
            return;
        }

        _turnManager.Initialize(world);
        MarkCampaignSource(world);
        _commandResolver.Initialize(_turnManager, _combatResolver, _localization);
        _aiController.Initialize(_commandResolver, _turnManager, _localization);
        hudController.Initialize(_turnManager, _commandResolver, _aiController, _localization, _worldRepository, mapController);

        if (!_mapHudSignalsConnected)
        {
            mapController.CitySelected += hudController.OnCitySelected;
            mapController.ContextRequested += hudController.ShowMapMenu;
            _mapHudSignalsConnected = true;
        }

        mapController.Visible = true;
        hudController.Visible = true;
        hudController.ApplyLoadedWorld(world);
        startMenuController.HideMenu();
        _audioController?.PlayGameplayBgm();
        if (resumeSavedBattle && hudController.TryResumeSavedCampaignBattle(campaignId))
        {
            return;
        }
        GD.Print("Game flow bootstrap complete.");
    }

    internal static void MarkCampaignSource(WorldState world)
    {
        if (world.History is not { } history) return;
        history.DebugRun |= OS.IsDebugBuild() || world.ViewAllInformationEnabled;
        history.Automated |= OS.GetCmdlineUserArgs().Contains("--branch-audit");
    }

    public void ReturnToMainMenu()
    {
        GetNodeOrNull<MapController>("MapScene")?.Hide();
        GetNodeOrNull<HudController>("HUD")?.Hide();
        GetNodeOrNull<GameStartMenuController>("GameStartMenu")?.ShowMainMenu();
        _audioController?.PlayMainMenuBgm();
    }

    private static void SetPlayerFaction(WorldState world, int factionId)
    {
        foreach (var faction in world.Factions)
        {
            faction.IsPlayer = faction.Id == factionId;
        }
    }

    private static string BuildSaveSlotPath(int slotNumber)
    {
        return SaveSlotSettings.GetPath(slotNumber);
    }
}
