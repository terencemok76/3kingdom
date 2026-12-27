using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;

namespace ThreeKingdom.UI;

public partial class HudController : CanvasLayer
{
    private const double AiTurnDisplaySeconds = 0.35;
    private const string FactionOutcomeDialogScenePath = "res://scenes/ui/main/FactionOutcomeDialog.tscn";
    private readonly Queue<(string Title, string Message, bool ReturnToMainMenu, int PortraitOfficerId)> _factionOutcomeQueue = new();
    private Control? _factionOutcomeDialog;
    private bool _factionOutcomeReturnsToMainMenu;

    private CommandResult ExecutePlayerCommand(
        CommandType type,
        int? targetCityId = null,
        int troopsToSend = 0,
        int goldToSend = 0,
        int foodToSend = 0,
        int horsesToSend = 0,
        int woodToSend = 0,
        int metalToSend = 0,
        int stoneToSend = 0,
        int partsToSend = 0,
        TroopAllocationData? troopAllocation = null,
        SiegeEngineAllocationData? siegeEngineAllocation = null,
        List<AttackOfficerDeploymentData>? attackOfficerDeployments = null,
        BattleSupportDeploymentData? battleSupport = null,
        List<int>? officerIds = null,
        List<int>? captiveOfficerIds = null,
        bool sellFood = false,
        MerchantTradeMode merchantTradeMode = MerchantTradeMode.BuyFood,
        TroopType recruitTroopType = TroopType.Infantry,
        DefenderBattlePlan? defenderBattlePlanOverride = null,
        bool forceCaravanAmbushForDebug = false)
    {
        if (_gameEnded || _turnManager?.World == null || _commandResolver == null || _selectedCity == null)
        {
            return new CommandResult
            {
                Success = false,
                Message = string.Empty,
                MessageZhHant = string.Empty,
                MessageEn = string.Empty
            };
        }

        var request = new CommandRequest
        {
            Type = type,
            ActorFactionId = _turnManager.GetPlayerFactionId(),
            SourceCityId = _selectedCity.Id,
            TargetCityId = targetCityId,
            TroopsToSend = troopsToSend,
            HasTroopAllocation = type == CommandType.Move && troopAllocation != null,
            TroopAllocation = type == CommandType.Move ? (troopAllocation ?? new TroopAllocationData()) : new TroopAllocationData(),
            GoldToSend = type is CommandType.Move or CommandType.Attack ? goldToSend : 0,
            FoodToSend = type is CommandType.Move or CommandType.Attack or CommandType.Merchant ? foodToSend : 0,
            HorsesToSend = type == CommandType.Move ? horsesToSend : 0,
            WoodToSend = type == CommandType.Move ? woodToSend : 0,
            MetalToSend = type == CommandType.Move ? metalToSend : 0,
            StoneToSend = type == CommandType.Move ? stoneToSend : 0,
            PartsToSend = type == CommandType.Move ? partsToSend : 0,
            ForceCaravanAmbushForDebug = type == CommandType.Move && (forceCaravanAmbushForDebug || _turnManager.World.ForceNextCaravanAmbushForDebug),
            SiegeEngineAllocation = type == CommandType.Move ? (siegeEngineAllocation ?? new SiegeEngineAllocationData()) : new SiegeEngineAllocationData(),
            SellFood = type == CommandType.Merchant && sellFood,
            MerchantTradeMode = merchantTradeMode,
            RecruitTroopType = recruitTroopType,
            AttackOfficerDeployments = type == CommandType.Attack ? (attackOfficerDeployments ?? new List<AttackOfficerDeploymentData>()) : new List<AttackOfficerDeploymentData>(),
            BattleSupport = type == CommandType.Attack ? (battleSupport?.Clone() ?? new BattleSupportDeploymentData()) : new BattleSupportDeploymentData(),
            DefenderBattlePlanOverride = type == CommandType.Attack ? defenderBattlePlanOverride : null,
            OfficerIds = type is CommandType.Merchant or CommandType.Pass ? new List<int>() : (officerIds ?? new List<int>()),
            CaptiveOfficerIds = type == CommandType.Move ? (captiveOfficerIds ?? new List<int>()) : new List<int>()
        };

        var result = _commandResolver.Execute(request);
        if (result.Success) _commandDrafts.Clear();
        AddLog(GetLocalizedResultMessage(result), isPlayerRelated: true);

        var refreshed = _turnManager.World.GetCity(_selectedCity.Id);
        if (refreshed != null)
        {
            _selectedCity = refreshed;
        }

        RefreshSelectedCity();
        CheckFactionEliminations();
        EvaluateWinLose();
        _mapController?.RefreshVisuals();
        return result;
    }

