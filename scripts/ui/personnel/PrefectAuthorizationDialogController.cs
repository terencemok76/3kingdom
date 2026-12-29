using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal sealed class PrefectAuthorizationDialogController : FloatingOverlayController
{
    private readonly PersonnelUiContext _context;
    private OptionButton? _authorizationOption;
    private HBoxContainer? _directionRow;
    private OptionButton? _directionOption;
    private HBoxContainer? _planJobRow;
    private HBoxContainer? _planDurationRow;
    private OptionButton? _planJobOption;
    private SpinBox? _planDurationSpinBox;
    private Label? _summaryLabel;
    private Button? _advisorButton;
    private Button? _confirmButton;
    private bool _signalsConnected;
    protected override Vector2 MinimumOverlaySize => new(500.0f, 430.0f);

    public PrefectAuthorizationDialogController(PersonnelUiContext context)
        : base(context, "res://scenes/ui/personnel/PrefectAuthorizationDialog.tscn")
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

        Populate();
        RefreshText();
        ShowOverlay();
    }

    public void RefreshIfOpen()
    {
        if (OverlayRoot?.Visible != true)
        {
            return;
        }

        Populate();
        RefreshText();
    }

    public void RefreshText()
    {
        if (_context.Localization == null || !EnsureOverlayReady())
        {
            return;
        }

        SetOverlayTitleText(_context.Localization.T("command.personnel.prefect_authorization"));
        SetLabelText("AuthorizationLabel", _context.Localization.T("ui.prefect_authorization_mode"));
        SetLabelText("PlanJobRow/PlanJobLabel", _context.Localization.T("ui.internal_affairs_job"));
        SetLabelText("PlanDurationRow/PlanDurationLabel", _context.Localization.T("ui.internal_affairs_duration"));
        SetLabelText("DirectionRow/DirectionLabel", _context.Localization.T("ui.prefect_direction"));
        PopulateDirections();
        if (_confirmButton != null)
        {
            _confirmButton.Text = _context.Localization.T("ui.confirm_plan");
        }
        if (_advisorButton != null) _advisorButton.Text = _context.Localization.T("ui.personnel_advice_authorization");

        RefreshAuthorizationOptionTexts();
        RefreshPlanJobOptionTexts();
        UpdateSummary();
    }

    protected override void OnOverlayContentReady(VBoxContainer root)
    {
        _authorizationOption = root.GetNodeOrNull<OptionButton>("AuthorizationOption");
        _directionRow = root.GetNodeOrNull<HBoxContainer>("DirectionRow");
        _directionOption = root.GetNodeOrNull<OptionButton>("DirectionRow/DirectionOption");
        _planJobRow = root.GetNodeOrNull<HBoxContainer>("PlanJobRow");
        _planDurationRow = root.GetNodeOrNull<HBoxContainer>("PlanDurationRow");
        _planJobOption = root.GetNodeOrNull<OptionButton>("PlanJobRow/PlanJobOption");
        _planDurationSpinBox = root.GetNodeOrNull<SpinBox>("PlanDurationRow/PlanDurationSpinBox");
        _summaryLabel = root.GetNodeOrNull<Label>("SummaryLabel");
        _advisorButton = root.GetNodeOrNull<Button>("ConfirmRow/AdvisorButton");
        _confirmButton = root.GetNodeOrNull<Button>("ConfirmRow/ConfirmButton");
        if (_confirmButton != null)
        {
            _context.ApplyCommandButtonTheme(_confirmButton);
        }
        if (_advisorButton != null) _context.ApplyCommandButtonTheme(_advisorButton);

        if (!_signalsConnected)
        {
            if (_authorizationOption != null)
            {
                _authorizationOption.ItemSelected += _ =>
                {
                    UpdatePlanInputsVisibility();
                    UpdateSummary();
                };
            }

            if (_planJobOption != null)
            {
                _planJobOption.ItemSelected += _ => UpdateSummary();
            }
            if (_directionOption != null)
            {
                _directionOption.ItemSelected += _ => UpdateSummary();
            }

            if (_confirmButton != null)
            {
                _confirmButton.Pressed += OnConfirmPressed;
            }
            if (_advisorButton != null) _advisorButton.Pressed += OnAdvisorPressed;

            _signalsConnected = true;
        }
    }

    private void Populate()
    {
        if (_authorizationOption == null || _context.Localization == null)
        {
            return;
        }

        _authorizationOption.Clear();
        AddAuthorizationOption(PrefectAuthorizationType.None);
        AddAuthorizationOption(PrefectAuthorizationType.Half);
        AddAuthorizationOption(PrefectAuthorizationType.Full);
        PopulatePlanJobOptions();
        _directionOption?.Clear();
        PopulateDirections();

        var city = _context.SelectedCity;
        var selectedIndex = 0;
        if (city != null)
        {
            selectedIndex = city.PrefectAuthorizationType switch
            {
                PrefectAuthorizationType.Half => 1,
                PrefectAuthorizationType.Full => 2,
                PrefectAuthorizationType.Direction => 1,
                _ => 0
            };
        }

        if (_authorizationOption.ItemCount > selectedIndex)
        {
            _authorizationOption.Select(selectedIndex);
        }

        if (_planDurationSpinBox != null)
        {
            _planDurationSpinBox.Value = city != null && city.PrefectPlanTotalMonths > 0
                ? city.PrefectPlanTotalMonths
                : 3;
        }

        if (_planJobOption != null && city != null)
        {
            for (var index = 0; index < _planJobOption.ItemCount; index += 1)
            {
                var metadata = _planJobOption.GetItemMetadata(index);
                if (metadata.VariantType == Variant.Type.Int && metadata.AsInt32() == (int)city.PrefectPlanJobType)
                {
                    _planJobOption.Select(index);
                    break;
                }
            }
        }

        UpdatePlanInputsVisibility();
        UpdateSummary();
    }

    private void AddAuthorizationOption(PrefectAuthorizationType authorizationType)
    {
        if (_authorizationOption == null || _context.Localization == null)
        {
            return;
        }

        _authorizationOption.AddItem(GetAuthorizationDisplayName(authorizationType));
        _authorizationOption.SetItemMetadata(_authorizationOption.ItemCount - 1, (int)authorizationType);
    }

    private void RefreshAuthorizationOptionTexts()
    {
        if (_authorizationOption == null || _context.Localization == null)
        {
            return;
        }

        var selectedAuthorizationType = GetSelectedAuthorizationType();
        _authorizationOption.Clear();
        AddAuthorizationOption(PrefectAuthorizationType.None);
        AddAuthorizationOption(PrefectAuthorizationType.Half);
        AddAuthorizationOption(PrefectAuthorizationType.Full);
        SelectAuthorizationOption(selectedAuthorizationType);
        UpdatePlanInputsVisibility();
    }

    private void RefreshPlanJobOptionTexts()
    {
        if (_planJobOption == null || _context.Localization == null)
        {
            return;
        }

        var selectedJobType = GetSelectedPlanJobType();
        PopulatePlanJobOptions();
        SelectPlanJobOption(selectedJobType);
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
        var world = _context.TurnManager?.World;
        var city = _context.SelectedCity;
        var localization = _context.Localization;
        if (world == null || city == null || localization == null) return;
        var advisor = _context.FindPersonnelAdvisor();
        var role = advisor?.Id == world.GetFaction(city.OwnerFactionId)?.ChancellorOfficerId ? localization.T("ui.chancellor") : localization.T("ui.local_place");
        var prefect = GetCityPrefect(world, city);
        var message = prefect == null
            ? localization.T("ui.personnel_advice_prefect_missing")
            : localization.Format(AuthorizationAdviceKey(), localization.GetOfficerName(prefect));
        _context.ShowAdvisorMessage(advisor, role, message);
    }

    private string AuthorizationAdviceKey() => GetSelectedAuthorizationType() switch
    {
        PrefectAuthorizationType.Full => "fmt.prefect_aid_full",
        PrefectAuthorizationType.Half => "fmt.prefect_aid_half",
        _ => "fmt.personnel_advice_authorization"
    };

    private string BuildHalfAuthorizationAdvice(WorldState world, CityData city, OfficerData prefect, LocalizationService localization)
    {
        var recommendedJob = ChooseRecommendedHalfAuthorizationJob(world, city, prefect);
        var recommendedMonths = ChooseRecommendedHalfAuthorizationMonths(city, recommendedJob, prefect);
        var selectedJob = GetSelectedPlanJobType();
        var selectedMonths = GetSelectedPlanDuration();
        var matchesRecommendation = selectedJob == recommendedJob && selectedMonths == recommendedMonths;
        return localization.Format(
            "fmt.personnel_advice_half_authorization",
            localization.GetOfficerName(prefect),
            GetJobDisplayName(recommendedJob),
            recommendedMonths,
            BuildHalfAuthorizationReason(city, recommendedJob, localization),
            GetJobDisplayName(selectedJob),
            selectedMonths,
            matchesRecommendation ? localization.T("ui.personnel_advice_good_choice") : localization.T("ui.personnel_advice_half_adjust"));
    }

    private static InternalAffairsJobType ChooseRecommendedHalfAuthorizationJob(WorldState world, CityData city, OfficerData prefect)
    {
        var activeJobs = new System.Collections.Generic.HashSet<InternalAffairsJobType>(
            world.InternalAffairsSchedules
                .Where(schedule => schedule.State == InternalAffairsScheduleState.Active && schedule.CityId == city.Id)
                .Select(schedule => schedule.JobType));
        var balancedCivil = (prefect.Politics + prefect.Intelligence) / 2;
        var defensiveBias = (prefect.Leadership + prefect.Intelligence + Math.Max(0, 100 - prefect.Ambition / 2)) / 3;
        var growthBias = (prefect.Politics + Math.Max(0, prefect.Ambition) + prefect.Loyalty / 2) / 3;
        var candidates = new (InternalAffairsJobType Job, int Score)[]
        {
            (InternalAffairsJobType.Farm, city.Farm - balancedCivil / 6 - (city.Population < 42000 ? 10 : 0) - (city.Food < 1800 ? 14 : 0)),
            (InternalAffairsJobType.Commercial, city.Commercial - growthBias / 6 - (city.Gold < 700 ? 18 : 0)),
            (InternalAffairsJobType.Defend, city.Defense - defensiveBias / 6 - (city.Defense < 55 ? 14 : 0) - (city.Troops < 1800 ? 6 : 0)),
            (InternalAffairsJobType.WaterControl, city.DisasterPrevention - prefect.Intelligence / 6 - (city.DisasterPrevention < 45 ? 12 : 0)),
            (InternalAffairsJobType.Construction, (city.Commercial + city.Defense) / 2 - (prefect.Leadership + prefect.Politics + prefect.Intelligence) / 21),
            (InternalAffairsJobType.Extraction, ResourceRules.GetExtractionPriority(city))
        };
        return candidates.Where(candidate => !activeJobs.Contains(candidate.Job) && candidate.Score < int.MaxValue).OrderBy(candidate => candidate.Score).ThenBy(candidate => (int)candidate.Job).First().Job;
    }

    private static int ChooseRecommendedHalfAuthorizationMonths(CityData city, InternalAffairsJobType job, OfficerData prefect) => job switch
    {
        InternalAffairsJobType.Farm when city.Farm < 45 => 4,
        InternalAffairsJobType.Commercial when city.Commercial < 45 => 4,
        InternalAffairsJobType.Defend when city.Defense < 50 => 4,
        InternalAffairsJobType.WaterControl when city.DisasterPrevention < 35 => 4,
        InternalAffairsJobType.Defend when prefect.Leadership >= 75 => 3,
        InternalAffairsJobType.Commercial when prefect.Politics >= 75 && prefect.Ambition >= 60 => 3,
        InternalAffairsJobType.Farm when prefect.Intelligence >= 70 => 3,
        _ => 2
    };

    private static string BuildHalfAuthorizationReason(CityData city, InternalAffairsJobType job, LocalizationService localization) => job switch
    {
        InternalAffairsJobType.Farm => localization.Format("ui.personnel_advice_half_farm_reason", city.Farm, city.Food),
        InternalAffairsJobType.Commercial => localization.Format("ui.personnel_advice_half_commercial_reason", city.Commercial, city.Gold),
        InternalAffairsJobType.Defend => localization.Format("ui.personnel_advice_half_defend_reason", city.Defense, city.Troops),
        InternalAffairsJobType.WaterControl => localization.Format("ui.personnel_advice_half_water_reason", city.DisasterPrevention),
        InternalAffairsJobType.Extraction => localization.T("ui.personnel_advice_half_extraction_reason"),
        _ => localization.T("ui.personnel_advice_half_construction_reason")
    };

    private void OnConfirmPressed()
    {
        var city = _context.SelectedCity;
        var turnManager = _context.TurnManager;
        var commandResolver = _context.CommandResolver;
        if (city == null || turnManager == null || commandResolver == null)
        {
            return;
        }

        var authorizationType = GetSelectedAuthorizationType();
        var result = commandResolver.ExecuteAuthorizePrefect(
            turnManager.GetPlayerFactionId(),
            city.Id,
            authorizationType);
        var logMessages = new System.Collections.Generic.List<string> { _context.GetLocalizedResultMessage(result) };
        if (result.Success && authorizationType == PrefectAuthorizationType.Half && _directionOption != null)
        {
            var previous = city.DevelopmentDirection;
            result = commandResolver.ExecuteSetCityDevelopmentDirection(turnManager.GetPlayerFactionId(), city.Id,
                (CityDevelopmentDirection)_directionOption.GetSelectedMetadata().AsInt32());
            if (result.Success && previous != city.DevelopmentDirection)
                PlayerChoices.Record(turnManager.World, city.OwnerFactionId, city.DevelopmentDirection switch
                {
                    CityDevelopmentDirection.Fortress => RulingStyle.Defense,
                    CityDevelopmentDirection.Agriculture => RulingStyle.Governance,
                    CityDevelopmentDirection.Balanced => null,
                    _ => RulingStyle.Wealth
                });
            logMessages.Add(_context.GetLocalizedResultMessage(result));
        }

        _context.AddLog(string.Join(" | ", logMessages.Where(message => !string.IsNullOrWhiteSpace(message))), isPlayerRelated: true);
        if (result.Success)
        {
            _context.UiEventHub.PublishCityStateChanged(city.Id, city.OwnerFactionId);
        }

        HideOverlay();
    }

    private void UpdateSummary()
    {
        if (_summaryLabel == null || _context.Localization == null)
        {
            return;
        }

        var city = _context.SelectedCity;
        var world = _context.TurnManager?.World;
        if (city == null || world == null)
        {
            _summaryLabel.Text = string.Empty;
            return;
        }

        var prefect = GetCityPrefect(world, city);
        var prefectName = prefect != null
            ? _context.Localization.GetOfficerName(prefect)
            : _context.Localization.T("ui.unassigned");

        var currentMode = GetAuthorizationDisplayName(city.PrefectAuthorizationType);
        var selectedMode = GetAuthorizationDisplayName(GetSelectedAuthorizationType());
        if (_authorizationOption != null)
            _authorizationOption.TooltipText = prefect == null ? _context.Localization.T("ui.personnel_advice_prefect_missing")
                : _context.Localization.Format(AuthorizationAdviceKey(), prefectName);
        var planText = city.PrefectPlanRemainingMonths > 0
            ? $"{GetJobDisplayName(city.PrefectPlanJobType)} / {city.PrefectPlanRemainingMonths}"
            : _context.Localization.T("ui.none");
        var currentPlanSourceText = city.PrefectPlanRemainingMonths > 0
            ? GetPlanSourceDisplayName(city.PrefectPlanIsPlayerDirected)
            : _context.Localization.T("ui.none");
        var pendingDirectionText = GetSelectedAuthorizationType() switch
        {
            PrefectAuthorizationType.Half when _directionOption != null =>
                GetDirectionName((CityDevelopmentDirection)_directionOption.GetSelectedMetadata().AsInt32()),
            PrefectAuthorizationType.Full => _context.Localization.Format("policy.next",
                _context.Localization.T($"policy.{FactionPolicyRules.Resolve(world, city.OwnerFactionId).Domestic}"),
                AnnualPrefectRules.Preview(world, city, AnnualPrefectRules.Current(world, city), _context.Localization)),
            _ => _context.Localization.T("ui.none")
        };

        _summaryLabel.Text =
            $"{_context.Localization.T("ui.prefect_authorization_prefect")}: {prefectName}\n" +
            $"{_context.Localization.T("ui.prefect_authorization_current")}: {currentMode}\n" +
            $"{_context.Localization.T("ui.prefect_current_direction")}: {GetDirectionName(city.DevelopmentDirection)}\n" +
            $"{_context.Localization.T("ui.prefect_authorization_pending")}: {selectedMode}\n" +
            $"{_context.Localization.T("ui.current_plan")}: {planText}\n" +
            $"{_context.Localization.T("ui.prefect_plan_source")}: {currentPlanSourceText}\n" +
            $"{_context.Localization.T("ui.prefect_selected_direction")}: {pendingDirectionText}";
    }

    private PrefectAuthorizationType GetSelectedAuthorizationType()
    {
        if (_authorizationOption == null || _authorizationOption.ItemCount == 0 || _authorizationOption.Selected < 0)
        {
            return PrefectAuthorizationType.None;
        }

        var metadata = _authorizationOption.GetItemMetadata(_authorizationOption.Selected);
        if (metadata.VariantType == Variant.Type.Int)
        {
            return (PrefectAuthorizationType)metadata.AsInt32();
        }

        return PrefectAuthorizationType.None;
    }

    private void SelectAuthorizationOption(PrefectAuthorizationType authorizationType)
    {
        if (_authorizationOption == null)
        {
            return;
        }

        for (var index = 0; index < _authorizationOption.ItemCount; index += 1)
        {
            var metadata = _authorizationOption.GetItemMetadata(index);
            if (metadata.VariantType == Variant.Type.Int && metadata.AsInt32() == (int)authorizationType)
            {
                _authorizationOption.Select(index);
                return;
            }
        }

        if (_authorizationOption.ItemCount > 0)
        {
            _authorizationOption.Select(0);
        }
    }

    private string GetAuthorizationDisplayName(PrefectAuthorizationType authorizationType)
    {
        if (_context.Localization == null)
        {
            return authorizationType.ToString();
        }

        return authorizationType switch
        {
            PrefectAuthorizationType.None => _context.Localization.T("ui.prefect_authorization.none"),
            PrefectAuthorizationType.Half => _context.Localization.T("ui.prefect_authorization.half"),
            PrefectAuthorizationType.Full => _context.Localization.T("ui.prefect_authorization.full"),
            PrefectAuthorizationType.Direction => _context.Localization.T("ui.prefect_authorization.half"),
            _ => authorizationType.ToString()
        };
    }

    private void PopulatePlanJobOptions()
    {
        if (_planJobOption == null)
        {
            return;
        }

        _planJobOption.Clear();
        AddPlanJobOption(InternalAffairsJobType.Farm);
        AddPlanJobOption(InternalAffairsJobType.Commercial);
        AddPlanJobOption(InternalAffairsJobType.Defend);
        AddPlanJobOption(InternalAffairsJobType.WaterControl);
        AddPlanJobOption(InternalAffairsJobType.Construction);
        AddPlanJobOption(InternalAffairsJobType.Extraction);
        if (_planJobOption.ItemCount > 0)
        {
            _planJobOption.Select(0);
        }
    }

    private void AddPlanJobOption(InternalAffairsJobType jobType)
    {
        if (_planJobOption == null)
        {
            return;
        }

        _planJobOption.AddItem(GetJobDisplayName(jobType));
        _planJobOption.SetItemMetadata(_planJobOption.ItemCount - 1, (int)jobType);
    }

    private void UpdatePlanInputsVisibility()
    {
        var visible = false;
        if (_directionRow != null) _directionRow.Visible = GetSelectedAuthorizationType() == PrefectAuthorizationType.Half;
        if (_planJobRow != null)
        {
            _planJobRow.Visible = visible;
        }

        if (_planDurationRow != null)
        {
            _planDurationRow.Visible = visible;
        }
    }

    private void PopulateDirections()
    {
        if (_directionOption == null || _context.Localization == null) return;
        var selected = _directionOption.Selected >= 0
            ? (CityDevelopmentDirection)_directionOption.GetSelectedMetadata().AsInt32()
            : _context.SelectedCity?.DevelopmentDirection ?? CityDevelopmentDirection.Balanced;
        _directionOption.Clear();
        foreach (var direction in System.Enum.GetValues<CityDevelopmentDirection>())
        {
            _directionOption.AddItem(GetDirectionName(direction));
            _directionOption.SetItemMetadata(_directionOption.ItemCount - 1, (int)direction);
            if (direction == CityDevelopmentDirection.Logistics)
                _directionOption.SetItemTooltip(_directionOption.ItemCount - 1, _context.Localization.T("ui.logistics_direction_hint"));
        }
        _directionOption.Select((int)selected);
    }

    private string GetDirectionName(CityDevelopmentDirection direction) =>
        _context.Localization?.GetDirectionName(direction) ?? direction.ToString();

    private InternalAffairsJobType GetSelectedPlanJobType()
    {
        if (_planJobOption == null || _planJobOption.Selected < 0)
        {
            return InternalAffairsJobType.Farm;
        }

        var metadata = _planJobOption.GetItemMetadata(_planJobOption.Selected);
        return metadata.VariantType == Variant.Type.Int
            ? (InternalAffairsJobType)metadata.AsInt32()
            : InternalAffairsJobType.Farm;
    }

    private void SelectPlanJobOption(InternalAffairsJobType jobType)
    {
        if (_planJobOption == null)
        {
            return;
        }

        for (var index = 0; index < _planJobOption.ItemCount; index += 1)
        {
            var metadata = _planJobOption.GetItemMetadata(index);
            if (metadata.VariantType == Variant.Type.Int && metadata.AsInt32() == (int)jobType)
            {
                _planJobOption.Select(index);
                return;
            }
        }

        if (_planJobOption.ItemCount > 0)
        {
            _planJobOption.Select(0);
        }
    }

    private int GetSelectedPlanDuration()
    {
        return _planDurationSpinBox != null
            ? Mathf.Clamp((int)_planDurationSpinBox.Value, 1, 24)
            : 3;
    }

    private string GetJobDisplayName(InternalAffairsJobType jobType)
    {
        return jobType switch
        {
            InternalAffairsJobType.Farm => _context.Localization?.T("command.internal_affairs.farm") ?? jobType.ToString(),
            InternalAffairsJobType.Commercial => _context.Localization?.T("command.internal_affairs.commercial") ?? jobType.ToString(),
            InternalAffairsJobType.Defend => _context.Localization?.T("command.internal_affairs.defend") ?? jobType.ToString(),
            InternalAffairsJobType.WaterControl => _context.Localization?.T("command.internal_affairs.disaster_prevention") ?? jobType.ToString(),
            InternalAffairsJobType.Construction => _context.Localization?.T("command.internal_affairs.construction") ?? jobType.ToString(),
            InternalAffairsJobType.Extraction => _context.Localization?.T("command.internal_affairs.extraction") ?? jobType.ToString(),
            _ => jobType.ToString()
        };
    }

    private string GetPlanSourceDisplayName(bool isPlayerDirected)
    {
        if (_context.Localization == null)
        {
            return isPlayerDirected ? "Player" : "Prefect";
        }

        return isPlayerDirected
            ? _context.Localization.T("ui.prefect_plan_source.player")
            : _context.Localization.T("ui.prefect_plan_source.prefect");
    }

    private static OfficerData? GetCityPrefect(WorldState world, CityData city)
    {
        return city.OfficerIds
            .Select(world.GetOfficer)
            .FirstOrDefault(officer =>
                officer != null &&
                OfficerAppointmentRules.HasAppointment(officer, OfficerAppointmentRules.Governor));
    }
}
