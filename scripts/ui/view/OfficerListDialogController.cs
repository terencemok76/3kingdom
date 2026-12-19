using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

internal sealed class OfficerListDialogController : FloatingOverlayController
{
    private readonly ViewUiContext _context;
    private readonly OfficerDetailDialogController _officerDetailDialogController;
    protected override Vector2 MinimumOverlaySize => new(960.0f, 380.0f);
    protected override Vector2? UserOverlaySize => _userSize;
    private Vector2? _userSize;
    private bool _resizing;
    private bool _showCovertOfficers;
    private bool _showAppointments;
    private Button? _covertOfficersButton;
    private Button? _appointmentsButton;
    private Button? _attackAgreementsButton;
    private Vector2 _resizeStartMouse;
    private Vector2 _resizeStartSize;

    public OfficerListDialogController(ViewUiContext context, OfficerDetailDialogController officerDetailDialogController)
        : base(context, "res://scenes/ui/view/OfficerListDialog.tscn")
    {
        _context = context;
        _officerDetailDialogController = officerDetailDialogController;
    }

    public void Initialize()
    {
        InitializeOverlay();
        _context.OfficerListDialog = OverlayRoot;
        _context.ApplyOfficerListTheme();
        if (_attackAgreementsButton != null && _context.ViewCityOfficersButton is { } agreementTemplate)
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
                if (agreementTemplate.HasThemeStyleboxOverride(state))
                    _attackAgreementsButton.AddThemeStyleboxOverride(state, agreementTemplate.GetThemeStylebox(state));
            foreach (var color in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_disabled_color" })
                if (agreementTemplate.HasThemeColorOverride(color))
                    _attackAgreementsButton.AddThemeColorOverride(color, agreementTemplate.GetThemeColor(color));
        }
        if (_covertOfficersButton != null && _context.ViewCityOfficersButton is { } template)
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
                if (template.HasThemeStyleboxOverride(state))
                    _covertOfficersButton.AddThemeStyleboxOverride(state, template.GetThemeStylebox(state));
            foreach (var color in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_disabled_color" })
                if (template.HasThemeColorOverride(color))
                    _covertOfficersButton.AddThemeColorOverride(color, template.GetThemeColor(color));
        }
        if (_appointmentsButton != null && _context.ViewCityOfficersButton is { } appointmentTemplate)
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
                if (appointmentTemplate.HasThemeStyleboxOverride(state))
                    _appointmentsButton.AddThemeStyleboxOverride(state, appointmentTemplate.GetThemeStylebox(state));
            foreach (var color in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_disabled_color" })
                if (appointmentTemplate.HasThemeColorOverride(color))
                    _appointmentsButton.AddThemeColorOverride(color, appointmentTemplate.GetThemeColor(color));
        }
    }

    public void Hide()
    {
        _resizing = false;
        HideOverlay();
    }

    public bool IsOpen()
    {
        return OverlayRoot?.Visible == true;
    }

    public void RefreshText()
    {
        _context.RefreshDialogsText();
        RefreshChrome();
        if (IsOpen() && (_showAppointments || _context.IsOfficerListShowingLogistics())) PopulateDialog();
    }

    public void ShowMainDialog()
    {
        if (!_context.CanOpenMainViewDialog())
        {
            return;
        }

        _showCovertOfficers = false;
        _showAppointments = false;
        _context.SetOfficerListModeToView();
        _context.ResetOfficerListDialogLayoutToSceneDefaults();
        _context.HideOfficerListAuxRow();
        _context.SetOfficerListContentToCityOfficers();
        _context.SetOfficerListConfirmButtonToDefaultText();
        RefreshChrome();
        PopulateDialog();
        ShowOverlay();
        RequestDeferredTableVisualRefresh();
    }

    public void RefreshChrome()
    {
        UpdateToolbar();
        UpdateDialogTitle();
    }