    private void ConfigureMoveSpinBox(SpinBox? spinBox, int maxValue, int defaultValue)
    {
        if (spinBox == null)
        {
            return;
        }

        spinBox.MinValue = 0;
        spinBox.MaxValue = maxValue;
        spinBox.Value = maxValue <= 0 ? 0 : Mathf.Clamp(defaultValue, 0, maxValue);
    }


    private void OnEndTurnPressed()
    {
        if (_gameEnded || _turnManager?.World == null || _localization == null || _aiController == null ||
            _isEndTurnTransitionUiActive || _endTurnReview != null || _authorityBlockDialog != null ||
            _factionOutcomeDialog?.Visible == true || VisibleDialogs().Any(root =>
                _floatingDialogs.TryGetValue(root, out var dialog) && (RequiresDecision(dialog) || IsSystemDialog(dialog)))) return;

        if (_questDialog != null || TryShowStoryEvent(beforeEndTurn: true)) return;
        if (TryShowPendingAiCampaignSupport(OnEndTurnPressed)) return;
        if (TryOpenCouncil(beforeEndTurn: true)) return;
        if (!_turnManager.World.IsBattleResolutionPhase && TryReviewEndTurn()) return;
        CommitEndTurn();
    }

    private void CommitEndTurn()
    {
        if (_gameEnded || _isEndTurnTransitionUiActive || _turnManager?.World is not { } world || _localization == null) return;
        BeginEndTurnTransitionUi();
        AddLog(_localization.T("log.player_end_turn"), isPlayerRelated: true);
        if (world.IsBattleResolutionPhase)
        {
            _isResolvingEndTurn = true;
            _pendingNonAttackResolutionQueue.Clear();
            _pendingAttackResolutionQueue.Clear();
            _pendingAttackResolutionQueue.AddRange(_turnManager.GetPendingCommandsOfType(CommandType.Attack));
            ContinuePendingAttackResolution();
            return;
        }

        // Keep an opening invitation that was blocked when the player ended January.
        if (world.Month == 1 && world.GetFaction(_turnManager.GetPlayerFactionId()) is { } host &&
            AnnualCouncil.Due(world, host)) host.CouncilDueYear = world.Year;
        if (_aiController != null)
            foreach (var result in _aiController.RunStoryPlanning(_turnManager.GetPlayerFactionId()))
                AddLog((_localization.IsTraditionalChinese ? "委託執行　" : "Delegated · ") +
                    GetLocalizedResultMessage(result), isPlayerRelated: true);
        _pendingAiFactionTurns.Clear();
        foreach (var faction in world.Factions.Where(faction => !faction.IsPlayer))
        {
            _pendingAiFactionTurns.Enqueue(faction.Id);
        }

        PlayFactionMovementAnimations(_turnManager.GetPlayerFactionId(), ContinueAiFactionTurn);
    }

