using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal sealed class PersonnelCommandDialogController : FloatingOverlayController
{
    private readonly PersonnelUiContext _context;
    private readonly System.Action _showBonusDialog;
    private readonly System.Action _showAssignRoleDialog;
    private readonly System.Action _showRulerChangeDialog;
    private readonly System.Action _showPrefectAuthorizationDialog;
    private readonly System.Action _showFireOfficerDialog;
    private readonly System.Action _showRequestItemDialog;
    private readonly System.Action _showHireOfficerDialog;
    private readonly System.Action _showPrisonerManagementDialog;

    private OptionButton? _commandOption;
    private VBoxContainer _policyPanel = null!;
    private OptionButton _domestic = null!;
    private OptionButton _foreign = null!;
    private const string PolicyCommand = "command.personnel.faction_policy";
    private Button? _confirmButton;
    private bool _signalsConnected;
    protected override Vector2 MinimumOverlaySize => _policyPanel?.Visible == true ? new(520, 420) : new(440, 150);
    protected override bool AutoFitOverlayHeight => true;

    public PersonnelCommandDialogController(
        PersonnelUiContext context,
        System.Action showBonusDialog,
        System.Action showAssignRoleDialog,
        System.Action showRulerChangeDialog,
        System.Action showPrefectAuthorizationDialog,
        System.Action showFireOfficerDialog,
        System.Action showRequestItemDialog,
        System.Action showHireOfficerDialog,
        System.Action showPrisonerManagementDialog)
        : base(context, "res://scenes/ui/personnel/PersonnelDialog.tscn")
    {
        _context = context;
        _showBonusDialog = showBonusDialog;
        _showAssignRoleDialog = showAssignRoleDialog;
        _showRulerChangeDialog = showRulerChangeDialog;
        _showPrefectAuthorizationDialog = showPrefectAuthorizationDialog;
        _showFireOfficerDialog = showFireOfficerDialog;
        _showRequestItemDialog = showRequestItemDialog;
        _showHireOfficerDialog = showHireOfficerDialog;
        _showPrisonerManagementDialog = showPrisonerManagementDialog;
    }

    public void Initialize()
    {
        InitializeOverlay();
    }

    public void Hide() => HideOverlay();

    public void Show()
    {
        if (_context.Localization == null)
        {
            return;
        }

        RefreshText();
        _commandOption?.Select(0);
        UpdatePolicyPanel();
        ShowOverlay();
    }

    public void RefreshText()
    {
        if (_context.Localization == null || !EnsureOverlayReady())
        {
            return;
        }

        SetOverlayTitleText(_context.Localization.T("ui.personnel"));
        GetOverlayContentNode<Button>("ConfirmRow/AssignShortcut")!.Text = _context.Localization.T("command.personnel.assign_title");
        var label = GetOverlayContentNode<Label>("CommandLabel");
        if (label != null) label.Text = _context.Localization.T("ui.personnel_command");
        if (_confirmButton != null)
        {
            _confirmButton.Text = _context.Localization.T("ui.confirm_personnel");
        }

        RefreshCommandOptionTexts();
        UpdatePolicyPanel();
    }

    protected override void OnOverlayContentReady(VBoxContainer root)
    {
        var shortcut = root.GetNode<Button>("ConfirmRow/AssignShortcut");
        _context.ApplyCommandButtonTheme(shortcut);
        shortcut.Pressed += () => Callable.From(_showAssignRoleDialog).CallDeferred();
        _commandOption = root.GetNode<OptionButton>("CommandOption");
        _policyPanel = root.GetNode<VBoxContainer>("Policy");
        _domestic = _policyPanel.GetNode<OptionButton>("Domestic");
        _foreign = _policyPanel.GetNode<OptionButton>("Foreign");
        _commandOption.ItemSelected += _ => UpdatePolicyPanel();
        _domestic.ItemSelected += _ => PreviewPolicy();
        _foreign.ItemSelected += _ => PreviewPolicy();
        _confirmButton = root.GetNodeOrNull<Button>("ConfirmRow/ConfirmButton");
        if (_confirmButton != null)
        {
            _context.ApplyCommandButtonTheme(_confirmButton);
        }
        if (!_signalsConnected && _confirmButton != null)
        {
            _confirmButton.Pressed += OnConfirmPressed;
            _signalsConnected = true;
        }
    }

    private void PopulateOptions()
    {
        if (_commandOption == null || _context.Localization == null)
        {
            return;
        }

        _commandOption.Clear();
        AddOption("command.personnel.give_bonus");
        AddOption("command.personnel.assign_title");
        AddOption("command.personnel.change_ruler");
        AddOption("command.personnel.prefect_authorization");
        AddOption(PolicyCommand);
        AddOption("command.personnel.fire_officer");
        AddOption("command.personnel.request_item");
        AddOption("command.personnel.hire_officer");
        AddOption("command.personnel.manage_prisoners");
    }

    private void AddOption(string localeKey)
    {
        if (_commandOption == null || _context.Localization == null)
        {
            return;
        }

        _commandOption.AddItem(_context.Localization.T(localeKey));
        _commandOption.SetItemMetadata(_commandOption.ItemCount - 1, localeKey);
    }

    private void RefreshCommandOptionTexts()
    {
        if (_commandOption == null || _context.Localization == null)
        {
            return;
        }

        var selectedCommandKey = _commandOption.Selected >= 0
            ? _commandOption.GetItemMetadata(_commandOption.Selected).AsString()
            : string.Empty;

        PopulateOptions();

        if (string.IsNullOrWhiteSpace(selectedCommandKey))
        {
            return;
        }

        for (var index = 0; index < _commandOption.ItemCount; index += 1)
        {
            var metadata = _commandOption.GetItemMetadata(index);
            if (metadata.VariantType == Variant.Type.String && metadata.AsString() == selectedCommandKey)
            {
                _commandOption.Select(index);
                return;
            }
        }
    }

    private void UpdatePolicyPanel()
    {
        var turn = _context.TurnManager;
        var loc = _context.Localization;
        if (_commandOption == null || loc == null || _confirmButton == null) return;
        var selected = _commandOption.Selected >= 0 && _commandOption.GetSelectedMetadata().AsString() == PolicyCommand;
        _policyPanel.Visible = selected;
        _confirmButton.Text = loc.T(selected ? "policy.apply" : "ui.confirm_personnel");
        var faction = turn?.World?.GetFaction(turn.GetPlayerFactionId());
        _confirmButton.Disabled = selected && (faction == null || _context.SelectedCity?.OwnerFactionId != faction.Id);
        if (selected && faction != null)
        {
            _policyPanel.GetNode<Label>("DomesticLabel").Text = loc.T("policy.domestic");
            _policyPanel.GetNode<Label>("ForeignLabel").Text = loc.T("policy.foreign");
            _domestic.Clear();
            _foreign.Clear();
            foreach (var item in System.Enum.GetValues<DomesticPolicy>()) _domestic.AddItem(loc.T($"policy.{item}"), (int)item);
            foreach (var item in System.Enum.GetValues<ForeignPolicy>()) _foreign.AddItem(loc.T($"policy.{item}"), (int)item);
            _domestic.Select(_domestic.GetItemIndex((int)faction.DomesticPolicy));
            _foreign.Select(_foreign.GetItemIndex((int)faction.ForeignPolicy));
            PreviewPolicy();
        }
        UpdateOverlayLayoutNow();
    }

    private void PreviewPolicy()
    {
        var turn = _context.TurnManager;
        if (turn?.World == null || _context.Localization is not { } loc) return;
        var policy = FactionPolicyRules.Resolve(turn.World, turn.GetPlayerFactionId(),
            (DomesticPolicy)_domestic.GetSelectedId(), (ForeignPolicy)_foreign.GetSelectedId());
        _policyPanel.GetNode<Label>("Preview").Text = loc.Format("policy.preview",
            loc.T($"policy.{policy.Domestic}"), loc.T($"policy.{policy.Foreign}"), loc.T($"policy.focus.{policy.Domestic}"),
            policy.GoldReserve, policy.FoodReserve, policy.Garrison, policy.AllianceRelation, policy.TruceGap, policy.DemandAdvantage);
        Callable.From(UpdateOverlayLayoutNow).CallDeferred();
    }

    private void OnConfirmPressed()
    {
        if (_context.Localization == null || _commandOption == null)
        {
            return;
        }

        var metadata = _commandOption.GetItemMetadata(_commandOption.Selected);
        var commandKey = metadata.VariantType == Variant.Type.String ? metadata.AsString() : string.Empty;
        var selectedCommandText = _commandOption.GetItemText(_commandOption.Selected);
        Callable.From(() => CompleteConfirm(commandKey, selectedCommandText)).CallDeferred();
    }

    private void CompleteConfirm(string commandKey, string selectedCommandText)
    {
        switch (commandKey)
        {
            case PolicyCommand:
                if (_context.TurnManager is not { } turn || _context.CommandResolver is not { } resolver ||
                    _context.SelectedCity is not { } city || _context.Localization is not { } loc) return;
                var faction = turn.World?.GetFaction(turn.GetPlayerFactionId());
                var prior = (faction?.DomesticPolicy, faction?.ForeignPolicy);
                var result = resolver.ExecuteSetFactionPolicy(turn.GetPlayerFactionId(), city.Id,
                    (DomesticPolicy)_domestic.GetSelectedId(), (ForeignPolicy)_foreign.GetSelectedId());
                if (result.Success && faction != null && prior != (faction.DomesticPolicy, faction.ForeignPolicy))
                    PlayerChoices.Record(turn.World, faction.Id, PlayerChoices.Policy(faction.DomesticPolicy, faction.ForeignPolicy));
                _context.AddLog(loc.IsTraditionalChinese ? result.MessageZhHant : result.MessageEn, isPlayerRelated: true);
                if (result.Success) Hide();
                return;
            case "command.personnel.give_bonus":
                _showBonusDialog();
                return;
            case "command.personnel.assign_title":
                _showAssignRoleDialog();
                return;
            case "command.personnel.change_ruler":
                _showRulerChangeDialog();
                return;
            case "command.personnel.prefect_authorization":
                _showPrefectAuthorizationDialog();
                return;
            case "command.personnel.fire_officer":
                _showFireOfficerDialog();
                return;
            case "command.personnel.request_item":
                _showRequestItemDialog();
                return;
            case "command.personnel.hire_officer":
                _showHireOfficerDialog();
                return;
            case "command.personnel.manage_prisoners":
                _showPrisonerManagementDialog();
                return;
            default:
                _context.AddLog(
                    _context.Localization?.Format("log.personnel_command_selected", selectedCommandText) ?? selectedCommandText,
                    isPlayerRelated: true);
                return;
        }
    }
}
