using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

internal sealed partial class DiplomacyDialogController
{
    private Button _courtButton = null!, _courtBack = null!, _edicts = null!;
    private VBoxContainer _courtPanel = null!;
    private Label _emperor = null!, _seat = null!, _protector = null!, _authority = null!,
        _standing = null!, _favor = null!, _merit = null!, _courtNote = null!;
    private ProgressBar _favorBar = null!;

    private void BuildCourt(VBoxContainer root)
    {
        _courtButton = root.GetNode<Button>("FooterSection/FooterRow/CourtButton");
        _context.ApplyCommandButtonTheme(_courtButton);
        _courtButton.Pressed += () => SetCourtVisible(true);
        _courtPanel = new VBoxContainer { Name = "CourtPanel", Visible = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(_courtPanel);
        _courtPanel.AddThemeConstantOverride("separation", 7);
        _courtPanel.AddChild(new TextureRect
        {
            Texture = GD.Load<Texture2D>(StoryDialogue.BackgroundPath(StoryDialogue.Background.Palace)),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            CustomMinimumSize = new(0, 76), MouseFilter = Control.MouseFilterEnum.Ignore
        });
        Label Caption(string name, int size, string color)
        {
            // Hidden sections initially have zero width. Keep the first layout from wrapping every glyph.
            var label = new Label { Name = name, ClipText = true, CustomMinimumSize = new(450, 0) };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color(color));
            _courtPanel.AddChild(label);
            return label;
        }
        _emperor = Caption("CourtEmperor", 22, "ffdb93");
        _seat = Caption("CourtSeat", 18, "f3e7d3");
        _protector = Caption("CourtProtector", 18, "f3e7d3");
        _authority = Caption("CourtAuthority", 18, "f3e7d3");
        BuildFinance(root);
        _courtPanel.AddChild(new HSeparator());
        _standing = Caption("CourtStanding", 20, "ffdb93");
        _favor = Caption("CourtFavor", 18, "f3e7d3");
        _favorBar = new ProgressBar { MinValue = -100, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new(0, 9) };
        _courtPanel.AddChild(_favorBar);
        _merit = Caption("CourtMerit", 18, "f3e7d3");
        _courtNote = Caption("CourtNote", 16, "cfc4b3");
        _courtNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _courtNote.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        BuildOfferings(root);
        BuildOffice(root);
        _courtBack = new Button { Name = "CourtBack", CustomMinimumSize = new(0, 34) };
        _context.ApplyCommandButtonTheme(_courtBack);
        _courtBack.Pressed += () => SetCourtVisible(false);
        var footer = new HBoxContainer();
        _courtPanel.AddChild(footer);
        _edicts = new Button { Name = "CourtEdicts" };
        _context.ApplyCommandButtonTheme(_edicts);
        _edicts.SizeFlagsHorizontal = _courtBack.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _edicts.Pressed += () => { HideOverlay(); Callable.From(_context.OpenEdicts).CallDeferred(); };
        footer.AddChild(_edicts);
        footer.AddChild(_courtBack);
    }

    private void SetCourtVisible(bool show)
    {
        if (OverlayContentRoot == null) return;
        _offeringForm.Hide();
        _officePanel.Hide();
        _financePanel.Hide();
        foreach (string section in new[] { "HeaderSection", "MiddleSection", "FooterSection" })
            OverlayContentRoot.GetNode<Control>(section).Visible = !show;
        _courtPanel.Visible = show;
        RefreshCourt();
        UpdateDialogSize();
        if (IsOverlayVisible) Callable.From(UpdateOverlayLayoutNow).CallDeferred();
    }

    private void RefreshCourt()
    {
        if (_context.Localization is not { } t) return;
        _courtButton.Text = t.T("court.button");
        var manager = _context.TurnManager;
        if (manager?.World is not { ImperialCourt: { Emperor: { } emperor } court } world ||
            ImperialCourtRules.Standing(world, manager.GetPlayerFactionId()) is not { } standing)
        {
            _courtButton.Hide();
            if (_courtPanel.Visible || _offeringForm.Visible || _officePanel.Visible || _financePanel.Visible) SetCourtVisible(false);
            return;
        }
        _courtButton.Show();
        if (_financePanel.Visible)
        {
            RefreshFinance();
            return;
        }
        int pending = EdictRules.PendingCount(world, manager.GetPlayerFactionId());
        _courtButton.Text = t.T("court.button") + (pending > 0 ? " !" : "");
        _edicts.Text = t.T("edict.button") + (pending > 0 ? $" ({pending})" : "");
        if (_officePanel.Visible)
        {
            RefreshOffice();
            return;
        }
        if (_offeringForm.Visible)
        {
            RefreshOfferingText();
            return;
        }
        SetOverlayTitleText(_courtPanel.Visible ? (t.IsTraditionalChinese ? court.DynastyZhHant : court.DynastyEn)
            : t.T("ui.diplomacy"));
        if (!_courtPanel.Visible) return;
        var protector = ImperialCourtRules.Protector(world);
        _emperor.Text = t.T("court.emperor") + "    " + (t.IsTraditionalChinese ? emperor.NameZhHant : emperor.NameEn);
        _seat.Text = t.T("court.seat") + "    " + (world.GetCity(court.SeatCityId) is { } city ? t.GetCityName(city) : t.T("ui.unknown"));
        _protector.Text = t.T("court.protector") + "    " +
            (protector == null ? t.T("court.unprotected") : t.GetFactionName(world, protector.Id));
        _authority.Text = t.T("court.authority") + $"    {court.Authority} / 100";
        var subsidy = CourtProtection.Preview(world);
        _financeButton.Text = t.Format("finance.open", court.Treasury, court.Granary) +
            (court.Treasury + (subsidy?.Gold ?? 0) < court.MonthlyGoldCost ||
             court.Granary + (subsidy?.Food ?? 0) < court.MonthlyFoodCost ? "  ⚠" : "");
        _standing.Text = t.Format("court.standing", t.GetFactionName(world, manager.GetPlayerFactionId()));
        _favor.Text = t.T("court.favor") + "    " + standing.Favor.ToString("+0;-0;0");
        _favorBar.Value = standing.Favor;
        _favorBar.AddThemeStyleboxOverride("fill", new StyleBoxFlat
            { BgColor = new Color(standing.Favor < 0 ? "c57963" : "91c5ad") });
        _merit.Text = t.T("court.merit") + "    " + standing.Merit;
        _officeButton.Text = t.T("office.short") + "  ·  " + t.T("office.rank" + standing.Rank) +
            "  ·  " + t.T("office.title" + standing.Title);
        _tribute.Text = t.T("offering.CourtTribute");
        _grain.Text = t.T("offering.CourtGrain");
        _courtNote.Text = standing.LastOffering is { } last ?
            t.Format("offering.last", t.Format("fmt.hud_date", last.Year, last.Month),
                t.T(last.Gold > 0 ? "offering.CourtTribute" : "offering.CourtGrain"),
                last.Gold + last.Food, last.Favor, last.Merit) : t.T("court.note");
        _courtBack.Text = t.T("court.back");
    }
}