    public void PopulateDialog()
    {
        if (_context.SelectedCity == null || _context.World == null)
        {
            return;
        }

        if (_context.IsOfficerListInViewMode() && _context.IsOfficerListShowingLogistics() &&
            !CaravanRouteRules.CanInspectLogistics(_context.World, _context.PlayerFactionId, _context.SelectedCity.OwnerFactionId))
        {
            _context.SetOfficerListContentToCityOfficers();
            RefreshChrome();
        }
        var root = _context.PrepareOfficerListTableRoot();
        if (root == null)
        {
            return;
        }

        if (_showAppointments && _context.IsOfficerListInViewMode())
        {
            PopulateAppointmentRows(root);
            UpdateDialogTitle();
            RequestDeferredTableVisualRefresh();
            return;
        }

        if (_showCovertOfficers && _context.IsOfficerListInViewMode())
        {
            PopulateCovertRows(root);
            UpdateDialogTitle();
            RequestDeferredTableVisualRefresh();
            return;
        }

        if (_context.IsOfficerListInViewMode() && _context.IsOfficerListShowingCityContent())
        {
            var cityCount = _context.PopulateCityRows(root);
            if (cityCount == 0)
            {
                _context.AddLog(_context.CityEmptyMessage());
            }

            UpdateDialogTitle();
            RequestDeferredTableVisualRefresh();
            return;
        }

        if (_context.IsOfficerListInViewMode() && _context.IsOfficerListShowingItems())
        {
            var itemCount = _context.PopulateItemRows(root);
            if (itemCount == 0)
            {
                _context.AddLog(_context.ItemEmptyMessage());
            }

            UpdateDialogTitle();
            RequestDeferredTableVisualRefresh();
            return;
        }

        if (_context.IsOfficerListInViewMode() && _context.IsOfficerListShowingAttackAgreements())
        {
            _context.PopulateAttackAgreementRows(root);
            UpdateDialogTitle();
            RequestDeferredTableVisualRefresh();
            return;
        }

        if (_context.IsOfficerListInViewMode() && _context.IsOfficerListShowingDiplomacyRelations())
        {
            var relationCount = _context.PopulateDiplomacyRelationRows(root);
            if (relationCount == 0)
            {
                _context.AddLog(_context.DiplomacyEmptyMessage());
            }

            UpdateDialogTitle();
            RequestDeferredTableVisualRefresh();
            return;
        }

        if (_context.IsOfficerListInViewMode() && _context.IsOfficerListShowingLogistics())
        {
            _ = _context.PopulateLogisticsRows(root);
            UpdateDialogTitle();
            RequestDeferredTableVisualRefresh();
            return;
        }

        var officerData = _context.GetOfficerListRowsData();
        if (officerData == null)
        {
            UpdateDialogTitle();
            return;
        }

        var (officers, includeCityName, emptyMessage) = officerData.Value;
        var columnCount = includeCityName ? 8 : 7;
        for (var index = 0; index < officers.Count; index += 1)
        {
            var row = _context.OfficerListTable?.CreateItem(root);
            if (row == null)
            {
                continue;
            }

            _context.PopulateOfficerRow(row, officers[index], includeCityName);
            _context.ApplyOfficerListRowStriping(row, index, columnCount);
        }

        if (officers.Count == 0)
        {
            _context.AddLog(emptyMessage);
        }

        UpdateDialogTitle();
        RequestDeferredTableVisualRefresh();
    }