    private void ContinueAiFactionTurn()
    {
        if (_turnManager?.World == null || _localization == null || _aiController == null)
        {
            return;
        }

        if (_pendingAiFactionTurns.Count == 0)
        {
            ResolveEndTurnPendingCommands();
            return;
        }

        var factionId = _pendingAiFactionTurns.Dequeue();
        var world = _turnManager.World;
        _mainHudUiController?.SetTopBarTurnState(factionId, isAiTurn: true, buttonsEnabled: false);

        foreach (var appointmentResult in _aiController.RunFactionAppointmentDecisions(factionId).Where(result => result.Success))
        {
            var factionName = _localization.GetFactionName(world, factionId);
            var appointmentMessage = GetLocalizedResultMessage(appointmentResult);
            AddLog(_localization.FormatAiCityAction(factionName, "-", appointmentMessage), appointmentResult.IsRulerChange,
                godModeOnly: appointmentResult.IsLogisticsOrder && factionId != _turnManager.GetPlayerFactionId());
            if (appointmentResult.IsRulerChange)
            {
                QueueFactionOutcome(_localization.T("ui.ruler_changed_title"), $"{_localization.T("ui.ruler_changed_manual_reason_ai")}\n\n{appointmentMessage}");
            }
        }

        var cityIds = world.Cities.Where(city => city.OwnerFactionId == factionId).Select(city => city.Id).ToList();
        foreach (var cityId in cityIds)
        {
            var city = world.GetCity(cityId);
            if (city == null)
            {
                continue;
            }

            if (_aiDecisionDebugEnabled)
            {
                AddLog(_localization.Format("fmt.ai_debug_evaluation_start", _localization.GetCityName(city), city.Troops, city.Gold, city.Food), isPlayerRelated: false);
            }
            _ = _aiController.RunSingleCityDecision(factionId, cityId);
            var cityName = _localization.GetCityName(city);
            var factionName = _localization.GetFactionName(world, factionId);
            if (_aiDecisionDebugEnabled && !string.IsNullOrWhiteSpace(_aiController.LastAttackDecisionDetail))
            {
                AddLog(_localization.Format("fmt.ai_debug_detail", _aiController.LastAttackDecisionDetail), _aiController.LastAttackDecisionTargetFactionId == _turnManager.GetPlayerFactionId());
            }
            if (_aiDecisionDebugEnabled && !string.IsNullOrWhiteSpace(_aiController.LastDecisionDebugDetail))
            {
                AddLog(_localization.Format("fmt.ai_debug_detail", _aiController.LastDecisionDebugDetail), _aiController.LastDiplomacyDecisionTargetFactionId == _turnManager.GetPlayerFactionId());
            }
            var publicResult = _aiController.LastPublicDecisionResult;
            if (publicResult != null)
                AddLog(_localization.FormatAiCityAction(factionName, cityName, GetLocalizedResultMessage(publicResult)));
            if (_aiController.LastLogisticsDecisionResult is { } shipment)
                AddLog(_localization.FormatAiCityAction(factionName, cityName, GetLocalizedResultMessage(shipment)),
                    godModeOnly: factionId != _turnManager.GetPlayerFactionId());
            if (_aiController.LastSpyDecisionResult is { } secretResult)
            {
                var secretCommand = world.PendingCommands.LastOrDefault(command => command.ActorFactionId == factionId && command.SourceCityId == cityId &&
                    command.Type is CommandType.Spy or CommandType.ContactOfficer);
                var isPlayerRelated = secretCommand != null && IsPlayerRelatedPendingCommand(secretCommand, _turnManager.GetPlayerFactionId());
                AddLog(_localization.FormatAiCityAction(factionName, cityName, GetLocalizedResultMessage(secretResult)), isPlayerRelated, godModeOnly: true);
            }
            if (_aiDecisionDebugEnabled && publicResult != null)
            {
                AddLog(_localization.Format(publicResult.Success ? "fmt.ai_debug_final_success" : "fmt.ai_debug_final_failure", cityName, GetLocalizedResultMessage(publicResult)), isPlayerRelated: false);
            }
            CheckFactionEliminations();
        }

        PlayFactionMovementAnimations(factionId, () =>
            GetTree().CreateTimer(AiTurnDisplaySeconds).Timeout += ContinueAiFactionTurn);
    }

    private void PlayFactionMovementAnimations(int factionId, Action continuation)
    {
        _pendingFactionMovementAnimations.Clear();
        _afterFactionMovementAnimations = continuation;
        if (_turnManager?.World != null)
        {
            foreach (var command in MapCommandPresentationRules.GetFactionCommands(_turnManager.World, factionId, _turnManager.GetPlayerFactionId()))
            {
                _pendingFactionMovementAnimations.Enqueue(command);
            }
        }

        PlayNextFactionMovementAnimation();
    }

