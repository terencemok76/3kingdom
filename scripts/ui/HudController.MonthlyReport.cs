using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private Control? _monthlyEconomyReportDialog;
    private PanelContainer? _monthlyEconomyReportPanel;
    private MonthlyEconomyResult? _pendingMonthlyEconomyReport;
    private Vector2 _monthlyReportDragOffset;
    private bool _isDraggingMonthlyReport;
    private bool _monthlyEconomyReportEnabled = true;
    private readonly List<(string Message, int OfficerId, string OfficerName)> _pendingAuthorityBlockNotices = new();
    private Control? _authorityBlockDialog;

    private void ShowMonthlyEconomyReport(MonthlyEconomyResult result)
    {
        if (!_monthlyEconomyReportEnabled || _localization == null || _turnManager?.World == null || _monthlyEconomyReportDialog != null)
        {
            return;
        }

        var world = _turnManager.World;
        var root = new Control
        {
            Name = "MonthlyEconomyReportDialog",
            LayoutMode = 1,
            AnchorsPreset = (int)Control.LayoutPreset.FullRect,
            AnchorRight = 1,
            AnchorBottom = 1,
            GrowHorizontal = Control.GrowDirection.Both,
            GrowVertical = Control.GrowDirection.Both,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(900, 620),
            Size = new Vector2(900, 620),
            Position = new Vector2(80, 70),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        panel.AddThemeStyleboxOverride("panel", CreateMonthlyReportPanelStyle());
        root.AddChild(panel);
        _monthlyEconomyReportPanel = panel;
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 10);
        panel.AddChild(content);

        var header = new HBoxContainer { CustomMinimumSize = new Vector2(0, 48), MouseFilter = Control.MouseFilterEnum.Stop };
        header.GuiInput += OnMonthlyReportHeaderGuiInput;
        content.AddChild(header);
        var title = new Label
        {
            Text = _localization.T("ui.monthly_report_title"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        title.AddThemeFontSizeOverride("font_size", 22);
        title.AddThemeColorOverride("font_color", new Color(0.94f, 0.84f, 0.62f));
        header.AddChild(title);
        var close = new Button { Text = "×", CustomMinimumSize = new Vector2(38, 32) };
        close.Pressed += CloseMonthlyEconomyReport;
        header.AddChild(close);

        var retrospective = BuildMonthlyAdvisorRetrospective(result, out var advisor);
        if (!string.IsNullOrEmpty(retrospective))
        {
            var reviewRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            reviewRow.AddThemeConstantOverride("separation", 10);
            if (advisor != null && BuildOfficerPortraitTexture(advisor.Id) is { } portraitTexture)
            {
                reviewRow.AddChild(new TextureRect
                {
                    Texture = portraitTexture,
                    CustomMinimumSize = new Vector2(64, 64),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
                });
            }

            var review = new Label
            {
                Text = retrospective,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center
            };
            review.AddThemeColorOverride("font_color", new Color(0.84f, 0.9f, 0.72f));
            reviewRow.AddChild(review);
            content.AddChild(reviewRow);
        }

        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        content.AddChild(scroll);
        var cities = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        cities.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(cities);
        var deliveries = result.PlayerRepairAidDeliveries
            .Select(delivery => _localization.FormatRepairAidDelivery(world, delivery))
            .Where(line => line.Length > 0).ToList();
        if (deliveries.Count > 0)
        {
            var aidPanel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            aidPanel.AddThemeStyleboxOverride("panel", CreateMonthlyReportCardStyle());
            var rows = new VBoxContainer();
            aidPanel.AddChild(rows);
            var heading = new Label { Text = _localization.T("ui.monthly_repair_aid") };
            heading.AddThemeFontSizeOverride("font_size", 18);
            heading.AddThemeColorOverride("font_color", new Color(0.94f, 0.84f, 0.62f));
            rows.AddChild(heading);
            foreach (var line in deliveries)
                rows.AddChild(new Label { Text = line, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            cities.AddChild(aidPanel);
        }
        if (result.PlayerCityEconomyReports.Count == 0)
        {
            cities.AddChild(new Label { Text = _localization.T("ui.monthly_report_no_cities") });
        }
        else
        {
            foreach (var report in result.PlayerCityEconomyReports)
            {
                var city = world.GetCity(report.CityId);
                if (city != null)
                {
                    cities.AddChild(CreateMonthlyReportCityCard(world, city, report, result));
                }
            }
        }

        var buttonRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        var dontShowAgain = new CheckBox
        {
            Text = _localization.T("ui.monthly_report_dont_show_again"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 34)
        };
        ConfigureMonthlyReportCheckbox(dontShowAgain);
        dontShowAgain.Toggled += OnMonthlyEconomyReportDontShowAgainToggled;
        buttonRow.AddChild(dontShowAgain);
        var acknowledge = new Button { Text = _localization.T("ui.monthly_report_close"), CustomMinimumSize = new Vector2(120, 36) };
        if (MainHudViewButton != null)
        {
            CopyButtonTheme(MainHudViewButton, acknowledge);
        }
        acknowledge.Pressed += CloseMonthlyEconomyReport;
        buttonRow.AddChild(acknowledge);
        content.AddChild(buttonRow);
        var overlayRoot = GetNodeOrNull<Control>("Root") as Node ?? this;
        overlayRoot.AddChild(root);
        _monthlyEconomyReportDialog = root;
    }

    private void QueueMonthlyEconomyReport(MonthlyEconomyResult result)
    {
        _pendingMonthlyEconomyReport = result;
        TryShowQueuedMonthlyEconomyReport();
    }

    private void TryShowQueuedMonthlyEconomyReport()
    {
        if (_pendingMonthlyEconomyReport == null || _activeEventPresentation != null || _pendingEventPresentations.Count > 0 ||
            _factionOutcomeDialog != null || _factionOutcomeQueue.Any(outcome => outcome.PortraitOfficerId > 0))
        {
            return;
        }

        var report = _pendingMonthlyEconomyReport;
        _pendingMonthlyEconomyReport = null;
        ShowMonthlyEconomyReport(report);
        if (_monthlyEconomyReportDialog == null) ShowAuthorityBlockNotices();
    }

    private Control CreateMonthlyReportCityCard(WorldState world, CityData city, MonthlyCityEconomyReport report, MonthlyEconomyResult monthlyResult)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", CreateMonthlyReportCardStyle());
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 5);
        card.AddChild(content);
        var status = BuildStorageStatus(city);
        var damaged = StorageConditionRules.Facilities.Any(project => StorageConditionRules.Health(city, project) < 100);
        var warning = damaged || status == _localization!.T("ui.storage_full");
        if (damaged)
        {
            var damageText = _localization!.T("ui.storage_damaged");
            status = status == _localization.T("ui.storage_normal") ? damageText : $"{status}｜{damageText}";
        }
        var cityLabel = new Label { Text = $"{_localization!.GetCityName(city)}｜{status}" };
        cityLabel.AddThemeFontSizeOverride("font_size", 18);
        cityLabel.AddThemeColorOverride("font_color", warning ? new Color(0.96f, 0.5f, 0.4f) : new Color(0.94f, 0.84f, 0.62f));
        content.AddChild(cityLabel);
        content.AddChild(new Label
        {
            Text = _localization.Format(
                "fmt.monthly_report_stock_line",
                FormatSignedNumber(report.FoodDelta), report.FoodAmount, report.FoodCapacity,
                FormatSignedNumber(report.HorseDelta), report.HorseAmount, report.HorseCapacity,
                FormatSignedNumber(report.WoodDelta), report.WoodAmount, report.WoodCapacity,
                FormatSignedNumber(report.MetalDelta), report.MetalAmount, report.MetalCapacity,
                FormatSignedNumber(report.StoneDelta), report.StoneAmount, report.StoneCapacity)
        });
        var reasons = new Label
        {
            Text = BuildMonthlyReportReasons(report, monthlyResult),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        reasons.AddThemeColorOverride("font_color", new Color(0.76f, 0.76f, 0.7f));
        content.AddChild(reasons);
        void Detail(string text) => content.AddChild(new Label
        {
            Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        string Product(MarketProductType type) => _localization.T("ui.monthly_report_" + type.ToString().ToLowerInvariant());
        if (report.PartsProduced + report.PartsUsed + report.PartsAmount > 0)
            Detail(_localization.Format("fmt.parts_report", report.PartsProduced, report.PartsUsed,
                report.PartsAmount, MarketRules.GetCapacity(city, MarketProductType.Parts)));
        if (report.Commerce.Total > 0)
            Detail(_localization.Format("fmt.commerce_bonus", report.Commerce.Total, report.Commerce.Governor,
                report.Commerce.Specialist, report.Commerce.Treaties));
        if (monthlyResult.PlayerCityGoldIncome.Find(entry => entry.CityId == report.CityId).Amount is > 0 and var tax)
            Detail(_localization.Format("fmt.commerce_income", tax));
        if (report.Disruption.Percent < 100)
            Detail(_localization.Format(report.Disruption.Besieged ? "fmt.report_siege" : "fmt.report_raid", report.Disruption.Percent));
        foreach (var trade in report.Trades)
            Detail(_localization.Format(trade.Sold ? "fmt.report_sale" : "fmt.report_purchase",
                Product(trade.Product), trade.Quantity, trade.Gold / trade.Quantity, trade.Gold));
        if (report.Quotes.Count == 0)
            Detail(_localization.T("ui.report_no_market"));
        else
        {
            string Prices(bool sale)
            {
                string Price(int price) => price <= 0 ? "—" : (sale ? MarketRules.SellPrice(price) : price).ToString();
                return string.Join(" · ", report.Quotes.Select(q => $"{Product(q.Product)} {Price(q.Previous)}→{Price(q.Current)}"));
            }
            Detail(_localization.Format("fmt.report_quotes", Prices(false)));
            Detail(_localization.Format("fmt.report_sell_quotes", Prices(true)));
        }
        content.AddChild(new Label
        {
            Text = _localization.Format(
                "fmt.monthly_report_facilities",
                city.GranaryLevel,
                city.HorseStableLevel,
                city.ResourceDepotLevel)
        });
        foreach (var project in StorageConditionRules.Facilities)
        {
            var health = StorageConditionRules.Health(city, project);
            if (health == 100) continue;
            var cost = StorageConditionRules.Cost(city, project);
            content.AddChild(new Label
            {
                Text = _localization.Format("fmt.storage_report_status", _localization.StorageName(project), health,
                    _localization.StorageStatus(world, city, project), cost.Wood, cost.Metal, cost.Stone),
                TooltipText = _localization.FormatFacilityTooltip(city, project),
                MouseFilter = Control.MouseFilterEnum.Pass,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        }
        if (report.StorageLoss.HasLoss)
        {
            content.AddChild(new Label
            {
                Text = _localization.Format(
                    "log.phase5_monthly_storage_loss",
                    _localization.GetCityName(city), report.StorageLoss.Food, report.StorageLoss.Horse,
                    report.StorageLoss.Metal, report.StorageLoss.Wood, report.StorageLoss.Stone, report.StorageLoss.Parts),
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        }

        return card;
    }

    private string BuildMonthlyAdvisorRetrospective(MonthlyEconomyResult result, out OfficerData? advisor)
    {
        advisor = null;
        var world = _turnManager?.World;
        var summary = MonthlyAdvisorRetrospectiveRules.SelectPriority(result);
        if (world == null || summary == null)
        {
            return string.Empty;
        }

        var city = world.GetCity(summary.CityId);
        var report = result.PlayerCityEconomyReports.FirstOrDefault(item => item.CityId == summary.CityId);
        if (city == null || report == null)
        {
            return string.Empty;
        }

        var speakerSelection = MonthlyAdvisorSpeakerRules.Select(world, city.OwnerFactionId);
        advisor = world.GetOfficer(speakerSelection.OfficerId);
        var speaker = advisor != null ? _localization!.GetOfficerName(advisor) : _localization!.T("ui.chief_strategist");
        var speakerTitle = GetMonthlyAdvisorTitle(speakerSelection.Role);
        var cityName = _localization!.GetCityName(city);
        var advice = summary.Focus switch
        {
            MonthlyAdvisorRetrospectiveFocus.StorageLoss => _localization.FormatStorageLossAdvice(
                world, city, report.StorageLoss, BuildStorageLossList(report.StorageLoss)),
            MonthlyAdvisorRetrospectiveFocus.CityEvent => BuildMonthlyAdvisorEventAdvice(cityName, summary.CityId, result),
            MonthlyAdvisorRetrospectiveFocus.FoodPressure => _localization.Format(
                "fmt.monthly_advisor_food_pressure", cityName, report.FoodUpkeep, FormatSignedNumber(report.FoodDelta)),
            MonthlyAdvisorRetrospectiveFocus.ResourceOpportunity => _localization.Format(
                "fmt.monthly_advisor_resource_opportunity", cityName, GetLargestRawMaterialName(report), FormatSignedNumber(GetLargestRawMaterialGain(report))),
            _ => _localization.Format("fmt.monthly_advisor_stable", cityName)
        };
        return _localization.Format("fmt.monthly_advisor_review", speaker, speakerTitle, advice);
    }

    private string GetMonthlyAdvisorTitle(MonthlyAdvisorSpeakerRole role) => role switch
    {
        MonthlyAdvisorSpeakerRole.ChiefStrategist => _localization!.T("ui.chief_strategist"),
        MonthlyAdvisorSpeakerRole.Strategist => _localization!.GetAppointmentName(OfficerAppointmentRules.Strategist),
        _ => string.Empty
    };

    private string BuildStorageLossList(MarketStorageLoss loss)
    {
        var items = new List<string>();
        AddStorageLossItem(items, "ui.monthly_report_food", loss.Food);
        AddStorageLossItem(items, "ui.monthly_report_horse", loss.Horse);
        AddStorageLossItem(items, "ui.monthly_report_wood", loss.Wood);
        AddStorageLossItem(items, "ui.monthly_report_metal", loss.Metal);
        AddStorageLossItem(items, "ui.monthly_report_stone", loss.Stone);
        AddStorageLossItem(items, "ui.monthly_report_parts", loss.Parts);
        return string.Join("、", items);
    }

    private void AddStorageLossItem(List<string> items, string resourceKey, int loss)
    {
        if (loss > 0)
        {
            items.Add($"{_localization!.T(resourceKey)} {loss:N0}");
        }
    }

    private string BuildMonthlyAdvisorEventAdvice(string cityName, int cityId, MonthlyEconomyResult result)
    {
        var cityEvent = result.PlayerCityEvents.FirstOrDefault(item => item.CityId == cityId &&
            (item.GoldDelta < 0 || item.FoodDelta < 0 || item.LoyaltyDelta < 0 || item.FarmDelta < 0 ||
             item.DefenseDelta < 0 || item.PopulationDelta < 0 || item.TroopDelta < 0));
        if (cityEvent == null)
        {
            return _localization!.Format("fmt.monthly_advisor_stable", cityName);
        }

        return _localization!.Format("fmt.monthly_advisor_city_event", cityName, GetEventDisplayName(cityEvent.EventType));
    }

    private string GetLargestRawMaterialName(MonthlyCityEconomyReport report)
    {
        if (report.MetalDelta >= report.WoodDelta && report.MetalDelta >= report.StoneDelta)
        {
            return _localization!.T("ui.monthly_report_metal");
        }

        return report.WoodDelta >= report.StoneDelta
            ? _localization!.T("ui.monthly_report_wood")
            : _localization!.T("ui.monthly_report_stone");
    }

    private static int GetLargestRawMaterialGain(MonthlyCityEconomyReport report) =>
        System.Math.Max(report.WoodDelta, System.Math.Max(report.MetalDelta, report.StoneDelta));

    private string BuildMonthlyReportReasons(MonthlyCityEconomyReport report, MonthlyEconomyResult monthlyResult)
    {
        var groups = new List<string>
        {
            BuildMonthlyResourceReason(
                "ui.monthly_report_food",
                report.FoodDelta,
                BuildFoodMonthlyReasons(report, monthlyResult)),
            BuildMonthlyResourceReason(
                "ui.monthly_report_horse",
                report.HorseDelta,
                BuildHorseMonthlyReasons(report, monthlyResult)),
            BuildMonthlyResourceReason(
                "ui.monthly_report_wood",
                report.WoodDelta,
                BuildStorageLossReason(report.StorageLoss.Wood)),
            BuildMonthlyResourceReason(
                "ui.monthly_report_metal",
                report.MetalDelta,
                BuildStorageLossReason(report.StorageLoss.Metal)),
            BuildMonthlyResourceReason(
                "ui.monthly_report_stone",
                report.StoneDelta,
                BuildStorageLossReason(report.StorageLoss.Stone))
        };

        return _localization!.Format("fmt.monthly_report_reasons", string.Join("｜", groups));
    }

    private string BuildFoodMonthlyReasons(MonthlyCityEconomyReport report, MonthlyEconomyResult monthlyResult)
    {
        var reasons = new List<string>();
        var harvest = monthlyResult.PlayerCityFoodIncome.Find(entry => entry.CityId == report.CityId).Amount;
        if (harvest > 0)
        {
            reasons.Add(_localization!.Format("fmt.monthly_report_harvest", FormatSignedNumber(harvest)));
        }

        if (report.FoodUpkeep > 0)
        {
            reasons.Add(_localization!.Format("fmt.monthly_report_upkeep", FormatSignedNumber(-report.FoodUpkeep)));
        }

        AddMonthlyFoodEventReasons(reasons, report.CityId, monthlyResult);
        AddStorageLossReason(reasons, report.StorageLoss.Food);
        return string.Join("、", reasons);
    }

    private string BuildHorseMonthlyReasons(MonthlyCityEconomyReport report, MonthlyEconomyResult monthlyResult)
    {
        var reasons = new List<string>();
        var births = monthlyResult.PlayerCityHorseBirths.Find(entry => entry.CityId == report.CityId).Amount;
        if (births > 0)
        {
            reasons.Add(_localization!.Format("fmt.monthly_report_horse_birth", FormatSignedNumber(births)));
        }

        AddStorageLossReason(reasons, report.StorageLoss.Horse);
        return string.Join("、", reasons);
    }

    private void AddMonthlyFoodEventReasons(List<string> reasons, int cityId, MonthlyEconomyResult monthlyResult)
    {
        foreach (var cityEvent in monthlyResult.PlayerCityEvents)
        {
            if (cityEvent.CityId == cityId && cityEvent.FoodDelta != 0)
            {
                reasons.Add(_localization!.Format(
                    "fmt.monthly_report_event",
                    GetEventDisplayName(cityEvent.EventType),
                    FormatSignedNumber(cityEvent.FoodDelta)));
            }
        }
    }

    private string BuildStorageLossReason(int loss) => loss > 0
        ? _localization!.Format("fmt.monthly_report_storage_loss", FormatSignedNumber(-loss))
        : string.Empty;

    private void AddStorageLossReason(List<string> reasons, int loss)
    {
        var reason = BuildStorageLossReason(loss);
        if (!string.IsNullOrEmpty(reason))
        {
            reasons.Add(reason);
        }
    }

    private string BuildMonthlyResourceReason(string resourceKey, int delta, string reasons)
    {
        if (string.IsNullOrEmpty(reasons))
        {
            reasons = delta == 0
                ? _localization!.T("ui.monthly_report_no_change")
                : _localization!.Format("fmt.monthly_report_net_change", FormatSignedNumber(delta));
        }

        return _localization!.Format("fmt.monthly_report_resource_reason", _localization.T(resourceKey), reasons);
    }

    private string BuildStorageStatus(CityData city)
    {
        var products = new[] { MarketProductType.Food, MarketProductType.Horse, MarketProductType.Wood, MarketProductType.Metal, MarketProductType.Stone, MarketProductType.Parts };
        foreach (var product in products)
        {
            if (MarketRules.GetAmount(city, product) >= MarketRules.GetCapacity(city, product))
            {
                return _localization!.T("ui.storage_full");
            }
        }

        foreach (var product in products)
        {
            if (MarketRules.GetAmount(city, product) * 4 >= MarketRules.GetCapacity(city, product) * 3)
            {
                return _localization!.T("ui.storage_near_full");
            }
        }

        return _localization!.T("ui.storage_normal");
    }

    private void CloseMonthlyEconomyReport()
    {
        var wasVisible = _monthlyEconomyReportDialog != null;
        _monthlyEconomyReportDialog?.QueueFree();
        _monthlyEconomyReportDialog = null;
        _monthlyEconomyReportPanel = null;
        _isDraggingMonthlyReport = false;
        if (wasVisible) Callable.From(ShowAuthorityBlockNotices).CallDeferred();
    }

    private void ShowAuthorityBlockNotices()
    {
        if (_pendingAuthorityBlockNotices.Count == 0 || _authorityBlockDialog != null || _localization == null) return;
        var dialog = GD.Load<PackedScene>(FactionOutcomeDialogScenePath).Instantiate<Control>();
        _authorityBlockDialog = dialog;
        var overlayRoot = GetNodeOrNull<Control>("Root") as Node ?? this;
        overlayRoot.AddChild(dialog);
        dialog.GetNode<Label>("Center/OutcomePanel/Root/Header/TitleLabel").Text =
            _localization.T("ui.prefect_blocked");
        var content = dialog.GetNode<VBoxContainer>("Center/OutcomePanel/Root/Body/Content");
        var message = content.GetNode<Label>("MessageLabel");
        content.RemoveChild(message);
        message.QueueFree();
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(620, 180), SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        content.AddChild(scroll);
        content.MoveChild(scroll, 0);
        var reports = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        reports.AddThemeConstantOverride("separation", 20);
        scroll.AddChild(reports);
        foreach (var notice in _pendingAuthorityBlockNotices)
        {
            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 16);
            reports.AddChild(row);
            if (notice.OfficerId > 0 && BuildOfficerPortraitTexture(notice.OfficerId) is { } portrait)
                row.AddChild(new TextureRect { Texture = portrait, CustomMinimumSize = new Vector2(110, 140),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
            var text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            text.AddThemeConstantOverride("separation", 8);
            row.AddChild(text);
            var speaker = string.IsNullOrWhiteSpace(notice.OfficerName)
                ? _localization.T("ui.city_report")
                : _localization.Format("fmt.prefect_speaker", notice.OfficerName);
            var speakerLabel = new Label { Text = speaker };
            speakerLabel.AddThemeColorOverride("font_color", new Color(0.94f, 0.84f, 0.62f));
            text.AddChild(speakerLabel);
            text.AddChild(new Label { Text = _localization.Format("fmt.prefect_message", notice.Message),
                AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        }
        _pendingAuthorityBlockNotices.Clear();
        var button = dialog.GetNode<Button>("Center/OutcomePanel/Root/Body/Content/ButtonRow/AcknowledgeButton");
        button.Text = _localization?.T("ui.acknowledge") ?? "OK";
        button.Pressed += () => { dialog.QueueFree(); _authorityBlockDialog = null; };
        dialog.Visible = true;
    }

    private void OnMonthlyEconomyReportDontShowAgainToggled(bool pressed)
    {
        if (!pressed)
        {
            return;
        }

        _monthlyEconomyReportEnabled = false;
        SaveOptionSettings();
    }

    private static void ConfigureMonthlyReportCheckbox(CheckBox checkBox)
    {
        checkBox.AddThemeIconOverride("unchecked", CreateMonthlyReportCheckboxIcon(false));
        checkBox.AddThemeIconOverride("checked", CreateMonthlyReportCheckboxIcon(true));
        checkBox.AddThemeIconOverride("unchecked_disabled", CreateMonthlyReportCheckboxIcon(false));
        checkBox.AddThemeIconOverride("checked_disabled", CreateMonthlyReportCheckboxIcon(true));
        checkBox.AddThemeColorOverride("font_color", new Color(0.96f, 0.92f, 0.84f));
        checkBox.AddThemeColorOverride("font_hover_color", new Color(1.0f, 0.83f, 0.42f));
        checkBox.AddThemeConstantOverride("h_separation", 10);
    }

    private static Texture2D CreateMonthlyReportCheckboxIcon(bool isChecked)
    {
        var image = Image.CreateEmpty(22, 22, false, Image.Format.Rgba8);
        var border = new Color(0.88f, 0.69f, 0.31f);
        var fill = isChecked ? new Color(0.75f, 0.54f, 0.19f) : new Color(0.16f, 0.14f, 0.11f);
        image.Fill(border);
        image.FillRect(new Rect2I(2, 2, 18, 18), fill);

        if (isChecked)
        {
            var mark = new Color(0.12f, 0.09f, 0.05f);
            image.FillRect(new Rect2I(4, 10, 5, 3), mark);
            image.FillRect(new Rect2I(7, 13, 3, 3), mark);
            image.FillRect(new Rect2I(11, 6, 3, 10), mark);
        }

        return ImageTexture.CreateFromImage(image);
    }

    private void OnMonthlyReportHeaderGuiInput(InputEvent inputEvent)
    {
        if (_monthlyEconomyReportPanel == null)
        {
            return;
        }

        if (inputEvent is InputEventMouseButton mouseButton && mouseButton.ButtonIndex == MouseButton.Left)
        {
            _isDraggingMonthlyReport = mouseButton.Pressed;
            if (_isDraggingMonthlyReport)
            {
                _monthlyReportDragOffset = mouseButton.GlobalPosition - _monthlyEconomyReportPanel.GlobalPosition;
            }
            return;
        }

        if (inputEvent is InputEventMouseMotion mouseMotion && _isDraggingMonthlyReport)
        {
            var viewportSize = GetViewport().GetVisibleRect().Size;
            var position = mouseMotion.GlobalPosition - _monthlyReportDragOffset;
            position.X = Mathf.Clamp(position.X, 0, Mathf.Max(0, viewportSize.X - _monthlyEconomyReportPanel.Size.X));
            position.Y = Mathf.Clamp(position.Y, 0, Mathf.Max(0, viewportSize.Y - _monthlyEconomyReportPanel.Size.Y));
            _monthlyEconomyReportPanel.GlobalPosition = position;
        }
    }

    private static StyleBoxFlat CreateMonthlyReportPanelStyle() => new()
    {
        BgColor = new Color(0.075f, 0.075f, 0.09f, 0.98f),
        BorderColor = new Color(0.58f, 0.45f, 0.27f),
        BorderWidthLeft = 3,
        BorderWidthTop = 3,
        BorderWidthRight = 3,
        BorderWidthBottom = 3,
        CornerRadiusTopLeft = 5,
        CornerRadiusTopRight = 5,
        CornerRadiusBottomLeft = 5,
        CornerRadiusBottomRight = 5,
        ContentMarginLeft = 20,
        ContentMarginTop = 14,
        ContentMarginRight = 20,
        ContentMarginBottom = 14
    };

    private static StyleBoxFlat CreateMonthlyReportCardStyle() => new()
    {
        BgColor = new Color(0.1f, 0.1f, 0.12f, 0.94f),
        BorderColor = new Color(0.42f, 0.34f, 0.22f),
        BorderWidthLeft = 1,
        BorderWidthTop = 1,
        BorderWidthRight = 1,
        BorderWidthBottom = 1,
        CornerRadiusTopLeft = 4,
        CornerRadiusTopRight = 4,
        CornerRadiusBottomLeft = 4,
        CornerRadiusBottomRight = 4,
        ContentMarginLeft = 12,
        ContentMarginTop = 8,
        ContentMarginRight = 12,
        ContentMarginBottom = 8
    };
}