    private void PopulateCovertRows(TreeItem root)
    {
        var world = _context.World;
        var table = _context.OfficerListTable;
        var localization = _context.Localization;
        if (world == null || table == null || localization == null) return;
        table.Columns = 5;
        for (var column = 0; column < table.Columns; column++)
        {
            table.SetColumnExpand(column, true);
            table.SetColumnCustomMinimumWidth(column, 140);
        }
        table.SetColumnTitle(0, localization.T("ui.officers"));
        table.SetColumnTitle(1, localization.T("ui.city"));
        table.SetColumnTitle(2, localization.T("ui.covert_task"));
        table.SetColumnTitle(3, localization.T("ui.status"));
        table.SetColumnTitle(4, localization.T("ui.covert_fee"));
        var agents = world.CovertOfficerRecords.Where(agent => agent.SponsorFactionId == _context.PlayerFactionId && CovertOfficerRules.IsValid(world, agent))
            .OrderBy(agent => localization.GetOfficerName(world.GetOfficer(agent.OfficerId)!)).ToList();
        for (var i = 0; i < agents.Count; i++)
        {
            var agent = agents[i];
            var officer = world.GetOfficer(agent.OfficerId)!;
            var city = world.GetCity(officer.CityId);
            var row = table.CreateItem(root);
            row.SetMetadata(0, officer.Id);
            row.SetText(0, localization.GetOfficerName(officer));
            row.SetText(1, city != null ? localization.GetCityName(city) : _context.UnknownInfoText);
            row.SetText(2, localization.T(agent.DiscordTargetOfficerId > 0 ? "ui.covert_discord_pending" : agent.AwaitingDefection ? "ui.covert_mode_waiting" : "ui.covert_mode_intel"));
            row.SetText(3, localization.T(agent.MaintenanceUnpaid ? "ui.covert_unstable" : "ui.covert_stable"));
            row.SetText(4, localization.T(agent.MaintenanceUnpaid ? "ui.covert_fee_unpaid" : "ui.covert_fee_annual"));
            _context.ApplyOfficerListRowStriping(row, i, table.Columns);
        }
    }

    private void PopulateAppointmentRows(TreeItem root)
    {
        var world = _context.World;
        var table = _context.OfficerListTable;
        var localization = _context.Localization;
        var city = _context.SelectedCity;
        if (world == null || table == null || localization == null || city == null || !_context.CanInspectSelectedFaction()) return;
        var faction = world.GetFaction(city.OwnerFactionId);
        if (faction == null) return;

        table.Columns = 6;
        var headers = new[] { "ui.appointment_category", "ui.assign_role_title", "ui.appointment_quota", "ui.holder", "ui.city", "ui.appointment_effect" };
        var widths = new[] { 76, 100, 116, 104, 100, 420 };
        for (var column = 0; column < headers.Length; column++)
        {
            table.SetColumnTitle(column, localization.T(headers[column]));
            table.SetColumnCustomMinimumWidth(column, widths[column]);
            table.SetColumnExpand(column, column == headers.Length - 1);
            table.SetColumnTitleAlignment(column, HorizontalAlignment.Left);
        }

        var rows = AppointmentOverviewRules.Build(world, faction);
        for (var index = 0; index < rows.Count; index++)
        {
            var entry = rows[index];
            var row = table.CreateItem(root);
            var officer = world.GetOfficer(entry.OfficerId);
            var location = world.GetCity(entry.CityId);
            row.SetText(0, localization.T(entry.CategoryKey));
            if (officer != null) row.SetMetadata(0, officer.Id);
            row.SetText(1, localization.GetAppointmentName(entry.Appointment));
            row.SetText(2, entry.Used > entry.Quota
                ? localization.Format("ui.appointment_over_quota", entry.Used, entry.Quota, entry.Used - entry.Quota)
                : $"{entry.Used}/{entry.Quota}");
            row.SetText(3, officer != null ? localization.GetOfficerName(officer) : localization.T("ui.unassigned"));
            row.SetText(4, location != null ? localization.GetCityName(location) : "-");
            var effect = localization.T(entry.EffectKey);
            var summaryKey = entry.Appointment switch
            {
                OfficerAppointmentRules.GrandGeneral => "ui.appointment_summary_grand_general",
                OfficerAppointmentRules.VanguardGeneral => "ui.appointment_summary_vanguard_general",
                OfficerAppointmentRules.RearGeneral => "ui.appointment_summary_rear_general",
                OfficerAppointmentRules.Strategist => "ui.appointment_summary_strategist",
                OfficerAppointmentRules.ChiefStrategist => "ui.appointment_summary_chief",
                _ => entry.EffectKey
            };
            row.SetText(5, localization.T(summaryKey));
            row.SetTooltipText(5, effect);
            _context.ApplyOfficerListRowStriping(row, index, table.Columns);
        }
    }

