using System;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;

namespace ThreeKingdom.UI;

internal sealed class MainHudUiContext : IFloatingOverlayContext
{
    private readonly HudController _owner;

    public MainHudUiContext(HudController owner)
    {
        _owner = owner;
    }

    public LocalizationService? Localization => _owner.MainHudLocalization;
    public TurnManager? TurnManager => _owner.MainHudTurnManager;
    public WorldState? World => _owner.MainHudWorld;
    public CityData? SelectedCity => _owner.MainHudSelectedCity;
    public int PlayerFactionId => _owner.MainHudPlayerFactionId;
    public UiEventHub UiEventHub => _owner.UiEventHub;
    public MapController? MapController => _owner.MainHudMapController;

    public Label? DateLabel => _owner.MainHudDateLabel;
    public Label? PlayerFactionLabel => _owner.MainHudPlayerFactionLabel;
    public Label? StoryLabel => _owner.MainHudStoryLabel;
    public Button? LanguageButton => _owner.MainHudLanguageButton;
    public Button? GodModeButton => _owner.MainHudGodModeButton;
    public Button? TestButton => _owner.MainHudTopBarTestButton;
    public Button? EndTurnButton => _owner.MainHudEndTurnButton;
    public Label? EndTurnButtonLabel => _owner.MainHudEndTurnButtonLabel;
    public Button? OptionButton => _owner.MainHudOptionButton;

    public Label? CityNameLabel => _owner.MainHudCityNameLabel;
    public Button? OverviewTab => _owner.MainHudOverviewTab;
    public Button? ResourcesTab => _owner.MainHudResourcesTab;
    public Button? MilitaryTab => _owner.MainHudMilitaryTab;
    public Button? ConstructionTab => _owner.MainHudConstructionTab;
    public Button? DomesticTab => _owner.MainHudDomesticTab;
    public VBoxContainer? CityStatsPanel => _owner.MainHudCityStatsPanel;
    public Label? CommandsTitle => _owner.MainHudCommandsTitle;
    public Button? DevelopButton => _owner.MainHudDevelopButton;
    public Button? RecruitButton => _owner.MainHudRecruitButton;
    public Button? MoveButton => _owner.MainHudMoveButton;
    public Button? SearchButton => _owner.MainHudSearchButton;
    public Button? MerchantButton => _owner.MainHudMerchantButton;
    public Button? DiplomacyButton => _owner.MainHudDiplomacyButton;
    public Button? SpyButton => _owner.MainHudSpyButton;
    public Button? PersonnelButton => _owner.MainHudPersonnelButton;
    public Button? AdvisorButton => _owner.MainHudAdvisorButton;
    public Button? CivilButton => _owner.MainHudCivilButton;
    public Button? AttackButton => _owner.MainHudAttackButton;
    public Button? ViewButton => _owner.MainHudViewButton;
    public Button? StrategicMapButton => _owner.MainHudStrategicMapButton;
    public Button? TestCaptureButton => _owner.MainHudTestCaptureButton;

    public RichTextLabel? LogText => _owner.MainHudLogText;
    public Label? CityPanelHeaderLabel => _owner.MainHudCityPanelHeaderLabel;
    public Button? ReturnMainCityButton => _owner.MainHudReturnMainCityButton;
    public Label? LogPanelHeaderLabel => _owner.MainHudLogPanelHeaderLabel;