    private void PlayNextFactionMovementAnimation()
    {
        if (_pendingFactionMovementAnimations.Count == 0)
        {
            var continuation = _afterFactionMovementAnimations;
            _afterFactionMovementAnimations = null;
            continuation?.Invoke();
            return;
        }

        var command = _pendingFactionMovementAnimations.Dequeue();
        if (command.Type == CommandType.Move && (_turnManager?.World is not { } world ||
            !CaravanRouteRules.CanInspectLogistics(world, _turnManager.GetPlayerFactionId(), command.ActorFactionId)))
        {
            Callable.From(PlayNextFactionMovementAnimation).CallDeferred();
            return;
        }
        if (_mapController == null)
        {
            PlayNextFactionMovementAnimation();
            return;
        }

        Action completed = () => Callable.From(PlayNextFactionMovementAnimation).CallDeferred();
        if (command.Type == CommandType.Attack)
        {
            _mapController.PlayAttackAnimation(command.SourceCityId, command.TargetCityId, completed);
        }
        else
        {
            _mapController.PlayPendingCommandAnimation(command, completed);
        }
    }

    private void BeginEndTurnTransitionUi()
    {
        if (_isEndTurnTransitionUiActive)
        {
            return;
        }

        _isEndTurnTransitionUiActive = true;
        ResetCommandNavigation();
        HideNonTopBarUiForEndTurn();
        _mainHudUiController?.SetCityInfoTemporarilyHidden(true);
        _mainHudUiController?.SetLogTemporarilyHidden(true);
        _mainHudUiController?.SetTopBarTurnState(_turnManager?.GetPlayerFactionId() ?? -1, isAiTurn: false, buttonsEnabled: false);
        SetGameplayButtonsEnabled(false);
    }

    private void HideNonTopBarUiForEndTurn()
    {
        var overlays = new List<Control>();
        CollectVisibleEventSuppressibleUiOverlays(overlays);
        foreach (var overlay in overlays)
        {
            if (GodotObject.IsInstanceValid(overlay))
            {
                overlay.Hide();
            }
        }

        // The monthly report is non-modal and not owned by an overlay
        // controller, so it must be dismissed separately before the turn UI
        // is locked. A later month can then create a fresh report normally.
        CloseMonthlyEconomyReport();
    }

    private void CompleteEndTurnTransitionUi()
    {
        if (!_isEndTurnTransitionUiActive)
        {
            return;
        }

        _isEndTurnTransitionUiActive = false;
        _mainHudUiController?.SetCityInfoTemporarilyHidden(false);
        _mainHudUiController?.SetLogTemporarilyHidden(false);
        _mainHudUiController?.SetTopBarTurnState(_turnManager?.GetPlayerFactionId() ?? -1, isAiTurn: false, buttonsEnabled: true);
        RefreshSelectedCity();
        Callable.From(ShowPendingAiCampaignSupportAfterTurn).CallDeferred();
    }

    private void AutoSelectPlayerCityForNewRound()
    {
        if (_turnManager?.World == null)
        {
            return;
        }

        var world = _turnManager.World;
        var playerFactionId = _turnManager.GetPlayerFactionId();
        var refreshedSelectedCity = _selectedCity != null ? world.GetCity(_selectedCity.Id) : null;
        if (refreshedSelectedCity != null && refreshedSelectedCity.OwnerFactionId == playerFactionId)
        {
            _selectedCity = refreshedSelectedCity;
            return;
        }

        var fallbackCity = world.Cities.FirstOrDefault(city =>
            city.OwnerFactionId == playerFactionId &&
            city.OfficerIds.Count > 0)
            ?? world.Cities.FirstOrDefault(city => city.OwnerFactionId == playerFactionId);

        if (fallbackCity == null)
        {
            _selectedCity = refreshedSelectedCity;
            return;
        }

        _selectedCity = fallbackCity;
        _mapController?.SelectCityById(fallbackCity.Id);
    }