    protected override void OnOverlayContentReady(VBoxContainer root)
    {
        _context.OfficerListDialog = OverlayRoot;
        _context.OfficerListToolbar = root.GetNodeOrNull<HBoxContainer>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar");
        _context.OfficerListAuxRow = root.GetNodeOrNull<HBoxContainer>("OfficerListContentMargin/OfficerListContent/OfficerListAuxRow");
        _context.OfficerListAuxLabel = root.GetNodeOrNull<Label>("OfficerListContentMargin/OfficerListContent/OfficerListAuxRow/OfficerListAuxLabel");
        _context.OfficerListAuxOption = root.GetNodeOrNull<OptionButton>("OfficerListContentMargin/OfficerListContent/OfficerListAuxRow/OfficerListAuxOption");
        _context.ViewCityOfficersButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/ViewCityOfficersButton");
        _context.ViewFactionOfficersButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/ViewFactionOfficersButton");
        _context.ViewFactionItemsButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/ViewFactionItemsButton");
        _context.ViewDiplomacyRelationsButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/ViewDiplomacyRelationsButton");
        _attackAgreementsButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/ViewAttackAgreementsButton");
        if (_attackAgreementsButton != null) _attackAgreementsButton.Pressed += OnViewAttackAgreementsPressed;
        _context.ViewCitiesButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/ViewCitiesButton");
        _context.ViewLogisticsButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/ViewLogisticsButton");
        _covertOfficersButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/ViewCovertOfficersButton");
        if (_covertOfficersButton != null) _covertOfficersButton.Pressed += OnViewCovertOfficersPressed;
        _appointmentsButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/ViewAppointmentsButton");
        if (_appointmentsButton != null) _appointmentsButton.Pressed += OnViewAppointmentsPressed;
        _context.CityListFilterOption = root.GetNodeOrNull<OptionButton>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/CityListFilterOption");
        _context.OfficerSortOption = root.GetNodeOrNull<OptionButton>("OfficerListContentMargin/OfficerListContent/OfficerListToolbar/OfficerSortOption");
        _context.OfficerListTable = root.GetNodeOrNull<Tree>("OfficerListContentMargin/OfficerListContent/OfficerListTable");
        _context.OfficerListConfirmButton = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListConfirmRow/OfficerListConfirmButton");
        var resizeHandle = root.GetNodeOrNull<Button>("OfficerListContentMargin/OfficerListContent/OfficerListConfirmRow/ResizeHandle");
        if (resizeHandle != null)
        {
            resizeHandle.MouseDefaultCursorShape = Control.CursorShape.Fdiagsize;
            resizeHandle.GuiInput += OnResizeHandleGuiInput;
        }

        if (_context.OfficerListAuxOption != null)
        {
            _context.OfficerListAuxOption.ItemSelected += OnAuxOptionSelected;
        }

        if (_context.ViewCityOfficersButton != null)
        {
            _context.ViewCityOfficersButton.Pressed += OnViewCityOfficersPressed;
        }

        if (_context.ViewFactionOfficersButton != null)
        {
            _context.ViewFactionOfficersButton.Pressed += OnViewFactionOfficersPressed;
        }

        if (_context.ViewFactionItemsButton != null)
        {
            _context.ViewFactionItemsButton.Pressed += OnViewFactionItemsPressed;
        }

        if (_context.ViewDiplomacyRelationsButton != null)
        {
            _context.ViewDiplomacyRelationsButton.Pressed += OnViewDiplomacyRelationsPressed;
        }

        if (_context.ViewCitiesButton != null)
        {
            _context.ViewCitiesButton.Pressed += OnViewCitiesPressed;
        }

        if (_context.ViewLogisticsButton != null)
        {
            _context.ViewLogisticsButton.Pressed += OnViewLogisticsPressed;
        }

        if (_context.CityListFilterOption != null)
        {
            _context.CityListFilterOption.ItemSelected += OnCityListFilterSelected;
        }

        if (_context.OfficerSortOption != null)
        {
            _context.OfficerSortOption.ItemSelected += OnOfficerSortSelected;
        }

        if (_context.OfficerListTable != null)
        {
            _context.OfficerListTable.ItemSelected += OnOfficerListSelected;
            _context.OfficerListTable.ItemActivated += OnOfficerListActivated;
            _context.OfficerListTable.ColumnTitleClicked += OnOfficerListColumnTitleClicked;
        }

        if (_context.OfficerListConfirmButton != null)
        {
            _context.OfficerListConfirmButton.Pressed += OnOfficerListConfirmPressed;
        }
    }