    public string BuildGodModeButtonText() => _owner.MainHudBuildGodModeButtonText();
    public bool IsGodModeEnabled() => _owner.MainHudIsGodModeEnabled();
    public string BuildCityHeaderText(CityData? city) => _owner.MainHudBuildCityHeaderText(city);
    public void PopulateCityStats(VBoxContainer panel, string ownerName, CityData? city, int freeOfficerCount, CityInfoDataTab tab) => _owner.MainHudPopulateCityStats(panel, ownerName, city, freeOfficerCount, tab);
    public void UpdateGameplayButtonStates() => _owner.MainHudUpdateGameplayButtonStates();
    public void ApplyCommandButtonTheme(Button button) => _owner.MainHudApplyCommandButtonTheme(button);
    public void RequestFloatingPanelLayoutRefresh() => _owner.MainHudRequestFloatingPanelLayoutRefresh();
    public void MoveToFront(CanvasItem? item) => _owner.MainHudMoveToFront(item);
    public void ToggleLanguage() => _owner.MainHudToggleLanguage();
    public void ToggleGodMode() => _owner.MainHudToggleGodMode();
    public void OpenTestDialog() => _owner.MainHudOpenTestDialog();
    public Button? MonthlyReportButton => _owner.MainHudMonthlyReportButton;
    public void OpenMonthlyReport() => _owner.OpenMonthlyReportHistory();
    public void EndTurn() => _owner.MainHudEndTurn();
    public void OpenInternalAffairs() => _owner.MainHudOpenInternalAffairs();
    public void OpenMilitary() => _owner.MainHudOpenMilitary();
    public void OpenMove() => _owner.MainHudOpenMove();
    public void OpenSearch() => _owner.MainHudOpenSearch();
    public void OpenMerchant() => _owner.MainHudOpenMerchant();
    public void OpenDiplomacy() => _owner.MainHudOpenDiplomacy();
    public void OpenSpy() => _owner.MainHudOpenSpy();
    public void OpenPersonnel() => _owner.MainHudOpenPersonnel();
    public void OpenAdvisor() => _owner.MainHudOpenAdvisor();
    public void OpenCivil() => _owner.MainHudOpenCivil();
    public void OpenAttack() => _owner.MainHudOpenAttack();
    public void OpenView() => _owner.MainHudOpenView();
    public bool CanClaimExiledCity => _owner.MainHudCanClaimExiledCity;
    public void ClaimExiledCity() => _owner.MainHudClaimExiledCity();
    public bool CanMoveExiledRuler => _owner.MainHudCanMoveExiledRuler;
    public void MoveExiledRuler() => _owner.MainHudMoveExiledRuler();
    public void OpenStrategicMap() => _owner.MainHudOpenStrategicMap();
    public void FocusOwnedCity(int cityId) => _owner.MainHudFocusOwnedCity(cityId);
    public bool SelectCityById(int cityId) => _owner.MainHudSelectCityById(cityId);
    public void ShowStrategicMapSelection(StrategicMapSelectionRequest request) =>
        _owner.MainHudShowStrategicMapSelection(request);
    public void OpenTestCapture() => _owner.MainHudOpenTestCapture();
    public void AddTestBattleEquipment() => _owner.MainHudAddTestBattleEquipment();
    public void AddTestEngineers() => _owner.MainHudAddTestEngineers();
    public void UpgradeTestBowWorkshop() => _owner.MainHudUpgradeTestBowWorkshop();
    public void UpgradeTestHorsePasture() => _owner.MainHudUpgradeTestHorsePasture();
    public void TriggerTestCaravanRoadBattle() => _owner.MainHudTriggerTestCaravanRoadBattle();
    public void ForceTestSurrender() => _owner.MainHudForceTestSurrender();
    public void CycleTestCityOwner() => _owner.MainHudCycleTestCityOwner();

    public Control CreateOverlay(string scenePath, Action closeAction)
    {
        var dialog = GD.Load<PackedScene>(scenePath).Instantiate<Control>();
        dialog.Visible = false;
        Node parent = _owner;
        if (_owner.MainHudOverlayParent != null)
        {
            parent = _owner.MainHudOverlayParent;
        }

        parent.AddChild(dialog);
        return dialog;
    }

    public void PopupDialog(Control? dialog) => _owner.MainHudPopupDialog(dialog);

    public void CloseOverlay(Action closeAction)
    {
        _owner.MainHudPlayUiClickSfx();
        closeAction();
    }

    public void BringOverlayToFront(CanvasItem? item) => _owner.MainHudMoveToFront(item);
}
