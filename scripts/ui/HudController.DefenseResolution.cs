using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private readonly Queue<string> _allianceReinforcementResponseQueue = new();
    private readonly Queue<string> _playerAllianceResultQueue = new();
    private int _campaignWaitingForAllianceResponse;
    private Control? _allianceReinforcementResponseDialog;
    private Control? _playerAllianceResultDialog;
    private Control? _officerContactResultDialog;

    private static string FormatSignedNumber(int value) => value > 0 ? $"+{value:N0}" : value.ToString("N0");

    private void ResolveEndTurnPendingCommands()
    {
        if (_turnManager == null || _commandResolver == null || _localization == null)
        {
            return;
        }

        var world = _turnManager.World;
        if (world == null)
        {
            return;
        }

        _isResolvingEndTurn = true;
        var activeSchedules = world.InternalAffairsSchedules
            .Where(schedule => schedule.State == InternalAffairsScheduleState.Active)
            .ToList();
        var playerFactionId = _turnManager.GetPlayerFactionId();
        var pendingResults = _commandResolver.ResolveInternalAffairsSchedules();
        _pendingAuthorityBlockNotices.Clear();
        foreach (var notice in pendingResults.Where(result => result.IsAuthorityBlockedNotice))
        {
            var prefect = world.GetOfficer(notice.AuthorityNoticeOfficerId);
            _pendingAuthorityBlockNotices.Add((GetLocalizedResultMessage(notice), notice.AuthorityNoticeOfficerId,
                prefect != null ? _localization.GetOfficerName(prefect) : string.Empty));
        }
        for (var index = 0; index < pendingResults.Count; index += 1)
        {
            var isPlayerRelated = pendingResults[index].IsPlayerRelated ??
                (index < activeSchedules.Count && IsPlayerRelatedInternalAffairsSchedule(activeSchedules[index], playerFactionId));
            AddLog(GetLocalizedResultMessage(pendingResults[index]), isPlayerRelated,
                godModeOnly: pendingResults[index].IsLogisticsOrder && !isPlayerRelated);
            CheckFactionEliminations();
        }

        _pendingNonAttackResolutionQueue.Clear();
        _pendingNonAttackResolutionQueue.AddRange(_turnManager.GetPendingCommandsExceptAttackInResolutionOrder());
        ContinuePendingNonAttackResolution();
    }

    private void ContinuePendingNonAttackResolution()
    {
        if (!_isResolvingEndTurn || _turnManager?.World == null || _commandResolver == null || _localization == null)
        {
            return;
        }

        if (HasQueuedFactionOutcomes())
        {
            Callable.From(ShowNextFactionOutcomeIfPossible).CallDeferred();
            return;
        }

        var playerFactionId = _turnManager.GetPlayerFactionId();
        while (_pendingNonAttackResolutionQueue.Count > 0)
        {
            var pendingCommand = _pendingNonAttackResolutionQueue[0];
            _pendingNonAttackResolutionQueue.RemoveAt(0);
            if (ShouldPromptForPlayerDiplomacyProposal(pendingCommand))
            {
                _diplomacyUiController?.ShowProposalDialog(pendingCommand);
                return;
            }

            // A successful hire moves the target before the result is logged.
            // Capture relevance first so losing a player officer remains visible.
            var isPlayerRelated = IsPlayerRelatedPendingCommand(pendingCommand, playerFactionId);
            var isForeignSecret = SpyLogVisibilityRules.IsForeignSecretAction(pendingCommand, playerFactionId);
            var targetOfficerBefore = _turnManager.World.GetOfficer(pendingCommand.TargetOfficerId);
            var targetCityBefore = _turnManager.World.GetCity(pendingCommand.TargetCityId > 0
                ? pendingCommand.TargetCityId : targetOfficerBefore?.CityId ?? 0);
            var targetsPlayer = isForeignSecret && targetCityBefore?.OwnerFactionId == playerFactionId;
            var oldGold = targetCityBefore?.Gold ?? 0;
            var oldFood = targetCityBefore?.Food ?? 0;
            var oldDefense = targetCityBefore?.Defense ?? 0;
            var oldCityLoyalty = targetCityBefore?.Loyalty ?? 0;
            var oldOfficerLoyalty = targetOfficerBefore?.Loyalty ?? 0;
            var oldOfficerIds = targetsPlayer && pendingCommand.SpyActionType == SpyActionType.Assassination
                ? targetCityBefore!.OfficerIds.ToArray() : System.Array.Empty<int>();
            var result = _commandResolver.ResolvePendingCommand(pendingCommand);
            if (!(pendingCommand.Type == CommandType.Move && pendingCommand.IsTraveling))
            {
                _turnManager.World.PendingCommands.Remove(pendingCommand);
            }
            if (isForeignSecret)
            {
                AddLog(GetLocalizedResultMessage(result), isPlayerRelated, godModeOnly: true);
                if (targetsPlayer && targetCityBefore != null)
                {
                    var cityName = _localization.GetCityName(targetCityBefore);
                    var effectKey = SpyLogVisibilityRules.GetVisibleEffectKey(pendingCommand, result, true);
                    if (effectKey == "log.foreign_spy_damage")
                        AddLog(_localization.Format(effectKey, cityName, System.Math.Max(0, oldGold - targetCityBefore.Gold), System.Math.Max(0, oldFood - targetCityBefore.Food), System.Math.Max(0, oldDefense - targetCityBefore.Defense)), true);
                    else if (effectKey == "log.foreign_spy_unrest")
                        AddLog(_localization.Format(effectKey, cityName, System.Math.Max(0, oldCityLoyalty - targetCityBefore.Loyalty)), true);
                    else if (effectKey == "log.foreign_spy_loyalty" && targetOfficerBefore != null)
                        AddLog(_localization.Format(effectKey, cityName, _localization.GetOfficerName(targetOfficerBefore), System.Math.Max(0, oldOfficerLoyalty - targetOfficerBefore.Loyalty)), true);
                    else if (effectKey == "log.foreign_spy_death")
                    {
                        var victim = oldOfficerIds.Where(id => !targetCityBefore.OfficerIds.Contains(id)).Select(_turnManager.World.GetOfficer)
                            .FirstOrDefault(officer => officer != null && officer.IsDead && officer.DeathYear == _turnManager.World.Year);
                        AddLog(_localization.Format(effectKey, cityName, victim != null ? _localization.GetOfficerName(victim) : _localization.T("ui.unknown")), true);
                    }
                    if (result.SpyExposed)
                    {
                        var spy = _turnManager.World.GetOfficer(pendingCommand.OfficerIds.FirstOrDefault());
                        AddLog(_localization.Format("log.foreign_spy_detected", cityName,
                            _localization.GetFactionName(_turnManager.World, pendingCommand.ActorFactionId),
                            spy != null ? _localization.GetOfficerName(spy) : _localization.T("ui.unknown")), true);
                    }
                }
            }
            else AddLog(GetLocalizedResultMessage(result), isPlayerRelated,
                godModeOnly: pendingCommand.Type == CommandType.Move && pendingCommand.ActorFactionId != playerFactionId);
            if (result.ActiveBattleCampaignId > 0)
            {
                _turnManager.World.IsBattleResolutionPhase = true;
                _turnManager.World.ResumeAttackResolutionAfterCampaign = true;
                LaunchCampaignBattle(result.ActiveBattleCampaignId);
                return;
            }
            CheckFactionEliminations();
            if (HasQueuedFactionOutcomes())
            {
                return;
            }
            if ((pendingCommand.Type == CommandType.ContactOfficer || pendingCommand.Type == CommandType.Spy && pendingCommand.SpyActionType == SpyActionType.RecruitCovertOfficer) && pendingCommand.ActorFactionId == playerFactionId)
            {
                ShowOfficerContactResult(result, pendingCommand.TargetOfficerId);
                return;
            }
            if (QueuePlayerAllianceResultNotification(pendingCommand, result, playerFactionId))
            {
                return;
            }
            if (_personnelUiController?.HasPendingPlayerSuccession() == true)
            {
                _personnelUiController.ShowSuccessionDialog();
                return;
            }
        }

        _pendingAttackResolutionQueue.Clear();
        _pendingAttackResolutionQueue.AddRange(_turnManager.GetPendingCommandsOfType(CommandType.Attack));
        ContinuePendingAttackResolution();
    }

    private void ShowOfficerContactResult(CommandResult result, int officerId)
    {
        if (_officerContactResultDialog != null) return;
        _officerContactResultDialog = GD.Load<PackedScene>(FactionOutcomeDialogScenePath).Instantiate<Control>();
        var overlayRoot = GetNodeOrNull<Control>("Root") as Node ?? this;
        overlayRoot.AddChild(_officerContactResultDialog);
        _officerContactResultDialog.GetNode<Label>("Center/OutcomePanel/Root/Header/TitleLabel").Text =
            _localization?.T("ui.officer_contact_result_title") ?? "Officer Contact";
        var content = _officerContactResultDialog.GetNode<VBoxContainer>("Center/OutcomePanel/Root/Body/Content");
        var messageLabel = content.GetNode<Label>("MessageLabel");
        messageLabel.Text = GetLocalizedResultMessage(result);
        messageLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var responseRow = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        responseRow.AddThemeConstantOverride("separation", 18);
        content.AddChild(responseRow);
        content.MoveChild(responseRow, 0);
        var portraitFrame = new PanelContainer { CustomMinimumSize = new Vector2(110, 140) };
        responseRow.AddChild(portraitFrame);
        var portrait = new TextureRect
        {
            Texture = BuildOfficerPortraitTexture(officerId),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(110, 140)
        };
        portraitFrame.AddChild(portrait);
        if (portrait.Texture == null)
        {
            var officer = _turnManager?.World?.GetOfficer(officerId);
            portraitFrame.AddChild(new Label
            {
                Text = officer != null ? _localization?.GetOfficerName(officer) ?? officer.Name : _localization?.T("ui.unknown") ?? "Unknown",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        }
        messageLabel.Reparent(responseRow, false);
        var acknowledgeButton = _officerContactResultDialog.GetNode<Button>("Center/OutcomePanel/Root/Body/Content/ButtonRow/AcknowledgeButton");
        acknowledgeButton.Text = _localization?.T("ui.acknowledge") ?? "Acknowledge";
        acknowledgeButton.Pressed += CloseOfficerContactResult;
        _officerContactResultDialog.Visible = true;
        _officerContactResultDialog.MoveToFront();
    }

    private void CloseOfficerContactResult()
    {
        if (_officerContactResultDialog == null) return;
        _officerContactResultDialog.QueueFree();
        _officerContactResultDialog = null;
        Callable.From(ContinuePendingNonAttackResolution).CallDeferred();
    }

    private bool ShouldPromptForPlayerDiplomacyProposal(PendingCommandData pendingCommand)
    {
        if (_turnManager == null)
        {
            return false;
        }

        return pendingCommand.Type == CommandType.Diplomacy &&
               pendingCommand.ActorFactionId != _turnManager.GetPlayerFactionId() &&
               pendingCommand.TargetFactionId == _turnManager.GetPlayerFactionId() &&
               pendingCommand.DiplomacyActionType is DiplomacyActionType.Alliance or DiplomacyActionType.Truce or DiplomacyActionType.Gift or DiplomacyActionType.Demand or DiplomacyActionType.BreakPact;
    }

    private bool QueuePlayerAllianceResultNotification(
        PendingCommandData pendingCommand,
        CommandResult result,
        int playerFactionId)
    {
        if (_localization == null ||
            pendingCommand.Type != CommandType.Diplomacy ||
            (pendingCommand.DiplomacyActionType != DiplomacyActionType.Alliance &&
             !(pendingCommand.DiplomacyActionType == DiplomacyActionType.Truce && result.PlayerOrdersWithdrawn)) ||
            pendingCommand.ActorFactionId != playerFactionId)
        {
            return false;
        }

        _playerAllianceResultQueue.Enqueue(GetLocalizedResultMessage(result));
        ShowNextPlayerAllianceResult();
        return true;
    }

    private void ShowNextPlayerAllianceResult()
    {
        if (_playerAllianceResultDialog != null || _playerAllianceResultQueue.Count == 0)
        {
            return;
        }

        _playerAllianceResultDialog = GD.Load<PackedScene>(FactionOutcomeDialogScenePath).Instantiate<Control>();
        var overlayRoot = GetNodeOrNull<Control>("Root") as Node ?? this;
        overlayRoot.AddChild(_playerAllianceResultDialog);
        _playerAllianceResultDialog.GetNode<Label>("Center/OutcomePanel/Root/Header/TitleLabel").Text =
            _localization?.T("ui.pact_result") ?? "Treaty result";
        _playerAllianceResultDialog.GetNode<Label>("Center/OutcomePanel/Root/Body/Content/MessageLabel").Text =
            _playerAllianceResultQueue.Dequeue();
        var acknowledgeButton = _playerAllianceResultDialog.GetNode<Button>("Center/OutcomePanel/Root/Body/Content/ButtonRow/AcknowledgeButton");
        acknowledgeButton.Text = _localization?.T("ui.acknowledge") ?? "Acknowledge";
        acknowledgeButton.Pressed += ClosePlayerAllianceResult;
        _playerAllianceResultDialog.Visible = true;
    }

    private void ClosePlayerAllianceResult()
    {
        if (_playerAllianceResultDialog == null)
        {
            return;
        }

        _playerAllianceResultDialog.QueueFree();
        _playerAllianceResultDialog = null;
        if (_playerAllianceResultQueue.Count > 0)
        {
            Callable.From(ShowNextPlayerAllianceResult).CallDeferred();
            return;
        }

        Callable.From(ContinuePendingNonAttackResolution).CallDeferred();
    }

    private void ContinuePendingAttackResolution()
    {
        if (!_isResolvingEndTurn || _turnManager?.World == null || _commandResolver == null)
        {
            return;
        }

        if (HasQueuedFactionOutcomes())
        {
            Callable.From(ShowNextFactionOutcomeIfPossible).CallDeferred();
            return;
        }

        var world = _turnManager.World;
        if (TryLaunchPlayerCampaignForCurrentMonth())
        {
            return;
        }

        while (_pendingAttackResolutionQueue.Count > 0)
        {
            var pendingCommand = _pendingAttackResolutionQueue[0];
            if (!world.PendingCommands.Contains(pendingCommand))
            {
                _pendingAttackResolutionQueue.RemoveAt(0);
                continue;
            }

            if (CommandDiplomacyRules.IsAttackBlockedByTreaty(world, pendingCommand))
            {
                _pendingAttackResolutionQueue.RemoveAt(0);
                var withdrawn = _commandResolver.ResolvePendingCommand(pendingCommand);
                if (pendingCommand.ActorFactionId == _turnManager.GetPlayerFactionId())
                    AddLog(GetLocalizedResultMessage(withdrawn), true);
                continue;
            }

            if (pendingCommand.IsAwaitingPrebattleSupport && !AiPlayerCampaignSupportRules.IsDeferredAttackValid(world, pendingCommand))
            {
                _pendingAttackResolutionQueue.RemoveAt(0);
                var cancelled = _commandResolver.ResolvePendingCommand(pendingCommand);
                AddLog(GetLocalizedResultMessage(cancelled), true);
                continue;
            }

            if (!pendingCommand.IsAwaitingPrebattleSupport && AiPlayerCampaignSupportRules.TryDeferAttackForPlayerSupport(world, pendingCommand))
            {
                _pendingAttackResolutionQueue.RemoveAt(0);
                AddLog(_localization!.Format("ui.battle.ai_support_wait", _localization.GetFactionName(world, pendingCommand.ActorFactionId)), true);
                continue;
            }
            if (pendingCommand.IsAwaitingPrebattleSupport && !AiPlayerCampaignSupportRules.IsDeferredResponseReady(world, pendingCommand))
            {
                _pendingAttackResolutionQueue.RemoveAt(0);
                continue;
            }
            if (pendingCommand.IsAwaitingPrebattleSupport && pendingCommand.PlayerSupportRequest is { Status: BattleInvitationStatus.Pending } deferredRequest &&
                !AiPlayerCampaignSupportRules.IsDeferredEnvoyAvailable(world, pendingCommand))
                deferredRequest.Status = BattleInvitationStatus.Declined;

            var sourceCity = world.GetCity(pendingCommand.SourceCityId);
            var targetCity = world.GetCity(pendingCommand.TargetCityId);
            if (sourceCity == null || targetCity == null)
            {
                _pendingAttackResolutionQueue.RemoveAt(0);
                var missingResult = _commandResolver.ResolvePendingCommand(pendingCommand);
                AddLog(GetLocalizedResultMessage(missingResult), IsPlayerRelatedPendingCommand(pendingCommand, _turnManager.GetPlayerFactionId()));
                CheckFactionEliminations();
                continue;
            }

            if (ShouldPromptForPlayerDefense(targetCity, pendingCommand))
            {
                _militaryUiController?.ShowDefenseAttackDialog(pendingCommand, targetCity, sourceCity);
                return;
            }

            pendingCommand.PlayerSupportRequest ??= AiPlayerCampaignSupportRules.CreatePrebattleRequest(world, pendingCommand, CampaignBattleSide.Defender);
            if (pendingCommand.PlayerSupportRequest is { Status: BattleInvitationStatus.Pending } supportRequest)
            {
                ShowAiPlayerSupportRequest(pendingCommand, supportRequest);
                return;
            }

            // Keep the pending command at the front of the queue while the
            // player chooses defenders.  Confirm Defense resumes this method;
            // only then is the same configured attack removed and resolved.
            _pendingAttackResolutionQueue.RemoveAt(0);
            var result = _commandResolver.ResolvePendingCommand(pendingCommand);
            if (result.ActiveBattleCampaignId > 0)
            {
                world.PendingCommands.Remove(pendingCommand);
                world.ResumeAttackResolutionAfterCampaign = true;
                world.IsBattleResolutionPhase = true;
                AddLog(GetLocalizedResultMessage(result), IsPlayerRelatedAttackCommand(sourceCity, targetCity));
                QueueAllianceReinforcementResponses(result.ActiveBattleCampaignId);
                return;
            }

            AddLog(GetLocalizedResultMessage(result), IsPlayerRelatedAttackCommand(sourceCity, targetCity));
            foreach (var followUpResult in result.FollowUpResults)
            {
                AddAiCapturedOfficerDispositionLog(followUpResult);
            }
            QueueCapturedRulerChangeOutcomes(
                result.CapturedOfficerIds,
                pendingCommand.ActorFactionId,
                result.AttackerRulerOfficerId,
                pendingCommand.SourceCityId,
                pendingCommand.TargetCityId,
                world.Year,
                world.Month);
            CheckFactionEliminations();
            if (HasQueuedFactionOutcomes())
            {
                return;
            }
            if (_personnelUiController?.HasPendingPlayerSuccession() == true)
            {
                _personnelUiController.ShowSuccessionDialog();
                return;
            }
        }

        FinishEndTurnResolution();
    }

    private void QueueAllianceReinforcementResponses(int campaignId)
    {
        if (_turnManager?.World == null || _localization == null)
        {
            LaunchCampaignBattle(campaignId);
            return;
        }
        var campaign = _turnManager.World.ActiveBattleCampaigns.FirstOrDefault(item => item.Id == campaignId);
        if (campaign == null)
        {
            LaunchCampaignBattle(campaignId);
            return;
        }
        foreach (var invitation in campaign.Invitations.Where(item => item.InviterFactionId == _turnManager.GetPlayerFactionId()))
        {
            var factionName = _localization.GetFactionName(_turnManager.World, invitation.InvitedFactionId);
            var order = BattleCampaignService.GetInvitationReinforcement(campaign, invitation);
            var source = order == null ? null : _turnManager.World.GetCity(order.SourceCityId);
            var message = invitation.Status == BattleInvitationStatus.Pending
                ? _localization.Format("log.alliance_response_pending", factionName, invitation.ResponseBattleDays)
                : invitation.Status == BattleInvitationStatus.Accepted && order != null
                ? _localization.Format("log.alliance_support_dispatched", factionName, source == null ? "?" : _localization.GetCityName(source), order.Teams.Sum(team => team.ActiveTroops), order.Gold, order.Food, order.RemainingBattleDays)
                : _localization.Format("log.alliance_reinforcement_unavailable", factionName);
            AddLog(message, isPlayerRelated: true);
            _allianceReinforcementResponseQueue.Enqueue(message);
        }
        _campaignWaitingForAllianceResponse = campaignId;
        ShowNextAllianceReinforcementResponse();
    }

    private void ShowNextAllianceReinforcementResponse()
    {
        if (_allianceReinforcementResponseDialog != null)
        {
            return;
        }

        if (_allianceReinforcementResponseQueue.Count == 0)
        {
            var campaignId = _campaignWaitingForAllianceResponse;
            _campaignWaitingForAllianceResponse = 0;
            LaunchCampaignBattle(campaignId);
            return;
        }

        _allianceReinforcementResponseDialog = GD.Load<PackedScene>(FactionOutcomeDialogScenePath).Instantiate<Control>();
        var overlayRoot = GetNodeOrNull<Control>("Root") as Node ?? this;
        overlayRoot.AddChild(_allianceReinforcementResponseDialog);
        _allianceReinforcementResponseDialog.GetNode<Label>("Center/OutcomePanel/Root/Header/TitleLabel").Text =
            _localization?.T("ui.alliance_reinforcement_response_title") ?? "Alliance Response";
        _allianceReinforcementResponseDialog.GetNode<Label>("Center/OutcomePanel/Root/Body/Content/MessageLabel").Text =
            _allianceReinforcementResponseQueue.Dequeue();
        var acknowledgeButton = _allianceReinforcementResponseDialog.GetNode<Button>("Center/OutcomePanel/Root/Body/Content/ButtonRow/AcknowledgeButton");
        acknowledgeButton.Text = _localization?.T("ui.acknowledge") ?? "Acknowledge";
        acknowledgeButton.Pressed += CloseAllianceReinforcementResponse;
        _allianceReinforcementResponseDialog.Visible = true;
    }

    private void CloseAllianceReinforcementResponse()
    {
        if (_allianceReinforcementResponseDialog == null)
        {
            return;
        }

        _allianceReinforcementResponseDialog.QueueFree();
        _allianceReinforcementResponseDialog = null;
        Callable.From(ShowNextAllianceReinforcementResponse).CallDeferred();
    }

    private bool ShouldPromptForPlayerDefense(CityData targetCity, PendingCommandData pendingCommand)
    {
        if (_turnManager?.World == null)
        {
            return false;
        }

        var playerFactionId = _turnManager.GetPlayerFactionId();
        if (targetCity.OwnerFactionId != playerFactionId)
        {
            return false;
        }

        if (targetCity.Troops <= 0 || targetCity.OfficerIds.Count == 0)
        {
            return false;
        }

        return pendingCommand.DefenderOfficerDeployments.Count == 0;
    }

    private void FinishEndTurnResolution()
    {
        if (_turnManager?.World == null || _localization == null)
        {
            return;
        }

        var world = _turnManager.World;
        world.PendingCommands.RemoveAll(command => command.Type == CommandType.Attack &&
            !(command.IsAwaitingPrebattleSupport && command.PlayerSupportRequest?.Status == BattleInvitationStatus.Pending));
        _isResolvingEndTurn = false;
        _pendingNonAttackResolutionQueue.Clear();
        if (_diplomacyUiController != null)
        {
            _diplomacyUiController.PendingProposalCommand = null;
        }
        if (_personnelUiController != null)
        {
            _personnelUiController.PendingSuccessionFactionId = -1;
        }
        _militaryUiController?.ResetAttackDialogState();

        var playerFactionId = _turnManager.GetPlayerFactionId();
        var cityOwnersBeforeMonth = world.Cities.ToDictionary(city => city.Id, city => city.OwnerFactionId);
        var awaitingReplies = world.ActiveBattleCampaigns.SelectMany(campaign => campaign.Invitations
            .Where(invitation => invitation.InviterFactionId == playerFactionId && invitation.Status == BattleInvitationStatus.Pending)
            .Select(invitation => (Campaign: campaign, Invitation: invitation))).ToList();
        var pendingPrewarReplies = world.PrewarAllianceRequests.Where(item => item.IsPending && item.InviterFactionId == playerFactionId).ToList();
        var activeQuests = world.Quests.Where(q => q.FactionId == playerFactionId && q.Status == QuestStatus.Active).ToList();
        var previousEdicts = world.ImperialCourt?.Edicts.Where(e => e.FactionId == playerFactionId)
            .ToDictionary(e => e.Id, e => e.Status);
        int previousRosterSize = world.Officers.Count;
        int previousLord = world.GetFaction(playerFactionId)?.RulerOfficerId ?? 0;
        _turnManager.AdvanceMonth();
        foreach (var recruit in world.Officers.Skip(previousRosterSize).Where(o => o.IsLocalGraduate &&
                     world.GetFaction(playerFactionId)?.OfficerIds.Contains(o.Id) == true))
        {
            if (world.GetCity(recruit.CityId) is not { } townCity) continue;
            string graduateName = _localization.GetOfficerName(recruit);
            string town = _localization.GetCityName(townCity);
            AddLog(_localization.IsTraditionalChinese ? $"地方舉薦　{graduateName} 在{town}入仕。" :
                $"Local appointment · {graduateName} enters service in {town}.", isPlayerRelated: true);
        }
        if (LocalOfficerIntake.Enabled(world) && world.GetFaction(playerFactionId) is { } realm &&
            world.GetOfficer(realm.RulerOfficerId) is { } currentLord)
        {
            bool chinese = _localization.IsTraditionalChinese;
            if (previousLord > 0 && previousLord != currentLord.Id && world.GetOfficer(previousLord)?.IsDead == true)
            {
                string successorName = _localization.GetOfficerName(currentLord);
                AddLog(chinese ? $"先主病逝，唯一合資格人選{successorName}繼位。" :
                    $"The ruler has died. {successorName}, the sole eligible successor, takes office.", isPlayerRelated: true);
            }
            if (world.Month == 1)
            {
                int eligible = OfficerSuccessionAndPrefectRules.GetSuccessionCandidates(world, realm, currentLord).Count;
                var exposed = world.Cities.Where(c => c.OwnerFactionId == playerFactionId &&
                    c.OfficerIds.Select(world.GetOfficer).OfType<OfficerData>().Count(o =>
                        o.CityId == c.Id && OfficerSuccessionAndPrefectRules.CanInherit(world, realm, o)) < 2)
                    .Select(c => _localization.GetCityName(c)).ToArray();
                string advice = eligible < 2
                    ? chinese ? "　宜招攬人才，避免全員出征。" : " Recruit officers and keep a deputy at home."
                    : "";
                if (exposed.Length > 0)
                    advice += chinese ? $"　可留守武將不足兩人：{string.Join("、", exposed)}。" :
                        $" Fewer than two available officers in {string.Join(", ", exposed)}.";
                AddLog((chinese ? $"歲首點名　可繼位武將 {eligible} 人。" :
                    $"Annual muster · Eligible successors {eligible}.") + advice, isPlayerRelated: true);
            }
        }
        if (CourtOfficeRules.ThisMonth(world, playerFactionId) is { } decree)
            AddLog(CourtOfficeRules.Outcome(world, _localization, decree), isPlayerRelated: true);
        foreach (var quest in activeQuests.Where(q => q.Status != QuestStatus.Active))
        {
            if (EdictRules.IsOrder(quest.Id)) continue;
            var outcome = quest.Status == QuestStatus.Completed ? QuestAchievements.Paid(_localization, quest.Reward, quest.ScoreEarned, quest.PrestigeEarned)
                : _localization.T("quest." + quest.Status);
            AddLog(_localization.T("quest." + quest.Id) + "  ·  " + outcome, isPlayerRelated: true);
        }
        foreach (var request in pendingPrewarReplies)
        {
            var name = _localization.GetFactionName(world, request.AllyFactionId);
            var result = world.PrewarAllianceRequests.Contains(request) && !request.IsPending
                ? "ui.campaign.invite_accepted" : "ui.campaign.invite_declined";
            AddLog(_localization.Format("ui.campaign.invite_response_message", name, _localization.T(result)), isPlayerRelated: true);
        }
        foreach (var (campaign, invitation) in awaitingReplies.Where(item => item.Invitation.Status is BattleInvitationStatus.Accepted or BattleInvitationStatus.Declined))
        {
            var name = _localization.GetFactionName(world, invitation.InvitedFactionId);
            var order = BattleCampaignService.GetInvitationReinforcement(campaign, invitation);
            var message = invitation.Status == BattleInvitationStatus.Accepted && order != null
                ? _localization.Format("log.campaign.envoy_accepted", name, order.Teams.Sum(team => team.ActiveTroops), order.Gold, order.Food, order.RemainingBattleDays)
                : _localization.Format("log.campaign.envoy_declined", name);
            AddLog(message, isPlayerRelated: true);
        }
        foreach (var notice in _turnManager.LoyaltyNotices)
        {
            bool relevant = notice.Faction == playerFactionId ||
                notice.Type == OfficerLoyalty.Kind.Defection && notice.Target == playerFactionId;
            AddLog(notice.Describe(world, _localization), isPlayerRelated: relevant, godModeOnly: !relevant);
        }
        _turnManager.LoyaltyNotices.Clear();
        foreach (var maintenance in _turnManager.ConsumeCovertMaintenanceEvents())
        {
            var officer = world.GetOfficer(maintenance.OfficerId);
            if (officer != null)
                AddLog(_localization.Format("ui.covert_maintenance_" + maintenance.Kind, _localization.GetOfficerName(officer)),
                    isPlayerRelated: maintenance.SponsorId == playerFactionId, godModeOnly: maintenance.SponsorId != playerFactionId);
        }
        foreach (var action in _turnManager.ConsumeCovertDiscordEvents())
        {
            var agent = world.GetOfficer(action.OfficerId);
            var target = world.GetOfficer(action.TargetId);
            if (agent != null && target != null)
            {
                var targetsPlayer = world.GetCity(target.CityId)?.OwnerFactionId == playerFactionId;
                AddLog(_localization.Format("ui.covert_discord_" + action.Kind, _localization.GetOfficerName(agent), _localization.GetOfficerName(target)),
                    isPlayerRelated: action.SponsorId == playerFactionId || targetsPlayer, godModeOnly: action.SponsorId != playerFactionId);
                if (action.SponsorId != playerFactionId && action.Kind == "exposed" && targetsPlayer)
                    AddLog(_localization.Format("log.foreign_covert_detected", _localization.GetOfficerName(agent), _localization.GetFactionName(world, action.SponsorId)), true);
            }
        }
        foreach (var action in _turnManager.ConsumeCovertCitySurrenderEvents())
        {
            var officer = world.GetOfficer(action.OfficerId);
            var city = world.GetCity(action.CityId);
            var officerName = officer != null ? _localization.GetOfficerName(officer) : _localization.T("ui.unknown");
            var cityName = city != null ? _localization.GetCityName(city) : _localization.T("ui.unknown");
            var message = _localization.Format("ui.covert_city_surrender_" + action.Kind, officerName, cityName);
            if (action.JoinedOfficerIds.Count > 0)
            {
                var names = string.Join("、", action.JoinedOfficerIds.Select(world.GetOfficer).Where(item => item != null).Select(item => _localization.GetOfficerName(item!)));
                message += "\n\n" + _localization.Format("ui.covert_city_surrender_followers", names);
            }
            var wasPlayerCity = cityOwnersBeforeMonth.TryGetValue(action.CityId, out var originalOwner) && originalOwner == playerFactionId;
            var logMessage = action.SponsorId == playerFactionId ? message :
                _localization.FormatAiCityAction(_localization.GetFactionName(world, action.SponsorId), cityName, message);
            AddLog(logMessage, isPlayerRelated: action.SponsorId == playerFactionId || wasPlayerCity, godModeOnly: action.SponsorId != playerFactionId);
            if (action.SponsorId == playerFactionId)
                QueueFactionOutcome(_localization.T("ui.covert_city_surrender_title_" + action.Kind), message, portraitOfficerId: action.OfficerId);
            else if (wasPlayerCity)
            {
                if (action.Kind == "success")
                    AddLog(_localization.Format("log.foreign_city_handover", cityName, officerName, _localization.GetFactionName(world, action.SponsorId)), true);
                else if (action.Kind == "exposed")
                    AddLog(_localization.Format("log.foreign_covert_detected", officerName, _localization.GetFactionName(world, action.SponsorId)), true);
            }
        }
        world.IsBattleResolutionPhase = false;
        foreach (var escapeEvent in _turnManager.ConsumeOfficerEscapeEvents())
        {
            var officer = world.GetOfficer(escapeEvent.OfficerId);
            var city = world.GetCity(escapeEvent.JailedCityId);
            if (officer == null || city == null)
            {
                continue;
            }

            AddLog(
                _localization.Format(
                    "log.captured_officer_escaped",
                    _localization.GetOfficerName(officer),
                    _localization.GetCityName(city)),
                isPlayerRelated: escapeEvent.CaptorFactionId == playerFactionId);
        }
        var economyResult = _turnManager.ApplyMonthlyEconomy();
        if (world.ImperialCourt?.LastStatement?.Subsidy is { } subsidy && subsidy.FactionId == playerFactionId)
            AddLog(_localization.Format("support.receipt", _localization.T("support." + subsidy.Paid),
                subsidy.Gold, subsidy.Food, subsidy.Favor), isPlayerRelated: true);
        if (CourtProtection.Preview(world) is { } forecast && forecast.FactionId == playerFactionId &&
            CourtProtection.Warning(world, forecast) is { } warning)
            AddLog(_localization.T(warning), isPlayerRelated: true);
        if (world.ImperialCourt is { } court)
            foreach (var edict in court.Edicts.Where(e => e.FactionId == playerFactionId))
                if (previousEdicts == null || !previousEdicts.TryGetValue(edict.Id, out var oldStatus) || oldStatus != edict.Status)
                    AddLog(EdictWorkshop.Title(_localization, edict) + "  ·  " + EdictRules.Message(_localization, edict), isPlayerRelated: true);
        var snapshot = MonthlyReportSnapshot.Capture(world, playerFactionId, economyResult);
        LogMonthlySummary(world, economyResult);

        QueueMonthlyCityEventPresentations(economyResult.AllCityEvents);
        if (_pendingEventPresentations.Count == 0)
        {
            CompleteEndTurnTransitionUi();
        }
        QueueMonthlyEconomyReport(snapshot);

        AddLog(_localization.FormatMonthAdvanced(world.Year, world.Month), isPlayerRelated: true);
        RefreshMonth();
        AutoSelectPlayerCityForNewRound();
        RefreshSelectedCity();
        _internalAffairsUiController?.RefreshIfOpen();
        _personnelUiController?.RefreshIfOpen();
        EvaluateWinLose();
        _mapController?.RefreshVisuals();

        if (_personnelUiController?.HasPendingPlayerSuccession() == true)
        {
            _personnelUiController.ShowSuccessionDialog();
        }
        else if (_militaryUiController?.HasPendingPlayerCapturedOfficer() == true)
        {
            _militaryUiController.ShowCapturedOfficerDialog();
        }
    }

    private bool IsPlayerRelatedAttackCommand(CityData sourceCity, CityData targetCity)
    {
        if (_turnManager == null)
        {
            return false;
        }

        var playerFactionId = _turnManager.GetPlayerFactionId();
        return sourceCity.OwnerFactionId == playerFactionId || targetCity.OwnerFactionId == playerFactionId;
    }

    private bool IsPlayerRelatedPendingCommand(PendingCommandData pendingCommand, int playerFactionId)
    {
        return _turnManager?.World is { } world && IsPlayerRelatedPendingCommandForWorld(world, pendingCommand, playerFactionId);
    }

    internal static bool IsPlayerRelatedPendingCommandForWorld(WorldState world, PendingCommandData pendingCommand, int playerFactionId)
    {
        if (playerFactionId <= 0) return false;

        if (pendingCommand.ActorFactionId == playerFactionId || pendingCommand.TargetFactionId == playerFactionId)
        {
            return true;
        }

        if (pendingCommand.Type is CommandType.HireOfficer or CommandType.ContactOfficer)
        {
            var targetOfficer = world.GetOfficer(pendingCommand.TargetOfficerId);
            if (targetOfficer != null &&
                (world.GetFaction(playerFactionId)?.OfficerIds.Contains(targetOfficer.Id) == true ||
                 world.GetCity(targetOfficer.CityId)?.OwnerFactionId == playerFactionId))
                return true;
        }

        var sourceCity = world.GetCity(pendingCommand.SourceCityId);
        if (sourceCity != null && sourceCity.OwnerFactionId == playerFactionId)
        {
            return true;
        }

        var targetCity = world.GetCity(pendingCommand.TargetCityId);
        return targetCity != null && targetCity.OwnerFactionId == playerFactionId;
    }

    private bool IsPlayerRelatedInternalAffairsSchedule(InternalAffairsScheduleData schedule, int playerFactionId)
    {
        if (_turnManager?.World == null || playerFactionId <= 0)
        {
            return false;
        }

        var city = _turnManager.World.GetCity(schedule.CityId);
        return city != null && city.OwnerFactionId == playerFactionId;
    }
}