    private void EvaluateWinLose()
    {
        if (_turnManager?.World == null || _gameEnded)
        {
            return;
        }

        var world = _turnManager.World;
        var playerFactionId = _turnManager.GetPlayerFactionId();
        var playerCityCount = 0;

        foreach (var city in world.Cities)
        {
            if (city.OwnerFactionId == playerFactionId)
            {
                playerCityCount += 1;
            }
        }

        if (playerCityCount == 0)
        {
            if (FreeOfficerMovement.GetPlayerExiledRuler(world) != null || BattleCampaignService.HasFactionRulerInActiveCampaign(world, playerFactionId)) return;
            _gameEnded = true;
            AddLog(_localization?.T("log.defeat_all_cities") ?? "Defeat: You have lost all cities.", isPlayerRelated: true);
            SetGameplayButtonsEnabled(false);
            QueueFactionOutcome(
                _localization?.T("ui.game_over_title") ?? "Game Over",
                _localization?.T("ui.game_over_no_cities") ?? "You have lost all cities.",
                returnToMainMenu: true);
            return;
        }

        var playerFaction = world.GetFaction(playerFactionId);
        var playerOfficerIds = playerFaction?.OfficerIds
            .Append(playerFaction.RulerOfficerId)
            .Where(id => id > 0)
            .ToHashSet() ?? new HashSet<int>();
        var hasLivingPlayerOfficer = world.Officers.Any(officer =>
            (playerOfficerIds.Contains(officer.Id) || officer.Belongs == playerFactionId.ToString()) &&
            officer.IsAliveIn(world.Year));
        if (!hasLivingPlayerOfficer)
        {
            _gameEnded = true;
            AddLog(_localization?.T("log.defeat_all_officers") ?? "Defeat: You have no surviving officers.", isPlayerRelated: true);
            SetGameplayButtonsEnabled(false);
            QueueFactionOutcome(
                _localization?.T("ui.game_over_title") ?? "Game Over",
                _localization?.T("ui.game_over_no_officers") ?? "You have no surviving officers.",
                returnToMainMenu: true);
            return;
        }

        if (playerCityCount == world.Cities.Count)
        {
            _gameEnded = true;
            AddLog(_localization?.T("log.victory_all_cities") ?? "Victory: You control all cities.", isPlayerRelated: true);
            SetGameplayButtonsEnabled(false);
        }
    }

    private void ResetAliveFactionSnapshot()
    {
        _aliveFactionIds.Clear();
        if (_turnManager?.World == null)
        {
            return;
        }

        foreach (var city in _turnManager.World.Cities)
        {
            if (city.OwnerFactionId > 0)
            {
                _aliveFactionIds.Add(city.OwnerFactionId);
            }
        }
    }

    private void CheckFactionEliminations()
    {
        if (_turnManager?.World == null || _localization == null)
        {
            return;
        }

        var world = _turnManager.World;
        var aliveNow = new HashSet<int>();
        foreach (var city in world.Cities)
        {
            if (city.OwnerFactionId > 0)
            {
                aliveNow.Add(city.OwnerFactionId);
            }
        }

        foreach (var factionId in _aliveFactionIds)
        {
            if (aliveNow.Contains(factionId))
            {
                continue;
            }

            var factionName = _localization.GetFactionName(world, factionId);
            var faction = world.GetFaction(factionId);
            if (faction?.IsPlayer == true && BattleCampaignService.HasFactionRulerInActiveCampaign(world, factionId))
            {
                QueueFactionOutcome(_localization.T("ui.exile.title"), _localization.T("ui.exile.ruler_fighting"));
                continue;
            }
            if (faction?.IsPlayer == true && FreeOfficerMovement.GetPlayerExiledRuler(world) is { } exiled)
            {
                QueueFactionOutcome(_localization.T("ui.exile.title"), _localization.Format("ui.exile.lost_cities", _localization.GetOfficerName(exiled)));
                continue;
            }
            if (faction?.SurrenderedToFactionId > 0)
            {
                var receivingFactionName = _localization.GetFactionName(world, faction.SurrenderedToFactionId);
                QueueFactionOutcome(
                    _localization.T("ui.faction_surrendered_title"),
                    _localization.Format("ui.faction_surrendered_message", factionName, receivingFactionName));
                continue;
            }

            var ruler = faction == null ? null : world.GetOfficer(faction.RulerOfficerId);
            var rulerName = ruler == null ? string.Empty : _localization.GetOfficerName(ruler);
            AddLog(_localization.FormatFactionDestroyed(factionName, rulerName));
            QueueFactionOutcome(
                _localization.T("ui.faction_destroyed_title"),
                _localization.Format("ui.faction_destroyed_message", factionName));
        }

        _aliveFactionIds.Clear();
        foreach (var factionId in aliveNow)
        {
            _aliveFactionIds.Add(factionId);
        }
    }

