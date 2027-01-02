using Godot;
using ThreeKingdom.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using static ThreeKingdom.Battle.BattleBalanceSettings;
using static ThreeKingdom.Battle.BattleUnitTypes;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private Label? _resultHeadline;
    private Label? _resultDetail;
    private Label? _resultHint;
    private Tween? _resultReveal;
    private bool _showingSettledResult;

    private void PresentBattleResult(string message, bool animate)
    {
        if (_battleResultOverlay == null || _battleResultLabel == null) return;
        var panel = _battleResultOverlay.GetNode<Control>("ResultPanel");
        if (_resultHeadline == null)
        {
            panel.OffsetLeft = -380;
            panel.OffsetRight = 380;
            panel.OffsetTop = -158;
            panel.OffsetBottom = 158;
            var stack = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            stack.AddThemeConstantOverride("separation", 10);
            _battleResultLabel.GetParent().AddChild(stack);
            Label Row(int size, string color)
            {
                var row = new Label
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                row.AddThemeFontSizeOverride("font_size", size);
                row.AddThemeColorOverride("font_color", new Color(color));
                row.AddThemeConstantOverride("outline_size", 3);
                stack.AddChild(row);
                return row;
            }
            _resultHeadline = Row(38, "ffdc8a");
            stack.AddChild(new HSeparator());
            _battleResultLabel.Reparent(stack, false);
            _battleResultLabel.AddThemeFontSizeOverride("font_size", 22);
            _resultDetail = Row(20, "f4c38c");
            _resultHint = Row(17, "c7bda7");
        }

        // The victory/draw line is already localized by the result rules.
        var lines = message.Split('\n');
        var headlineIndex = lines.Length >= 3 ? 1 : 0;
        _resultHeadline.Text = lines[headlineIndex];
        _battleResultLabel.Text = string.Join("\n", lines.Skip(headlineIndex + 1));
        _battleResultOverlay.Visible = true;
        if (!animate) return;
        _resultDetail!.Text = headlineIndex == 1 && _exitCards.Count > 0 ? _lastExit : "";
        _resultDetail.Visible = _resultDetail.Text.Length > 0;
        _resultHint!.Visible = false;
        _resultReveal?.Kill();
        _battleResultOverlay.Modulate = new Color(1, 1, 1, 0);
        panel.PivotOffset = panel.Size / 2;
        panel.Scale = Vector2.One * 0.93f;
        _resultReveal = _battleResultOverlay.CreateTween();
        if (_exitCards.Count > 0) _resultReveal.TweenInterval(0.68);
        _resultReveal.TweenProperty(_battleResultOverlay, "modulate:a", 1f, 0.28);
        _resultReveal.Parallel().TweenProperty(panel, "scale", Vector2.One, 0.32)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private void RefreshBattleResultState()
    {
        if (_showingSettledResult) return;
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
        PresentBattleResult(resultMessage, !wasFinished);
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

        var teamAHasBattleTeam = _activeCampaign?.IsCaravanEscortBattle == true
            ? HasActiveCaravanBattleTeam(isDefender: false)
            : HasActiveBattleTeam(isDefender: false);
        var teamBHasBattleTeam = _activeCampaign?.IsCaravanEscortBattle == true
            ? HasActiveCaravanBattleTeam(isDefender: true)
            : HasActiveBattleTeam(isDefender: true);
        if (!teamBHasBattleTeam && PalaceStrength() > 0)
        {
            teamBHasBattleTeam = true;
            if (teamAHasBattleTeam && _activeCampaign is { Stage: CampaignStage.CityBattle } campaign &&
                ScenarioType != BattleScenarioType.PalaceDefense && !_palaceTransitionPending)
            {
                campaign.PalaceLastStand = true;
                _palaceTransitionPending = true;
                Callable.From(EnterPalaceBattle).CallDeferred();
            }
        }
        if (!teamAHasBattleTeam && !teamBHasBattleTeam)
        {
            resultMessage = string.Join('\n',
                BattleText("ui.battle.result_finished", "Battle Finished"),
                BattleText("ui.battle.result_draw", "Draw"),
                IsStandardFieldBattle
                    ? BattleText("ui.battle.field_draw", "Neither side has combat units left on the field.")
                    : BattleText("ui.battle.result_both_no_officer_teams", "Both sides have no officer-led battle teams."));
            return true;
        }

        if (!teamAHasBattleTeam || !teamBHasBattleTeam)
        {
            var winnerName = FormatTeamName(teamAHasBattleTeam ? TeamAInfo.Name : TeamBInfo.Name);
            var defeatedName = FormatTeamName(teamAHasBattleTeam ? TeamBInfo.Name : TeamAInfo.Name);
            resultMessage = string.Join('\n',
                BattleText("ui.battle.result_finished", "Battle Finished"),
                BattleFormat("ui.battle.result_victory", "{0} Victory", winnerName),
                IsStandardFieldBattle
                    ? BattleFormat("ui.battle.field_eliminated", "{0} has no combat units left on the field.", defeatedName)
                    : BattleFormat("ui.battle.result_no_officer_teams", "{0} has no officer-led battle teams remaining.", defeatedName));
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

    private bool IsStandardFieldBattle => ScenarioType == BattleScenarioType.FieldBattle &&
        _activeCampaign?.IsCaravanEscortBattle != true;

    private static bool IsFieldCombatUnit(BattleOccupantInfo unit) =>
        unit.Category == CategoryUnit && unit.HitPoints > 0 && unit.TroopCount > 0 &&
        unit.TroopType is TroopInfantry or TroopSpearman or TroopArcher or TroopCrossbow or TroopCavalry or TroopGuard;

    private bool HasActiveBattleTeam(bool isDefender)
    {
        // Count hidden troops too. The occupancy index drops departed and destroyed units.
        bool field = IsStandardFieldBattle;
        return _occupantsByGrid.Values
            .SelectMany(static occupants => occupants)
            .Any(occupant => IsDefenderTeam(occupant) == isDefender &&
                             (field ? IsFieldCombatUnit(occupant) :
                                IsGeneralCountedPiece(occupant.Category, occupant.OfficerName)));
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

        return IsStandardFieldBattle && outpostGrids.Count == 3 && outpostGrids.All(grid =>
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
