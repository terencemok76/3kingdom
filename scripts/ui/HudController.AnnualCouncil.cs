using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private Texture2D? _councilHallTexture;

    private static string CouncilPositionName(CouncilPosition position, bool zh) => position switch
    {
        CouncilPosition.Proposer => zh ? "提案" : "Author",
        CouncilPosition.Support => zh ? "支持" : "For",
        CouncilPosition.Oppose => zh ? "反對" : "Against",
        _ => zh ? "保留" : "Unsure"
    };

    private static string CouncilTally(CouncilOpinion[] votes, bool zh) => string.Join("     ",
        new[] { CouncilPosition.Support, CouncilPosition.Undecided, CouncilPosition.Oppose, CouncilPosition.Proposer }
            .Where(position => position != CouncilPosition.Proposer || votes.Any(v => v.Position == position))
            .Select(position => CouncilPositionName(position, zh) + " " + votes.Count(v => v.Position == position)));

    private static string CouncilScope(bool zh) => zh ? "全國" : "Nationwide";

    private static string CouncilMetric(DomesticPolicy focus, bool zh, bool national = false) =>
        (national ? focus == DomesticPolicy.Expansion ? zh ? "總" : "Total " : zh ? "平均" : "Avg. " : "") +
        (focus switch
    {
        DomesticPolicy.Recovery => zh ? "農業" : "Farming",
        DomesticPolicy.Prosperity => zh ? "商業" : "Commerce",
        DomesticPolicy.Defense => zh ? "城防" : "Defense",
        DomesticPolicy.Expansion => zh ? "兵力" : "Troops",
        _ => zh ? "民忠" : "Loyalty"
    });

    private void AddCouncilHud(Control actions, Control parent, WorldState w, int id, LocalizationService t)
    {
        if (w.GetFaction(id) is not { IsPlayer: true } f) return;
        bool zh = t.IsTraditionalChinese;
        bool annual = AnnualCouncil.Due(w, f);
        var invite = RulerAction(actions, true, zh ? "會議" : "Council", annual, OpenManually);
        invite.Disabled = !AnnualCouncil.CanConvene(w, f);
        invite.TooltipText += "\n" + (invite.Disabled ? (zh ? "待君主返回或繼位完成後再議。" : "Await the ruler's return or succession.") :
            annual ? (zh ? "召開年度會議" : "Convene the annual council") :
            (zh ? "聽取重臣建議，制定或修改年度方針。" : "Hear proposals and set or revise this year's plan."));
        void OpenManually()
        {
            if (TryOpenCouncil(manual: true) || parent.HasNode("CouncilNotice")) return;
            string message = !AnnualCouncil.CanConvene(w, f)
                ? (zh ? "待君主返回或繼位完成後再議。" : "Await the ruler's return or succession.")
                : (zh ? "請先關閉其他視窗或等候回合結算完成。" : "Close other windows or wait for the turn to finish.");
            var notice = QuestLabel(parent, message, 16, "ffda86");
            notice.Name = "CouncilNotice";
            notice.HorizontalAlignment = HorizontalAlignment.Right;
            notice.MouseFilter = Control.MouseFilterEnum.Ignore;
            parent.MoveChild(notice, 0);
            var timer = notice.CreateTween();
            timer.TweenInterval(3);
            timer.TweenCallback(Callable.From(notice.QueueFree));
        }
        if (!annual && Governance.Goal(w, f) is { } goal)
        {
            var plan = goal.Plan;
            bool national = plan.CityId == AnnualCouncil.Nationwide;
            string scope = national ? CouncilScope(zh) : w.GetCity(plan.CityId) is { } city ? t.GetCityName(city) : "—";
            string status = !goal.Lost ? $"{CouncilMetric(plan.Domestic, zh, national)} {goal.Value}/{plan.Target}" :
                (zh ? "已失守" : "Lost");
            string title = (zh ? "年度方針" : "Annual plan") + (!goal.Lost ? $"   {Governance.Percent(goal)}%" : "");
            var panel = Tracker(parent, "Council", title, w.CouncilTrackerCollapsed, () =>
            {
                w.CouncilTrackerCollapsed = !w.CouncilTrackerCollapsed;
                RefreshQuestHud();
            });
            if (w.CouncilTrackerCollapsed) return;
            var label = QuestLabel(panel, scope + " · " + status, 16, "ffda86");
            label.Name = "CouncilHudProgress";
            label.HorizontalAlignment = HorizontalAlignment.Center;
            if (!goal.Lost)
            {
                var bar = new ProgressBar { Name = "CouncilHudBar", Value = Governance.Percent(goal),
                    ShowPercentage = false, CustomMinimumSize = new(0, 6) };
                bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color("473a2b") });
                bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color("e0b964") });
                panel.AddChild(bar);
            }
            label.MouseFilter = Control.MouseFilterEnum.Pass;
            label.TooltipText = t.T("policy." + plan.Domestic) + " · " + t.T("policy." + plan.Foreign) +
                (zh ? "\n會議定案時的方針。現行政策可在人事中查看。" : "\nAs ratified. Check Personnel for current policies.");
            if (plan.Opinions.Length > 0) label.TooltipText += "\n" + CouncilTally(plan.Opinions, zh);
            if (plan.Military is { } campaign)
            {
                string warning = MilitaryWarning(w, id, campaign, zh);
                if (warning == "" && CouncilMilitary.Attacking(campaign.Posture))
                    warning = AnnualReadiness.Summary(w, f, plan, zh);
                var strategy = QuestLabel(panel, MilitaryText(w, t, campaign) + (warning == "" ? "" : " · " + warning),
                    15, CouncilMilitary.Check(w, id, campaign) == CouncilMilitary.Status.Active ? "abdac4" : "ff967b");
                strategy.Name = "CouncilHudMilitary";
                strategy.HorizontalAlignment = HorizontalAlignment.Center;
            }
        }
    }

    private static void ReviewCouncilPlan(PanelContainer panel, WorldState w, FactionData f, AnnualCouncil.Session session,
        LocalizationService t, int scope, DomesticPolicy domestic, ForeignPolicy foreign, int target,
        CouncilOpinion[] opinions, int sponsor, AnnualMilitaryPlan? military, Action confirm, Action back)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string chinese, string english) => zh ? chinese : english;
        string Policies(DomesticPolicy d, ForeignPolicy p) => t.T("policy." + d) + " · " + t.T("policy." + p);
        string Plan(int id, DomesticPolicy d, ForeignPolicy p, int value) =>
            (id == AnnualCouncil.Nationwide ? CouncilScope(zh) : w.GetCity(id) is { } c ? t.GetCityName(c) + (c.OwnerFactionId != f.Id ? L("（失守）", " (lost)") : "") : "—") +
            " · " + Policies(d, p) + " · " + CouncilMetric(d, zh, id == AnnualCouncil.Nationwide) + " " + value;
        var page = new VBoxContainer { Name = "CouncilComparison" };
        panel.AddChild(page);
        page.AddThemeConstantOverride("separation", 12);
        QuestLabel(page, t.FormatYearMonth(w.Year, w.Month) + L("　年度方針覆核", "   Review annual plan"), 25, "ffda86");
        if (session.Prior is { } old)
            QuestLabel(page, L($"第 {old.Version} 版　", $"Version {old.Version}   ") +
                Plan(old.CityId, old.Domestic, old.Foreign, old.Target), 18, "c5c5d5").Name = "CouncilOldPlan";
        if (session.Prior == null || session.Prior.Domestic != f.DomesticPolicy || session.Prior.Foreign != f.ForeignPolicy)
            QuestLabel(page, L("現行政策　", "Current policies   ") + Policies(f.DomesticPolicy, f.ForeignPolicy), 17, "ffb18a");
        QuestLabel(page, L("新草案　", "Draft   ") + Plan(scope, domestic, foreign, target), 20, "abdac4").Name = "CouncilNewPlan";
        var before = FactionPolicyRules.Resolve(w, f.Id);
        var after = FactionPolicyRules.Resolve(w, f.Id, domestic, foreign);
        QuestLabel(page, L("每城建議留備　金 ", "Reserves per city   Gold ") + $"{before.GoldReserve} → {after.GoldReserve}" +
            L("　糧 ", "   Grain ") + $"{before.FoodReserve} → {after.FoodReserve}" +
            L("　駐軍 ", "   Garrison ") + $"{before.Garrison} → {after.Garrison}", 17);
        if (opinions.Length > 0) QuestLabel(page, L("施政　", "Policy · ") + CouncilTally(opinions, zh), 17, "ffda86");
        if (opinions.Any(v => v.MilitaryPosition.HasValue))
            QuestLabel(page, L("軍事　", "Military · ") + CouncilTally(opinions.Select(v =>
                v with { Position = v.MilitaryPosition!.Value }).ToArray(), zh), 17, "abdac4");
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        page.AddChild(scroll);
        var details = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(details);
        if (military != null || session.Prior?.Military != null)
            QuestLabel(details, L("軍事戰略　", "Military strategy   ") + MilitaryText(w, t, session.Prior?.Military) +
                "　→　" + MilitaryText(w, t, military), 17, "ffda86").Name = "CouncilMilitaryReview";
        if (CoordinationText(CouncilMilitary.Conflicts(after, military), zh) is { Length: > 0 } conflict)
            QuestLabel(details, conflict, 16, "ffac84").Name = "CouncilCoordinationReview";
        if (military != null && SiegeReport(w, t, f.Id, military, after) is { Length: > 0 } review)
            QuestLabel(details, L("本月軍情　", "Current outlook · ") + review.Split('\n')[0], 16, "abdac4").Name = "CouncilSiegeReview";
        QuestLabel(details, L("各城下次規劃預估　·　已下達的命令和太守工作不變",
            "Next planning cycle · Existing orders and prefect assignments stay in place"), 18, "ffda86");
        int draftStart = AnnualCouncil.Goal(w, session, scope, domestic).Baseline;
        var draft = new AnnualPlan(w.Year, w.Month, f.RulerOfficerId, scope, domestic, foreign,
            draftStart, target, [], sponsor)
            { Division = AnnualCouncil.Division(session, sponsor, scope, domestic), Military = military,
                Objectives = AnnualMissions.Assign(w, f, scope, domestic, draftStart, target) };
        if (military != null && CouncilMilitary.Attacking(military.Posture))
            QuestLabel(details, L("全權太守每月按軍情備糧、補兵及調運器械。出兵由主公決定。",
                "Fully delegated governors reassess grain, troops and siege gear monthly. The ruler orders attacks."), 16, "ffda86");
        if (draft.Division is { } pair) QuestLabel(details, DivisionText(w, t, pair), 17, "abdac4");
        foreach (var c in w.Cities.Where(c => c.OwnerFactionId == f.Id).OrderByDescending(c => c.Id == scope).ThenBy(c => c.Id))
        {
            string impact = c.PrefectAuthorizationType switch
            {
                PrefectAuthorizationType.Full => AnnualPrefectRules.Preview(w, c, AnnualPrefectRules.Current(w, c), t) +
                    " → " + AnnualPrefectRules.Preview(w, c, draft, t),
                PrefectAuthorizationType.Half => L("半權委任　維持指定方向", "Partial delegation · Retain direction"),
                _ => L("君主直轄", "Direct control")
            };
            if (draft.Objectives.FirstOrDefault(x => x.CityId == c.Id) is { } quota)
                impact += $"   ·   {CouncilMetric(domestic, t.IsTraditionalChinese)} {AnnualCouncil.Value(c, domestic)}/{quota.Target}";
            if (c.PrefectPlanRemainingMonths > 0)
                impact += L($"　現行工作尚餘 {c.PrefectPlanRemainingMonths} 月", $"   Current work · {c.PrefectPlanRemainingMonths} months left");
            QuestLabel(details, t.GetCityName(c) + "   ·   " + impact, 16).Name = "CouncilImpact_" + c.Id;
        }
        var supply = PrefectSupply.Plan(w, f, draft);
        if (supply.Count > 0)
        {
            QuestLabel(details, L("太守跨城協作預估　·　調運量／缺口", "Governor support · Forecast shipment / shortage"), 18, "ffda86");
            foreach (var line in supply)
                QuestLabel(details, line.Describe(t), 16, line.Source == null ? "ffb18a" : "abdac4")
                    .Name = $"CouncilSupply_{line.Need.City.Id}_{line.Need.Item}";
        }
        if (session.Prior != null && f.PreviousAnnualPlans.Count > 0)
        {
            QuestLabel(details, L("本年歷次定案", "Earlier plans this year"), 18, "ffda86");
            foreach (var previous in f.PreviousAnnualPlans.AsEnumerable().Reverse())
                QuestLabel(details, $"#{previous.Version}  " + t.FormatYearMonth(previous.Year, previous.Month) + "   " +
                    Plan(previous.CityId, previous.Domestic, previous.Foreign, previous.Target), 16);
        }
        bool changed = AnnualCouncil.Changed(session, scope, domestic, foreign, target, sponsor, military);
        bool validMilitary = CouncilMilitary.ValidDraft(w, session, military);
        if (!validMilitary) QuestLabel(page, L("軍略已失效，請返回修改或撤銷軍略。", "Revise or clear the outdated military plan."), 17, "ff967b");
        if (!changed) QuestLabel(page, L("草案與現行方針相同，無須重新頒布。", "No changes to ratify."), 17, "ffda86");
        var footer = new HBoxContainer();
        page.AddChild(footer);
        QuestButton(footer, "CouncilBack", L("返回修改", "Back to draft"), () =>
        {
            panel.RemoveChild(page);
            page.QueueFree();
            back();
        });
        footer.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        QuestButton(footer, "CouncilConfirm", L("確認頒布", "Confirm plan"), confirm, true).Disabled = !changed || !validMilitary;
    }

    private bool TryOpenCouncil(bool manual = false, bool beforeEndTurn = false)
    {
        if (_turnManager?.World is not { } w || _localization is not { } t || _commandResolver == null ||
            _storyDialog != null || w.IsBattleResolutionPhase) return false;
        int id = _turnManager.GetPlayerFactionId();
        if (w.GetFaction(id) is not { } f ||
            (!manual && (!AnnualCouncil.Due(w, f) || f.CouncilDeferredYear == w.Year ||
                _deferredStory?.Status == StoryEventStatus.Pending || !beforeEndTurn && f.CouncilDueYear != w.Year)) ||
            MainHudEndTurnButton?.Disabled == true || _monthlyEconomyReportDialog != null ||
            _pendingMonthlyEconomyReport != null || _activeEventPresentation != null || _pendingEventPresentations.Count > 0 ||
            _mapMenu?.Visible == true || !MapReady() ||
            AnnualCouncil.Prepare(w, id, extraordinary: !AnnualCouncil.Due(w, f)) is not { } session) return false;

        bool zh = t.IsTraditionalChinese;
        string L(string chinese, string english) => zh ? chinese : english;
        var ruler = w.GetOfficer(session.RulerId)!;
        var cities = w.Cities.Where(c => c.OwnerFactionId == id).OrderBy(c => c.Id).ToArray();
        var root = _storyDialog = new ColorRect { Name = "AnnualCouncil", Color = new Color("09090edb"),
            MouseFilter = Control.MouseFilterEnum.Stop, MouseForcePassScrollEvents = false };
        GetNode<Control>("Root").AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var hall = _councilHallTexture ??= GD.Load<Texture2D>(StoryDialogue.BackgroundPath(StoryDialogue.Background.Council));
        var backdrop = CouncilArt(root, hall, 0);
        backdrop.Name = "CouncilHall";
        backdrop.SelfModulate = new Color("908578");
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var viewport = GetViewport().GetVisibleRect().Size;
        var panel = new PanelContainer { Name = "CouncilPanel", Size = new(Math.Min(1900, viewport.X - 24), Math.Min(1120, viewport.Y - 24)) };
        root.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);
        var frame = CreateMonthlyReportPanelStyle();
        frame.BgColor = new Color("131316ef");
        panel.AddThemeStyleboxOverride("panel", frame);
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 6);
        panel.AddChild(layout);
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 16);
        CouncilFrame(layout, "381b13ed", 5).AddChild(header);
        CouncilArt(header, BuildOfficerPortraitTexture(ruler.Id), 54);
        var titles = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        header.AddChild(titles);
        var title = QuestLabel(titles, "", 23, "ffda86");
        title.Name = "CouncilAttendance";
        QuestLabel(titles, L($"治下 {cities.Length} 城　金 {cities.Sum(c => (long)c.Gold):N0}　糧 {cities.Sum(c => (long)c.Food):N0}　兵 {cities.Sum(c => (long)c.Troops):N0}",
            $"{cities.Length} cities   ·   Gold {cities.Sum(c => (long)c.Gold):N0}   ·   Grain {cities.Sum(c => (long)c.Food):N0}   ·   Troops {cities.Sum(c => (long)c.Troops):N0}"), 18, "abdac4");
        int front = session.Survey.Count(x => x.Borders > 0);
        int shortfall = session.Survey.Count(x => x.GoldGap > 0 || x.FoodGap > 0);
        var brief = QuestButton(header, "CouncilSurveyButton", L($"天下形勢　›\n前線 {front} 城　缺金糧 {shortfall} 城",
            $"Realm overview  ›\n{front} frontier · {shortfall} short on supplies"), () => ShowCouncilSurvey(panel, layout, w, session, t));
        brief.CustomMinimumSize = new(244, 60);
        var row = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 16);
        layout.AddChild(row);
        var left = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var right = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddChild(left);
        row.AddChild(right);
        var stage = CouncilFrame(left, "211511ed", 2);
        CouncilArt(stage, hall, 0).SelfModulate = new Color("d7b588");
        var dais = new CouncilDais { Name = "CouncilDais", CustomMinimumSize = new(0, viewport.Y >= 820 ? 118 : 82) };
        stage.AddChild(dais);
        var atlas = CouncilFrame(left, "221910ff", 3);
        atlas.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var map = new LordPreviewMap { Name = "CouncilMap", ClipContents = true, CustomMinimumSize = new(0, 120) };
        atlas.AddChild(map);
        map.ShowCouncil(w, t, id, ruler.CityId);
        var tools = new HBoxContainer();
        left.AddChild(tools);
        var layers = new OptionButton { Name = "AtlasLayer", CustomMinimumSize = new(112, 0), FitToLongestItem = false };
        tools.AddChild(layers);
        foreach (var caption in new[] { L("勢力分布", "Realm"), L("軍事情報", "Military"), L("戰略威脅", "Threats"),
            L("敵軍增援", "Support"), L("物資分布", "Supplies") }) layers.AddItem(caption, layers.ItemCount);
        var resource = new OptionButton { Name = "AtlasStock", CustomMinimumSize = new(100, 0), FitToLongestItem = false };
        tools.AddChild(resource);
        foreach (var kind in Enum.GetValues<CouncilIntel.Stock>())
            resource.AddItem(LordPreviewMap.StockName(kind, zh), (int)kind);
        var mode = new OptionButton { Name = "AtlasMode", CustomMinimumSize = new(110, 0), FitToLongestItem = false };
        tools.AddChild(mode);
        mode.AddItem(L("主攻路線", "Primary"), 0);
        mode.AddItem(L("次要目標", "Secondary"), 1);
        mode.AddItem(L("施政城市", "Policy city"), 2);
        mode.AddItem(L("查看軍情", "Inspect"), 3);
        QuestButton(tools, "AtlasOut", "−", () => map.ZoomAt(0.8f, map.Size / 2));
        QuestButton(tools, "AtlasIn", "+", () => map.ZoomAt(1.25f, map.Size / 2));
        QuestButton(tools, "AtlasFocus", L("定位", "Focus"), map.FramePlan);
        QuestButton(tools, "AtlasReset", L("全圖", "Fit"), map.ResetAtlas);
        bool compactLegend = viewport.X < 1450;
        var legend = QuestLabel(compactLegend ? left : tools, "", 14, "e8ca93");
        legend.Name = "AtlasHint";
        legend.VerticalAlignment = VerticalAlignment.Center;
        legend.MaxLinesVisible = compactLegend ? 1 : 2;
        legend.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        map.TooltipText = L("滾輪縮放，拖曳平移。紅線主攻，橙色虛線次攻，青環施政。", "Scroll to zoom, drag to pan. Red primary, amber secondary, jade policy.");
        CouncilRibbon(left, L("會議提案　·　君主草案與重臣建議", "Council proposals · Ruler and advisers"));
        var group = new ButtonGroup();
        var scroll = new ScrollContainer { CustomMinimumSize = new(0, viewport.Y >= 800 ? 148 : 102), FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        left.AddChild(scroll);
        var roster = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(roster);
        var desk = CouncilFrame(right, "171519ed", 8);
        desk.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        desk.SizeFlagsStretchRatio = 1.15f;
        var floorFrame = CouncilFrame(right, "211914ed", 8);
        floorFrame.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var floor = new VBoxContainer();
        floorFrame.AddChild(floor);
        CouncilRibbon(floor, L("群臣議論", "Council debate"));
        var notes = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        floor.AddChild(notes);
        var remarks = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        notes.AddChild(remarks);
        var gallery = new VBoxContainer();
        remarks.AddChild(gallery);
        var voices = new System.Collections.Generic.Dictionary<int, Button>();
        var statements = new System.Collections.Generic.Dictionary<int, (Label Policy, Label Military, Label Speech)>();
        var speakerRow = new HBoxContainer();
        floor.AddChild(speakerRow);
        var portrait = CouncilArt(speakerRow, null, 50);
        portrait.Name = "CouncilPortrait";
        var byline = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        speakerRow.AddChild(byline);
        var speaker = QuestLabel(byline, "", 17, "ffda86");
        var origin = QuestLabel(byline, "", 14, "d9c090");
        origin.Name = "CouncilOrigin";
        var response = QuestLabel(remarks, "", 18, "abdac4");
        response.Name = "CouncilResponse";
        var comment = QuestLabel(remarks, "", 16);
        comment.Name = "CouncilComment";
        var militaryAdvice = QuestLabel(remarks, "", 16, "ffda86");
        militaryAdvice.Name = "MilitaryAdvice";
        var militaryResponse = QuestLabel(remarks, "", 16, "abdac4");
        militaryResponse.Name = "MilitaryResponse";
        var proposalTitle = QuestLabel(remarks, L("個人提案", "Personal proposal"), 18, "ffda86");
        var advice = QuestLabel(remarks, "", 16);
        advice.Name = "CouncilReason";
        var strategy = QuestLabel(remarks, "", 16, "cbd9bc");
        strategy.Name = "CouncilStrategy";
        var breakdown = QuestLabel(remarks, "", 15, "c6b998");
        breakdown.Name = "CouncilBreakdown";
        breakdown.Hide();
        var scores = QuestButton(remarks, "CouncilScores", L("評分依據", "Scoring details"), () =>
        {
            breakdown.Visible = !breakdown.Visible;
            if (breakdown.Visible) Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(notes) && notes.IsInsideTree()) notes.EnsureControlVisible(breakdown);
            }).CallDeferred();
        });
        remarks.MoveChild(scores, breakdown.GetIndex());
        var draftScroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        desk.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var papers = new VBoxContainer();
        desk.AddChild(papers);
        var attribution = CouncilRibbon(papers, L("君主草案", "Ruler's draft"));
        papers.AddChild(draftScroll);
        draftScroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var draft = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        draft.AddThemeConstantOverride("separation", 8);
        draftScroll.AddChild(draft);
        GridContainer Fields()
        {
            var fields = new GridContainer { Columns = viewport.X >= 1150 ? 2 : 1 };
            fields.AddThemeConstantOverride("h_separation", 12);
            draft.AddChild(fields);
            return fields;
        }
        var comparison = QuestLabel(draft, "", 16, "eac78e");
        comparison.Name = "CouncilComparison";
        var policyFields = Fields();
        var form = policyFields;
        OptionButton Select(string name, string caption)
        {
            var line = new HBoxContainer();
            form.AddChild(line);
            line.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var heading = QuestLabel(line, caption, 16);
            heading.CustomMinimumSize = new(116, 0);
            heading.SizeFlagsHorizontal = Control.SizeFlags.Fill;
            heading.VerticalAlignment = VerticalAlignment.Center;
            var select = new OptionButton { Name = name, CustomMinimumSize = new(0, 36),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FitToLongestItem = false };
            line.AddChild(select);
            return select;
        }
        var place = Select("CouncilCity", L("目標範圍", "Goal scope"));
        place.AddItem(CouncilScope(zh), AnnualCouncil.Nationwide);
        var domestic = Select("CouncilDomestic", t.T("policy.domestic"));
        var foreign = Select("CouncilForeign", t.T("policy.foreign"));
        foreach (var city in cities) place.AddItem(t.GetCityName(city), city.Id);
        foreach (var p in Enum.GetValues<DomesticPolicy>().Where(p => p != DomesticPolicy.Auto))
            domestic.AddItem(t.T("policy." + p), (int)p);
        foreach (var p in Enum.GetValues<ForeignPolicy>()) foreign.AddItem(t.T("policy." + p), (int)p);
        var targetRow = new HBoxContainer();
        form.AddChild(targetRow);
        targetRow.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        QuestLabel(targetRow, L("年度目標值", "Annual target"), 17);
        var target = new SpinBox { Name = "CouncilTarget", Step = 1, Rounded = true, UpdateOnTextChanged = true,
            CustomMinimumSize = new(116, 36) };
        targetRow.AddChild(target);
        var goal = QuestLabel(draft, "", 18, "abdac4");
        goal.Name = "CouncilGoal";
        var estimate = QuestLabel(draft, "", 16);
        estimate.Name = "CouncilEstimate";
        estimate.TooltipText = L("按現有資源及人手，每城每月一項工作估算。未計日後稅收、收成、調運及戰損，實際成果視委任與執行而定。",
            "One action per city per month using current resources and staff. Excludes future taxes, harvests, transfers and losses. Actual results depend on orders.");
        estimate.MouseFilter = Control.MouseFilterEnum.Pass;
        var allocation = QuestLabel(draft, "", 16, "ffda86");
        allocation.Name = "CouncilDivision";
        var preview = QuestLabel(draft, "", 16);
        preview.Name = "CouncilPolicySummary";
        preview.MouseFilter = Control.MouseFilterEnum.Pass;
        var counts = new HBoxContainer();
        layout.AddChild(counts);
        var tally = QuestLabel(counts, "", 16, "ffda86");
        tally.Name = "CouncilTally";
        var buttons = new System.Collections.Generic.Dictionary<int, Button>();
        CouncilOpinion[] votes = [];
        var attendance = session.Seats.ToDictionary(s => s.OfficerId);
        CouncilDeliberation.Forecast forecast = null!;
        string constraint = "";
        string subject = "";
        Button use = null!;
        int sponsor = 0;
        AnnualMilitaryPlan? military = session.Prior?.Military;
        AnnualCouncil.Proposal? selected = null;
        AnnualCouncil.Proposal? considering = null;
        AnnualMilitaryPlan? shownMilitary = null;
        FactionPolicy shownPolicy = default;
        int shownBaseline = 0;
        int stagedSource = 0;
        Button? publish = null;
        Button useAll = null!, rulerDraft = null!;
        var actions = new HBoxContainer();
        speakerRow.AddChild(actions);
        bool updating = false;
        var routes = CouncilMilitary.Routes(w, id);
        AnnualMilitaryPlan[] proposals = [];
        var militaryTally = QuestLabel(counts, "", 16, "abdac4");
        militaryTally.Name = "MilitaryTally";
        Button useMilitary = null!;
        void AtlasHint()
        {
            legend.Text = mode.GetSelectedId() switch
            {
                1 => L("點選同一敵國、同一出兵城可達的另一座城。", "Choose another adjacent city of the same enemy."),
                2 => L("點選我方城市設定施政範圍。", "Select one of your cities for the policy goal."),
                3 => L("點選城市查看軍情，草案不變。", "Inspect a city without editing the plan."),
                _ => L("先點我城，再點敵城。滾輪縮放，拖曳平移。", "Pick base, then enemy. Scroll to zoom, drag to pan.")
            };
            legend.TooltipText = legend.Text;
        }
        void RefreshIntel()
        {
            var layer = (CouncilIntel.Layer)layers.Selected;
            resource.Visible = layer == CouncilIntel.Layer.Supply;
            map.SetIntel(layer, (CouncilIntel.Stock)resource.GetSelectedId(), shownPolicy, mode.GetSelectedId() == 1);
            if (layer != CouncilIntel.Layer.Realm) legend.TooltipText = legend.Text = map.LayerKey;
            else if (considering != null) legend.TooltipText = legend.Text = L("預覽中，可點城查閱軍情。", "Preview · Click to inspect.");
            else AtlasHint();
        }
        layers.ItemSelected += _ => RefreshIntel();
        resource.ItemSelected += _ => RefreshIntel();
        mode.ItemSelected += _ => { map.Stage(0); RefreshIntel(); };
        void EditMilitary(AnnualMilitaryPlan? next)
        {
            map.Stage(0);
            AtlasHint();
            military = next;
            Preview();
        }
        var militarySummary = QuestLabel(draft, "", 16, "ffda86");
        militarySummary.Name = "CouncilMilitarySummary";
        var coordination = QuestLabel(draft, "", 16, "ffac84");
        coordination.Name = "CouncilCoordination";
        string siegeReport = "";
        var details = QuestButton(draft, "CouncilIntelligence", L("詳細軍情", "Intelligence"),
            () => ShowSiegeDetails(panel, layout, siegeReport, zh));
        form = Fields();
        var intelligence = new HBoxContainer();
        draft.AddChild(intelligence);
        details.Reparent(intelligence, false);
        details.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var candidates = new VBoxContainer { Name = "CouncilCandidates", Visible = false };
        draft.AddChild(candidates);
        string compareTitle = L("攻城目標比較", "Compare targets");
        Button compareTargets = null!;
        var loadMilitary = MilitaryFields(Select, w, t, routes, EditMilitary);
        void CloseTargets()
        {
            candidates.Hide();
            compareTargets.Text = compareTitle;
            foreach (var child in candidates.GetChildren()) { candidates.RemoveChild(child); child.QueueFree(); }
        }
        compareTargets = QuestButton(intelligence, "CompareTargets", compareTitle, () =>
        {
            if (candidates.Visible) { CloseTargets(); return; }
            compareTargets.Text = L("收起目標比較", "Close comparison");
            candidates.Show();
            ShowCouncilTargets(candidates, w, t, id, shownPolicy, shownMilitary, proposals, considering != null, route =>
            {
                var next = CouncilMilitary.MapOrder(w, id, military, route.Source.Id, route.Target.Id, false);
                if (considering != null || next == null || !CouncilMilitary.ValidDraft(w, session, next)) return;
                mode.Select(0);
                loadMilitary(next);
                EditMilitary(next);
                map.FramePlan();
                draftScroll.EnsureControlVisible(militarySummary);
            });
            draftScroll.EnsureControlVisible(compareTargets);
        });
        compareTargets.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        compareTargets.Visible = routes.Length > 0;
        foreach (Control item in new Control[] { militarySummary, coordination, intelligence, candidates, preview })
            draft.MoveChild(item, -1);
        void Preview(bool resetGoal = false)
        {
            if (candidates.Visible) CloseTargets();
            bool reviewing = considering != null;
            int scope = considering?.Scope ?? place.GetSelectedId();
            int authorId = considering?.OfficerId ?? sponsor;
            shownMilitary = reviewing ? proposals.Single(x => x.AuthorId == authorId) : military;
            policyFields.Visible = form.Visible = !reviewing;
            comparison.Visible = reviewing;
            mode.Disabled = reviewing;
            if (publish != null) publish.Disabled = reviewing;
            var owner = reviewing ? papers : (Control)speakerRow;
            if (actions.GetParent() != owner) actions.Reparent(owner, false);
            var city = scope == AnnualCouncil.Nationwide ? null : w.GetCity(scope);
            var d = considering?.Domestic ?? (DomesticPolicy)domestic.GetSelectedId();
            if (resetGoal && !reviewing)
            {
                updating = true;
                var suggested = AnnualCouncil.Goal(w, session, scope, d);
                target.MinValue = 0;
                target.MaxValue = d == DomesticPolicy.Expansion ? int.MaxValue : 100;
                target.MinValue = suggested.Baseline;
                target.Value = suggested.Target;
                updating = false;
            }
            dais.HighlightProposal(considering?.OfficerId ?? ruler.Id);
            if (reviewing) buttons[authorId].ButtonPressed = true;
            else
            {
                rulerDraft.ButtonPressed = true;
                string scopeName = city == null ? CouncilScope(zh) : t.GetCityName(city);
                rulerDraft.Text = t.GetOfficerName(ruler) + L(" · 君主草案　│　", " · Ruler's draft   |   ") +
                    scopeName + " · " + CouncilMetric(d, zh, city == null) + $" {(int)target.Value}　│　" +
                    MilitaryText(w, t, military);
                rulerDraft.TooltipText = rulerDraft.Text;
            }
            var diplomacy = considering?.Foreign ?? (ForeignPolicy)foreign.GetSelectedId();
            var p = shownPolicy = FactionPolicyRules.Resolve(w, id, d, diplomacy);
            var proposed = AnnualCouncil.Goal(w, session, scope, d);
            shownBaseline = proposed.Baseline;
            attribution.Text = L("  ◆   君主草案", "  ◆   Ruler's draft") +
                (authorId == 0 ? "" : L("　·　施政建言 ", " · Policy by ") + t.GetOfficerName(w.GetOfficer(authorId)!));
            string area = city == null ? CouncilScope(zh) : t.GetCityName(city);
            if (reviewing)
            {
                string proposer = t.GetOfficerName(w.GetOfficer(authorId)!);
                attribution.Text = L($"  ◆   預覽　{proposer}提案　·　尚未寫入草案", $"  ◆   Preview · {proposer} · Draft unchanged");
                string Policy(DomesticPolicy policy, ForeignPolicy foreignChoice) =>
                    t.T("policy." + policy) + " · " + t.T("policy." + foreignChoice);
                string originalArea = w.GetCity(place.GetSelectedId()) is { } originalCity ? t.GetCityName(originalCity) : CouncilScope(zh);
                comparison.Text = L("君主原案　", "Original · ") +
                    Policy((DomesticPolicy)domestic.GetSelectedId(), (ForeignPolicy)foreign.GetSelectedId()) +
                    $" · {originalArea} {(int)target.Value} · " + MilitaryText(w, t, military) +
                    L("\n重臣建議　", "\nProposed · ") + Policy(d, diplomacy);
            }
            var division = AnnualCouncil.Division(session, authorId, scope, d);
            allocation.Visible = division != null;
            if (division != null) allocation.Text = DivisionText(w, t, division);
            forecast = CouncilDeliberation.Assess(w, f, city, d, diplomacy, reviewing ? proposed.Target : (int)target.Value);
            subject = area + " · " + CouncilMetric(d, zh, city == null) + $" {forecast.Current} → {forecast.Target}";
            goal.Text = L("年度目標　", "Annual goal   ") + subject;
            subject += " · " + t.T("policy." + p.Foreign);
            string grade = forecast.Difficulty switch
            {
                0 => L("已達標", "Already met"),
                1 => L("可行", "Feasible"),
                2 => L("餘裕有限", "Tight"),
                3 => L("有缺口", "Shortfall"),
                _ => L("難度高", "High risk")
            };
            constraint = forecast.Limit switch
            {
                CouncilDeliberation.Constraint.Staff => L("缺少可調派武將", "needs available officers"),
                CouncilDeliberation.Constraint.Funds => L("可用庫金不足", "needs project funds"),
                CouncilDeliberation.Constraint.Stone => L("石材不足", "needs stone"),
                CouncilDeliberation.Constraint.Provisions => L("徵兵金糧不足", "needs recruitment funds or grain"),
                CouncilDeliberation.Constraint.Loyalty => L("民忠限制徵兵", "loyalty limits recruitment"),
                CouncilDeliberation.Constraint.Population => L("可徵兵源不足", "lacks recruits"),
                CouncilDeliberation.Constraint.Relief => L("賑濟金糧不足", "needs relief funds or grain"),
                _ => L("剩餘時間不足", "needs more time")
            };
            if (forecast.Limit != CouncilDeliberation.Constraint.Time && w.GetCity(forecast.CityId) is { } limited)
                constraint = t.GetCityName(limited) + " " + constraint;
            estimate.Text = L($"{grade}　·　預估可達 {forecast.Reach}", $"{grade} · Estimate {forecast.Reach}");
            if (forecast.Difficulty >= 3) estimate.Text += "\n" + constraint;
            estimate.AddThemeColorOverride("font_color", new Color(forecast.Difficulty >= 3 ? "ff967b" :
                forecast.Difficulty == 2 ? "ffda86" : "abdac4"));
            preview.Text = t.T("policy." + p.Domestic) + " · " + t.T("policy." + p.Foreign) + "　" +
                t.T("policy.focus." + p.Domestic) +
                L($"\n每城建議留守　金 {p.GoldReserve} · 糧 {p.FoodReserve} · 兵 {p.Garrison}",
                    $"\nReserves per city · Gold {p.GoldReserve} · Grain {p.FoodReserve} · Troops {p.Garrison}");
            preview.TooltipText = t.Format("policy.preview", t.T("policy." + p.Domestic), t.T("policy." + p.Foreign),
                t.T("policy.focus." + p.Domestic), p.GoldReserve, p.FoodReserve, p.Garrison, p.AllianceRelation, p.TruceGap, p.DemandAdvantage);
            if (city?.PrefectAuthorizationType == PrefectAuthorizationType.Full)
                preview.TooltipText += d switch
                {
                    DomesticPolicy.Expansion => L("\n全權太守可動用金糧徵步兵。", "\nFull delegation allows spending gold and grain on infantry."),
                    DomesticPolicy.Balanced => L("\n全權太守可動用金或糧賑濟。", "\nFull delegation allows spending gold or grain on relief."),
                    _ => ""
                };
            votes = CouncilDeliberation.Poll(w, session, city, d, diplomacy, authorId, forecast);
            votes = CouncilMilitary.Poll(w, p, shownMilitary, votes, proposals, id);
            var active = shownMilitary != null && CouncilMilitary.Check(w, id, shownMilitary) == CouncilMilitary.Status.Active ? shownMilitary : null;
            map.Highlight(active?.SourceId ?? 0, active?.TargetId ?? 0, active?.SecondaryId ?? 0, scope);
            RefreshIntel();
            var issues = CouncilMilitary.Conflicts(p, shownMilitary);
            coordination.Text = CoordinationText(issues, zh);
            coordination.Visible = issues != CouncilMilitary.Conflict.None;
            siegeReport = shownMilitary == null ? "" : SiegeReport(w, t, id, shownMilitary, p);
            details.Visible = siegeReport.Length > 0;
            string author = shownMilitary is { AuthorId: > 0 } plan && w.GetOfficer(plan.AuthorId) is { } writer
                ? t.GetOfficerName(writer) : L("君主", "Ruler");
            militarySummary.Text = author + " · " + MilitaryText(w, t, shownMilitary);
            if (details.Visible)
            {
                militarySummary.Text += "\n" + siegeReport.Split('\n')[0];
                if (!session.Extraordinary)
                    militarySummary.Text += L("\n全權太守按月整備，出兵由主公下令。",
                        "\nFully delegated governors prepare monthly. You order the attack.");
            }
            if (routes.Length == 0) militarySummary.Text += L("\n無可直接進攻的敵城。", "\nNo eligible adjacent enemy cities.");
            if (shownMilitary != null && MilitaryWarning(w, id, shownMilitary, zh) is { Length: > 0 } warning)
                militarySummary.Text += "\n" + warning + L("，請重選軍事方針。", ". Revise military posture.");
            militaryTally.Visible = votes.Any(v => v.MilitaryPosition.HasValue);
            militaryTally.Text = militaryTally.Visible ? (reviewing ? L("軍略預評　", "Military preview   ") : L("軍事草案表態　", "Military vote   ")) +
                CouncilTally(votes.Select(v => v with { Position = v.MilitaryPosition!.Value }).ToArray(), zh) : "";
            tally.Text = (reviewing ? L("施政預評　", "Policy preview   ") : L("施政草案表態　", "Policy vote   ")) + CouncilTally(votes, zh) +
                L("　·　最終由君主裁決", "   ·   The ruler has the final say");
            tally.Visible = votes.Length > 0;
            foreach (var vote in votes)
            {
                var voice = voices[vote.OfficerId];
                var own = proposals.Single(x => x.AuthorId == vote.OfficerId);
                string stanceText = L("施政 ", "Policy ") + CouncilPositionName(vote.Position, zh) +
                    L("　軍事 ", "   Military ") + (vote.MilitaryPosition is { } stance ? CouncilPositionName(stance, zh) : "—");
                string remark = vote.Position switch
                {
                    CouncilPosition.Proposer => L("臣願依此案施行。", "I stand by this proposal."),
                    CouncilPosition.Oppose when vote.Feasibility <= -7 => L($"宜先以 {forecast.Reach} 為目標。", $"Aim for {forecast.Reach} first."),
                    CouncilPosition.Oppose => L($"臣請優先考慮{t.T("policy." + vote.AlternativeDomestic)}。", $"I favor {t.T("policy." + vote.AlternativeDomestic)}."),
                    CouncilPosition.Support => L("此策可行，臣願附議。", "I support this policy."),
                    _ => L("尚有取捨，請容臣再議。", "I reserve judgment.")
                };
                var line = statements[vote.OfficerId];
                CouncilBadge(line.Policy, L("施政", "Policy"), vote.Position, zh);
                CouncilBadge(line.Military, L("軍事", "Army"), vote.MilitaryPosition, zh);
                if (vote.MilitaryPosition == CouncilPosition.Oppose && shownMilitary != null)
                    remark = issues != CouncilMilitary.Conflict.None ? L("施政與軍略相牴觸，請重議。", "Reconcile policy and strategy first.") :
                        !CouncilMilitary.Attacking(own.Posture) ? L("宜先休整固守，暫緩出兵。", "Hold the line and rebuild first.") :
                        own.EnemyId != shownMilitary.EnemyId ? L("臣另有進攻之策。", "I favor a different campaign.") :
                        L("進攻風險尚高，請先整備。", "The attack needs more preparation.");
                line.Speech.Text = remark;
                voice.TooltipText = t.GetOfficerName(w.GetOfficer(vote.OfficerId)!) + "　" + stanceText + "　│　" + remark +
                    "\n" + MilitaryText(w, t, own);
            }
            if (selected != null) Hear(selected);
        }
        void Draft(int city, DomesticPolicy d, ForeignPolicy p, int author)
        {
            place.Select(place.GetItemIndex(city));
            domestic.Select(domestic.GetItemIndex((int)d));
            foreign.Select(foreign.GetItemIndex((int)p));
            sponsor = author;
            Preview(true);
        }
        map.CouncilCityPressed += cityId =>
        {
            if (w.GetCity(cityId) is not { } c) return;
            void Hint(string message) => legend.TooltipText = legend.Text = message;
            string name = t.GetCityName(c);
            int action = considering != null ? 3 : mode.GetSelectedId();
            if (action == 3) { Hint(map.CityHint(c)); return; }
            if (action == 2)
            {
                int index = place.GetItemIndex(cityId);
                if (c.OwnerFactionId != id || index < 0) { Hint(L("請選我方城市。", "Choose a friendly city.")); return; }
                if (place.Selected != index)
                {
                    place.Select(index);
                    sponsor = 0;
                    Preview(true);
                }
                Hint(L("施政重點　", "Policy · ") + name);
                return;
            }
            if (action == 0 && c.OwnerFactionId == id)
            {
                if (!routes.Any(r => r.Source.Id == cityId))
                {
                    map.Stage(0);
                    Hint(L($"{name}無可進攻的鄰城。", $"{name} has no eligible targets."));
                    return;
                }
                map.Stage(cityId);
                Hint(L($"{name}出兵，請點選相鄰敵城。", $"From {name} · Select an adjacent enemy."));
                return;
            }
            int source = map.PendingSource > 0 ? map.PendingSource : military?.SourceId ?? 0;
            if (source == 0)
            {
                Hint(action == 1 ? L("請先設定主攻路線。", "Set a primary route first.") :
                    L("請先點選我方出兵城。", "Select a friendly base first."));
                return;
            }
            var next = CouncilMilitary.MapOrder(w, id, military, source, cityId, action == 1);
            if (next == null || !CouncilMilitary.ValidDraft(w, session, next))
            {
                Hint(action == 1 ? L("次攻須為同一敵國的另一座相鄰城市。", "Choose a different adjacent city of that enemy.") :
                    L("無法進攻，請確認道路、歸屬及盟約。", "Check roads, ownership and treaties."));
                return;
            }
            loadMilitary(next);
            EditMilitary(next);
            if (map.IntelLayer == CouncilIntel.Layer.Realm) Hint(MilitaryText(w, t, next));
            draftScroll.EnsureControlVisible(militarySummary);
        };
        foreach (var control in new[] { place, domestic, foreign })
            control.ItemSelected += _ => { sponsor = 0; Preview(control != foreign); };
        target.ValueChanged += _ => { if (!updating) { sponsor = 0; Preview(); } };
        void EndPreview(bool replaceMilitary)
        {
            if (considering == null) return;
            considering = null;
            map.Stage(replaceMilitary ? 0 : stagedSource);
            AtlasHint();
            draftScroll.ScrollVertical = 0;
        }
        void AdoptParts(bool policy, bool orders)
        {
            if ((considering ?? selected) is not { } proposal) return;
            EndPreview(orders);
            selected = proposal;
            if (orders)
            {
                military = proposals.Single(x => x.AuthorId == proposal.OfficerId);
                map.Stage(0);
                loadMilitary(military);
                AtlasHint();
            }
            if (policy) Draft(proposal.Scope, proposal.Domestic, proposal.Foreign, proposal.OfficerId);
            else Preview();
        }
        use = QuestButton(actions, "CouncilUse", L("採納施政", "Use policy"), () => AdoptParts(true, false));
        useMilitary = QuestButton(actions, "CouncilUseMilitary", L("採納軍略", "Use military"), () => AdoptParts(false, true));
        useAll = QuestButton(actions, "CouncilUseAll", L("全部採納", "Use both"), () => AdoptParts(true, true), true);
        rulerDraft = QuestButton(left, "CouncilRulerDraft", "", () =>
        {
            if (considering == null) return;
            EndPreview(false);
            Preview();
        });
        left.MoveChild(rulerDraft, scroll.GetIndex());
        rulerDraft.Icon = BuildOfficerPortraitTexture(ruler.Id);
        rulerDraft.ExpandIcon = true;
        rulerDraft.AddThemeConstantOverride("icon_max_width", 38);
        rulerDraft.AddThemeConstantOverride("h_separation", 8);
        rulerDraft.Alignment = HorizontalAlignment.Left;
        rulerDraft.ClipText = true;
        rulerDraft.ToggleMode = true;
        rulerDraft.ButtonGroup = group;
        string Seat(AnnualCouncil.Proposal p) => SeatTitle(attendance[p.OfficerId], t);
        void Hear(AnnualCouncil.Proposal p)
        {
            selected = p;
            int proposalId = (considering ?? p).OfficerId;
            foreach (var item in voices) item.Value.ButtonPressed = item.Key == p.OfficerId;
            var city = w.GetCity(p.CityId)!;
            portrait.Texture = BuildOfficerPortraitTexture(p.OfficerId);
            var officer = w.GetOfficer(p.OfficerId)!;
            var vote = votes.Single(v => v.OfficerId == p.OfficerId);
            string DraftHeading(int authorId, bool army, CouncilPosition position)
            {
                string author = authorId > 0 && w.GetOfficer(authorId) is { } writer
                    ? t.GetOfficerName(writer) : L("君主", "Ruler");
                string heading = zh ? author + "草案" : author + "'s draft";
                if (position == CouncilPosition.Proposer)
                    return heading + (army ? L(" · 軍略提案", " · Military proposal") : L(" · 施政提案", " · Policy proposal"));
                return heading + (army ? L("（軍略）", " (military)") : L("（施政）", " (policy)")) +
                    " · " + t.GetOfficerName(officer) + (zh ? " " : " · ") + CouncilPositionName(position, zh);
            }
            var suggestion = proposals.Single(x => x.AuthorId == p.OfficerId);
            militaryAdvice.Text = L("軍事建言　", "Military proposal · ") + MilitaryText(w, t, suggestion);
            militaryResponse.Text = vote.MilitaryPosition is { } stance
                ? DraftHeading(shownMilitary?.AuthorId ?? 0, true, stance) : "";
            militaryResponse.Visible = vote.MilitaryPosition.HasValue;
            if (militaryResponse.Visible)
            {
                if (coordination.Visible) militaryResponse.Text += "\n" + coordination.Text;
                else if (shownMilitary != null && CouncilMilitary.Attacking(suggestion.Posture) && shownMilitary.EnemyId == suggestion.EnemyId)
                {
                    var siege = CouncilSiege.Assess(w, id, shownMilitary, shownPolicy);
                    militaryResponse.Text += siege?.State switch
                    {
                        CouncilSiege.Readiness.Hold => L("　守城兵糧優先。", " · Preserve reserves."),
                        CouncilSiege.Readiness.Scout => L("　先探明敵情。", " · Scout first."),
                        CouncilSiege.Readiness.Prepare when siege.TroopGap > 0 => L("　先增兵再戰。", " · Reinforce first."),
                        CouncilSiege.Readiness.Prepare => L("　糧草尚未備足。", " · Gather grain."),
                        _ => ""
                    };
                }
            }
            useMilitary.Disabled = military == proposals.Single(x => x.AuthorId == proposalId);
            useMilitary.Text = useMilitary.Disabled ? L("軍略已採納", "Military selected") : L("採納軍略", "Use military");
            speaker.Text = Seat(p) + " · " + t.GetOfficerName(officer);
            var seat = attendance[p.OfficerId];
            bool written = seat.Attendance == CouncilAttendance.Memorial;
            origin.Text = t.GetCityName(w.GetCity(seat.OriginCityId)!) + "　·　" + AttendanceText(seat, zh) +
                (written ? "　·　" + AttendanceReason(seat, zh) : "");
            string support = "";
            if (p.Strategy is { } insight)
            {
                string view = CouncilView(insight.View, zh);
                proposalTitle.Text = L($"個人提案　·　{view}視野　{insight.Considered} 城",
                    $"Proposal · {view} · {insight.Considered} cities");
                string angle = p.Role switch
                {
                    OfficerAppointmentRules.Chancellor => L("比較各城金糧與商業潛力", "Treasury, provisions and trade"),
                    OfficerAppointmentRules.ChiefStrategist or OfficerAppointmentRules.Strategist =>
                        L("權衡防線、交通與補給", "Defensive lines, roads and supplies"),
                    OfficerAppointmentRules.Governor => L("本城民生與守備", "Local welfare and defense"),
                    _ => L("比較駐軍、城防與軍備", "Garrisons, defenses and arms")
                };
                strategy.Text = angle + "　·　" + t.GetCityName(city) + "\n" + CouncilEvidence(insight, zh);
                if (insight.Division is { } pair)
                {
                    var partner = w.GetCity(pair.PartnerId)!;
                    string purpose = pair.Support switch
                    {
                        CityDevelopmentDirection.Commerce => L("發展商貿，籌措經費", "raise funds through trade"),
                        CityDevelopmentDirection.Workshop => L("整備工坊，供應軍械", "prepare arms at the workshops"),
                        CityDevelopmentDirection.Resources => L("開採石材，支應築城", "quarry stone for defenses"),
                        CityDevelopmentDirection.Logistics => L("整備道路，維持補給", "improve supply routes"),
                        _ => L("勸農備糧，穩住後方", "farm and build up grain reserves")
                    };
                    support = L($"\n另請{t.GetCityName(partner)}{purpose}。", $"\nLet {t.GetCityName(partner)} {purpose}.");
                }
            }
            response.Text = DraftHeading(considering?.OfficerId ?? sponsor, false, vote.Position);
            response.AddThemeColorOverride("font_color", statements[p.OfficerId].Policy.GetThemeColor("font_color"));
            comment.Text = subject + "\n";
            if (forecast.Difficulty >= 3)
                comment.Text += L($"{constraint}，估計尚差 {forecast.Target - forecast.Reach}，請考慮調低目標或增援。\n",
                    $"{constraint}. Expect a gap of {forecast.Target - forecast.Reach}. Consider a lower target or additional support.\n");
            else if (forecast.Difficulty == 2)
                comment.Text += L("時間與資源餘裕有限，須緊盯進度。\n", "There is little margin for delays.\n");
            else if (forecast.Difficulty == 0)
                comment.Text += L("現已達標，今年只需守成。\n", "We already meet this goal. Maintain it.\n");
            else comment.Text += L("依現有資源，年內有望達標。\n", "This looks feasible with current resources.\n");
            string evidence = p.Domestic switch
            {
                DomesticPolicy.Recovery => L($"官糧 {city.Food}，農業 {city.Farm}", $"Grain {city.Food}, farming {city.Farm}"),
                DomesticPolicy.Prosperity => L($"庫金 {city.Gold}，商業 {city.Commercial}", $"Gold {city.Gold}, commerce {city.Commercial}"),
                DomesticPolicy.Balanced => L($"民忠 {city.Loyalty}", $"Loyalty {city.Loyalty}"),
                _ => L($"城防 {city.Defense}，駐軍 {city.Troops}", $"Defense {city.Defense}, troops {city.Troops}")
            };
            string ability = p.Domestic switch
            {
                DomesticPolicy.Expansion => L($"武力 {officer.Strength}、統率 {officer.Leadership}、野心 {officer.Ambition}",
                    $"Strength {officer.Strength}, leadership {officer.Leadership}, ambition {officer.Ambition}"),
                DomesticPolicy.Defense => L($"智力 {officer.Intelligence}、統率 {officer.Leadership}", $"Intelligence {officer.Intelligence}, leadership {officer.Leadership}"),
                DomesticPolicy.Recovery => L($"政治 {officer.Politics}、魅力 {officer.Charm}", $"Politics {officer.Politics}, charm {officer.Charm}"),
                DomesticPolicy.Prosperity => L($"政治 {officer.Politics}、智力 {officer.Intelligence}", $"Politics {officer.Politics}, intelligence {officer.Intelligence}"),
                _ => L($"魅力 {officer.Charm}", $"Charm {officer.Charm}")
            };
            string Points(int n) => n.ToString("+0;-0;0");
            var r = p.Reasons;
            bool national = p.Scope == AnnualCouncil.Nationwide;
            string area = national ? CouncilScope(zh) : t.GetCityName(city);
            string metric = CouncilMetric(p.Domestic, zh, national);
            int aim = AnnualCouncil.Goal(w, session, p.Scope, p.Domestic).Target;
            string appeal = p.Domestic switch
            {
                DomesticPolicy.Recovery => L("請先勸農，充實糧倉", "Invest in farming to replenish our stores"),
                DomesticPolicy.Prosperity => L("請扶持商旅，增裕府庫", "Encourage trade to strengthen our treasury"),
                DomesticPolicy.Defense => L("請加固城防，穩住防線", "Fortify our defenses to hold the line"),
                DomesticPolicy.Expansion => L("請備足軍糧，再招募新兵", "Secure provisions before recruiting troops"),
                _ => L("請安撫百姓，穩定民心", "Relieve hardship to restore public trust")
            };
            advice.Text = (written ? L("臣謹奏：", "Memorial · ") : "") +
                L($"主公，{t.GetCityName(city)}現有{evidence}。{appeal}，以{area}{metric} {aim} 為今年目標。",
                $"{t.GetCityName(city)} · {evidence}. {appeal}. I propose {area} · {metric} {aim} this year.") + support + "\n" +
                t.T("policy." + p.Domestic) + " · " + t.T("policy." + p.Foreign);
            breakdown.Text = OfficerDecisions.Label(officer.ActionPersonality, zh) + " · " +
                OfficerDecisions.Label(CouncilDeliberation.Temperament(officer), zh) + "\n" + ability + "\n" +
                L($"職責與局勢 {Points(r.Duty + r.Need)}　能力 {Points(r.Skill)}　性格 {Points(r.Action + r.Temperament)}",
                    $"Role and needs {Points(r.Duty + r.Need)}, skills {Points(r.Skill)}, personality {Points(r.Action + r.Temperament)}");
            if (r.Continuity != 0) breakdown.Text += L($"　沿用君主方針 {Points(r.Continuity)}", $"   Continuity {Points(r.Continuity)}");
            if (p.Strategy is { Affinity: not 0 } bias)
                breakdown.Text += L($"\n選城時太守交情 {Points(bias.Affinity)}", $"\nGovernor affinity in location choice {Points(bias.Affinity)}");
            if (vote.Position == CouncilPosition.Proposer)
                comment.Text += L("這是我的提案，不另計支持票。", "This is my proposal. I do not vote twice.");
            else
            {
                string reason = vote.Position switch
                {
                    CouncilPosition.Support when vote.SponsorTrust >= 6 => L("我信任提案人，願附議。", "I trust the author and second this plan."),
                    CouncilPosition.Support when vote.Feasibility < -5 => L("雖有風險，施政方向值得支持。", "Despite the risk, I support the policy."),
                    CouncilPosition.Support when vote.City == 3 => L($"此案照顧了{area}，臣願附議。", $"This addresses the needs of {area}. I support it."),
                    CouncilPosition.Support => L("此案與我的主張相合，願附議。", "This plan fits my priorities. I support it."),
                    CouncilPosition.Oppose when vote.Feasibility <= -7 && forecast.Reach < shownBaseline =>
                        L("臣請先補足缺口，穩住原有基礎。", "Address the shortfall and restore the starting level first."),
                    CouncilPosition.Oppose when vote.Feasibility <= -7 => L($"臣請先以 {forecast.Reach} 為目標，再看局勢加碼。", $"I suggest aiming for {forecast.Reach} first, then reassessing."),
                    CouncilPosition.Oppose when vote.SponsorTrust <= -6 => L("我對提案人有所疑慮，請另議。", "I distrust the author and ask for a different plan."),
                    CouncilPosition.Oppose when vote.Policy < 0 => L($"臣以為應優先改善{area}{metric}。", $"I would prioritize {area} · {metric}."),
                    CouncilPosition.Oppose when vote.Diplomacy < 0 => L($"臣建議外交改採「{t.T("policy." + p.Foreign)}」。", $"I recommend {t.T("policy." + p.Foreign)} diplomacy."),
                    CouncilPosition.Oppose when vote.City < 0 => L($"臣請先顧及{area}。", $"I would give priority to {area}."),
                    CouncilPosition.Oppose => L("我不贊成此案，請另議。", "I oppose this draft. Please reconsider."),
                    _ => L("此案尚有取捨，容我保留意見。", "I see trade-offs and reserve judgment.")
                };
                comment.Text += reason;
            }
            comment.TooltipText = L($"評價 {Points(vote.Total)}　施政 {Points(vote.Policy)}　範圍 {Points(vote.City)}　外交 {Points(vote.Diplomacy)}\n可行性 {Points(vote.Feasibility)}　君主 {Points(vote.RulerTrust)}　提案人 {Points(vote.SponsorTrust)}",
                $"Score {Points(vote.Total)} · Policy {Points(vote.Policy)}, scope {Points(vote.City)}, diplomacy {Points(vote.Diplomacy)}\nFeasibility {Points(vote.Feasibility)}, ruler {Points(vote.RulerTrust)}, author {Points(vote.SponsorTrust)}");
            comment.MouseFilter = Control.MouseFilterEnum.Pass;
            breakdown.Text += "\n" + comment.TooltipText;
            notes.ScrollVertical = 0;
            use.Disabled = sponsor == proposalId;
            useAll.Disabled = use.Disabled && useMilitary.Disabled;
            useAll.Visible = considering != null;
            use.Text = use.Disabled ? L("施政已採納", "Policy selected") : L("採納施政", "Use policy");

        }
        void Discuss(AnnualCouncil.Proposal p)
        {
            Hear(p);
            notes.EnsureControlVisible(response);
            if (considering == null) scroll.EnsureControlVisible(buttons[p.OfficerId]);
        }
        void Compare(AnnualCouncil.Proposal p)
        {
            if (considering == null) stagedSource = map.PendingSource;
            map.Stage(0);
            considering = selected = p;
            legend.TooltipText = legend.Text = L("預覽中，可點城查閱軍情。", "Preview · Click to inspect.");
            Preview();
            draftScroll.ScrollVertical = 0;
        }
        void BuildRoster(int preferred)
        {
            int written = session.Seats.Count(s => s.Attendance == CouncilAttendance.Memorial);
            int present = session.Seats.Length - written;
            title.Text = t.FormatYearMonth(w.Year, w.Month) + (session.Extraordinary ?
                L("　臨時會議　·　", "   Special council   ·   ") : L("　年度君主會議　·　", "   Annual council   ·   ")) +
                t.GetOfficerName(ruler) + L($" 主持　出席 {present} 人　奏議 {written} 份", $"   ·   {present} present   ·   {written} memorials");
            foreach (var child in roster.GetChildren()) { roster.RemoveChild(child); child.QueueFree(); }
            buttons.Clear();
            foreach (var child in gallery.GetChildren()) { gallery.RemoveChild(child); child.QueueFree(); }
            voices.Clear();
            statements.Clear();
            dais.Seat(w, session, t, BuildOfficerPortraitTexture);
            proposals = session.Proposals.Select(p => CouncilMilitary.Suggest(w, p, routes)).ToArray();
            selected = session.Proposals.FirstOrDefault(p => p.OfficerId == preferred) ?? session.Proposals.FirstOrDefault();
            foreach (var p in session.Proposals)
            {
                var seat = attendance[p.OfficerId];
                bool national = p.Scope == AnnualCouncil.Nationwide;
                string area = national ? CouncilScope(zh) : t.GetCityName(w.GetCity(p.CityId)!);
                int aim = AnnualCouncil.Goal(w, session, p.Scope, p.Domestic).Target;
                string officerName = t.GetOfficerName(w.GetOfficer(p.OfficerId)!);
                var plan = proposals.Single(x => x.AuthorId == p.OfficerId);
                string militaryLine = MilitaryTitle(plan.Posture, zh);
                if (CouncilMilitary.Attacking(plan.Posture))
                    militaryLine += $" {t.GetCityName(w.GetCity(plan.SourceId)!)} → {t.GetCityName(w.GetCity(plan.TargetId)!)}";
                string originName = t.GetCityName(w.GetCity(seat.OriginCityId)!);
                string policyLine = officerName + " · " + SeatTitle(seat, t, compact: true) +
                    (zh && panel.Size.X >= 1350 ? "　" + originName : "") + " │ " +
                    area + " · " + CouncilMetric(p.Domestic, zh, national) + " " + aim;
                string summary = policyLine + " │ " + militaryLine;
                var voice = QuestButton(gallery, "CouncilVoice_" + p.OfficerId, "", () => Discuss(p));
                var line = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
                voice.AddChild(line);
                line.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                line.OffsetLeft = 54;
                line.OffsetRight = -8;
                line.AddThemeConstantOverride("separation", 8);
                Label Part(string caption, int width)
                {
                    var part = QuestLabel(line, caption, 15);
                    part.MouseFilter = Control.MouseFilterEnum.Ignore;
                    part.AutowrapMode = TextServer.AutowrapMode.Off;
                    part.ClipText = true;
                    part.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
                    if (width > 0)
                    {
                        part.CustomMinimumSize = new(width, 0);
                        part.SizeFlagsHorizontal = Control.SizeFlags.Fill;
                        part.HorizontalAlignment = HorizontalAlignment.Center;
                    }
                    return part;
                }
                Part(officerName, zh ? 68 : 90);
                var policyBadge = Part("", zh ? 80 : 130);
                var militaryBadge = Part("", zh ? 80 : 130);
                militaryBadge.Name = "MilitaryBadge_" + p.OfficerId;
                statements.Add(p.OfficerId, (policyBadge, militaryBadge, Part("", 0)));
                voice.ToggleMode = true;
                voice.ExpandIcon = true;
                voice.AddThemeConstantOverride("icon_max_width", 38);
                voice.ClipText = true;
                voice.Alignment = HorizontalAlignment.Left;
                voice.CustomMinimumSize = new(0, 46);
                voices.Add(p.OfficerId, voice);
                var button = QuestButton(roster, "CouncilOfficer_" + p.OfficerId, summary, () => Compare(p));
                if (!zh || panel.Size.X < 1350) button.AddThemeFontSizeOverride("font_size", 15);
                button.CustomMinimumSize = new(0, 46);
                button.Icon = BuildOfficerPortraitTexture(p.OfficerId);
                voice.Icon = button.Icon;
                button.ExpandIcon = true;
                button.AddThemeConstantOverride("icon_max_width", panel.Size.X >= 1250 ? 52 : 34);
                button.AddThemeConstantOverride("h_separation", 8);
                button.Alignment = HorizontalAlignment.Left;
                button.ToggleMode = true;
                button.ButtonGroup = group;
                button.ClipText = true;
                button.TooltipText = policyLine + (zh && panel.Size.X >= 1350 ? "" : " · " + originName) +
                    "\n" + MilitaryText(w, t, plan);
                buttons.Add(p.OfficerId, button);
            }
        }
        BuildRoster(0);
        QuestButton(header, "CouncilInviteButton", L("君主指定邀請", "Invite officers"), () =>
            ShowCouncilInvites(panel, layout, w, f, session, t, next =>
            {
                int preferred = next.Summoned.Except(session.Summoned).FirstOrDefault();
                if (preferred == 0) preferred = selected?.OfficerId ?? 0;
                EndPreview(false);
                session = next;
                attendance = session.Seats.ToDictionary(s => s.OfficerId);
                if (military is { AuthorId: > 0 } authored && !attendance.ContainsKey(authored.AuthorId) &&
                    authored != session.Prior?.Military) military = authored with { AuthorId = 0 };
                if (!attendance.ContainsKey(sponsor)) sponsor = 0;
                BuildRoster(preferred);
                Preview();
                if (selected is { } p) Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(scroll) && scroll.IsInsideTree() && buttons.TryGetValue(p.OfficerId, out var b))
                        scroll.EnsureControlVisible(b);
                }).CallDeferred();
            }));
        void ResetDraft()
        {
            EndPreview(true);
            map.Stage(0);
            mode.Select(0);
            AtlasHint();
            var prior = session.Prior;
            military = prior?.Military;
            loadMilitary(military);
            Draft(prior != null && prior.CityId != AnnualCouncil.Nationwide && w.GetCity(prior.CityId)?.OwnerFactionId == id ? prior.CityId : AnnualCouncil.Nationwide,
                prior?.Domestic ?? FactionPolicyRules.Resolve(w, id).Domestic, prior?.Foreign ?? f.ForeignPolicy, 0);
        }
        ResetDraft();
        if (selected == null)
        {
            origin.Hide();
            proposalTitle.Hide();
            response.Hide();
            comment.Hide();
            scores.Hide();
            strategy.Hide();
            portrait.Texture = BuildOfficerPortraitTexture(ruler.Id);
            speaker.Text = t.GetOfficerName(ruler);
            advice.Text = L("本次無重臣可列席，請主公親定方針。", "No advisers are available. Set the policies directly.");
            actions.Hide();
            militaryAdvice.Hide();
        }
        QuestLabel(layout, session.Extraordinary ? (session.Prior is { } old ?
            L($"本年度第 {old.Version} 版　修改後請檢視差異。取消不會變更現行方針。", $"Version {old.Version}   Review changes before ratifying. Cancel keeps your policies.") :
            L("今年尚未定案，可在本次會議補訂方針。", "No plan yet this year. You can set one now.")) :
            L("年度目標供施政參考，沒有任務獎懲。稍後可從主地圖召開，略過本年會保留現行政策。",
            "Goals carry no rewards or penalties. Later keeps the invitation. Skip retains current policies."), 16, "c2bdb4");
        var footer = new HBoxContainer();
        layout.AddChild(footer);
        void Close()
        {
            if (_storyDialog != root) return;
            _storyDialog = null;
            root.QueueFree();
            RefreshQuestHud();
        }
        void Leave(bool skip)
        {
            if (_storyDialog != root || _turnManager.World != w) return;
            if (!session.Extraordinary) AnnualCouncil.Postpone(w, session, skip);
            Close();
        }
        if (session.Extraordinary) QuestButton(footer, "CouncilReset", L("還原草案", "Reset draft"), ResetDraft);
        else QuestButton(footer, "CouncilSkip", L("略過本年", "Skip this year"), () => Leave(true));
        void Report(bool previous)
        {
            layout.Hide();
            ShowGovernance(panel, w, f, t, previous, layout.Show);
        }
        QuestButton(footer, "CouncilProgress", L("施政報告", "Progress"), () => Report(false));
        if (f.LastYearReview is { } review)
        {
            string outcome = review.ClosingGoal is { } closed ? closed.Lost ? L("失守", "Lost") :
                $"{Governance.Percent(closed)}%" : L("未定案", "No plan");
            QuestButton(footer, "CouncilYearEnd", L($"{review.Year} 年考核 · {outcome}", $"{review.Year} review · {outcome}"),
                () => Report(true), !session.Extraordinary);
        }
        footer.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        QuestButton(footer, "CouncilLater", session.Extraordinary ? L("取消會議", "Cancel") : L("稍後再議", "Later"), () => Leave(false));
        int ReadTarget()
        {
            if (target.GetLineEdit().HasFocus()) target.Apply();
            return (int)target.Value;
        }
        void Ratify(int approvedTarget)
        {
            if (_storyDialog != root || _turnManager.World != w) return;
            if (AnnualCouncil.Adopt(w, session, place.GetSelectedId(), (DomesticPolicy)domestic.GetSelectedId(),
                (ForeignPolicy)foreign.GetSelectedId(), sponsor, _commandResolver, approvedTarget, military))
            {
                PlayerChoices.Record(w, id, PlayerChoices.Policy(f.DomesticPolicy, f.ForeignPolicy));
                AddLog(goal.Text + " · " + t.T("policy." + f.DomesticPolicy) + " · " + t.T("policy." + f.ForeignPolicy) +
                    (military == null ? "" : " · " + MilitaryText(w, t, military)), isPlayerRelated: true);
            }
            else AddLog(L("局勢有變，請重新召開會議。", "Conditions changed. Convene again."), isPlayerRelated: true);
            Close();
        }
        if (!session.Extraordinary) publish = QuestButton(footer, "CouncilConfirm", L("頒布年度方針", "Ratify plan"), () => Ratify(ReadTarget()), true);
        else publish = QuestButton(footer, "CouncilReview", L("檢視改案", "Review plan"), () =>
        {
            int reviewedTarget = ReadTarget();
            layout.Hide();
            ReviewCouncilPlan(panel, w, f, session, t, place.GetSelectedId(),
                (DomesticPolicy)domestic.GetSelectedId(), (ForeignPolicy)foreign.GetSelectedId(),
                reviewedTarget, votes, sponsor, military, () => Ratify(reviewedTarget), layout.Show);
        }, true);
        return true;
    }
}