    private void QueueFactionOutcome(string title, string message, bool returnToMainMenu = false, int portraitOfficerId = 0)
    {
        _factionOutcomeQueue.Enqueue((title, message, returnToMainMenu, portraitOfficerId));
        Callable.From(ShowNextFactionOutcomeIfPossible).CallDeferred();
    }

    private bool HasQueuedFactionOutcomes() =>
        _factionOutcomeDialog != null || _factionOutcomeQueue.Count > 0;

    private void QueueCapturedRulerChangeOutcomes(
        IEnumerable<int> capturedOfficerIds,
        int attackerFactionId,
        int attackerRulerOfficerId,
        int sourceCityId,
        int targetCityId,
        int year,
        int month)
    {
        if (_turnManager?.World == null || _localization == null)
        {
            return;
        }

        var world = _turnManager.World;
        var sourceCity = world.GetCity(sourceCityId);
        var targetCity = world.GetCity(targetCityId);
        var attackerRuler = attackerRulerOfficerId > 0
            ? world.GetOfficer(attackerRulerOfficerId)
            : null;
        var attackerName = attackerRuler == null
            ? _localization.GetFactionName(world, attackerFactionId)
            : _localization.GetOfficerName(attackerRuler);
        foreach (var capturedRuler in capturedOfficerIds
                     .Distinct()
                     .Select(world.GetOfficer)
                     .Where(officer => officer?.DisplacedRulerFactionId > 0)
                     .Cast<OfficerData>())
        {
            var faction = world.GetFaction(capturedRuler.DisplacedRulerFactionId);
            var successor = faction == null || faction.RulerOfficerId <= 0
                ? null
                : world.GetOfficer(faction.RulerOfficerId);
            if (successor == null)
            {
                // A player faction has a pending succession dialog, while a
                // faction without a successor is handled by the elimination flow.
                continue;
            }

            var capturedRulerName = _localization.GetOfficerName(capturedRuler);
            var successionMessage = _localization.Format(
                "ui.ruler_changed_message",
                capturedRulerName,
                _localization.GetOfficerName(successor));
            var captureReason = sourceCity == null || targetCity == null
                ? string.Empty
                : _localization.Format(
                    "ui.ruler_changed_capture_reason",
                    _localization.FormatYearMonth(year, month),
                    attackerName,
                    _localization.GetCityName(sourceCity),
                    _localization.GetCityName(targetCity),
                    capturedRulerName);

            QueueFactionOutcome(
                _localization.T("ui.ruler_changed_title"),
                string.IsNullOrEmpty(captureReason)
                    ? successionMessage
                    : $"{captureReason}\n\n{successionMessage}");
        }
    }

