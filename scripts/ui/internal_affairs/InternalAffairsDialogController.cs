using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal sealed class InternalAffairsDialogController : FloatingOverlayController
{
    private readonly InternalAffairsUiContext _context;
    private OptionButton? _jobOption;
    private SpinBox? _durationSpinBox;
    private SpinBox? _goldSpinBox;
    private SpinBox? _partsLimit;
    private int _formCityId = -1;
    private HBoxContainer? _constructionProjectRow;
    private OptionButton? _constructionProjectOption;
    private Label? _selectedOfficerLabel;
    private Button? _selectOfficerButton;
    private Button? _advisorButton;
    private Button? _confirmButton;
    private ItemList? _scheduleList;
    private Button? _pauseButton;
    private Button? _resumeButton;
    private Button? _cancelCurrentMonthButton;
    private Button? _terminateButton;
    private Label? _warningLabel;
    private Label? _budgetPreview;
    private int _latestScheduleId = -1;
    private int _selectedOfficerId = -1;
    private bool _isUpdatingGoldSpinBox;
    private bool _goldValueManuallyEdited;
    private bool _signalsConnected;
    protected override Vector2 MinimumOverlaySize => new(720.0f, 620.0f);
    protected override bool AutoFitOverlayWidth => true;
    protected override bool AutoFitOverlayHeight => true;

    public InternalAffairsDialogController(InternalAffairsUiContext context)
        : base(context, "res://scenes/ui/internal_affairs/InternalAffairsDialog.tscn")
    {
        _context = context;
    }

    public void Initialize()
    {
        InitializeOverlay();
    }

    public void Hide() => HideOverlay();

    public void Show()
    {
        if (_context.SelectedCity == null || _context.TurnManager?.World == null || _context.Localization == null)
        {
            return;
        }

        _latestScheduleId = -1;
        RefreshText();
        Populate();
        SetWarning(string.Empty);
        ShowOverlay();
    }

    public void RefreshText()
    {
        if (_context.Localization == null || !EnsureOverlayReady())
        {
            return;
        }

        var cityName = _context.SelectedCity == null ? string.Empty : _context.Localization.GetCityName(_context.SelectedCity);
        SetOverlayTitleText(_context.Localization.Format("fmt.command_city_title", _context.Localization.T("ui.internal_affairs"), cityName));
        SetLabelText("JobRow/JobLabel", _context.Localization.T("ui.internal_affairs_job"));
        SetLabelText("DurationRow/DurationLabel", _context.Localization.T("ui.internal_affairs_duration"));
        SetLabelText("GoldRow/GoldLabel", _context.Localization.T("ui.internal_affairs_gold"));
        SetLabelText("PartsLimitRow/PartsLimitLabel", _context.Localization.T("ui.parts_batch_limit"));
        RefreshConstructionProjectLabel();
        SetLabelText("OfficerListLabel", _context.Localization.T("ui.internal_affairs_officer"));
        SetLabelText("ScheduleListLabel", _context.Localization.T("ui.internal_affairs_active_schedules"));
        if (_selectOfficerButton != null)
        {
            _selectOfficerButton.Text = _context.Localization.T("ui.select_officer");
        }
        if (_terminateButton != null)
        {
            _terminateButton.Text = _context.Localization.T("ui.terminate_internal_affairs");
        }
        if (_pauseButton != null)
        {
            _pauseButton.Text = _context.Localization.T("ui.pause_internal_affairs");
        }
        if (_resumeButton != null)
        {
            _resumeButton.Text = _context.Localization.T("ui.resume_internal_affairs");
        }
        if (_cancelCurrentMonthButton != null)
        {
            _cancelCurrentMonthButton.Text = _context.Localization.T("ui.cancel_current_month_internal_affairs");
        }
        if (_confirmButton != null)
        {
            _confirmButton.Text = _context.Localization.T("ui.confirm_internal_affairs");
        }
        if (_advisorButton != null)
        {
            _advisorButton.Text = _context.Localization.T("ui.internal_affairs_advice_button") ?? "Domestic Advice";
        }

        RefreshJobOptionText();
        RefreshConstructionProjectOptionText();
        RefreshConstructionProjectVisibility();
        RefreshScheduleList();
        UpdateSelectedOfficerSummary();
    }

    public void RefreshIfOpen()
    {
        if (OverlayRoot?.Visible != true)
        {
            return;
        }

        RefreshText();
        Populate(keepSelection: _context.SelectedCity?.Id == _formCityId);
        SetWarning(string.Empty);
    }

    protected override void OnOverlayContentReady(VBoxContainer root)
    {
        _budgetPreview = root.GetNode<Label>("BudgetPreview");
        _jobOption = root.GetNodeOrNull<OptionButton>("JobRow/JobOption");
        _durationSpinBox = root.GetNodeOrNull<SpinBox>("DurationRow/DurationSpinBox");
        _goldSpinBox = root.GetNodeOrNull<SpinBox>("GoldRow/GoldSpinBox");
        _partsLimit = root.GetNodeOrNull<SpinBox>("PartsLimitRow/PartsLimitSpinBox");
        if (_partsLimit != null) _partsLimit.MaxValue = ConstructionRules.GetMaximumLevel(ConstructionProjectType.Parts);
        _constructionProjectRow = root.GetNodeOrNull<HBoxContainer>("ConstructionProjectRow");
        _constructionProjectOption = root.GetNodeOrNull<OptionButton>("ConstructionProjectRow/ConstructionProjectOption");
        _selectedOfficerLabel = root.GetNodeOrNull<Label>("OfficerSelectorRow/SelectedOfficerLabel");
        _selectOfficerButton = root.GetNodeOrNull<Button>("OfficerSelectorRow/SelectOfficerButton");
        _advisorButton = root.GetNodeOrNull<Button>("ConfirmRow/AdvisorButton");
        _confirmButton = root.GetNodeOrNull<Button>("ConfirmRow/ConfirmButton");
        _scheduleList = root.GetNodeOrNull<ItemList>("ScheduleList");
        _pauseButton = root.GetNodeOrNull<Button>("ScheduleActionsRow/PauseButton");
        _resumeButton = root.GetNodeOrNull<Button>("ScheduleActionsRow/ResumeButton");
        _cancelCurrentMonthButton = root.GetNodeOrNull<Button>("ScheduleActionsRow/CancelCurrentMonthButton");
        _terminateButton = root.GetNodeOrNull<Button>("TerminateButton");
        _warningLabel = root.GetNodeOrNull<Label>("WarningLabel");
        ApplyButtonThemes();

        if (!_signalsConnected)
        {
            if (_selectOfficerButton != null)
            {
                _selectOfficerButton.Pressed += OnSelectOfficerPressed;
            }
            if (_scheduleList != null)
            {
                _scheduleList.ItemSelected += OnScheduleSelected;
            }
            if (_jobOption != null)
            {
                _jobOption.ItemSelected += OnJobSelectionChanged;
            }
            if (_constructionProjectOption != null)
                _constructionProjectOption.ItemSelected += _ =>
                {
                    RefreshConstructionProjectVisibility();
                    Callable.From(UpdateOverlayLayoutNow).CallDeferred();
                };
            if (_durationSpinBox != null)
            {
                _durationSpinBox.UpdateOnTextChanged = true;
                _durationSpinBox.ValueChanged += OnDurationValueChanged;
            }
            if (_goldSpinBox != null)
            {
                _goldSpinBox.UpdateOnTextChanged = true;
                _goldSpinBox.ValueChanged += OnGoldValueChanged;
            }
            if (_terminateButton != null)
            {
                _terminateButton.Pressed += OnTerminatePressed;
            }
            if (_pauseButton != null)
            {
                _pauseButton.Pressed += OnPausePressed;
            }
            if (_resumeButton != null)
            {
                _resumeButton.Pressed += OnResumePressed;
            }
            if (_cancelCurrentMonthButton != null)
            {
                _cancelCurrentMonthButton.Pressed += OnCancelCurrentMonthPressed;
            }
            if (_confirmButton != null)
            {
                _confirmButton.Pressed += OnConfirmPressed;
            }
            if (_advisorButton != null)
            {
                _advisorButton.Pressed += OnAdvisorPressed;
            }

            _signalsConnected = true;
        }
    }

    private void ApplyButtonThemes()
    {
        if (_selectOfficerButton != null)
        {
            _context.ApplyCommandButtonTheme(_selectOfficerButton);
        }

        if (_terminateButton != null)
        {
            _context.ApplyCommandButtonTheme(_terminateButton);
        }

        if (_pauseButton != null)
        {
            _context.ApplyCommandButtonTheme(_pauseButton);
        }

        if (_resumeButton != null)
        {
            _context.ApplyCommandButtonTheme(_resumeButton);
        }

        if (_cancelCurrentMonthButton != null)
        {
            _context.ApplyCommandButtonTheme(_cancelCurrentMonthButton);
        }

        if (_confirmButton != null)
        {
            _context.ApplyCommandButtonTheme(_confirmButton);
        }

        if (_advisorButton != null)
        {
            _context.ApplyCommandButtonTheme(_advisorButton);
        }
    }

    private void Populate(bool keepSelection = false)
    {
        if (_context.SelectedCity == null || _context.TurnManager?.World == null)
        {
            return;
        }

        _formCityId = _context.SelectedCity.Id;
        // RefreshText already restored the selected job and project by metadata.
        if (!keepSelection)
        {
            if (_partsLimit != null) _partsLimit.Value = 0;
            PopulateJobOptions();
            PopulateConstructionProjectOptions();
        }

        var availableOfficerIds = _context.GetAvailableCityOfficerIds();
        if (!availableOfficerIds.Contains(_selectedOfficerId))
        {
            _selectedOfficerId = availableOfficerIds.Count > 0 ? availableOfficerIds[0] : -1;
        }

        if (_goldSpinBox != null && _context.SelectedCity != null)
        {
            _goldSpinBox.MaxValue = Math.Max(1, _context.SelectedCity.Gold);
            var suggestedGold = Math.Min(_context.SelectedCity.Gold, GetSuggestedInvestmentGold());
            if (_goldValueManuallyEdited)
            {
                SetGoldSpinBoxValue(Math.Clamp((int)_goldSpinBox.Value, 1, Math.Max(1, _context.SelectedCity.Gold)));
            }
            else
            {
                SetGoldSpinBoxValue(Math.Max(1, suggestedGold > 0 ? suggestedGold : _context.SelectedCity.Gold));
            }
        }

        UpdateSelectedOfficerSummary();
        RefreshConstructionProjectVisibility();
        RefreshScheduleList();
        SyncSelectedOfficerWithScheduleSelection();
        UpdateScheduleActionButtons();
    }

    private void PopulateJobOptions()
    {
        if (_jobOption == null)
        {
            return;
        }

        _jobOption.Clear();
        AddJobOption(InternalAffairsJobType.Farm);
        AddJobOption(InternalAffairsJobType.Commercial);
        AddJobOption(InternalAffairsJobType.Defend);
        AddJobOption(InternalAffairsJobType.WaterControl);
        AddJobOption(InternalAffairsJobType.Construction);
        AddJobOption(InternalAffairsJobType.Manufacturing);
        AddJobOption(InternalAffairsJobType.Extraction);
        AddJobOption(InternalAffairsJobType.Survey);
    }

    private void RefreshJobOptionText()
    {
        if (_jobOption == null)
        {
            return;
        }

        var selectedJobType = GetSelectedJobType();
        if (selectedJobType == InternalAffairsJobType.Survey &&
            _context.SelectedCity != null &&
            _context.TurnManager?.World != null &&
            !ResourceRules.HasSurveyableResource(_context.TurnManager.World, _context.SelectedCity))
        {
            selectedJobType = InternalAffairsJobType.Farm;
        }
        PopulateJobOptions();
        SelectJobOption(selectedJobType);
    }

    private void AddJobOption(InternalAffairsJobType jobType)
    {
        if (_jobOption == null)
        {
            return;
        }

        _jobOption.AddItem(GetJobName(jobType));
        var index = _jobOption.ItemCount - 1;
        _jobOption.SetItemMetadata(index, (int)jobType);
        if (jobType == InternalAffairsJobType.Survey && _context.SelectedCity != null)
        {
            var world = _context.TurnManager?.World;
            var availability = world != null
                ? ResourceRules.GetSurveyAvailability(world, _context.SelectedCity)
                : ResourceRules.GetSurveyAvailability(_context.SelectedCity);
            _jobOption.SetItemDisabled(index, availability is not (
                ResourceRules.SurveyAvailability.Available or
                ResourceRules.SurveyAvailability.AvailableWithoutResourcePoint));
            _jobOption.SetItemTooltip(index, GetSurveyAvailabilityText(availability));
        }
    }

    private void PopulateConstructionProjectOptions()
    {
        if (_constructionProjectOption == null)
        {
            return;
        }

        var city = _context.SelectedCity;
        var jobType = GetSelectedJobType();
        _constructionProjectOption.Clear();
        if (jobType == InternalAffairsJobType.Construction)
        {
            AddConstructionProjectOption(ConstructionProjectType.BowWorkshop);
            AddConstructionProjectOption(ConstructionProjectType.SiegeWorkshop);
            AddConstructionProjectOption(ConstructionProjectType.HorsePasture);
            AddConstructionProjectOption(ConstructionProjectType.ResourceDepot);
            AddConstructionProjectOption(ConstructionProjectType.Granary);
            AddConstructionProjectOption(ConstructionProjectType.HorseStable);
            AddConstructionProjectOption(ConstructionProjectType.Market);
        }
        else if (jobType == InternalAffairsJobType.Manufacturing && city?.SiegeWorkshopLevel > 0)
        {
            AddConstructionProjectOption(ConstructionProjectType.Ram);
            AddConstructionProjectOption(ConstructionProjectType.Catapult);
            AddConstructionProjectOption(ConstructionProjectType.Ladder);
            AddConstructionProjectOption(ConstructionProjectType.SupplyCart);
            AddConstructionProjectOption(ConstructionProjectType.Parts);
        }

        if (_constructionProjectOption.ItemCount > 0)
        {
            _constructionProjectOption.Select(0);
        }
    }

    private void RefreshConstructionProjectOptionText()
    {
        if (_constructionProjectOption == null)
        {
            return;
        }

        var selectedProjectType = GetSelectedConstructionProjectType();
        PopulateConstructionProjectOptions();
        SelectConstructionProjectOption(selectedProjectType);
    }

    private void AddConstructionProjectOption(ConstructionProjectType projectType)
    {
        if (_constructionProjectOption == null)
        {
            return;
        }

        var projectName = GetConstructionProjectName(projectType);
        var city = _context.SelectedCity;
        var jobType = GetSelectedJobType();
        if (city != null &&
            ConstructionRules.IsAtMaximumLevel(city, projectType))
        {
            return;
        }

        var resourceCost = city == null ? ConstructionRules.GetResourceCost(projectType) : StorageConditionRules.Cost(city, projectType);
        var actionText = projectName;
        if (_context.Localization != null && city != null)
        {
            if (jobType == InternalAffairsJobType.Construction)
            {
                var currentLevel = ConstructionRules.GetLevel(city, projectType);
                var health = StorageConditionRules.Health(city, projectType);
                actionText = health < 100
                    ? _context.Localization.Format("fmt.storage_action", _context.Localization.T(health == 0 ? "ui.rebuild" : "ui.repair"), projectName, health)
                    : currentLevel <= 0
                    ? _context.Localization.Format("fmt.internal_affairs_build_facility", projectName)
                    : _context.Localization.Format("fmt.internal_affairs_upgrade_facility", projectName, currentLevel, currentLevel + 1);
                if (projectType == ConstructionProjectType.SiegeWorkshop && currentLevel > 0)
                {
                    actionText = _context.Localization.Format(
                        "fmt.internal_affairs_siege_workshop_effects",
                        actionText,
                        _context.Localization.FormatSiegeWorkshopEffects(currentLevel + 1));
                }
            }
            else if (jobType == InternalAffairsJobType.Manufacturing)
            {
                actionText = _context.Localization.Format("fmt.internal_affairs_manufacture_equipment", projectName);
            }
        }

        var buildDescription = city != null &&
                               jobType == InternalAffairsJobType.Construction &&
                               ConstructionRules.IsFacilityProject(projectType) &&
                               ConstructionRules.GetLevel(city, projectType) <= 0
            ? _context.Localization?.FormatFacilityTooltip(city, projectType) ?? string.Empty
            : string.Empty;
        var optionText = resourceCost.IsEmpty || _context.Localization == null
            ? actionText
            : !string.IsNullOrWhiteSpace(buildDescription)
                ? _context.Localization.Format(
                    "fmt.construction_project_material_cost_description",
                    actionText,
                    resourceCost.Wood,
                    resourceCost.Metal,
                    resourceCost.Stone,
                    buildDescription)
                : _context.Localization.Format("fmt.construction_project_material_cost", actionText, resourceCost.Wood, resourceCost.Metal, resourceCost.Stone);
        if (projectType == ConstructionProjectType.Parts && city != null && _context.Localization != null)
            optionText = _context.Localization.Format("fmt.parts_recipe", city.Parts, MarketRules.GetCapacity(city, MarketProductType.Parts),
                ConstructionRules.GetRequiredPointsForNextValue(projectType, city.Parts));
        else if (resourceCost.Parts > 0)
            optionText += " " + _context.Localization?.Format("fmt.parts_used", resourceCost.Parts);
        if (city != null && _context.Localization != null &&
            ConstructionRules.PartsNeededForAssembly(city, projectType) is > 0 and var needed)
            optionText += " " + _context.Localization.Format("fmt.parts_preprocess", needed);
        _constructionProjectOption.AddItem(optionText);
        _constructionProjectOption.SetItemMetadata(_constructionProjectOption.ItemCount - 1, (int)projectType);
    }

    private void SelectJobOption(InternalAffairsJobType jobType)
    {
        if (_jobOption == null)
        {
            return;
        }

        for (var index = 0; index < _jobOption.ItemCount; index++)
        {
            var metadata = _jobOption.GetItemMetadata(index);
            if (metadata.VariantType == Variant.Type.Int && metadata.AsInt32() == (int)jobType)
            {
                _jobOption.Select(index);
                return;
            }
        }
    }

    private void SelectConstructionProjectOption(ConstructionProjectType projectType)
    {
        if (_constructionProjectOption == null || projectType == ConstructionProjectType.None)
        {
            return;
        }

        for (var index = 0; index < _constructionProjectOption.ItemCount; index++)
        {
            var metadata = _constructionProjectOption.GetItemMetadata(index);
            if (metadata.VariantType == Variant.Type.Int && metadata.AsInt32() == (int)projectType)
            {
                _constructionProjectOption.Select(index);
                return;
            }
        }
    }

    private void RefreshScheduleList()
    {
        var city = _context.SelectedCity;
        var world = _context.TurnManager?.World;
        var localization = _context.Localization;
        if (city == null || world == null || _scheduleList == null || localization == null)
        {
            return;
        }

        _scheduleList.Clear();
        foreach (var schedule in world.InternalAffairsSchedules)
        {
            if (schedule.CityId != city.Id ||
                schedule.State is InternalAffairsScheduleState.Terminated or InternalAffairsScheduleState.Interrupted or InternalAffairsScheduleState.Completed)
            {
                continue;
            }

            var officer = world.GetOfficer(schedule.OfficerId);
            var officerName = officer != null ? localization.GetOfficerName(officer) : "-";
            var stateText = GetScheduleStateText(schedule);
            var sourceText = schedule.IsAuthorizedPlan
                ? GetAuthorizedPlanSourceText(city)
                : localization.T("ui.none");
            var jobText = GetScheduleJobName(city, schedule);
            var itemIndex = _scheduleList.AddItem(
                schedule.IsAuthorizedPlan
                    ? localization.Format("fmt.internal_affairs_schedule_row_with_source", jobText, officerName, schedule.RemainingMonths, schedule.InvestedGold, stateText, sourceText)
                    : localization.Format("fmt.internal_affairs_schedule_row", jobText, officerName, schedule.RemainingMonths, schedule.InvestedGold, stateText));
            _scheduleList.SetItemMetadata(itemIndex, schedule.Id);
            if (schedule.Id == _latestScheduleId)
            {
                _scheduleList.SetItemText(itemIndex, localization.T("ui.plan_added") + "  " + _scheduleList.GetItemText(itemIndex));
                _scheduleList.SetItemCustomFgColor(itemIndex, new Color("ffdb82"));
                _scheduleList.SetItemTooltip(itemIndex, _scheduleList.GetItemText(itemIndex));
                _scheduleList.MoveItem(itemIndex, 0);
                _scheduleList.GetVScrollBar().Value = 0;
            }
        }
    }

    private void SetLabelText(string nodeName, string text)
    {
        var label = GetOverlayContentNode<Label>(nodeName);
        if (label != null)
        {
            label.Text = text;
        }
    }

    private void OnAdvisorPressed()
    {
        var city = _context.SelectedCity;
        var world = _context.TurnManager?.World;
        var localization = _context.Localization;
        if (city == null || world == null || localization == null)
        {
            return;
        }

        var advisor = FindPoliticsAdvisor(world, city);
        var role = world.GetFaction(city.OwnerFactionId)?.ChancellorOfficerId == advisor?.Id
            ? localization.T("ui.chancellor") ?? "Chancellor"
            : localization.T("ui.local_place") ?? "Local";
        var advice = BuildInternalAffairsAdvice(city, GetSelectedJobType(),
            Math.Max(0, (int)(_goldSpinBox?.Value ?? 0)),
            Math.Max(1, (int)(_durationSpinBox?.Value ?? 1)), localization);
        _context.ShowAdvisorMessage(advisor, role, advice);
    }

    private OfficerData? FindPoliticsAdvisor(WorldState world, CityData city)
    {
        var faction = world.GetFaction(city.OwnerFactionId);
        var chancellor = faction != null ? world.GetOfficer(faction.ChancellorOfficerId) : null;
        if (IsOfficerAvailableForAdvice(chancellor, world))
        {
            return chancellor;
        }

        return city.OfficerIds
            .Select(world.GetOfficer)
            .Where(officer => IsOfficerAvailableForAdvice(officer, world))
            .Cast<OfficerData>()
            .OrderByDescending(officer => officer.Politics)
            .ThenByDescending(officer => officer.Intelligence)
            .ThenBy(officer => officer.Id)
            .FirstOrDefault();
    }

    private static bool IsOfficerAvailableForAdvice(OfficerData? officer, WorldState world)
    {
        return officer != null &&
               officer.CaptiveFactionId <= 0 &&
               officer.IsAliveIn(world.Year);
    }

    private string BuildInternalAffairsAdvice(
        CityData city,
        InternalAffairsJobType jobType,
        int monthlyGold,
        int months,
        LocalizationService localization)
    {
        var plan = localization.Format("fmt.internal_affairs_advice_plan", GetJobName(jobType), monthlyGold, months);
        var focus = jobType switch
        {
            InternalAffairsJobType.Farm => city.Farm < 60 || city.Food < 900
                ? localization.T("ui.internal_affairs_advice_farm_priority")
                : localization.T("ui.internal_affairs_advice_farm_steady"),
            InternalAffairsJobType.Commercial => city.Commercial < 60 || city.Gold < 600
                ? localization.T("ui.internal_affairs_advice_commercial_priority")
                : localization.T("ui.internal_affairs_advice_commercial_steady"),
            InternalAffairsJobType.Defend => city.Defense < 60
                ? localization.T("ui.internal_affairs_advice_defense_priority")
                : localization.T("ui.internal_affairs_advice_defense_steady"),
            InternalAffairsJobType.WaterControl => city.DisasterPrevention < 55
                ? localization.T("ui.internal_affairs_advice_water_priority")
                : localization.T("ui.internal_affairs_advice_water_steady"),
            InternalAffairsJobType.Construction => localization.T("ui.internal_affairs_advice_construction"),
            InternalAffairsJobType.Extraction => ResourceRules.HasExtractableResource(city)
                ? localization.T("ui.internal_affairs_advice_extraction")
                : localization.T("ui.internal_affairs_advice_extraction_unavailable"),
            InternalAffairsJobType.Survey => _context.TurnManager?.World != null && ResourceRules.HasSurveyableResource(_context.TurnManager.World, city)
                ? localization.T("ui.internal_affairs_advice_survey")
                : localization.T("ui.internal_affairs_advice_survey_unavailable"),
            _ => localization.T("ui.no_advice")
        };
        return $"{plan}{focus}";
    }

    private void OnConfirmPressed()
    {
        var city = _context.SelectedCity;
        var world = _context.TurnManager?.World;
        var commandResolver = _context.CommandResolver;
        var localization = _context.Localization;
        if (city == null || world == null || commandResolver == null || localization == null)
        {
            return;
        }

        if (_selectedOfficerId <= 0)
        {
            SetWarning(localization.T("ui.select_officer_warning"));
            _context.ReopenDialog(OverlayRoot);
            return;
        }

        CommitSpinBoxEdits();

        var months = Math.Max(1, (int)(_durationSpinBox?.Value ?? 1));
        var investedGold = Math.Max(0, (int)(_goldSpinBox?.Value ?? 0));
        int officerId = _selectedOfficerId;
        var result = commandResolver.ScheduleInternalAffairs(
            _context.TurnManager!.GetPlayerFactionId(),
            city.Id,
            officerId,
            GetSelectedJobType(),
            months,
            GetSelectedConstructionProjectType(),
            investedGold,
            partsLimit: (int)(_partsLimit?.Value ?? 0));
        _context.AddLog(_context.GetLocalizedResultMessage(result), isPlayerRelated: true);
        if (result.Success)
        {
            _latestScheduleId = world.InternalAffairsSchedules.Last(s => s.CityId == city.Id && s.OfficerId == officerId).Id;
            PlayerChoices.Record(world, city.OwnerFactionId, PlayerChoices.Affairs(GetSelectedJobType(), GetSelectedConstructionProjectType()));
            _context.UiEventHub.PublishCityStateChanged(city.Id, city.OwnerFactionId);
            _context.UiEventHub.PublishOfficerStateChanged(officerId, city.Id, city.OwnerFactionId);
            _selectedOfficerId = -1;
            ResetGoldSuggestionState();
            Populate(keepSelection: true);
            _context.RefreshMapVisuals();
            SetWarning(string.Empty);
        }
        else
        {
            SetWarning(_context.GetLocalizedResultMessage(result));
        }
    }

    private void OnSelectOfficerPressed()
    {
        var localization = _context.Localization;
        if (_context.SelectedCity == null || _context.TurnManager?.World == null || localization == null)
        {
            return;
        }

        var candidateOfficerIds = _context.GetAvailableCityOfficerIds();
        if (candidateOfficerIds.Count == 0)
        {
            SetWarning(localization.T("ui.select_officer_warning"));
            return;
        }

        _context.ShowOfficerSelectorDialog(
            localization.T("ui.internal_affairs_officer"),
            candidateOfficerIds,
            HudController.OfficerSelectorPrimaryStat.Politics,
            officerId =>
            {
                _selectedOfficerId = officerId;
                UpdateSelectedOfficerSummary();
                SetWarning(string.Empty);
            },
            () => _context.Localization?.T("ui.internal_affairs_officer") ?? localization.T("ui.internal_affairs_officer"));
    }

    private void OnScheduleSelected(long _index)
    {
        SyncSelectedOfficerWithScheduleSelection();
        UpdateScheduleActionButtons();
    }

    private void OnJobSelectionChanged(long _index)
    {
        RefreshConstructionProjectOptionText();
        RefreshConstructionProjectVisibility();
        Callable.From(UpdateOverlayLayoutNow).CallDeferred();
        if (_goldSpinBox != null && !_goldValueManuallyEdited)
        {
            SetGoldSpinBoxValue(GetSuggestedInvestmentGold());
        }
    }

    private void OnDurationValueChanged(double _value)
    {
        if (_goldSpinBox != null && !_goldValueManuallyEdited)
        {
            SetGoldSpinBoxValue(GetSuggestedInvestmentGold());
        }
        RefreshBudgetPreview();
    }

    private void OnGoldValueChanged(double _value)
    {
        RefreshBudgetPreview();
        if (_isUpdatingGoldSpinBox)
        {
            return;
        }

        _goldValueManuallyEdited = true;
    }

    private void SetGoldSpinBoxValue(int value)
    {
        if (_goldSpinBox == null)
        {
            return;
        }

        _isUpdatingGoldSpinBox = true;
        _goldSpinBox.Value = value;
        _isUpdatingGoldSpinBox = false;
    }

    private void ResetGoldSuggestionState()
    {
        _goldValueManuallyEdited = false;
        if (_goldSpinBox != null)
        {
            SetGoldSpinBoxValue(GetSuggestedInvestmentGold());
        }
    }

    private void CommitSpinBoxEdits()
    {
        CommitSpinBoxEdit(_durationSpinBox);
        CommitSpinBoxEdit(_goldSpinBox);
        CommitSpinBoxEdit(_partsLimit);
    }

    private static void CommitSpinBoxEdit(SpinBox? spinBox)
    {
        if (spinBox == null)
        {
            return;
        }

        var lineEdit = spinBox.GetLineEdit();
        if (lineEdit == null)
        {
            return;
        }

        var text = lineEdit.Text?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (double.TryParse(text, out var parsedValue))
        {
            spinBox.Value = parsedValue;
        }
    }

    private void OnTerminatePressed()
    {
        var world = _context.TurnManager?.World;
        var commandResolver = _context.CommandResolver;
        var localization = _context.Localization;
        if (world == null || commandResolver == null || localization == null)
        {
            return;
        }

        var selectedIds = _context.GetSelectedItemMetadataIds(_scheduleList);
        if (selectedIds.Count == 0)
        {
            SetWarning(localization.T("ui.select_internal_affairs_schedule_warning"));
            return;
        }

        var result = commandResolver.TerminateInternalAffairsSchedule(_context.TurnManager!.GetPlayerFactionId(), selectedIds[0]);
        _context.AddLog(_context.GetLocalizedResultMessage(result), isPlayerRelated: true);
        if (_context.SelectedCity != null && result.Success)
        {
            _context.UiEventHub.PublishCityStateChanged(_context.SelectedCity.Id, _context.SelectedCity.OwnerFactionId);
        }
        Populate();
    }

    private void OnPausePressed()
    {
        var commandResolver = _context.CommandResolver;
        var localization = _context.Localization;
        if (_context.TurnManager?.World == null || commandResolver == null || localization == null)
        {
            return;
        }

        var selectedIds = _context.GetSelectedItemMetadataIds(_scheduleList);
        if (selectedIds.Count == 0)
        {
            SetWarning(localization.T("ui.select_internal_affairs_schedule_warning"));
            return;
        }

        var result = commandResolver.PauseInternalAffairsSchedule(_context.TurnManager!.GetPlayerFactionId(), selectedIds[0]);
        HandleScheduleActionResult(result);
    }

    private void OnResumePressed()
    {
        var commandResolver = _context.CommandResolver;
        var localization = _context.Localization;
        if (_context.TurnManager?.World == null || commandResolver == null || localization == null)
        {
            return;
        }

        var selectedIds = _context.GetSelectedItemMetadataIds(_scheduleList);
        if (selectedIds.Count == 0)
        {
            SetWarning(localization.T("ui.select_internal_affairs_schedule_warning"));
            return;
        }

        var selectedSchedule = GetSelectedSchedule();
        var resumeOfficerId = selectedSchedule?.State == InternalAffairsScheduleState.Paused ? _selectedOfficerId : 0;
        var result = commandResolver.ResumeInternalAffairsSchedule(_context.TurnManager!.GetPlayerFactionId(), selectedIds[0], resumeOfficerId);
        HandleScheduleActionResult(result);
    }

    private void OnCancelCurrentMonthPressed()
    {
        var commandResolver = _context.CommandResolver;
        var localization = _context.Localization;
        if (_context.TurnManager?.World == null || commandResolver == null || localization == null)
        {
            return;
        }

        var selectedIds = _context.GetSelectedItemMetadataIds(_scheduleList);
        if (selectedIds.Count == 0)
        {
            SetWarning(localization.T("ui.select_internal_affairs_schedule_warning"));
            return;
        }

        var result = commandResolver.CancelCurrentMonthInternalAffairsSchedule(_context.TurnManager!.GetPlayerFactionId(), selectedIds[0]);
        HandleScheduleActionResult(result);
    }

    private void UpdateSelectedOfficerSummary()
    {
        var localization = _context.Localization;
        if (_selectedOfficerLabel == null || localization == null)
        {
            return;
        }

        var officer = _selectedOfficerId > 0 ? _context.TurnManager?.World?.GetOfficer(_selectedOfficerId) : null;
        var officerName = officer != null ? localization.GetOfficerName(officer) : localization.T("ui.unassigned");
        _selectedOfficerLabel.Text = $"{localization.T("ui.internal_affairs_officer")}: {officerName}";
        RefreshBudgetPreview();
    }

    private void SyncSelectedOfficerWithScheduleSelection()
    {
        var city = _context.SelectedCity;
        var schedule = GetSelectedSchedule();
        if (city == null || schedule == null)
        {
            UpdateSelectedOfficerSummary();
            UpdateScheduleActionButtons();
            return;
        }

        if (schedule.State == InternalAffairsScheduleState.Paused)
        {
            var availableOfficerIds = _context.GetAvailableCityOfficerIds();
            if (!availableOfficerIds.Contains(_selectedOfficerId))
            {
                _selectedOfficerId = _context.GetRecommendedInternalAffairsOfficerId(city.Id, schedule.JobType);
            }
        }

        UpdateSelectedOfficerSummary();
        UpdateScheduleActionButtons();
    }

    private InternalAffairsScheduleData? GetSelectedSchedule()
    {
        var world = _context.TurnManager?.World;
        var selectedIds = _context.GetSelectedItemMetadataIds(_scheduleList);
        if (world == null || selectedIds.Count == 0)
        {
            return null;
        }

        return world.InternalAffairsSchedules.FirstOrDefault(schedule => schedule.Id == selectedIds[0]);
    }

    private InternalAffairsJobType GetSelectedJobType()
    {
        if (_jobOption == null || _jobOption.Selected < 0)
        {
            return InternalAffairsJobType.Farm;
        }

        var metadata = _jobOption.GetItemMetadata(_jobOption.Selected);
        return metadata.VariantType == Variant.Type.Int
            ? (InternalAffairsJobType)metadata.AsInt32()
            : InternalAffairsJobType.Farm;
    }

    private ConstructionProjectType GetSelectedConstructionProjectType()
    {
        if (GetSelectedJobType() is not (InternalAffairsJobType.Construction or InternalAffairsJobType.Manufacturing) || _constructionProjectOption == null || _constructionProjectOption.Selected < 0)
        {
            return ConstructionProjectType.None;
        }

        var metadata = _constructionProjectOption.GetItemMetadata(_constructionProjectOption.Selected);
        return metadata.VariantType == Variant.Type.Int
            ? (ConstructionProjectType)metadata.AsInt32()
            : ConstructionProjectType.None;
    }

    private string GetJobName(InternalAffairsJobType jobType)
    {
        if (_context.Localization == null)
        {
            return jobType.ToString();
        }

        return jobType switch
        {
            InternalAffairsJobType.Farm => _context.Localization.T("command.internal_affairs.farm"),
            InternalAffairsJobType.Commercial => _context.Localization.T("command.internal_affairs.commercial"),
            InternalAffairsJobType.Defend => _context.Localization.T("command.internal_affairs.defend"),
            InternalAffairsJobType.WaterControl => _context.Localization.T("command.internal_affairs.disaster_prevention"),
            InternalAffairsJobType.Construction => _context.Localization.T("command.internal_affairs.construction"),
            InternalAffairsJobType.Manufacturing => _context.Localization.T("command.internal_affairs.manufacturing"),
            InternalAffairsJobType.Extraction => _context.Localization.T("command.internal_affairs.extraction"),
            InternalAffairsJobType.Survey => _context.Localization.T("command.internal_affairs.survey"),
            _ => jobType.ToString()
        };
    }

    private string GetSurveyAvailabilityText(ResourceRules.SurveyAvailability availability)
    {
        if (_context.Localization == null)
        {
            return string.Empty;
        }

        return availability switch
        {
            ResourceRules.SurveyAvailability.Available => _context.Localization.T("ui.internal_affairs_advice_survey"),
            ResourceRules.SurveyAvailability.AvailableWithoutResourcePoint => _context.Localization.T("ui.internal_affairs_advice_survey_no_resource_point"),
            ResourceRules.SurveyAvailability.ResourceStillAvailable => _context.Localization.T("ui.internal_affairs_survey_has_reserve"),
            ResourceRules.SurveyAvailability.RenewableResource => _context.Localization.T("ui.internal_affairs_survey_wood_regrows"),
            ResourceRules.SurveyAvailability.AttemptsExhausted => _context.Localization.T("ui.internal_affairs_survey_attempts_exhausted"),
            ResourceRules.SurveyAvailability.DiscoveryPoolExhausted => _context.Localization.T("ui.internal_affairs_survey_discovery_pool_exhausted"),
            _ => _context.Localization.T("ui.internal_affairs_advice_survey_unavailable")
        };
    }

    private string GetConstructionProjectName(ConstructionProjectType projectType)
    {
        if (_context.Localization == null)
        {
            return projectType.ToString();
        }

        return projectType switch
        {
            ConstructionProjectType.BowWorkshop => _context.Localization.T("construction_project.bow_workshop"),
            ConstructionProjectType.Market => _context.Localization.T("construction_project.market"),
            ConstructionProjectType.SiegeWorkshop => _context.Localization.T("construction_project.siege_workshop"),
            ConstructionProjectType.HorsePasture => _context.Localization.T("construction_project.horse_pasture"),
            ConstructionProjectType.ResourceDepot => _context.Localization.T("construction_project.resource_depot"),
            ConstructionProjectType.Granary => _context.Localization.T("construction_project.granary"),
            ConstructionProjectType.HorseStable => _context.Localization.T("construction_project.horse_stable"),
            ConstructionProjectType.Ram => _context.Localization.T("construction_project.ram"),
            ConstructionProjectType.Catapult => _context.Localization.T("construction_project.catapult"),
            ConstructionProjectType.Ladder => _context.Localization.T("construction_project.ladder"),
            ConstructionProjectType.Parts => _context.Localization.T("product.parts"),
            ConstructionProjectType.SupplyCart => _context.Localization.T("construction_project.supply_cart"),
            _ => _context.Localization.T("ui.none")
        };
    }

    private string GetScheduleJobName(CityData city, InternalAffairsScheduleData schedule)
    {
        var jobName = GetJobName(schedule.JobType);
        if (schedule.JobType is not (InternalAffairsJobType.Construction or InternalAffairsJobType.Manufacturing))
        {
            return jobName;
        }

        var health = StorageConditionRules.Health(city, schedule.ConstructionProjectType);
        if (health < 100 && _context.Localization is { } localization)
            jobName = localization.T(health == 0 ? "ui.rebuild" : "ui.repair");
        if (schedule.RemainingPartsToProduce > 0)
            jobName += " " + _context.Localization?.Format("fmt.parts_batch_remaining", schedule.RemainingPartsToProduce);
        return $"{jobName} ({GetConstructionProjectName(schedule.ConstructionProjectType)} {GetConstructionProjectProgressText(city, schedule.ConstructionProjectType)})";
    }

    private string GetConstructionProjectProgressText(CityData city, ConstructionProjectType projectType)
    {
        var localization = _context.Localization;
        if (localization == null)
        {
            return string.Empty;
        }

        if (ConstructionRules.IsFacilityProject(projectType))
        {
            return localization.FormatFacilityProgress(city, projectType);
        }

        var count = ConstructionRules.GetProjectValue(city, projectType);
        var progress = ConstructionRules.GetProjectProgress(city, projectType);
        var required = ConstructionRules.GetRequiredPointsForNextValue(projectType, count);
        return localization.Format("fmt.facility_level_progress", count, progress, required);
    }

    private int GetSuggestedInvestmentGold()
    {
        return 100;
    }

    private string GetScheduleStateText(InternalAffairsScheduleData schedule)
    {
        var localization = _context.Localization;
        var world = _context.TurnManager?.World;
        if (localization == null || world == null)
        {
            return schedule.State.ToString();
        }

        if (schedule.SkipExecutionYear == world.Year && schedule.SkipExecutionMonth == world.Month)
        {
            return localization.T("ui.internal_affairs_status_cancelled_this_month");
        }

        return schedule.State switch
        {
            InternalAffairsScheduleState.Active => localization.T("ui.internal_affairs_status_active"),
            InternalAffairsScheduleState.Paused => localization.T("ui.internal_affairs_status_paused"),
            _ => schedule.State.ToString()
        };
    }

    private string GetAuthorizedPlanSourceText(CityData city)
    {
        var localization = _context.Localization;
        if (localization == null)
        {
            return city.PrefectPlanIsPlayerDirected ? "Player" : "Prefect";
        }

        return city.PrefectPlanIsPlayerDirected
            ? localization.T("ui.prefect_plan_source.player")
            : localization.T("ui.prefect_plan_source.prefect");
    }

    private void HandleScheduleActionResult(CommandResult result)
    {
        _context.AddLog(_context.GetLocalizedResultMessage(result), isPlayerRelated: true);
        if (_context.SelectedCity != null && result.Success)
        {
            _context.UiEventHub.PublishCityStateChanged(_context.SelectedCity.Id, _context.SelectedCity.OwnerFactionId);
            _context.RefreshMapVisuals();
        }

        Populate();
        SetWarning(string.Empty);
    }

    private void UpdateScheduleActionButtons()
    {
        var schedule = GetSelectedSchedule();
        var world = _context.TurnManager?.World;
        var hasSelection = schedule != null;
        var isPaused = schedule?.State == InternalAffairsScheduleState.Paused;
        var isActive = schedule?.State == InternalAffairsScheduleState.Active;
        var cancelledThisMonth = schedule != null &&
                                 world != null &&
                                 schedule.SkipExecutionYear == world.Year &&
                                 schedule.SkipExecutionMonth == world.Month;

        if (_pauseButton != null)
        {
            _pauseButton.Disabled = !(hasSelection && isActive);
        }

        if (_resumeButton != null)
        {
            _resumeButton.Disabled = !isPaused;
        }

        if (_cancelCurrentMonthButton != null)
        {
            _cancelCurrentMonthButton.Disabled = !(hasSelection && isActive && !cancelledThisMonth);
        }

        if (_terminateButton != null)
        {
            _terminateButton.Disabled = !hasSelection;
        }
    }

    private void RefreshConstructionProjectVisibility()
    {
        if (_constructionProjectRow == null)
        {
            return;
        }

        _constructionProjectRow.Visible = GetSelectedJobType() is InternalAffairsJobType.Construction or InternalAffairsJobType.Manufacturing;
        if (_partsLimit?.GetParent() is Control partsRow)
            partsRow.Visible = GetSelectedJobType() == InternalAffairsJobType.Manufacturing &&
                GetSelectedConstructionProjectType() == ConstructionProjectType.Parts;
        RefreshConstructionProjectLabel();
        if (_durationSpinBox != null)
        {
            var restoring = GetSelectedJobType() == InternalAffairsJobType.Construction && _context.SelectedCity is { } city &&
                StorageConditionRules.Health(city, GetSelectedConstructionProjectType()) < 100;
            if (_goldSpinBox != null)
            {
                _goldSpinBox.Editable = !restoring;
                if (restoring) SetGoldSpinBoxValue(InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(InternalAffairsJobType.Construction, 1));
            }
            var singleMonth = GetSelectedJobType() == InternalAffairsJobType.Survey || restoring;
            _durationSpinBox.Editable = !singleMonth;
            if (singleMonth)
            {
                _durationSpinBox.Value = 1;
            }
        }
        RefreshBudgetPreview();
    }

    private void RefreshBudgetPreview()
    {
        if (_budgetPreview == null || _context.Localization is not { } text ||
            _context.SelectedCity is not { } city || _context.TurnManager?.World is not { } world) return;
        var job = GetSelectedJobType();
        var project = GetSelectedConstructionProjectType();
        bool existing = CommandResolver.HasActiveInternalAffairsJob(world, city.Id, job, project);
        if (_confirmButton != null) _confirmButton.Disabled = existing;
        if (existing)
        {
            _budgetPreview.Text = text.T("ui.plan_existing");
            _budgetPreview.AddThemeColorOverride("font_color", new Color("ffdb82"));
            return;
        }
        var officer = world.GetOfficer(_selectedOfficerId);
        bool repair = job == InternalAffairsJobType.Construction && StorageConditionRules.Health(city, project) < 100;
        int months = repair || job == InternalAffairsJobType.Survey ? 1 : Math.Clamp((int)(_durationSpinBox?.Value ?? 1), 1, 24);
        int gold = (int)(_goldSpinBox?.Value ?? 0);
        if (repair || gold <= 0) gold = InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(job, months);
        int monthly = InternalAffairsPlanningRules.GetInternalAffairsMonthlyGoldCost(gold, months, months);
        long total = (long)monthly * months;
        var lines = new System.Collections.Generic.List<string>
        {
            text.Format("fmt.plan_gold", monthly, months, total, city.Gold)
        };
        if (city.Gold < total) lines.Add(text.Format("fmt.plan_gap", total - city.Gold));

        var cost = ConstructionRules.StrategicResourceCost.None;
        bool shortTerm = false;
        if (project != ConstructionProjectType.None)
        {
            cost = StorageConditionRules.Cost(city, project);
            if (repair) lines.Add(text.T("ui.plan_repair"));
            else if (officer != null)
            {
                int points = CommandResolver.MonthlyConstructionPoints(world, officer,
                    new InternalAffairsScheduleData { JobType = job, InvestedGold = monthly });
                if (job == InternalAffairsJobType.Manufacturing)
                    points = CommandResolver.ManufacturingPoints(world, city, project, points);
                int progress = ConstructionRules.GetProjectProgress(city, project);
                int required = ConstructionRules.GetRequiredPointsForNextValue(project, ConstructionRules.GetProjectValue(city, project));
                int eta = points > 0 ? Math.Max(1, (required - progress + points - 1) / points) : 0;
                shortTerm = eta > months;
                if (eta > 0) lines.Add(text.Format("fmt.plan_progress", progress, required, points, eta)
                    + (shortTerm ? text.T("ui.plan_extend") : ""));
            }
        }
        else if (officer != null && job is InternalAffairsJobType.Defend or InternalAffairsJobType.WaterControl
            or InternalAffairsJobType.Farm or InternalAffairsJobType.Commercial)
        {
            int gain = CommandResolver.MonthlyDomesticGains(world, officer, job, monthly).Primary;
            if (job == InternalAffairsJobType.Defend)
                cost = new(0, 0, ConstructionRules.GetDefenseStoneCost(gain + ConstructionRules.GetSiegeWorkshopDefenseRepairBonus(city)));
            else if (job == InternalAffairsJobType.WaterControl)
                cost = ConstructionRules.GetDisasterPreventionResourceCost(gain + ConstructionRules.GetSiegeWorkshopDisasterPreventionBonus(city));
            else
            {
                int current = job == InternalAffairsJobType.Farm ? city.Farm : city.Commercial;
                lines.Add(text.Format("fmt.plan_gain", GetJobName(job), current, Math.Min(100, current + gain)));
            }
        }
        var shortage = !ConstructionRules.CanAffordResourceCost(city, cost);
        if (!cost.IsEmpty)
        {
            var materials = text.Format(project == ConstructionProjectType.None ? "fmt.plan_month_materials" : "fmt.plan_materials",
                city.Wood, cost.Wood, city.Metal, cost.Metal, city.Stone, cost.Stone);
            if (cost.Parts > 0) materials += text.Format("fmt.plan_parts", city.Parts, cost.Parts);
            lines.Add(materials);
            if (shortage) lines.Add(text.T(project == ConstructionProjectType.None ? "ui.plan_reduced" : "ui.plan_missing"));
        }
        _budgetPreview.Text = string.Join("\n", lines);
        _budgetPreview.AddThemeColorOverride("font_color", new Color(shortage || city.Gold < total || shortTerm ? "ffb580" : "eed6a3"));
    }

    private void RefreshConstructionProjectLabel()
    {
        if (_context.Localization == null)
        {
            return;
        }

        var labelKey = GetSelectedJobType() == InternalAffairsJobType.Manufacturing
            ? "ui.internal_affairs_manufacturing_project"
            : "ui.internal_affairs_construction_project";
        SetLabelText("ConstructionProjectRow/ConstructionProjectLabel", _context.Localization.T(labelKey));
    }

    private void SetWarning(string text)
    {
        if (_warningLabel != null)
        {
            _warningLabel.Text = text;
        }
    }
}
