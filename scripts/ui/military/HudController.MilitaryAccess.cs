using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    internal TurnManager? MilitaryTurnManager => _turnManager;
    internal CommandResolver? MilitaryCommandResolver => _commandResolver;
    internal LocalizationService? MilitaryLocalization => _localization;
    internal CityData? MilitarySelectedCity => _selectedCity;
    internal Control? MilitaryOverlayParent => GetNodeOrNull<Control>("Root");

    internal void MilitaryPopupDialog(Window? dialog) => PopupDialogUsingSceneSize(dialog);
    internal void MilitaryPopupDialog(Control? dialog) => ShowOverlay(dialog);
    internal void MilitaryBringOverlayToFront(CanvasItem? item) => item?.MoveToFront();

    internal void MilitaryPlayUiClickSfx() => PlayUiClickSfx();

    internal void MilitaryAddLog(string message, bool isPlayerRelated = false) => AddLog(message, isPlayerRelated);

    internal void MilitaryShowAdvisorMessage(OfficerData? advisor, string speakerRole, string advice) =>
        _advisorUiController?.ShowContextualAdvice(advisor, speakerRole, advice);

    internal void MilitaryShowOfficerSelectorDialog(
        string title,
        List<int> candidateOfficerIds,
        OfficerSelectorPrimaryStat primaryStat,
        System.Action<int> confirmedAction,
        System.Func<string>? titleFactory = null) =>
        ShowOfficerSelectorDialog(title, candidateOfficerIds, primaryStat, confirmedAction, titleFactory: titleFactory);

    internal List<int> MilitaryGetAvailableOfficerIdsForOrder() => GetAvailableOfficerIdsForOrder().ToList();

    internal CommandResult MilitaryExecutePlayerCommand(
        CommandType commandType,
        int? targetCityId = null,
        int troopsToSend = 0,
        List<int>? officerIds = null,
        TroopType recruitTroopType = TroopType.Infantry) =>
        ExecutePlayerCommand(commandType, targetCityId: targetCityId, troopsToSend: troopsToSend, officerIds: officerIds, recruitTroopType: recruitTroopType);

    internal string MilitaryGetCommandName(CommandType commandType) => GetCommandName(commandType);
    internal string MilitaryGetTroopTypeDisplayName(TroopType troopType) => GetTroopTypeDisplayName(troopType);
    internal void MilitaryConfigureCompactOfficerTableColumns(Tree tree, bool includeCheck, bool includeAppointments = false) =>
        ConfigureCompactOfficerTableColumns(tree, includeCheck: includeCheck, includeAppointments: includeAppointments);

    internal void MilitaryPopulateCompactOfficerTableRow(TreeItem row, OfficerData officer, int rowIndex, bool includeCheck, bool includeAppointments = false) =>
        PopulateCompactOfficerTableRow(row, officer, rowIndex, includeCheck: includeCheck, includeAppointments: includeAppointments);
    internal List<int> MilitaryGetCheckedTreeMetadataIds(Tree? tree) => GetCheckedTreeMetadataIds(tree).ToList();
    internal CommandResult MilitaryExecuteMoveCommand(int targetCityId, TroopAllocationData troopAllocation, int gold, int food, int horses, int wood, int metal, int stone, int parts, SiegeEngineAllocationData siegeEngineAllocation, List<int> officerIds, List<int> captiveOfficerIds) =>
        ExecutePlayerCommand(CommandType.Move, targetCityId: targetCityId, troopsToSend: troopAllocation.Total, troopAllocation: troopAllocation, goldToSend: gold, foodToSend: food, horsesToSend: horses, woodToSend: wood, metalToSend: metal, stoneToSend: stone, partsToSend: parts, siegeEngineAllocation: siegeEngineAllocation, officerIds: officerIds, captiveOfficerIds: captiveOfficerIds);
    internal CommandResult MilitaryExecuteAttackCommand(int targetCityId, int troops, int gold, int food, List<AttackOfficerDeploymentData> deployments, BattleSupportDeploymentData battleSupport, List<int> officerIds, DefenderBattlePlan? defenderBattlePlanOverride = null) =>
        ExecutePlayerCommand(CommandType.Attack, targetCityId: targetCityId, troopsToSend: troops, goldToSend: gold, foodToSend: food, attackOfficerDeployments: deployments, battleSupport: battleSupport, officerIds: officerIds, defenderBattlePlanOverride: defenderBattlePlanOverride);
    internal string MilitaryGetLocalizedResultMessage(CommandResult result) => GetLocalizedResultMessage(result);
    internal void MilitaryContinuePendingAttackResolution() => ContinuePendingAttackResolution();
    internal bool MilitaryIsResolvingEndTurn() => _isResolvingEndTurn;
    internal Texture2D? MilitaryBuildOfficerPortraitTexture(int officerId) => BuildOfficerPortraitTexture(officerId);
    internal string MilitaryBuildOfficerDetailText(OfficerData officer) => BuildOfficerDetailText(officer);
    internal string MilitaryGetPortraitLabel() => _localization?.T("ui.portrait") ?? "Portrait";
    internal void MilitaryShowStrategicMapSelection(StrategicMapSelectionRequest request) =>
        _mainHudUiController?.ShowStrategicMapSelection(request);

    internal void MilitaryApplyCommandButtonTheme(Button button)
    {
        if (MainHudViewButton != null)
        {
            CopyButtonTheme(MainHudViewButton, button);
        }
    }
}