    private void ShowNextFactionOutcomeIfPossible()
    {
        if (_factionOutcomeDialog != null || _factionOutcomeQueue.Count == 0 || _battleReportDialog != null)
        {
            return;
        }

        // Handover results are queued during month advancement, before the
        // monthly event presentations have been collected.
        if (_factionOutcomeQueue.Peek().PortraitOfficerId > 0 &&
            (_isEndTurnTransitionUiActive || _activeEventPresentation != null || _pendingEventPresentations.Count > 0))
        {
            return;
        }

        var outcome = _factionOutcomeQueue.Dequeue();
        _factionOutcomeReturnsToMainMenu = outcome.ReturnToMainMenu;
        _factionOutcomeDialog = GD.Load<PackedScene>(FactionOutcomeDialogScenePath).Instantiate<Control>();
        var overlayRoot = GetNodeOrNull<Control>("Root") as Node ?? this;
        overlayRoot.AddChild(_factionOutcomeDialog);
        _factionOutcomeDialog.GetNode<Label>("Center/OutcomePanel/Root/Header/TitleLabel").Text = outcome.Title;
        var content = _factionOutcomeDialog.GetNode<VBoxContainer>("Center/OutcomePanel/Root/Body/Content");
        var messageLabel = content.GetNode<Label>("MessageLabel");
        messageLabel.Text = outcome.Message;
        if (outcome.PortraitOfficerId > 0)
        {
            var row = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 18);
            content.AddChild(row);
            content.MoveChild(row, 0);
            var frame = new PanelContainer { CustomMinimumSize = new Vector2(110, 140) };
            row.AddChild(frame);
            var portrait = new TextureRect { Texture = BuildOfficerPortraitTexture(outcome.PortraitOfficerId), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(110, 140) };
            frame.AddChild(portrait);
            if (portrait.Texture == null)
            {
                var officer = _turnManager?.World?.GetOfficer(outcome.PortraitOfficerId);
                frame.AddChild(new Label { Text = officer != null ? _localization?.GetOfficerName(officer) ?? officer.Name : _localization?.T("ui.unknown") ?? "Unknown", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            }
            messageLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            messageLabel.Reparent(row, false);
        }
        var acknowledgeButton = _factionOutcomeDialog.GetNode<Button>("Center/OutcomePanel/Root/Body/Content/ButtonRow/AcknowledgeButton");
        acknowledgeButton.Text = _localization?.T("ui.acknowledge") ?? "Acknowledge";
        acknowledgeButton.Pressed += CloseFactionOutcome;
        _factionOutcomeDialog.Visible = true;
    }

    private void CloseFactionOutcome()
    {
        if (_factionOutcomeDialog == null)
        {
            return;
        }

        _factionOutcomeDialog.QueueFree();
        _factionOutcomeDialog = null;
        if (_factionOutcomeReturnsToMainMenu)
        {
            _factionOutcomeReturnsToMainMenu = false;
            (GetParent() as GameBootstrap)?.ReturnToMainMenu();
            return;
        }

        if (_isResolvingEndTurn)
        {
            Callable.From(ContinuePendingNonAttackResolution).CallDeferred();
            return;
        }

        Callable.From(ShowNextFactionOutcomeIfPossible).CallDeferred();
        Callable.From(TryShowQueuedMonthlyEconomyReport).CallDeferred();
    }

    private void SetGameplayButtonsEnabled(bool enabled)
    {
        if (MainHudEndTurnButton != null)
        {
            MainHudEndTurnButton.Disabled = !enabled;
            if (MainHudMonthlyReportButton is { } reports)
                reports.Disabled = !enabled || !HasMonthlyReportHistory();
        }

        if (MainHudDevelopButton != null)
        {
            MainHudDevelopButton.Disabled = !enabled;
        }

        if (MainHudRecruitButton != null)
        {
            MainHudRecruitButton.Disabled = !enabled;
        }

        if (MainHudMoveButton != null)
        {
            MainHudMoveButton.Disabled = !enabled;
        }

        if (MainHudSearchButton != null)
        {
            MainHudSearchButton.Disabled = !enabled;
        }

        if (_advisorButton != null)
        {
            _advisorButton.Disabled = !enabled;
        }

        if (MainHudMerchantButton != null)
        {
            MainHudMerchantButton.Disabled = !enabled;
        }

        if (MainHudDiplomacyButton != null)
        {
            MainHudDiplomacyButton.Disabled = !enabled;
        }

        if (MainHudSpyButton != null)
        {
            MainHudSpyButton.Disabled = !enabled;
        }

        if (MainHudPersonnelButton != null)
        {
            MainHudPersonnelButton.Disabled = !enabled;
        }

        if (MainHudCivilButton != null)
        {
            MainHudCivilButton.Disabled = !enabled;
        }

        if (MainHudAttackButton != null)
        {
            MainHudAttackButton.Disabled = !enabled;
        }

        if (MainHudViewButton != null)
        {
            MainHudViewButton.Disabled = !enabled;
        }

        if (MainHudTestCaptureButton != null)
        {
            MainHudTestCaptureButton.Disabled = !enabled;
        }
    }

    private void UpdateGameplayButtonStates()
    {
        var baseEnabled = !_gameEnded && !_isEndTurnTransitionUiActive;
        var world = _turnManager?.World;
        var playerFactionId = _turnManager?.GetPlayerFactionId() ?? -1;
        var hasSelectedCity = _selectedCity != null;
        var isPlayerCity = hasSelectedCity && _selectedCity!.OwnerFactionId == playerFactionId;
        var canControlSelectedCity = isPlayerCity && world?.IsBattleResolutionPhase != true;
        var hasUsedSearch = false;

        if (world != null && _selectedCity != null)
        {
            hasUsedSearch =
                _selectedCity.LastSearchYear == world.Year &&
                _selectedCity.LastSearchMonth == world.Month;
        }

        if (MainHudEndTurnButton != null)
        {
            MainHudEndTurnButton.Disabled = !baseEnabled;
            if (MainHudMonthlyReportButton is { } reports)
                reports.Disabled = !baseEnabled || !HasMonthlyReportHistory();
        }

        void SetCityCommand(Button? button, string? hint = null, bool unavailable = false)
        {
            if (button == null) return;
            button.Disabled = !baseEnabled || !canControlSelectedCity || unavailable;
            var key = !isPlayerCity ? "ui.city_command.own_city"
                : !canControlSelectedCity ? "ui.city_command.battle" : hint;
            button.TooltipText = key == null ? string.Empty : _localization?.T(key) ?? string.Empty;
        }

        SetCityCommand(MainHudDevelopButton);
        SetCityCommand(MainHudRecruitButton, "ui.city_command.military");
        var noMerchant = _selectedCity?.HasMerchant != true;
        SetCityCommand(MainHudMerchantButton, noMerchant ? "ui.city_command.no_merchant" : null, noMerchant);
        SetCityCommand(MainHudDiplomacyButton);
        SetCityCommand(MainHudSpyButton);
        SetCityCommand(MainHudPersonnelButton);
        SetCityCommand(_advisorButton);
        SetCityCommand(MainHudCivilButton);
        SetCityCommand(MainHudMoveButton);
        SetCityCommand(MainHudAttackButton);

        if (MainHudSearchButton != null)
        {
            MainHudSearchButton.Disabled = !baseEnabled || !canControlSelectedCity || hasUsedSearch;
        }

        if (MainHudStrategicMapButton is { } strategy)
        {
            strategy.Disabled = !baseEnabled;
            strategy.TooltipText = _localization?.T("ui.city_command.strategy") ?? string.Empty;
        }

        if (MainHudViewButton != null)
        {
            MainHudViewButton.Disabled = !baseEnabled || !hasSelectedCity;
        }

        if (MainHudTestCaptureButton != null)
        {
            MainHudTestCaptureButton.Disabled = !baseEnabled || !isPlayerCity;
        }

    }

    private string GetLocalizedResultMessage(CommandResult result)
    {
        if (_localization == null)
        {
            return result.Message;
        }

        if (_localization.IsTraditionalChinese && !string.IsNullOrWhiteSpace(result.MessageZhHant))
        {
            return result.MessageZhHant;
        }

        if (!_localization.IsTraditionalChinese && !string.IsNullOrWhiteSpace(result.MessageEn))
        {
            return result.MessageEn;
        }

        return result.Message;
    }

    private void AddAiCapturedOfficerDispositionLog(CommandResult result)
    {
        var world = _turnManager?.World;
        if (world == null || _localization == null || result.ActorFactionId <= 0)
        {
            AddLog(GetLocalizedResultMessage(result));
            return;
        }

        AddLog(_localization.Format(
            "fmt.ai_captured_officer_disposition",
            _localization.GetFactionName(world, result.ActorFactionId),
            GetLocalizedResultMessage(result)));
    }


}
