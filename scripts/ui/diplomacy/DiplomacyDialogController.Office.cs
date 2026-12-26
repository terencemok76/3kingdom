using Godot;
using System.Linq;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

internal sealed partial class DiplomacyDialogController
{
    private VBoxContainer _officePanel = null!;
    private Button _officeButton = null!, _officeBack = null!;
    private Label _currentOffice = null!, _officeInfo = null!, _officeStatus = null!, _decree = null!;
    private readonly Label[] _tiers = new Label[CourtOfficeRules.Ladder.Length];
    private Label _dates = null!;
    private bool _showTitles;
    private Button _rankTab = null!, _titleTab = null!;
    private ScrollContainer _tierScroll = null!;

    private void BuildOffice(VBoxContainer root)
    {
        Button Action(BoxContainer parent, string name)
        {
            var button = new Button { Name = name, CustomMinimumSize = new(0, 38) };
            _context.ApplyCommandButtonTheme(button);
            parent.AddChild(button);
            return button;
        }
        _officeButton = Action(_courtPanel, "CourtOffice");
        _officePanel = new VBoxContainer { Name = "CourtOfficePanel", Visible = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _officePanel.AddThemeConstantOverride("separation", 10);
        root.AddChild(_officePanel);
        Label Line(string name, int size = 17, VBoxContainer? parent = null)
        {
            var label = new Label { Name = name, CustomMinimumSize = new(455, 0),
                AutowrapMode = TextServer.AutowrapMode.WordSmart };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color("efdfc4"));
            (parent ?? _officePanel).AddChild(label);
            return label;
        }
        _currentOffice = Line("CurrentOffice", 18);
        _currentOffice.AddThemeColorOverride("font_color", new Color("ffda86"));
        var tabs = new HBoxContainer();
        _officePanel.AddChild(tabs);
        _rankTab = Action(tabs, "OfficeRankTab");
        _titleTab = Action(tabs, "OfficeTitleTab");
        _rankTab.SizeFlagsHorizontal = _titleTab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _rankTab.Pressed += () => SelectTrack(false);
        _titleTab.Pressed += () => SelectTrack(true);
        _officeInfo = Line("OfficeInfo", 16);
        _tierScroll = new ScrollContainer { Name = "OfficeScroll", CustomMinimumSize = new(0, 112),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _officePanel.AddChild(_tierScroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 9);
        _tierScroll.AddChild(list);
        for (int i = 1; i < _tiers.Length; i++) _tiers[i] = Line("OfficeTier" + i, 16, list);
        _officePanel.AddChild(new HSeparator());
        _officeStatus = Line("OfficeStatus");
        _decree = Line("OfficeDecree");
        _decree.AddThemeColorOverride("font_color", new Color("a8d8bd"));
        _dates = Line("OfficeDates", 16);
        _dates.AddThemeColorOverride("font_color", new Color("ffda86"));
        _officeBack = Action(_officePanel, "OfficeBack");
        _officeBack.Pressed += () => SetCourtVisible(true);
        _officeButton.Pressed += () =>
        {
            _courtPanel.Hide();
            _officePanel.Show();
            SelectTrack(false);
            UpdateDialogSize();
            Callable.From(UpdateOverlayLayoutNow).CallDeferred();
        };
    }

    private void SelectTrack(bool titles)
    {
        _showTitles = titles;
        RefreshOffice();
        Callable.From(() =>
        {
            if (!_officePanel.Visible) return;
            _tierScroll.ScrollVertical = 0;
            if (_context.TurnManager is not { World: { } world } manager ||
                ImperialCourtRules.Standing(world, manager.GetPlayerFactionId()) is not { } s) return;
            int next = System.Math.Min((_showTitles ? s.Title : s.Rank) + 1,
                (_showTitles ? CourtOfficeRules.Titles.Length : _tiers.Length) - 1);
            _tierScroll.EnsureControlVisible(_tiers[next]);
        }).CallDeferred();
    }

    private void RefreshOffice()
    {
        if (_context.TurnManager is not { World: { } world } manager || _context.Localization is not { } t ||
            ImperialCourtRules.Standing(world, manager.GetPlayerFactionId()) is not { } s) return;
        SetOverlayTitleText(t.T("office.button"));
        int id = manager.GetPlayerFactionId();
        int level = _showTitles ? s.Title : s.Rank;
        int count = _showTitles ? CourtOfficeRules.Titles.Length : _tiers.Length;
        string NameOf(bool title, int i) => t.T((title ? "office.title" : "office.rank") + i);
        var ruler = world.GetOfficer(world.GetFaction(id)!.RulerOfficerId);
        _currentOffice.Text = (ruler == null ? t.T("ui.unknown") : t.GetOfficerName(ruler)) +
            "  ·  " + NameOf(false, s.Rank) + "  ·  " + NameOf(true, s.Title) + "\n" +
            t.Format("office.stats", s.Favor, s.Merit, world.Cities.Count(c => c.OwnerFactionId == id));
        _rankTab.Text = t.T("office.ranks");
        _titleTab.Text = t.T("office.titles");
        _rankTab.Disabled = !_showTitles;
        _titleTab.Disabled = _showTitles;
        _officeInfo.Text = t.T(_showTitles ? "office.titleInfo" : "office.info");
        for (int i = 1; i < _tiers.Length; i++)
        {
            _tiers[i].Visible = i < count;
            if (i >= count) continue;
            string line;
            if (_showTitles)
            {
                var title = CourtOfficeRules.Titles[i];
                line = t.Format("office.titleTier", NameOf(true, i), title.Merit, title.Prestige, title.Treaty);
            }
            else
            {
                var tier = CourtOfficeRules.Ladder[i];
                line = t.Format("office.tier", NameOf(false, i), CourtOfficeRules.RequiredFavor(world, id, tier),
                    tier.Merit, tier.Grain, tier.Tax, tier.Cities);
            }
            _tiers[i].Text = (i == level ? "✓ " : i == level + 1 ? "▸ " : "    ") + line;
            _tiers[i].AddThemeColorOverride("font_color", new Color(i == level ? "a8d8bd" :
                i == level + 1 ? "ffda86" : "cfbfaa"));
        }
        string Date(bool title)
        {
            var (year, month) = CourtOfficeRules.NextReview(world, title);
            return t.FormatYearMonth(year, month);
        }
        _dates.Text = t.Format("office.dates", Date(false), Date(true));
        _officeBack.Text = t.T("offering.back");
        if (level + 1 >= count)
            _officeStatus.Text = t.T(_showTitles ? "office.titleMax" : "office.max");
        else
        {
            var city = CourtOfficeRules.RewardCity(world, world.GetFaction(id)!);
            bool ready = CourtOfficeRules.Qualified(world, id, s, _showTitles);
            string status = t.T(city == null ? "office.invalid" : ready ? "office.ready" : "office.low");
            int next = level + 1;
            var target = CourtOfficeRules.Ladder[next];
            _officeStatus.Text = _showTitles
                ? t.Format("office.titleProgress", NameOf(true, next), s.Merit, CourtOfficeRules.Titles[next].Merit, status)
                : t.Format("office.rankProgress", NameOf(false, next), s.Favor, CourtOfficeRules.RequiredFavor(world, id, target), s.Merit, target.Merit,
                    world.Cities.Count(c => c.OwnerFactionId == id), target.Cities, status);
            if (!_showTitles && city != null) _officeStatus.Text += "  " + t.Format("office.city", t.GetCityName(city));
        }
        _decree.Visible = s.LastAward != null;
        _decree.Text = s.LastAward is { } award ? t.FormatYearMonth(award.Year, award.Month) +
            "  " + CourtOfficeRules.Outcome(world, t, award) : "";
    }
}
