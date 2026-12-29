using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;

namespace ThreeKingdom.UI;

public partial class HudController
{
    internal LocalizationService? MainHudLocalization => _localization;
    internal TurnManager? MainHudTurnManager => _turnManager;
#if DEBUG
    internal CommandResolver NaturalResolver => _commandResolver!;
    internal AiController NaturalAi => _aiController!;
    internal bool NaturalCheckEnding()
    {
        EvaluateWinLose();
        return _gameEnded;
    }
#endif
    internal WorldState? MainHudWorld => _turnManager?.World;
    internal int MainHudPlayerFactionId => _turnManager?.GetPlayerFactionId() ?? -1;
    internal CityData? MainHudSelectedCity => _selectedCity;
    internal MapController? MainHudMapController => _mapController;

    internal Label? MainHudDateLabel => GetNodeOrNull<Label>("Root/TopBar/DateLabel");
    internal Label? MainHudPlayerFactionLabel => GetNodeOrNull<Label>("Root/TopBar/PlayerFactionLabel");
    internal Label? MainHudStoryLabel => GetNodeOrNull<Label>("Root/TopBar/StoryLabel");
    internal Button? MainHudLanguageButton => GetNodeOrNull<Button>("Root/TopBar/LanguageButton");
    internal Button? MainHudGodModeButton => GetNodeOrNull<Button>("Root/TopBar/GodModeButton");
    internal Button? MainHudTopBarTestButton => GetNodeOrNull<Button>("Root/TestButton");
    internal Button? MainHudEndTurnButton => GetNodeOrNull<Button>("Root/EndTurnButton");
    internal Label? MainHudEndTurnButtonLabel => GetNodeOrNull<Label>("Root/EndTurnButton/Label");
    internal Button? MainHudOptionButton => GetNodeOrNull<Button>("Root/OptionButton");
    internal Control? MainHudOverlayParent => GetNodeOrNull<Control>("Root");

    internal Label? MainHudCityNameLabel => GetNodeOrNull<Label>("Root/LeftPanel/CityNameLabel");
    internal Button? MainHudOverviewTab => GetNodeOrNull<Button>("Root/LeftPanel/DataTabs/OverviewTab");
    internal Button? MainHudResourcesTab => GetNodeOrNull<Button>("Root/LeftPanel/DataTabs/ResourcesTab");
    internal Button? MainHudMilitaryTab => GetNodeOrNull<Button>("Root/LeftPanel/DataTabs/MilitaryTab");
    internal Button? MainHudConstructionTab => GetNodeOrNull<Button>("Root/LeftPanel/DataTabs/ConstructionTab");
    internal Button? MainHudDomesticTab => GetNodeOrNull<Button>("Root/LeftPanel/DataTabs/DomesticTab");
    internal VBoxContainer? MainHudCityStatsPanel => GetNodeOrNull<VBoxContainer>("Root/LeftPanel/CityStatsPanel");
    internal Label? MainHudCommandsTitle => GetNodeOrNull<Label>("Root/LeftPanel/CommandPanel/CommandContent/CommandsTitle");
    internal Button? MainHudDevelopButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/DevelopButton");
    internal Button? MainHudRecruitButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/RecruitButton");
    internal Button? MainHudMoveButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/MoveButton");
    internal Button? MainHudSearchButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/SearchButton");
    internal Button? MainHudMerchantButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/MerchantButton");
    internal Button? MainHudDiplomacyButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/DiplomacyButton");
    internal Button? MainHudSpyButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/SpyButton");
    internal Button? MainHudPersonnelButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/PersonnelButton");
    internal Button? MainHudAdvisorButton => _advisorButton;
    internal Button? MainHudCivilButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/CivilButton");
    internal Button? MainHudAttackButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/AttackButton");
    internal Button? MainHudViewButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/ViewButton");
    internal Button? MainHudStrategicMapButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/StrategicMapButton");
    internal Button? MainHudTestCaptureButton => GetNodeOrNull<Button>("Root/LeftPanel/CommandPanel/CommandContent/CommandButtons/TestCaptureButton");
    internal RichTextLabel? MainHudLogText =>
        GetNodeOrNull<RichTextLabel>("Root/LogText") ??
        GetNodeOrNull<RichTextLabel>("Root/LogPanelBg/LogText");
    internal Label? MainHudCityPanelHeaderLabel => _leftPanelHeaderLabel;
    internal Button? MainHudReturnMainCityButton => GetNodeOrNull<Button>("Root/ReturnMainCityButton");
    internal Label? MainHudLogPanelHeaderLabel => _logPanelHeaderLabel;