    private void OnResizeHandleGuiInput(InputEvent input)
    {
        if (OverlayPanel == null || OverlayRoot == null) return;
        if (input is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
        {
            _resizing = button.Pressed;
            if (_resizing)
            {
                _resizeStartMouse = OverlayRoot.GetViewport().GetMousePosition();
                _resizeStartSize = OverlayPanel.Size;
            }
        }
        else if (input is InputEventMouseMotion && _resizing)
        {
            var available = OverlayRoot.GetViewportRect().Size - OverlayPanel.Position;
            var desired = _resizeStartSize + OverlayRoot.GetViewport().GetMousePosition() - _resizeStartMouse;
            _userSize = new Vector2(
                Mathf.Clamp(desired.X, MinimumOverlaySize.X, Mathf.Max(MinimumOverlaySize.X, available.X)),
                Mathf.Clamp(desired.Y, MinimumOverlaySize.Y, Mathf.Max(MinimumOverlaySize.Y, available.Y)));
            UpdateOverlayLayoutNow();
            RequestDeferredTableVisualRefresh();
        }
    }

    private void OnAuxOptionSelected(long index)
    {
        if (!_showCovertOfficers) _context.HandleOfficerListAuxSelected(index);
    }
    private void OnViewCityOfficersPressed()
    {
        if (!_context.IsOfficerListInViewMode())
        {
            return;
        }

        _showCovertOfficers = false;
        _showAppointments = false;
        if (_context.OfficerListAuxRow != null) _context.OfficerListAuxRow.Visible = false;
        _context.SetOfficerListContentToCityOfficers();
        RefreshChrome();
        PopulateDialog();
    }

    private void OnViewFactionOfficersPressed()
    {
        if (!_context.IsOfficerListInViewMode())
        {
            return;
        }

        _showCovertOfficers = false;
        _showAppointments = false;
        if (_context.OfficerListAuxRow != null) _context.OfficerListAuxRow.Visible = false;
        _context.SetOfficerListContentToFactionOfficers();
        RefreshChrome();
        PopulateDialog();
    }

    private void OnViewFactionItemsPressed()
    {
        if (!_context.IsOfficerListInViewMode())
        {
            return;
        }

        _showCovertOfficers = false;
        _showAppointments = false;
        if (_context.OfficerListAuxRow != null) _context.OfficerListAuxRow.Visible = false;
        _context.SetOfficerListContentToFactionItems();
        RefreshChrome();
        PopulateDialog();
    }

    private void OnViewAttackAgreementsPressed()
    {
        if (!_context.IsOfficerListInViewMode()) return;
        _showCovertOfficers = false;
        _showAppointments = false;
        if (_context.OfficerListAuxRow != null) _context.OfficerListAuxRow.Visible = false;
        _context.SetOfficerListContentToAttackAgreements();
        RefreshChrome();
        PopulateDialog();
    }

    private void OnViewDiplomacyRelationsPressed()
    {
        if (!_context.IsOfficerListInViewMode())
        {
            return;
        }

        _showCovertOfficers = false;
        _showAppointments = false;
        if (_context.OfficerListAuxRow != null) _context.OfficerListAuxRow.Visible = false;
        _context.SetOfficerListContentToDiplomacyRelations();
        RefreshChrome();
        PopulateDialog();
    }

    private void OnViewCitiesPressed()
    {
        if (!_context.IsOfficerListInViewMode())
        {
            return;
        }

        _showCovertOfficers = false;
        _showAppointments = false;
        if (_context.OfficerListAuxRow != null) _context.OfficerListAuxRow.Visible = false;
        _context.SetOfficerListContentToCities();
        RefreshChrome();
        PopulateDialog();
    }

    private void OnViewLogisticsPressed()
    {
        if (!_context.IsOfficerListInViewMode() || _context.World is not { } world ||
            _context.SelectedCity is not { } city ||
            !CaravanRouteRules.CanInspectLogistics(world, _context.PlayerFactionId, city.OwnerFactionId))
        {
            return;
        }

        _showCovertOfficers = false;
        _showAppointments = false;
        if (_context.OfficerListAuxRow != null) _context.OfficerListAuxRow.Visible = false;
        _context.SetOfficerListContentToLogistics();
        RefreshChrome();
        PopulateDialog();
    }

    private void OnViewCovertOfficersPressed()
    {
        if (!_context.IsOfficerListInViewMode()) return;
        _context.SetOfficerListContentToCityOfficers();
        _showCovertOfficers = true;
        _showAppointments = false;
        _context.HideOfficerListAuxRow();
        RefreshChrome();
        PopulateDialog();
    }

    private void OnViewAppointmentsPressed()
    {
        if (!_context.IsOfficerListInViewMode() || !_context.CanInspectSelectedFaction()) return;
        _context.SetOfficerListContentToCityOfficers();
        _showCovertOfficers = false;
        _showAppointments = true;
        _context.HideOfficerListAuxRow();
        RefreshChrome();
        PopulateDialog();
    }

    private void OnCityListFilterSelected(long index) => _context.HandleCityListFilterSelected(index);
    private void OnOfficerSortSelected(long index) => _context.HandleOfficerSortSelected(index);

    private void OnOfficerListSelected()
    {
        var selectedItem = _context.GetSelectedOfficerListItem();
        if (selectedItem == null)
        {
            return;
        }

        _context.ApplyOfficerListSelectionHighlight(selectedItem);
        if (_context.IsOfficerListShowingNonOfficerContent() || _context.IsOfficerListSelectionOnlyMode())
        {
            return;
        }

        var metadata = selectedItem.GetMetadata(0);
        if (metadata.VariantType != Variant.Type.Int)
        {
            return;
        }

        var officer = _context.GetOfficerById(metadata.AsInt32());
        if (officer == null)
        {
            return;
        }

        _officerDetailDialogController.ShowOfficer(officer);
    }

    private void OnOfficerListActivated()
    {
        if (!_context.IsOfficerListShowingCityContent())
        {
            return;
        }

        var selectedItem = _context.GetSelectedOfficerListItem();
        if (selectedItem == null)
        {
            return;
        }

        var metadata = selectedItem.GetMetadata(0);
        if (metadata.VariantType != Variant.Type.Int)
        {
            return;
        }

        if (!_context.SelectCityById(metadata.AsInt32()))
        {
            return;
        }

        _context.HideOfficerListDialog();
    }

    private void OnOfficerListColumnTitleClicked(long column, long mouseButtonIndex)
    {
        if (!_showCovertOfficers && !_showAppointments && !_context.IsOfficerListShowingAttackAgreements()) _context.HandleOfficerListColumnTitleClicked(column, mouseButtonIndex);
    }
    private void OnOfficerListConfirmPressed() => _context.HandleOfficerListConfirmPressed();

    private void RequestDeferredTableVisualRefresh()
    {
        Callable.From(DeferredRefreshTableVisuals).CallDeferred();
    }

    private void DeferredRefreshTableVisuals()
    {
        _context.RefreshOfficerListRowStriping();
        var table = _context.OfficerListTable;
        if (table == null)
        {
            return;
        }

        table.QueueRedraw();
        table.ResetSize();
        if (table.GetParent() is Control parent)
        {
            parent.QueueRedraw();
            parent.ResetSize();
        }

        OverlayRoot?.QueueRedraw();
        UpdateOverlayLayoutNow();
        Callable.From(_context.RefreshOfficerListRowStriping).CallDeferred();
    }

    private void UpdateToolbar()
    {
        var toolbar = _context.OfficerListToolbar;
        var cityButton = _context.ViewCityOfficersButton;
        var factionButton = _context.ViewFactionOfficersButton;
        var itemButton = _context.ViewFactionItemsButton;
        var diplomacyButton = _context.ViewDiplomacyRelationsButton;
        var citiesButton = _context.ViewCitiesButton;
        var logisticsButton = _context.ViewLogisticsButton;
        var cityFilter = _context.CityListFilterOption;
        var sortOption = _context.OfficerSortOption;
        var selectedCity = _context.SelectedCity;
        var world = _context.World;
        var localization = _context.Localization;
        if (toolbar == null || cityButton == null || factionButton == null || itemButton == null || diplomacyButton == null || citiesButton == null || logisticsButton == null || cityFilter == null || sortOption == null || selectedCity == null || world == null || localization == null)
        {
            return;
        }

        var isViewMode = _context.IsOfficerListInViewMode();
        toolbar.Visible = isViewMode;
        if (!isViewMode)
        {
            return;
        }

        if (_covertOfficersButton != null)
        {
            _covertOfficersButton.Visible = true;
            _covertOfficersButton.Text = localization.T("ui.view_covert_officers");
            _covertOfficersButton.Disabled = _showCovertOfficers;
        }
        if (_appointmentsButton != null)
        {
            _appointmentsButton.Text = localization.T("ui.view_appointments");
            _appointmentsButton.Disabled = _showAppointments;
        }
        cityButton.Text = localization.T("ui.view_city_officers");
        factionButton.Text = localization.T("ui.view_faction_officers");
        itemButton.Text = localization.T("ui.view_faction_items");
        diplomacyButton.Text = localization.T("ui.view_diplomacy_relations");
        if (_attackAgreementsButton != null) _attackAgreementsButton.Text = localization.T("ui.campaign.agreement_view");
        citiesButton.Text = localization.T("ui.view_cities");
        logisticsButton.Text = localization.T("ui.view_logistics");

        if (cityFilter.ItemCount == 0)
        {
            cityFilter.AddItem(localization.T("ui.city_filter_self"));
            cityFilter.AddItem(localization.T("ui.city_filter_other"));
            cityFilter.AddItem(localization.T("ui.city_filter_all"));
        }
        else
        {
            cityFilter.SetItemText(0, localization.T("ui.city_filter_self"));
            cityFilter.SetItemText(1, localization.T("ui.city_filter_other"));
            cityFilter.SetItemText(2, localization.T("ui.city_filter_all"));
        }

        cityFilter.Select(_context.GetCityListFilterIndex());

        if (sortOption.ItemCount == 0)
        {
            sortOption.AddItem(localization.T("ui.sort_strength"));
            sortOption.AddItem(localization.T("ui.sort_intelligence"));
            sortOption.AddItem(localization.T("ui.sort_status"));
        }
        else
        {
            sortOption.SetItemText(0, localization.T("ui.sort_strength"));
            sortOption.SetItemText(1, localization.T("ui.sort_intelligence"));
            sortOption.SetItemText(2, localization.T("ui.sort_status"));
        }

        sortOption.Select(_context.GetOfficerSortIndex());

        var hasFaction = selectedCity.OwnerFactionId > 0 && world.GetFaction(selectedCity.OwnerFactionId) != null;
        var canInspectFaction = hasFaction && _context.CanInspectSelectedFaction();
        if (_appointmentsButton != null) _appointmentsButton.Visible = canInspectFaction;
        factionButton.Visible = canInspectFaction;
        itemButton.Visible = canInspectFaction;
        diplomacyButton.Visible = canInspectFaction;
        if (_attackAgreementsButton != null)
        {
            _attackAgreementsButton.Visible = canInspectFaction;
            _attackAgreementsButton.Disabled = _context.IsOfficerListShowingAttackAgreements();
        }
        cityButton.Disabled = !_showCovertOfficers && !_showAppointments && _context.IsOfficerListShowingCityOfficers();
        factionButton.Disabled = !canInspectFaction || _context.IsOfficerListShowingFactionOfficers();
        itemButton.Disabled = !canInspectFaction || _context.IsOfficerListShowingItems();
        diplomacyButton.Disabled = !canInspectFaction || _context.IsOfficerListShowingDiplomacyRelations();
        citiesButton.Disabled = _context.IsOfficerListShowingCityContent();
        var canInspectLogistics = hasFaction && CaravanRouteRules.CanInspectLogistics(world, _context.PlayerFactionId, selectedCity.OwnerFactionId);
        logisticsButton.Visible = canInspectLogistics;
        logisticsButton.Disabled = !canInspectLogistics || _context.IsOfficerListShowingLogistics();
        cityFilter.Visible = _context.IsOfficerListShowingCityContent();
        sortOption.Visible = false;
    }

    private void UpdateDialogTitle()
    {
        var localization = _context.Localization;
        if (localization == null || !_context.IsOfficerListInViewMode())
        {
            return;
        }

        if (_showCovertOfficers)
        {
            _context.SetOfficerListDialogTitle(localization.T("ui.view_covert_officers"));
            return;
        }

        if (_showAppointments)
        {
            var factionName = _context.World != null && _context.SelectedCity != null
                ? localization.GetFactionName(_context.World, _context.SelectedCity.OwnerFactionId)
                : string.Empty;
            _context.SetOfficerListDialogTitle(localization.Format("fmt.view_appointments_faction", factionName));
            return;
        }

        if (_context.IsOfficerListShowingCityContent())
        {
            _context.SetOfficerListDialogTitle(_context.GetCityListDialogTitle());
            return;
        }

        if (_context.IsOfficerListShowingItems())
        {
            _context.SetOfficerListDialogTitle(localization.T("ui.view_title.items_faction"));
            return;
        }

        if (_context.IsOfficerListShowingAttackAgreements())
        {
            _context.SetOfficerListDialogTitle(localization.T("ui.campaign.agreement_view_title"));
            return;
        }

        if (_context.IsOfficerListShowingDiplomacyRelations())
        {
            _context.SetOfficerListDialogTitle(localization.T("ui.view_title.diplomacy_faction"));
            return;
        }

        if (_context.IsOfficerListShowingLogistics())
        {
            _context.SetOfficerListDialogTitle(localization.T("ui.view_title.logistics"));
            return;
        }

        var selectedCity = _context.SelectedCity;
        var world = _context.World;
        _context.SetOfficerListDialogTitle(_context.IsOfficerListFactionScope()
            ? localization.T("ui.view_title.officers_faction")
            : selectedCity != null && world != null
                ? localization.Format("fmt.view_title.officers_city_faction", localization.GetFactionName(world, selectedCity.OwnerFactionId), localization.GetCityName(selectedCity))
                : localization.T("ui.view_title.officers_city"));
    }
}
