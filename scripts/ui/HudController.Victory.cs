using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private enum EndingKind { None, Victory, Defeat }
    private EndingKind _endingPending;

    // Let a final battle report, handover or succession finish before taking over the HUD.
    private void TryPresentEnding()
    {
        if (!Visible || _turnManager?.World is not { } world || _localization is not { } text ||
            _storyDialog != null || _battleReportDialog != null || _isEndTurnTransitionUiActive ||
            _activeEventPresentation != null || _pendingEventPresentations.Count > 0 ||
            _monthlyEconomyReportDialog != null || HasQueuedFactionOutcomes() || _mapMenu?.Visible == true) return;
        var side = world.GetFaction(_turnManager.GetPlayerFactionId());
        bool defeat = _endingPending == EndingKind.Defeat;
        if (side == null || !defeat && world.GetPendingSuccession(side.Id) != null) return;
        _endingPending = EndingKind.None;
        ThreeKingdom.Data.CampaignHistory.Record(world);
        var ending = UnificationEnding.Build(world, side, text, defeat);
        var entry = HallOfFame.Create(world, ending, defeat);
        var book = CampaignBook.Build(entry, world.History, text, world, ending);
        bool archived = HallOfFame.Save(HallOfFame.Root, entry, world.History!, book);
        string prefix = defeat ? "Defeat" : "Victory";
        string D(string key) => text.T("defeat." + key);
        var root = GetNode<Control>("Root");
        string T(string key) => text.T("victory." + key);
        void Play()
        {
            var stage = new StoryStage();
            _storyDialog = stage;
            root.AddChild(stage);
            stage.Present(ending.Scene, text, defeat ? D("title") : T("title"), BuildOfficerPortraitTexture, () =>
            {
                if (_storyDialog == stage && _turnManager.World == world) ShowRecord();
            }, decision: false);
        }
        void ShowRecord()
        {
            var screen = new ColorRect { Name = prefix + "Record", Color = Colors.Black };
            _storyDialog = screen;
            root.AddChild(screen);
            screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var art = new TextureRect { Texture = GD.Load<Texture2D>(ending.Scene.Lines[^1].Artwork!),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                Modulate = new Color(.66f, .61f, .53f) };
            screen.AddChild(art);
            art.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var body = BuildRecord(screen, text, entry, id => _officerPortraitTextures.TryGetValue(id, out var p) ? p : null, book);
            if (!archived) QuestLabel(body, text.T("fame.failed"), 17, "ffad91");
            var actions = new HBoxContainer();
            actions.AddThemeConstantOverride("separation", 14);
            body.AddChild(actions);
            QuestButton(actions, prefix + "Replay", T("again"), () =>
            {
                screen.Hide();
                screen.QueueFree();
                Play();
            }).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            if (defeat)
            {
                void Leave(bool load)
                {
                    if (GetParent() is not GameBootstrap game) return;
                    game.ReturnToMainMenu();
                    game.GetNode<GameStartMenuController>("GameStartMenu").OpenAfterDefeat(load);
                }
                QuestButton(actions, "DefeatNew", D("new"), () => Leave(false)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                QuestButton(actions, "DefeatLoad", D("load"), () => Leave(true)).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            }
            QuestButton(actions, prefix + "Menu", T("menu"), () =>
                (GetParent() as GameBootstrap)?.ReturnToMainMenu(), true).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        Play();
    }

    internal static VBoxContainer BuildRecord(Control screen, LocalizationService text, FameEntry entry,
        System.Func<int, Texture2D?> portrait, CampaignBook? book = null)
    {
        bool defeat = entry.Defeat;
        var ending = entry.For(text);
        string prefix = defeat ? "Defeat" : "Victory";
        string T(string key) => text.T("victory." + key);
        string D(string key) => text.T("defeat." + key);
        var center = new CenterContainer();
        screen.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 20);
        center.AddChild(columns);
        var card = new PanelContainer { CustomMinimumSize = new(860, 0) };
        columns.AddChild(card);
        var style = CreateMonthlyReportCardStyle();
        style.BgColor = new Color("15151af5");
        style.BorderColor = new Color("bc9759");
        style.SetContentMarginAll(26);
        card.AddThemeStyleboxOverride("panel", style);
        BuildAnalysis(columns, style, text, entry);
        var body = new VBoxContainer();
        card.AddChild(body);
        body.AddThemeConstantOverride("separation", 9);
        const string gold = "ffda86";
        QuestLabel(body, defeat ? D("record") : T("record"), 32, gold).HorizontalAlignment = HorizontalAlignment.Center;
        string duration = ending.ElapsedMonths is int elapsed
            ? text.Format("victory.duration", elapsed / 12, elapsed % 12, elapsed) : "—";
        var subtitle = QuestLabel(body, T("elapsed") + "    " + duration, 22);
        subtitle.Name = prefix + "_elapsed";
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        body.AddChild(new HSeparator());
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 44);
        grid.AddThemeConstantOverride("v_separation", 6);
        body.AddChild(grid);
        void Stat(string key, object? value, bool specific = false)
        {
            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            grid.AddChild(row);
            QuestLabel(row, specific ? D(key) : T(key), 19);
            var number = QuestLabel(row, value?.ToString() ?? "—", 21, gold);
            number.Name = prefix + "_" + key;
            number.AutowrapMode = TextServer.AutowrapMode.Off;
            number.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        }
        Stat("start", ending.StartDate);
        Stat("end", ending.Date);
        Stat("founder", ending.OpeningRuler);
        Stat("final", ending.Ruler);
        Stat("rulers", ending.RulerCount);
        Stat("months", ending.MonthsInPower, true);
        Stat("peak", ending.PeakCities, true);
        Stat("cities", ending.Cities);
        Stat("neutral", ending.Neutral);
        Stat("officers", ending.Officers);
        Stat("battles", ending.Battles);
        Stat("rate", ending.WinRate is decimal rate ? $"{rate:0.#}%" : "—");
        Stat("wins", ending.Wins);
        Stat("losses", ending.Losses, true);
        Stat("undecided", ending.Battles - ending.Wins - ending.Losses);
        Stat("quests", ending.Quests);
        body.AddChild(new HSeparator());
        var navigation = new HBoxContainer();
        body.AddChild(navigation);
        QuestLabel(navigation, T("lineage"), 17, gold).VerticalAlignment = VerticalAlignment.Center;
        QuestButton(navigation, "OpenBook", text.T("book.open"), () =>
        {
            book ??= HallOfFame.ReadBook(HallOfFame.Root, entry, text);
            ShowBook(center, columns, text, entry, book, portrait);
        }).CustomMinimumSize = new(275, 40);
        var scroll = new ScrollContainer { CustomMinimumSize = new(0, 52),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        QuestLabel(scroll, ending.Lineage, 20).Name = prefix + "Lineage";
        return body;
    }

    private static void BuildAnalysis(Control parent, StyleBoxFlat style, LocalizationService text, FameEntry entry)
    {
        var panel = new PanelContainer { Name = "MeritPanel", CustomMinimumSize = new(470, 0) };
        panel.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(panel);
        var pages = new VBoxContainer();
        pages.AddThemeConstantOverride("separation", 12);
        panel.AddChild(pages);
        var tabs = new HBoxContainer();
        pages.AddChild(tabs);
        var scores = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        pages.AddChild(scores);
        if (entry.Merit is { } merit) BuildMerit(scores, text, merit, entry.Defeat);
        else QuestLabel(scores, text.T("style.unscored"));
        var profile = RulingRadar.Build(text, entry.Style);
        pages.AddChild(profile);
        var review = new ScrollContainer { Name = "HistorianReview", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        pages.AddChild(review);
        BuildHistorian(review, text, entry);
        void Select(Control active)
        {
            scores.Visible = active == scores;
            profile.Visible = active == profile;
            review.Visible = active == review;
        }
        var group = new ButtonGroup();
        Button Tab(string name, string key, Control target)
        {
            var tab = QuestButton(tabs, name, text.T(key), () => Select(target));
            tab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            tab.ToggleMode = true;
            tab.ButtonGroup = group;
            tab.AddThemeColorOverride("font_pressed_color", new Color("ffda86"));
            return tab;
        }
        Tab("MeritTab", "style.score", scores).ButtonPressed = true;
        Tab("StyleTab", "style.title", profile);
        Tab("HistorianTab", "historian.tab", review);
        Select(scores);
    }

    private static void BuildHistorian(Control parent, LocalizationService text, FameEntry entry)
    {
        var body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 16);
        parent.AddChild(body);
        string T(string key) => text.T("historian." + key);
        string title = (entry.Verdict ?? Historian.Assess(entry)).Title;
        void Heading(string name, string key, int size, string color)
        {
            var label = QuestLabel(body, T(key), size, color);
            label.Name = name;
            label.HorizontalAlignment = HorizontalAlignment.Center;
        }
        Heading("Distinction", "heading", 16, "c4b393");
        Heading("SpecialTitle", "title." + title, 29, "ffda86");
        Heading("TitleReason", "reason." + title, 17, "a3ded7");
        body.AddChild(new HSeparator());
        Heading("HistorianHeading", "says", 22, "ffda86");
        var prose = QuestLabel(body, Historian.Commentary(entry, text), text.IsTraditionalChinese ? 23 : 19);
        prose.Name = "HistorianText";
        prose.AddThemeConstantOverride("line_spacing", 8);
    }

    private static void BuildMerit(VBoxContainer body, LocalizationService text, CampaignMerit merit, bool defeat)
    {
        body.AddThemeConstantOverride("separation", 9);
        string T(string key) => text.T("merit." + key);
        const string gold = "ffda86";
        var heading = QuestLabel(body, merit.Grade + "    " + text.T(merit.TitleKey(defeat)), 30, gold);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        heading.Name = "MeritGrade";
        var total = QuestLabel(body, $"{merit.Total:N0} / 10,000", 25);
        total.Name = "MeritTotal";
        total.HorizontalAlignment = HorizontalAlignment.Center;
        body.AddChild(new HSeparator());
        void Category(string key, int value, int max)
        {
            var row = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            body.AddChild(row);
            var line = new HBoxContainer();
            row.AddChild(line);
            QuestLabel(line, T(key), 18);
            var number = QuestLabel(line, $"{value} / {max}", 18, gold);
            number.AutowrapMode = TextServer.AutowrapMode.Off;
            number.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
            var bar = new ProgressBar { Name = "Merit_" + key, MaxValue = max, Value = value,
                ShowPercentage = false, CustomMinimumSize = new(0, 6) };
            bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color("393639") });
            bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color("cda968") });
            row.AddChild(bar);
            row.TooltipText = T(key + "Hint");
            bar.TooltipText = row.TooltipText;
        }
        Category("military", merit.Military, 2000);
        Category("domestic", merit.Domestic, 1500);
        Category("diplomacy", merit.Diplomacy, 1000);
        Category("talent", merit.Talent, 1000);
        Category("economy", merit.Economy, 1000);
        Category("welfare", merit.Welfare, 1000);
        Category("history", merit.History, 1000);
        Category("achievement", merit.Achievement, 1500);
        QuestLabel(body, T(merit.Objectives ? "objectives" : "growth"), 16, "d8c499");
        if (merit.Partial) QuestLabel(body, T("partial"), 16, "d8c499");
    }
}