    internal string MainHudBuildGodModeButtonText() => BuildGodModeButtonText();
    internal string MainHudBuildCityHeaderText(CityData? city) => BuildCityHeaderText(city);
    internal void MainHudPopulateCityStats(VBoxContainer panel, string ownerName, CityData? city, int freeOfficerCount, CityInfoDataTab tab) => PopulateCityStatsPanel(panel, ownerName, city, freeOfficerCount, tab);
    internal void MainHudUpdateGameplayButtonStates() => UpdateGameplayButtonStates();
    internal void MainHudRequestFloatingPanelLayoutRefresh() => RequestFloatingPanelLayoutRefresh();
    internal void MainHudMoveToFront(CanvasItem? item) => item?.MoveToFront();
    internal void MainHudToggleLanguage() => OnLanguageButtonPressed();
    internal void MainHudToggleGodMode() => OnGodModePressed();
    internal bool MainHudIsGodModeEnabled() => _turnManager?.World?.ViewAllInformationEnabled ?? false;
    internal void MainHudEndTurn() => OnEndTurnPressed();
    internal void MainHudOpenTestDialog() => _mainHudUiController?.ShowTestToolsDialog();
    internal void MainHudOpenInternalAffairs() => SwitchCommand(OnDevelopPressed);
    internal void MainHudOpenMilitary() => SwitchCommand(OnRecruitPressed);
    internal void MainHudOpenMove() => SwitchCommand(OnMovePressed);
    internal void MainHudOpenSearch() => SwitchCommand(OnSearchPressed);
    internal void MainHudOpenMerchant() => SwitchCommand(OnMerchantPressed);
    internal void MainHudOpenDiplomacy() => SwitchCommand(OnDiplomacyPressed);
    internal void MainHudOpenSpy() => SwitchCommand(OnSpyPressed);
    internal void MainHudOpenPersonnel() => SwitchCommand(OnPersonnelPressed);
    internal void MainHudOpenAdvisor() => SwitchCommand(OnAdvisorPressed);
    internal void MainHudOpenCivil() => SwitchCommand(OnCivilPressed);
    internal void MainHudOpenAttack() => SwitchCommand(OnAttackPressed);
    internal void MainHudOpenView() => SwitchCommand(OnViewPressed);
    internal bool MainHudCanClaimExiledCity => !_gameEnded && !_isEndTurnTransitionUiActive &&
        _turnManager?.World is { IsBattleResolutionPhase: false } world && _selectedCity != null &&
        FreeOfficerMovement.CanClaimPlayerExiledCity(world, _selectedCity.Id);
    internal bool MainHudCanMoveExiledRuler => !_gameEnded && !_isEndTurnTransitionUiActive &&
        _turnManager?.World is { IsBattleResolutionPhase: false } world && _selectedCity != null &&
        FreeOfficerMovement.GetPlayerExiledRuler(world) is { } ruler && ruler.CityId == _selectedCity.Id &&
        !(ruler.LastAssignedYear == world.Year && ruler.LastAssignedMonth == world.Month) &&
        _selectedCity.ConnectedCityIds.Any(cityId => world.GetCity(cityId) != null);
    internal void MainHudMoveExiledRuler()
    {
        if (MainHudCanMoveExiledRuler && _turnManager?.World is { } world) TryShowExiledRulerMovement(world);
    }
    internal void MainHudClaimExiledCity()
    {
        if (!MainHudCanClaimExiledCity || _turnManager?.World is not { } world || _selectedCity == null || _localization == null) return;
        var ruler = FreeOfficerMovement.GetPlayerExiledRuler(world);
        var city = _selectedCity;
        if (ruler == null || !FreeOfficerMovement.TryClaimPlayerExiledCity(world, city.Id)) return;
        AddLog(_localization.Format("ui.exile.restored", _localization.GetOfficerName(ruler), _localization.GetCityName(city)), true);
        _mapController?.RefreshVisuals();
        RefreshSelectedCity();
        UpdateGameplayButtonStates();
        EvaluateWinLose();
    }
    internal void MainHudOpenStrategicMap() => SwitchCommand(OnStrategicMapPressed);
    internal void MainHudApplyCommandButtonTheme(Button button)
    {
        if (MainHudViewButton != null)
        {
            CopyButtonTheme(MainHudViewButton, button);
        }
    }
    internal void MainHudFocusOwnedCity(int cityId)
    {
        if (_gameEnded || _isEndTurnTransitionUiActive || _turnManager?.World is not { } world ||
            world.GetCity(cityId)?.OwnerFactionId != _turnManager.GetPlayerFactionId() || _localization == null) return;
        if (OpenCommandForms().Count > 0)
        {
            AddLog(_localization.T("city.finish_forms"), isPlayerRelated: true);
            return;
        }
        _mapController?.FocusCityById(cityId);
    }

    internal bool MainHudSelectCityById(int cityId)
    {
        if (_turnManager?.World?.GetCity(cityId) == null || _mapController == null)
        {
            return false;
        }

        _mapController.SelectCityById(cityId);
        return true;
    }
    internal void MainHudShowStrategicMapSelection(StrategicMapSelectionRequest request) =>
        _mainHudUiController?.ShowStrategicMapSelection(request);
    internal void MainHudOpenTestCapture() => OnTestCapturePressed();
    internal void MainHudAddTestBattleEquipment() => OnTestBattleEquipmentPressed();
    internal void MainHudAddTestEngineers() => OnTestEngineersPressed();
    internal void MainHudUpgradeTestBowWorkshop() => OnTestBowWorkshopUpgradePressed();
    internal void MainHudUpgradeTestHorsePasture() => OnTestHorsePastureUpgradePressed();
    internal void MainHudTriggerTestCaravanRoadBattle() => OnTestCaravanRoadBattlePressed();
    internal void MainHudForceTestSurrender() => OnTestForceSurrenderPressed();
    internal void MainHudCycleTestCityOwner() => OnTestCycleCityOwnerPressed();
    internal void MainHudPopupDialog(Control? dialog) => ShowOverlay(dialog);
    internal void MainHudPlayUiClickSfx() => PlayUiClickSfx();
}
