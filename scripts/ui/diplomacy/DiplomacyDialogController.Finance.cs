using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal sealed partial class DiplomacyDialogController
{
    private VBoxContainer _financePanel = null!;
    private VBoxContainer _supportPanel = null!, _ledgerPanel = null!;
    private Button _supportTab = null!, _ledgerTab = null!, _palaceTab = null!;
    private VBoxContainer _palacePanel = null!;
    private Label _security = null!, _guards = null!, _forecast = null!, _securityHelp = null!;
    private OptionButton _policy = null!;
    private Label _payer = null!, _reserveRule = null!, _payment = null!, _benefits = null!, _alert = null!;
    private Button _financeButton = null!, _financeBack = null!;
    private Label _reserves = null!, _upkeep = null!, _budgetNotice = null!, _statementDate = null!,
        _statementBody = null!, _financeNote = null!;

    private void BuildFinance(VBoxContainer root)
    {
        _financeButton = new Button { Name = "CourtFinance", CustomMinimumSize = new(0, 38) };
        _context.ApplyCommandButtonTheme(_financeButton);
        _courtPanel.AddChild(_financeButton);
        _financePanel = new VBoxContainer { Name = "FinancePanel", Visible = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _financePanel.AddThemeConstantOverride("separation", 9);
        root.AddChild(_financePanel);
        var group = _financePanel;
        Label Line(string name, int size, string color)
        {
            var line = new Label { Name = name, CustomMinimumSize = new(450, 0),
                AutowrapMode = TextServer.AutowrapMode.WordSmart };
            line.AddThemeFontSizeOverride("font_size", size);
            line.AddThemeColorOverride("font_color", new Color(color));
            group.AddChild(line);
            return line;
        }
        _reserves = Line("CourtReserves", 23, "ffda86");
        _upkeep = Line("CourtUpkeep", 18, "f3e7d3");
        _budgetNotice = Line("CourtBudgetNotice", 17, "a8d8bd");
        var tabs = new HBoxContainer();
        _financePanel.AddChild(tabs);
        Button Tab(string name)
        {
            var tab = new Button { Name = name, CustomMinimumSize = new(0, 38), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            _context.ApplyCommandButtonTheme(tab);
            tabs.AddChild(tab);
            tab.Pressed += () => ShowFinanceTab(tab);
            return tab;
        }
        _ledgerTab = Tab("FinanceLedger");
        _supportTab = Tab("FinanceSupport");
        _palaceTab = Tab("FinancePalace");
        _palacePanel = new VBoxContainer { Visible = false, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _palacePanel.AddThemeConstantOverride("separation", 10);
        _financePanel.AddChild(_palacePanel);
        group = _palacePanel;
        _security = Line("CourtSecurity", 21, "ffda86");
        _guards = Line("ImperialGuards", 18, "f3e7d3");
        _forecast = Line("PalaceForecast", 17, "a8d8bd");
        _securityHelp = Line("PalaceHelp", 16, "cfbfaa");
        _ledgerPanel = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _ledgerPanel.AddThemeConstantOverride("separation", 10);
        _financePanel.AddChild(_ledgerPanel);
        group = _ledgerPanel;
        _statementDate = Line("CourtStatementDate", 20, "ffda86");
        _statementBody = Line("CourtStatement", 18, "f3e7d3");
        _financeNote = Line("CourtFinanceNote", 16, "cfbfaa");
        _financeNote.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _supportPanel = new VBoxContainer { Visible = false, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _supportPanel.AddThemeConstantOverride("separation", 9);
        _financePanel.AddChild(_supportPanel);
        group = _supportPanel;
        _payer = Line("SupportPayer", 19, "ffda86");
        _policy = new OptionButton { Name = "SupportPolicy", CustomMinimumSize = new(0, 40), FitToLongestItem = false };
        group.AddChild(_policy);
        _policy.ItemSelected += index =>
        {
            if (_context.TurnManager is not { World: { } world } manager) return;
            CourtProtection.SetPolicy(world, manager.GetPlayerFactionId(), (CourtPolicy)_policy.GetItemId((int)index));
            RefreshFinance();
        };
        _payment = Line("SupportPayment", 17, "a8d8bd");
        _reserveRule = Line("SupportReserve", 16, "cfbfaa");
        _benefits = Line("SupportBenefits", 16, "ffda86");
        _alert = Line("SupportAlert", 16, "ff967b");
        _financeBack = new Button { Name = "FinanceBack", CustomMinimumSize = new(0, 38) };
        _context.ApplyCommandButtonTheme(_financeBack);
        _financePanel.AddChild(_financeBack);
        _financeBack.Pressed += () => SetCourtVisible(true);
        _financeButton.Pressed += () =>
        {
            _courtPanel.Hide();
            _financePanel.Show();
            ShowFinanceTab(_ledgerTab);
            UpdateDialogSize();
            Callable.From(UpdateOverlayLayoutNow).CallDeferred();
        };
    }

    private void ShowFinanceTab(Button tab)
    {
        _ledgerPanel.Visible = _ledgerTab.Disabled = tab == _ledgerTab;
        _supportPanel.Visible = _supportTab.Disabled = tab == _supportTab;
        _palacePanel.Visible = _palaceTab.Disabled = tab == _palaceTab;
        RefreshFinance();
        Callable.From(UpdateOverlayLayoutNow).CallDeferred();
    }

    private void RefreshFinance()
    {
        if (_context.Localization is not { } t || _context.TurnManager is not { World: { ImperialCourt: { } court } world } manager) return;
        SetOverlayTitleText(t.T("finance.title"));
        _reserves.Text = t.Format("finance.balance", court.Treasury, court.Granary);
        _upkeep.Text = t.Format("finance.upkeep", court.MonthlyGoldCost, court.MonthlyFoodCost);
        var subsidy = CourtProtection.Preview(world);
        int goldGap = System.Math.Max(0, court.MonthlyGoldCost - court.Treasury - (subsidy?.Gold ?? 0));
        int foodGap = System.Math.Max(0, court.MonthlyFoodCost - court.Granary - (subsidy?.Food ?? 0));
        bool shortfall = goldGap > 0 || foodGap > 0;
        _budgetNotice.Text = shortfall ? t.Format("finance.warning", goldGap, foodGap) : t.T("finance.covered");
        _budgetNotice.AddThemeColorOverride("font_color", new Color(shortfall ? "ff967b" : "a8d8bd"));
        _statementDate.Text = court.LastStatement is { } month
            ? t.Format("finance.last", t.FormatYearMonth(month.Year, month.Month)) : t.T("finance.first");
        _statementBody.Text = court.LastStatement is { } s
            ? t.Format("finance.ledger", s.GoldIncome, s.FoodIncome, s.GoldPaid, s.FoodPaid,
                s.Awards, s.GoldShort, s.FoodShort, s.AuthorityLost) : "";
        _financeNote.Text = t.T("finance.note");
        _financeBack.Text = t.T("offering.back");
        _supportTab.Text = t.T("support.tab");
        _ledgerTab.Text = t.T("support.ledger");
        _palaceTab.Text = t.T("palace.tab");
        _security.Text = t.T("ui.unknown");
        _guards.Text = _forecast.Text = _securityHelp.Text = "";
        if (CourtSecurity.Assess(world) is { } current && CourtSecurity.Assess(world, projectMonth: true) is { } next)
        {
            _security.Text = t.Format("palace.score", current.Security, t.T(CourtSecurity.Level(current.Security)));
            _guards.Text = t.Format("palace.forces", current.Guards, current.Defense);
            _forecast.Text = t.T("palace.next") + "\n" + t.Format("palace.change", next.GuardChange,
                next.DefenseChange, next.Security, next.AuthorityLost);
            _forecast.AddThemeColorOverride("font_color", new Color(next.Security < 70 ? "ff967b" : "a8d8bd"));
            _securityHelp.Text = t.T(CourtSecurity.InBattle(world) ? "palace.live" : "palace.help");
        }
        if (court.LastStatement?.Subsidy is { } paid)
            _statementBody.Text += "\n" + t.Format("support.receipt", t.T("support." + paid.Paid), paid.Gold, paid.Food, paid.Favor);
        _policy.Clear();
        _policy.Disabled = subsidy?.FactionId != manager.GetPlayerFactionId();
        _payer.Text = t.T("support.none");
        _payment.Text = _reserveRule.Text = _alert.Text = "";
        _benefits.Text = t.T("support.benefits");
        if (subsidy == null) return;
        var city = world.GetCity(subsidy.CityId)!;
        _payer.Text = t.Format("support.payer", t.GetFactionName(world, subsidy.FactionId), t.GetCityName(city));
        foreach (var policy in System.Enum.GetValues<CourtPolicy>())
        {
            var terms = CourtProtection.Terms(policy);
            _policy.AddItem(t.Format("support.option", t.T("support." + policy), terms.Gold, terms.Food,
                terms.Favor.ToString("+0;-0;0")), (int)policy);
        }
        _policy.Select(_policy.GetItemIndex((int)subsidy.Requested));
        _payment.Text = t.Format("support.next", t.T("support." + subsidy.Paid), subsidy.Gold, subsidy.Food,
            subsidy.Favor.ToString("+0;-0;0"), subsidy.Gold - court.MonthlyGoldCost, subsidy.Food - court.MonthlyFoodCost);
        _reserveRule.Text = _policy.Disabled ? t.T("support.viewer") :
            t.Format("support.reserve", CourtProtection.GoldReserve, CourtProtection.FoodReserve(city));
        if (!_policy.Disabled && CourtProtection.Warning(world, subsidy) is { } warning) _alert.Text = t.T(warning);
    }
}
