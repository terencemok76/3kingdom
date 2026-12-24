using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private void RefreshBattleResultState()
    {
        if (!TryBuildBattleResultMessage(out var resultMessage))
        {
            _isBattleFinished = false;
            if (_battleResultOverlay != null)
            {
                _battleResultOverlay.Visible = false;
            }
            // Step controls own the button state until a drill or debug turn starts.
            if (_endTurnButton != null && !IsStandaloneBattleAiTest && !IsDebugAiStepMode)
            {
                _endTurnButton.Disabled = false;
            }
            return;
        }

        var wasFinished = _isBattleFinished;
        _isBattleFinished = true;
        CloseTurnReview();
        if (_drillAction != null) _drillAction.Visible = false;
        if (_aiRoundStatusLabel != null) _aiRoundStatusLabel.Text = string.Empty;
        HideCommandMenu();
        CancelCommandAction(clearSelection: false);
        if (_battleResultLabel != null)
        {
            _battleResultLabel.Text = resultMessage;
        }
        if (_battleResultOverlay != null)
        {
            _battleResultOverlay.Visible = true;
        }
        if (_endTurnButton != null)
        {
            _endTurnButton.Disabled = true;
        }
        if (!wasFinished)
        {
            AppendBattleLog("Battle", "Result", resultMessage.Replace('\n', ' '));
            if (IsCampaignMonthLimitReached)
            {
                QueueCampaignReturnToGameplayAfterMonthLimitResult();
            }
            else if (!IsStandaloneMonthLimitReached)
            {
                HandleCampaignBattleFinished();
            }
        }
    }

    private bool TryBuildBattleResultMessage(out string resultMessage)
    {
        resultMessage = string.Empty;
        if (IsCampaignMonthLimitReached && _activeCampaign != null)
        {
            var nextMonth = new DateTime(_activeCampaign.CurrentYear, _activeCampaign.CurrentMonth, 1).AddMonths(1);
            resultMessage = string.Join('\n',
                BattleText("ui.battle.result_month_paused", "Battle Paused"),
                BattleFormat(
                    "ui.battle.result_continue_next_month",
                    "This campaign will continue in {0}/{1:00}.",
                    nextMonth.Year,
                    nextMonth.Month));
            return true;
        }

        if (IsStandaloneMonthLimitReached)
        {
            var nextMonth = new DateTime(_battleDateYear, _battleDateMonth, 1).AddMonths(1);
            resultMessage = string.Join('\n',
                BattleText("ui.battle.result_month_paused", "Battle Paused"),
                BattleFormat(
                    "ui.battle.result_continue_test_next_month",
                    "This test reached the month limit. Restart it to continue in {0}/{1:00}.",
                    nextMonth.Year,
                    nextMonth.Month));
            return true;
        }

        if (_mapData == null)
        {
            return false;
        }

        if (_activeCampaign?.IsCaravanEscortBattle == true)
        {
            if (HasCaravanEscortDeliveryCompleted())
            {
                resultMessage = string.Join('\n',
                    BattleText("ui.battle.result_finished", "Battle Finished"),
                    BattleText("ui.battle.caravan_arrived_result", "The convoy reached the destination city."));
                return true;
            }

            if (!HasActiveCaravanBattleTeam(isDefender: true) && HasCaravanTransportTeamReturnedToSource())
            {
                resultMessage = string.Join('\n',
                    BattleText("ui.battle.result_finished", "Battle Finished"),
                    BattleText("ui.battle.caravan_returned_result", "Transport returned to the source city."));
                return true;
            }
        }

        var teamAHasOfficerBattleTeam = _activeCampaign?.IsCaravanEscortBattle == true
            ? HasActiveCaravanBattleTeam(isDefender: false)
            : HasActiveOfficerBattleTeam(isDefender: false);
        var teamBHasOfficerBattleTeam = _activeCampaign?.IsCaravanEscortBattle == true
            ? HasActiveCaravanBattleTeam(isDefender: true)
            : HasActiveOfficerBattleTeam(isDefender: true);
        if (!teamAHasOfficerBattleTeam && !teamBHasOfficerBattleTeam)
        {
            resultMessage = string.Join('\n',
                BattleText("ui.battle.result_finished", "Battle Finished"),
                BattleText("ui.battle.result_draw", "Draw"),
                BattleText("ui.battle.result_both_no_officer_teams", "Both sides have no officer-led battle teams."));
            return true;
        }

        if (!teamAHasOfficerBattleTeam || !teamBHasOfficerBattleTeam)
        {
            var winnerName = FormatTeamName(teamAHasOfficerBattleTeam ? TeamAInfo.Name : TeamBInfo.Name);
            var defeatedName = FormatTeamName(teamAHasOfficerBattleTeam ? TeamBInfo.Name : TeamAInfo.Name);
            resultMessage = string.Join('\n',
                BattleText("ui.battle.result_finished", "Battle Finished"),
                BattleFormat("ui.battle.result_victory", "{0} Victory", winnerName),
                BattleFormat("ui.battle.result_no_officer_teams", "{0} has no officer-led battle teams remaining.", defeatedName));
            return true;
        }

        if (_attackerOutpostVictorySecured)
        {
            resultMessage = string.Join('\n',
                BattleText("ui.battle.result_finished", "Battle Finished"),
                BattleFormat("ui.battle.result_victory", "{0} Victory", FormatTeamName(TeamAInfo.Name)),
                BattleText("ui.battle.result_outpost_victory", "All defense outposts are occupied and held."));
            return true;
        }

        return false;
    }

    private bool HasActiveOfficerBattleTeam(bool isDefender)
    {
        return _occupantsByGrid.Values
            .SelectMany(static occupants => occupants)
            .Any(occupant => IsDefenderTeam(occupant) == isDefender &&
                             IsGeneralCountedPiece(occupant.Category, occupant.OfficerName));
    }

    private bool HasActiveCaravanBattleTeam(bool isDefender)
    {
        return _occupantsByGrid.Values
            .SelectMany(static occupants => occupants)
            .Any(occupant => IsDefenderTeam(occupant) == isDefender && occupant.CampaignTeamId > 0);
    }

    private bool DoesAttackerHoldAllDefenseOutposts()
    {
        if (_mapData?.ScenarioDefinition.ScenarioType != BattleScenarioType.FieldBattle)
        {
            return false;
        }

        var outpostGrids = new List<Vector2I>();
        for (var y = 0; y < BattleMapData.Height; y++)
        {
            for (var x = 0; x < BattleMapData.Width; x++)
            {
                var cell = _mapData.GetCell(x, y);
                if (cell.IsDefenseOutpost)
                {
                    outpostGrids.Add(cell.Grid);
                }
            }
        }

        return outpostGrids.Count > 0 && outpostGrids.All(grid =>
            _mapData.GetCell(grid.X, grid.Y).DefenseOutpostOwner == BattleOutpostOwner.Attacker);
    }

    private static bool IsDefenderTeam(BattleOccupantInfo occupant)
    {
        return IsDefenderTeamName(occupant.TeamName);
    }

    private static bool IsDefenderTeamName(string teamName)
    {
        return BattleTeamIdentity.IsDefender(teamName);
    }

    private void ConfirmAttackerOutpostVictoryAtTurnEnd()
    {
        if (_currentTurnSide == BattleTurnSide.TeamB && DoesAttackerHoldAllDefenseOutposts())
        {
            _attackerOutpostVictorySecured = true;
        }
    }





}
