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
    private MonthlyReportSnapshot? _pendingMonthlyEconomyReport;
    private Vector2 _monthlyReportDragOffset;
    private bool _isDraggingMonthlyReport;
    private bool _monthlyEconomyReportEnabled = true;
    private readonly List<(string Message, int OfficerId, string OfficerName)> _pendingAuthorityBlockNotices = new();
    private Control? _authorityBlockDialog;

    internal Button? MainHudMonthlyReportButton => GetNodeOrNull<Button>("Root/MonthlyReportButton");

    private bool HasMonthlyReportHistory() => _turnManager?.World?.MonthlyReports.Exists(
        r => r.FactionId == _turnManager.GetPlayerFactionId()) == true;

    internal void OpenMonthlyReportHistory()
    {
        if (_turnManager?.World == null || _isResolvingEndTurn || MainHudEndTurnButton?.Disabled == true) return;
        if (_monthlyEconomyReportDialog != null)
        {
            CloseMonthlyEconomyReport();
            return;
        }
        var latest = _turnManager.World.MonthlyReports.FirstOrDefault(r => r.FactionId == _turnManager.GetPlayerFactionId());
        if (latest != null) ShowMonthlyEconomyReport(latest);
    }

    private void ShowMonthlyEconomyReport(MonthlyReportSnapshot snapshot, Vector2? position = null)
    {
        if (_localization == null || _turnManager?.World == null || _monthlyEconomyReportDialog != null) return;
        var history = _turnManager.World.MonthlyReports.Where(r => r.FactionId == _turnManager.GetPlayerFactionId()).ToList();
        var index = history.IndexOf(snapshot);
        if (index < 0) return;
        var (world, result) = snapshot.Read();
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
            Position = position ?? new Vector2(80, 70),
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
        var archive = new Button { Text = _localization.T("ui.archive.title") };
        archive.Pressed += () => OpenBattleHistory();
        header.AddChild(archive);
        void SelectMonth(int next)
        {
            if (next == index || next < 0 || next >= history.Count || _monthlyEconomyReportDialog != root) return;
            var previousPosition = panel.Position;
            root.Hide();
            root.QueueFree();
            _monthlyEconomyReportDialog = null;
            _isDraggingMonthlyReport = false;
            // Set the position before adding wrapped labels. Moving the new panel
            // during its first layout can lock in the labels' unwrapped height.
            ShowMonthlyEconomyReport(history[next], previousPosition);
        }
        var older = new Button { Text = _localization.T("ui.monthly_older"), Disabled = index == history.Count - 1 };
        older.Pressed += () => SelectMonth(index + 1);
        header.AddChild(older);
        var dates = new OptionButton { CustomMinimumSize = new Vector2(178, 36), TooltipText = _localization.T("ui.monthly_history") };
        foreach (var item in history) dates.AddItem(_localization.FormatYearMonth(item.Year, item.Month));
        dates.Selected = index;
        dates.ItemSelected += selected => SelectMonth((int)selected);
        header.AddChild(dates);
        var newer = new Button { Text = _localization.T("ui.monthly_newer"), Disabled = index == 0 };
        newer.Pressed += () => SelectMonth(index - 1);
        header.AddChild(newer);
        var close = new Button { Text = "×", CustomMinimumSize = new Vector2(38, 32) };
        close.Pressed += CloseMonthlyEconomyReport;
        header.AddChild(close);

        var cityRows = MonthlyRows(world, result);
        var overview = new Label { Text = MonthlyOverview(cityRows) };
        overview.AddThemeFontSizeOverride("font_size", 19);
        content.AddChild(overview);
        if (snapshot.CourtAccounts is { } accounts)
        {
            var balance = new Label { Name = "MonthlyCourtFinance", Text = _localization.Format("finance.report",
                accounts.Treasury, accounts.Granary, accounts.Awards, accounts.AuthorityLost) };
            if (accounts.Subsidy is { } subsidy)
                balance.Text += "   ·   " + _localization.Format("support.brief", subsidy.Gold, subsidy.Food);
            balance.AddThemeColorOverride("font_color", new Color(accounts.GoldShort + accounts.FoodShort > 0 ? "ff967b" : "ffda86"));
            content.AddChild(balance);
            if (accounts.Palace is { } palace)
            {
                var security = new Label { Name = "MonthlyCourtSecurity", Text = _localization.T("palace.tab") +
                    "   ·   " + _localization.Format("palace.change", palace.GuardChange, palace.DefenseChange,
                        palace.Security, palace.AuthorityLost) };
                security.AddThemeColorOverride("font_color", new Color(palace.Security < 70 ? "ff967b" : "a8d8bd"));
                content.AddChild(security);
            }
        }
        if (snapshot.Award is { } award)
        {
            var row = new HBoxContainer { Name = "MonthlyCourtAward" };
            row.AddThemeConstantOverride("separation", 12);
            row.AddChild(new TextureRect
            {
                Texture = GD.Load<Texture2D>(StoryDialogue.BackgroundPath(StoryDialogue.Background.Palace)),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new(100, 54)
            });
            var notice = new Label
            {
                Text = CourtOfficeRules.Outcome(_turnManager.World, _localization, award),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            notice.AddThemeColorOverride("font_color", new Color("ffda86"));
            row.AddChild(notice);
            content.AddChild(row);
        }
        var retrospective = BuildMonthlyAdvisorRetrospective(world, snapshot.Speaker, result, out var advisor);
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
        if (cityRows.Count == 0)
            cities.AddChild(new Label { Text = _localization.T("ui.monthly_report_no_cities") });
        foreach (var row in cityRows)
            cities.AddChild(CreateMonthlyReportCityCard(world, row, result, scroll));

        var buttonRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        var dontShowAgain = new CheckBox
        {
            Text = _localization.T("ui.monthly_report_dont_show_again"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 34)
        };
        dontShowAgain.ButtonPressed = !_monthlyEconomyReportEnabled;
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

    private void QueueMonthlyEconomyReport(MonthlyReportSnapshot result)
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
        if (_monthlyEconomyReportEnabled) ShowMonthlyEconomyReport(report);
        if (_monthlyEconomyReportDialog == null) ShowAuthorityBlockNotices();
    }

    internal enum MonthlyPriority { Shortage, Disruption, LossOrDisaster, Storage, Routine }

    internal static MonthlyPriority GetMonthlyPriority(MonthlyCityEconomyReport report, MonthlyEconomyResult result, bool storageWarning)
    {
        if (report.FoodShortage > 0) return MonthlyPriority.Shortage;
        if (report.Disruption.Percent < 100) return MonthlyPriority.Disruption;
        if (report.StorageLoss.HasLoss || result.PlayerCityEvents.Any(e =>
            e.CityId == report.CityId && MonthlyAdvisorRetrospectiveRules.HasNegativeImpact(e)))
            return MonthlyPriority.LossOrDisaster;
        return storageWarning ? MonthlyPriority.Storage : MonthlyPriority.Routine;
    }

    private record MonthlyRow(CityData City, MonthlyCityEconomyReport Report, MonthlyPriority Priority, string Notices);

    private List<MonthlyRow> MonthlyRows(WorldState world, MonthlyEconomyResult result)
    {
        var rows = new List<MonthlyRow>();
        var locale = _localization!;
        foreach (var report in result.PlayerCityEconomyReports)
        {
            if (world.GetCity(report.CityId) is not { } city) continue;
            var notices = new List<string>();
            if (report.FoodShortage > 0)
                notices.Add(locale.Format("fmt.garrison_shortage", report.FoodShortage));
            if (report.Disruption.Percent < 100)
                notices.Add(locale.Format(report.Disruption.Besieged ? "fmt.report_siege" : "fmt.report_raid", report.Disruption.Percent));
            if (report.StorageLoss.HasLoss)
                notices.Add(locale.Format("fmt.monthly_loss", BuildStorageLossList(report.StorageLoss)));
            var status = BuildStorageStatus(report);
            var damaged = StorageConditionRules.Facilities.Any(p => StorageConditionRules.Health(city, p) < 100);
            if (damaged) notices.Add(locale.T("ui.storage_damaged"));
            if (status != null) notices.Add(status);
            var priority = GetMonthlyPriority(report, result, damaged || status != null);
            rows.Add(new(city, report, priority, string.Join(" · ", notices)));
        }
        return rows.OrderBy(row => row.Priority).ToList();
    }

    private string MonthlyOverview(List<MonthlyRow> rows) =>
        _localization!.Format("fmt.monthly_overview", rows.Count,
            FormatSignedNumber(rows.Sum(r => r.Report.GoldDelta)), FormatSignedNumber(rows.Sum(r => r.Report.FoodDelta)),
            rows.Count(r => r.Priority != MonthlyPriority.Routine));

    private string MonthlyChanges(params (string Key, int Delta)[] changes) =>
        string.Join(" · ", changes.Where(c => c.Delta != 0).Select(c => $"{_localization!.T(c.Key)} {FormatSignedNumber(c.Delta)}"));

    private string MonthlyDelta(MonthlyCityEconomyReport r) => MonthlyChanges(
        ("ui.gold", r.GoldDelta), ("ui.monthly_report_food", r.FoodDelta), ("ui.monthly_report_horse", r.HorseDelta),
        ("ui.monthly_report_wood", r.WoodDelta), ("ui.monthly_report_metal", r.MetalDelta),
        ("ui.monthly_report_stone", r.StoneDelta), ("ui.monthly_report_parts", r.PartsDelta));

    private string MonthlyEventText(MonthlyCityEvent e) =>
        (GetEventDisplayName(e.EventType) + "  " + MonthlyChanges(("ui.gold", e.GoldDelta), ("ui.monthly_report_food", e.FoodDelta),
            ("ui.monthly_loyalty", e.LoyaltyDelta), ("ui.farm", e.FarmDelta), ("ui.defense", e.DefenseDelta),
            ("ui.population", e.PopulationDelta), ("ui.troops", e.TroopDelta))).TrimEnd();

    private void LogMonthlySummary(WorldState world, MonthlyEconomyResult result)
    {
        var rows = MonthlyRows(world, result);
        AddLog(_localization!.T("ui.monthly_report_title") + "  " + MonthlyOverview(rows), isPlayerRelated: true);
        var receipts = MonthlyChanges(("ui.gold", result.PlayerCityGoldIncome.Sum(i => i.Amount)),
            ("ui.monthly_report_food", result.PlayerCityFoodIncome.Sum(i => i.Amount)),
            ("ui.monthly_report_horse", result.PlayerCityHorseBirths.Sum(i => i.Amount)));
        if (receipts.Length > 0)
            AddLog(_localization.Format("fmt.monthly_receipts", receipts), isPlayerRelated: true);
        foreach (var row in rows)
        {
            var lines = new List<string>();
            if (row.Notices.Length > 0) lines.Add(row.Notices);
            if (!_monthlyEconomyReportEnabled)
            {
                var delta = MonthlyDelta(row.Report);
                if (delta.Length > 0) lines.Add(delta);
                var reasons = BuildMonthlyReportReasons(row.Report, result);
                if (reasons.Length > 0) lines.Add(reasons);
                if (lines.Count == 0) lines.Add(_localization.T("ui.monthly_report_no_change"));
            }
            if (lines.Count > 0)
                AddLog(_localization.GetCityName(row.City) + "  " + string.Join(" | ", lines), isPlayerRelated: true);
        }
        foreach (var item in result.AllCityEvents)
        {
            if (world.GetCity(item.CityId) is not { } city) continue;
            AddLog(_localization.GetCityName(city) + "  " + MonthlyEventText(item),
                isPlayerRelated: city.OwnerFactionId == _turnManager!.GetPlayerFactionId());
        }
    }

    internal static bool HasPriceChange(MarketQuote quote) => quote.Previous > 0 && quote.Previous != quote.Current;

    private Control CreateMonthlyReportCityCard(WorldState world, MonthlyRow row, MonthlyEconomyResult monthlyResult, ScrollContainer scroll)
    {
        var city = row.City;
        var report = row.Report;
        var locale = _localization!;
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", CreateMonthlyReportCardStyle());
        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 5);
        card.AddChild(content);
        var header = new HBoxContainer();
        content.AddChild(header);
        var delta = MonthlyDelta(report);
        var cityLabel = new Label
        {
            Text = locale.GetCityName(city) + "   " + (delta.Length > 0 ? delta : locale.T("ui.monthly_report_no_change")),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center
        };
        cityLabel.AddThemeFontSizeOverride("font_size", 18);
        cityLabel.AddThemeColorOverride("font_color", new Color(0.94f, 0.84f, 0.62f));
        header.AddChild(cityLabel);
        var details = new VBoxContainer { Visible = false };
        var toggle = new Button { Text = locale.T("ui.monthly_details"), ToggleMode = true, CustomMinimumSize = new Vector2(144, 34) };
        if (MainHudViewButton != null) CopyButtonTheme(MainHudViewButton, toggle);
        toggle.Toggled += open =>
        {
            details.Visible = open;
            toggle.Text = locale.T(open ? "ui.monthly_collapse" : "ui.monthly_details");
            if (open) Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(scroll) && details.IsInsideTree())
                    scroll.ScrollVertical = (int)card.Position.Y;
            }).CallDeferred();
        };
        header.AddChild(toggle);
        void Summary(string text, bool warning = false)
        {
            if (text.Length == 0) return;
            var line = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            line.AddThemeColorOverride("font_color", warning ? new Color(1f, 0.62f, 0.45f) : new Color(0.84f, 0.84f, 0.78f));
            content.AddChild(line);
        }
        Summary(row.Notices, true);
        foreach (var item in monthlyResult.PlayerCityEvents.Where(e => e.CityId == report.CityId))
            Summary(MonthlyEventText(item), MonthlyAdvisorRetrospectiveRules.HasNegativeImpact(item));
        Summary(BuildMonthlyReportReasons(report, monthlyResult));
        string Product(MarketProductType type) => locale.T("ui.monthly_report_" + type.ToString().ToLowerInvariant());
        var changes = report.Quotes.Where(HasPriceChange).Select(q => $"{Product(q.Product)} {q.Previous}→{q.Current}").ToList();
        if (changes.Count > 0) Summary(locale.Format("fmt.monthly_prices_changed", string.Join(" · ", changes)));
        content.AddChild(details);
        void Detail(string text) => details.AddChild(new Label
        {
            Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        Detail(BuildMonthlyStockLine(report));
        Detail(BuildMonthlyBalances(city, report));
        if (report.Commerce.Total > 0)
            Detail(locale.Format("fmt.commerce_bonus", report.Commerce.Total, report.Commerce.Governor,
                report.Commerce.Specialist, report.Commerce.Treaties));
        foreach (var trade in report.Trades)
            Detail(locale.Format(trade.Sold ? "fmt.report_sale" : "fmt.report_purchase",
                Product(trade.Product), trade.Quantity, trade.Gold / trade.Quantity, trade.Gold));
        if (report.Quotes.Count == 0)
            Detail(locale.T("ui.report_no_market"));
        else
        {
            string Prices(bool sale)
            {
                string Price(int price) => price <= 0 ? "—" : (sale ? MarketRules.SellPrice(price) : price).ToString();
                return string.Join(" · ", report.Quotes.Select(q =>
                    $"{Product(q.Product)} {Price(q.Previous)}→{Price(q.Current)}" +
                    (sale ? string.Empty : $" ({locale.T(q.ReasonKey)})")));
            }
            Detail(locale.Format("fmt.report_quotes", Prices(false)));
            Detail(locale.Format("fmt.report_sell_quotes", Prices(true)));
        }
        details.AddChild(new Label
        {
            Text = locale.Format(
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
            details.AddChild(new Label
            {
                Text = locale.Format("fmt.storage_report_status", locale.StorageName(project), health,
                    locale.StorageStatus(world, city, project), cost.Wood, cost.Metal, cost.Stone),
                TooltipText = locale.FormatFacilityTooltip(city, project),
                MouseFilter = Control.MouseFilterEnum.Pass,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        }
        return card;
    }

    private string BuildMonthlyAdvisorRetrospective(WorldState world, MonthlyAdvisorSpeakerSelection speakerSelection,
        MonthlyEconomyResult result, out OfficerData? advisor)
    {
        advisor = null;
        var summary = MonthlyAdvisorRetrospectiveRules.SelectPriority(result);
        if (summary == null)
        {
            return string.Empty;
        }

        var city = world.GetCity(summary.CityId);
        var report = result.PlayerCityEconomyReports.FirstOrDefault(item => item.CityId == summary.CityId);
        if (city == null || report == null)
        {
            return string.Empty;
        }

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

    private string BuildMonthlyStockLine(MonthlyCityEconomyReport report) =>
        _localization!.Format(
            "fmt.monthly_report_stock_line",
            FormatSignedNumber(report.FoodDelta), report.FoodAmount, report.FoodCapacity,
            FormatSignedNumber(report.HorseDelta), report.HorseAmount, report.HorseCapacity,
            FormatSignedNumber(report.WoodDelta), report.WoodAmount, report.WoodCapacity,
            FormatSignedNumber(report.MetalDelta), report.MetalAmount, report.MetalCapacity,
            FormatSignedNumber(report.StoneDelta), report.StoneAmount, report.StoneCapacity);

    private string BuildMonthlyBalances(CityData city, MonthlyCityEconomyReport report) =>
        _localization!.Format("fmt.monthly_balances", FormatSignedNumber(report.GoldDelta), report.GoldAmount,
            FormatSignedNumber(report.PartsDelta), report.PartsAmount, MarketRules.GetCapacity(city, MarketProductType.Parts));

    private string BuildMonthlyReportReasons(MonthlyCityEconomyReport report, MonthlyEconomyResult monthlyResult)
    {
        var locale = _localization!;
        var groups = new List<string>();
        var loss = report.StorageLoss;
        var events = monthlyResult.PlayerCityEvents.Where(e => e.CityId == report.CityId).ToList();
        var tax = monthlyResult.PlayerCityGoldIncome.Find(entry => entry.CityId == report.CityId).Amount;
        var harvest = monthlyResult.PlayerCityFoodIncome.Find(entry => entry.CityId == report.CityId).Amount;
        var births = monthlyResult.PlayerCityHorseBirths.Find(entry => entry.CityId == report.CityId).Amount;

        // The stock delta already includes trades. Show their contribution without
        // applying them again, and leave unclassified movements explicit.
        void Explain(MarketProductType? product, int delta, int produced, int used, int lost,
            string source = "fmt.report_extracted", string expense = "fmt.report_materials_used")
        {
            var reasons = new List<string>();
            var remaining = delta;
            void Record(string key, int amount)
            {
                if (amount == 0) return;
                reasons.Add(locale.Format(key, FormatSignedNumber(amount)));
                remaining -= amount;
            }

            Record(source, produced);
            Record(expense, -used);
            Record("fmt.report_trade_net", report.TradeDelta(product));
            foreach (var item in events)
            {
                var change = product == null ? item.GoldDelta : product == MarketProductType.Food ? item.FoodDelta : 0;
                if (change == 0) continue;
                reasons.Add(locale.Format("fmt.monthly_report_event", GetEventDisplayName(item.EventType), FormatSignedNumber(change)));
                remaining -= change;
            }
            Record("fmt.monthly_report_storage_loss", -lost);
            Record("fmt.report_other", remaining);
            if (reasons.Count == 0) return;
            var name = product == null ? "ui.gold" : "ui.monthly_report_" + product.Value.ToString().ToLowerInvariant();
            groups.Add(locale.Format("fmt.monthly_report_resource_reason", locale.T(name),
                string.Join(locale.IsTraditionalChinese ? "、" : ", ", reasons)));
        }

        Explain(null, report.GoldDelta, tax, report.InternalAffairsGold, 0, "fmt.commerce_income", "fmt.report_work_gold");
        Explain(MarketProductType.Food, report.FoodDelta, harvest, report.FoodUpkeep, loss.Food,
            "fmt.monthly_report_harvest", "fmt.monthly_report_upkeep");
        Explain(MarketProductType.Horse, report.HorseDelta, births, 0, loss.Horse, "fmt.monthly_report_horse_birth");
        Explain(MarketProductType.Wood, report.WoodDelta, report.WoodProduced, report.WoodUsed, loss.Wood);
        Explain(MarketProductType.Metal, report.MetalDelta, report.MetalProduced, report.MetalUsed, loss.Metal);
        Explain(MarketProductType.Stone, report.StoneDelta, report.StoneProduced, report.StoneUsed, loss.Stone);
        Explain(MarketProductType.Parts, report.PartsDelta, report.PartsProduced, report.PartsUsed, loss.Parts,
            "fmt.report_processed", "fmt.report_assembled");
        return groups.Count == 0 ? string.Empty : locale.Format("fmt.monthly_report_reasons", string.Join(" | ", groups));
    }

    private string? BuildStorageStatus(MonthlyCityEconomyReport report)
    {
        var nearFull = false;
        foreach (var (amount, capacity) in new[] {
            (report.FoodAmount, report.FoodCapacity), (report.HorseAmount, report.HorseCapacity),
            (report.WoodAmount, report.WoodCapacity), (report.MetalAmount, report.MetalCapacity),
            (report.StoneAmount, report.StoneCapacity), (report.PartsAmount, ConstructionRules.GetMaximumLevel(ConstructionProjectType.Parts)) })
        {
            if (amount <= 0) continue;
            if (amount >= capacity) return _localization!.T("ui.storage_full");
            if (amount * 4L >= capacity * 3L) nearFull = true;
        }
        return nearFull ? _localization!.T("ui.storage_near_full") : null;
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
        _monthlyEconomyReportEnabled = !pressed;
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
