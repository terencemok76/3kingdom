using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal sealed class DiplomacyProposalDialogController : FloatingOverlayController
{
    private readonly DiplomacyUiContext _context;
    private readonly System.Func<bool> _hasPendingPlayerSuccession;
    private readonly System.Action _showSuccessionDialog;
    private Label? _summaryLabel;
    private Label _impact = null!;
    private ScrollContainer _orders = null!;
    private Label _details = null!;
    private Button? _acceptButton;
    private Button? _rejectButton;
    protected override Vector2 MinimumOverlaySize => new(700.0f, 280.0f);

    public DiplomacyProposalDialogController(
        DiplomacyUiContext context,
        System.Func<bool> hasPendingPlayerSuccession,
        System.Action showSuccessionDialog)
        : base(context, "res://scenes/ui/diplomacy/DiplomacyProposalDialog.tscn")
    {
        _context = context;
        _hasPendingPlayerSuccession = hasPendingPlayerSuccession;
        _showSuccessionDialog = showSuccessionDialog;
    }

    public PendingCommandData? PendingProposalCommand { get; set; }

    public void Initialize()
    {
        InitializeOverlay();
    }

    public void Hide() => HideOverlay();

    public void RefreshText()
    {
        if (_context.Localization == null || !EnsureOverlayReady())
        {
            return;
        }

        SetOverlayTitleText(_context.Localization.T("ui.diplomacy_proposal"));
        if (_acceptButton != null)
        {
            _acceptButton.Text = IsNotificationOnly()
                ? _context.Localization.T("ui.confirm_diplomacy")
                : _context.Localization.T("ui.accept");
        }

        if (_rejectButton != null)
        {
            _rejectButton.Text = _context.Localization.T("ui.reject");
            _rejectButton.Visible = !IsNotificationOnly();
        }

        if (OverlayRoot?.Visible == true)
        {
            UpdateSummary();
        }
    }

    public void Show(PendingCommandData pendingCommand)
    {
        if (_context.Localization == null)
        {
            return;
        }

        PendingProposalCommand = pendingCommand;
        RefreshText();
        UpdateSummary();
        ShowOverlay();
    }

    protected override void OnOverlayContentReady(VBoxContainer root)
    {
        _summaryLabel = root.GetNodeOrNull<Label>("SummaryLabel");
        _impact = root.GetNode<Label>("Impact");
        _orders = root.GetNode<ScrollContainer>("Orders");
        _details = _orders.GetNode<Label>("Details");
        _acceptButton = root.GetNodeOrNull<Button>("FooterRow/AcceptButton");
        _rejectButton = root.GetNodeOrNull<Button>("FooterRow/RejectButton");

        if (_acceptButton != null)
        {
            _context.ApplyCommandButtonTheme(_acceptButton);
            _acceptButton.Pressed += OnAcceptPressed;
        }

        if (_rejectButton != null)
        {
            _context.ApplyCommandButtonTheme(_rejectButton);
            _rejectButton.Pressed += OnRejectPressed;
        }
    }

    protected override void OnOverlayCloseRequested()
    {
        if (IsNotificationOnly())
        {
            OnAcceptPressed();
            return;
        }

        OnRejectPressed();
    }

    private void UpdateSummary()
    {
        if (_summaryLabel == null)
        {
            return;
        }

        _summaryLabel.Text = BuildSummary();
        _orders.Visible = _impact.Visible = false;
        if (PendingProposalCommand is not { } proposal || !DiplomacyUiHelpers.IsTreaty(proposal.DiplomacyActionType) ||
            _context.TurnManager?.World is not { } world || _context.Localization is not { } loc) return;

        var player = _context.TurnManager.GetPlayerFactionId();
        var other = proposal.ActorFactionId;
        var relation = world.GetDiplomacyRelation(player, other);
        var status = _context.GetStatusText(relation?.Status ?? DiplomacyStatusType.Neutral);
        if (relation is { RemainingMonths: > 0, Status: not DiplomacyStatusType.Neutral })
            status += loc.Format("fmt.pact_remaining", relation.RemainingMonths);
        _summaryLabel.Text += "\n" + loc.Format("fmt.pact_relation", status, relation?.RelationScore ?? 0);
        _summaryLabel.Text += "\n" + loc.T("ui.pact_resolution");
        var pending = DiplomacyUiHelpers.PendingTreaties(world, loc, player, other);
        if (pending.Length > 0) _summaryLabel.Text += "\n" + pending;

        var attacks = DiplomacyUiHelpers.PendingAttacks(world, player, other);
        if (attacks.Count == 0) return;
        _impact.Text = loc.Format("fmt.pact_attacks", attacks.Count) + "\n" + loc.T("ui.pact_consequence");
        _details.Text = DiplomacyUiHelpers.AttackDetails(world, loc, attacks);
        _orders.ScrollVertical = 0;
        _orders.Visible = _impact.Visible = true;
    }

    private string BuildSummary()
    {
        if (_context.TurnManager?.World == null || _context.Localization == null || PendingProposalCommand == null)
        {
            return string.Empty;
        }

        var world = _context.TurnManager.World;
        var pendingCommand = PendingProposalCommand;
        var officer = world.GetOfficer(pendingCommand.OfficerIds.Count > 0 ? pendingCommand.OfficerIds[0] : 0);
        var sourceCity = world.GetCity(pendingCommand.SourceCityId);
        var envoyName = officer != null ? _context.Localization.GetOfficerName(officer) : _context.Localization.T("ui.unknown");
        var factionName = _context.Localization.GetFactionName(world, pendingCommand.ActorFactionId);
        var cityName = sourceCity != null ? _context.Localization.GetCityName(sourceCity) : _context.Localization.T("ui.unknown");
        return FormatProposal(pendingCommand, _context.Localization.CurrentLanguage, false, factionName, envoyName, cityName);
    }

    private string FormatProposal(PendingCommandData command, GameLanguage language, bool rejected,
        string faction, string envoy, string city)
    {
        var locale = _context.Localization;
        if (locale == null) return string.Empty;
        var action = command.DiplomacyActionType;
        var kind = action switch
        {
            DiplomacyActionType.Gift => "gift",
            DiplomacyActionType.Demand => "demand",
            DiplomacyActionType.BreakPact => "break_pact",
            _ => "treaty"
        };
        var detail = action is DiplomacyActionType.Gift or DiplomacyActionType.Demand
            ? DiplomacyUiHelpers.BuildDemandResourceSummary(locale, command.GoldToSend, command.FoodToSend, command.HorsesToSend, language)
            : locale.TForLanguage(language, DiplomacyUiHelpers.GetActionLocaleKey(action));
        var key = rejected ? $"diplomacy.reject.{kind}" : $"diplomacy.proposal.{kind}";
        return locale.FormatForLanguage(language, key, faction, envoy, city, detail, command.DurationMonths);
    }

    private bool IsNotificationOnly()
    {
        return PendingProposalCommand?.DiplomacyActionType == DiplomacyActionType.BreakPact;
    }

    private void OnAcceptPressed()
    {
        if (_context.TurnManager?.World == null || _context.CommandResolver == null || PendingProposalCommand == null)
        {
            return;
        }

        var pendingCommand = PendingProposalCommand;
        var result = _context.CommandResolver.ResolvePendingCommand(pendingCommand);
        if (result.Success && !IsNotificationOnly()) PlayerChoices.Record(_context.TurnManager.World,
            _context.TurnManager.GetPlayerFactionId(), RulingStyle.Diplomacy);
        _context.TurnManager.World.PendingCommands.Remove(pendingCommand);
        PendingProposalCommand = null;
        HideOverlay();
        LogDecision(pendingCommand, result, showConflictResult: true);
        _context.CheckFactionEliminations();
        if (_hasPendingPlayerSuccession())
        {
            _showSuccessionDialog();
            return;
        }

        _context.ContinuePendingNonAttackResolution();
    }

    private void OnRejectPressed()
    {
        if (_context.TurnManager?.World == null || _context.Localization == null || PendingProposalCommand == null)
        {
            return;
        }

        var world = _context.TurnManager.World;
        var pendingCommand = PendingProposalCommand;
        if (pendingCommand.DiplomacyActionType == DiplomacyActionType.Gift)
        {
            var sourceCity = world.GetCity(pendingCommand.SourceCityId);
            if (sourceCity != null)
            {
                sourceCity.Gold += pendingCommand.GoldToSend;
                sourceCity.Food += pendingCommand.FoodToSend;
                sourceCity.Horses += pendingCommand.HorsesToSend;
            }
        }

        world.PendingCommands.Remove(pendingCommand);
        var result = BuildRejectedResult(pendingCommand);
        PendingProposalCommand = null;
        HideOverlay();
        LogDecision(pendingCommand, result);
        _context.ContinuePendingNonAttackResolution();
    }

    private void LogDecision(PendingCommandData proposal, CommandResult result, bool showConflictResult = false)
    {
        var message = _context.GetLocalizedResultMessage(result);
        if (DiplomacyUiHelpers.IsTreaty(proposal.DiplomacyActionType) && _context.TurnManager?.World is { } world &&
            _context.Localization is { } loc)
        {
            var count = DiplomacyUiHelpers.PendingAttacks(world, _context.TurnManager.GetPlayerFactionId(), proposal.ActorFactionId).Count;
            if (count > 0)
                message += "\n" + loc.Format("fmt.pact_retained", loc.GetFactionName(world, proposal.ActorFactionId), count);
            // Portrait outcomes wait until after the end-turn transition, which is paused here.
            if (showConflictResult && (result.PlayerOrdersWithdrawn || count > 0))
                _context.ShowInvitationResult(loc.T("ui.pact_result"), message, portraitOfficerId: 0);
        }
        _context.AddLog(message, isPlayerRelated: true);
    }

    private CommandResult BuildRejectedResult(PendingCommandData pendingCommand)
    {
        if (_context.TurnManager?.World == null || _context.Localization == null)
        {
            return new CommandResult { Success = true, Message = string.Empty };
        }

        var world = _context.TurnManager.World;
        var officer = world.GetOfficer(pendingCommand.OfficerIds.Count > 0 ? pendingCommand.OfficerIds[0] : 0);
        var sourceCity = world.GetCity(pendingCommand.SourceCityId);
        var envoyZh = officer != null
            ? (!string.IsNullOrWhiteSpace(officer.NameZhHant) ? officer.NameZhHant : officer.Name)
            : _context.Localization.TForLanguage(GameLanguage.TraditionalChinese, "ui.unknown");
        var envoyEn = officer != null
            ? (!string.IsNullOrWhiteSpace(officer.Name) ? officer.Name : officer.NameZhHant)
            : _context.Localization.TForLanguage(GameLanguage.English, "ui.unknown");
        var factionZh = GetFactionNameForLanguage(world, pendingCommand.ActorFactionId, GameLanguage.TraditionalChinese);
        var factionEn = GetFactionNameForLanguage(world, pendingCommand.ActorFactionId, GameLanguage.English);
        var cityZh = GetCityNameForLanguage(sourceCity, GameLanguage.TraditionalChinese);
        var cityEn = GetCityNameForLanguage(sourceCity, GameLanguage.English);
        var zh = FormatProposal(pendingCommand, GameLanguage.TraditionalChinese, true, factionZh, envoyZh, cityZh);
        var en = FormatProposal(pendingCommand, GameLanguage.English, true, factionEn, envoyEn, cityEn);

        return new CommandResult
        {
            Success = true,
            Message = en,
            MessageZhHant = zh,
            MessageEn = en,
            IsPlayerRelated = true
        };
    }

    private string GetFactionNameForLanguage(WorldState world, int factionId, GameLanguage language)
    {
        if (_context.Localization == null)
        {
            return string.Empty;
        }

        if (factionId <= 0)
        {
            return _context.Localization.TForLanguage(language, "ui.neutral");
        }

        var faction = world.GetFaction(factionId);
        if (faction == null)
        {
            return _context.Localization.TForLanguage(language, "ui.unknown");
        }

        var ruler = world.GetOfficer(faction.RulerOfficerId);
        if (ruler != null)
        {
            return language == GameLanguage.TraditionalChinese
                ? (!string.IsNullOrWhiteSpace(ruler.NameZhHant) ? ruler.NameZhHant : ruler.Name)
                : (!string.IsNullOrWhiteSpace(ruler.Name) ? ruler.Name : ruler.NameZhHant);
        }

        return language == GameLanguage.TraditionalChinese
            ? (!string.IsNullOrWhiteSpace(faction.NameZhHant) ? faction.NameZhHant : faction.NameEn)
            : (!string.IsNullOrWhiteSpace(faction.NameEn) ? faction.NameEn : faction.NameZhHant);
    }

    private string GetCityNameForLanguage(CityData? city, GameLanguage language)
    {
        if (_context.Localization == null || city == null)
        {
            return _context.Localization?.TForLanguage(language, "ui.unknown") ?? string.Empty;
        }

        return language == GameLanguage.TraditionalChinese
            ? (!string.IsNullOrWhiteSpace(city.NameZhHant) ? city.NameZhHant : city.Name)
            : (!string.IsNullOrWhiteSpace(city.NameEn) ? city.NameEn : city.NameZhHant);
    }
}
