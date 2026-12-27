using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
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

    private static string CouncilMetric(DomesticPolicy focus, bool zh) => focus switch
    {
        DomesticPolicy.Recovery => zh ? "農業" : "Farming",
        DomesticPolicy.Prosperity => zh ? "商業" : "Commerce",
        DomesticPolicy.Defense => zh ? "城防" : "Defense",
        DomesticPolicy.Expansion => zh ? "兵力" : "Troops",
        _ => zh ? "民忠" : "Loyalty"
    };

    private void AddCouncilHud(Control parent, WorldState w, int id, LocalizationService t)
    {
        if (w.GetFaction(id) is not { IsPlayer: true } f) return;
        bool zh = t.IsTraditionalChinese;
        bool annual = AnnualCouncil.Due(w, f);
        var invite = QuestButton(parent, "CouncilButton", annual ? (zh ? "召開年度會議" : "Annual council") :
            (zh ? "會議" : "Council"), () => TryOpenCouncil(manual: true), annual);
        invite.CustomMinimumSize = new(130, 40);
        invite.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        invite.Disabled = !AnnualCouncil.CanConvene(w, f);
        invite.TooltipText = invite.Disabled ? (zh ? "待君主返回或繼位完成後再議。" : "Await the ruler's return or succession.") :
            (zh ? "聽取重臣建議，制定或修改年度方針。" : "Hear proposals and set or revise this year's plan.");
        if (!annual && f.LastAnnualPlan is { } plan && plan.Year == w.Year && w.GetCity(plan.CityId) is { } city)
        {
            string status = city.OwnerFactionId == id ? $"{CouncilMetric(plan.Domestic, zh)} {AnnualCouncil.Value(city, plan.Domestic)}/{plan.Target}" :
                (zh ? "已失守" : "Lost");
            if (Governance.Goal(w, f) is { Lost: false } goal) status += $" · {Governance.Percent(goal)}%";
            var label = QuestLabel(parent, (zh ? "年度方針　" : "Plan · ") + t.GetCityName(city) + " · " + status, 16, "ffda86");
            label.HorizontalAlignment = HorizontalAlignment.Right;
            label.MouseFilter = Control.MouseFilterEnum.Pass;
            label.TooltipText = t.T("policy." + plan.Domestic) + " · " + t.T("policy." + plan.Foreign) +
                (zh ? "\n會議定案時的方針。現行政策可在人事中查看。" : "\nAs ratified. Check Personnel for current policies.");
            if (plan.Opinions.Length > 0) label.TooltipText += "\n" + CouncilTally(plan.Opinions, zh);
        }
    }

    private static void ReviewCouncilPlan(PanelContainer panel, WorldState w, FactionData f, AnnualCouncil.Session session,
        LocalizationService t, CityData city, DomesticPolicy domestic, ForeignPolicy foreign, int target,
        CouncilOpinion[] opinions, Action confirm, Action back)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string chinese, string english) => zh ? chinese : english;
        string Policies(DomesticPolicy d, ForeignPolicy p) => t.T("policy." + d) + " · " + t.T("policy." + p);
        string Plan(int id, DomesticPolicy d, ForeignPolicy p, int value) =>
            (w.GetCity(id) is { } c ? t.GetCityName(c) + (c.OwnerFactionId != f.Id ? L("（失守）", " (lost)") : "") : "—") +
            " · " + Policies(d, p) + " · " + CouncilMetric(d, zh) + " " + value;
        var page = new VBoxContainer { Name = "CouncilComparison" };
        panel.AddChild(page);
        page.AddThemeConstantOverride("separation", 12);
        QuestLabel(page, t.FormatYearMonth(w.Year, w.Month) + L("　年度方針覆核", "   Review annual plan"), 25, "ffda86");
        if (session.Prior is { } old)
            QuestLabel(page, L($"第 {old.Version} 版　", $"Version {old.Version}   ") +
                Plan(old.CityId, old.Domestic, old.Foreign, old.Target), 18, "c5c5d5").Name = "CouncilOldPlan";
        if (session.Prior == null || session.Prior.Domestic != f.DomesticPolicy || session.Prior.Foreign != f.ForeignPolicy)
            QuestLabel(page, L("現行政策　", "Current policies   ") + Policies(f.DomesticPolicy, f.ForeignPolicy), 17, "ffb18a");
        QuestLabel(page, L("新草案　", "Draft   ") + Plan(city.Id, domestic, foreign, target), 20, "abdac4").Name = "CouncilNewPlan";
        var before = FactionPolicyRules.Resolve(w, f.Id);
        var after = FactionPolicyRules.Resolve(w, f.Id, domestic, foreign);
        QuestLabel(page, L("每城建議留備　金 ", "Reserves per city   Gold ") + $"{before.GoldReserve} → {after.GoldReserve}" +
            L("　糧 ", "   Grain ") + $"{before.FoodReserve} → {after.FoodReserve}" +
            L("　駐軍 ", "   Garrison ") + $"{before.Garrison} → {after.Garrison}", 17);
        if (opinions.Length > 0) QuestLabel(page, CouncilTally(opinions, zh), 17, "ffda86");
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        page.AddChild(scroll);
        var details = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(details);
        QuestLabel(details, L("各城下次規劃預估　·　已下達的命令和太守工作不變",
            "Next planning cycle · Existing orders and prefect assignments stay in place"), 18, "ffda86");
        var draft = new AnnualPlan(w.Year, w.Month, f.RulerOfficerId, city.Id, domestic, foreign,
            AnnualCouncil.Goal(session, city, domestic).Baseline, target, [], 0);
        foreach (var c in w.Cities.Where(c => c.OwnerFactionId == f.Id).OrderByDescending(c => c.Id == city.Id).ThenBy(c => c.Id))
        {
            string impact = c.PrefectAuthorizationType switch
            {
                PrefectAuthorizationType.Full => AnnualPrefectRules.Preview(w, c, AnnualPrefectRules.Current(w, c), t) +
                    " → " + AnnualPrefectRules.Preview(w, c, draft, t),
                PrefectAuthorizationType.Half => L("半權委任　維持指定方向", "Partial delegation · Retain direction"),
                _ => L("君主直轄", "Direct control")
            };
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
        bool changed = AnnualCouncil.Changed(session, city.Id, domestic, foreign, target);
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
        QuestButton(footer, "CouncilConfirm", L("確認頒布", "Confirm plan"), confirm, true).Disabled = !changed;
    }

    private bool TryOpenCouncil(bool manual = false, bool beforeEndTurn = false)
    {
        if (_turnManager?.World is not { } w || _localization is not { } t || _commandResolver == null ||
            _storyDialog != null || w.IsBattleResolutionPhase) return false;
        int id = _turnManager.GetPlayerFactionId();
        if (w.GetFaction(id) is not { } f ||
            (!manual && (!AnnualCouncil.Due(w, f) || f.CouncilDeferredYear == w.Year || !beforeEndTurn && f.CouncilDueYear != w.Year)) ||
            MainHudEndTurnButton?.Disabled == true || _monthlyEconomyReportDialog != null ||
            _pendingMonthlyEconomyReport != null || _activeEventPresentation != null || _pendingEventPresentations.Count > 0 ||
            _mapMenu?.Visible == true || !MapReady() || _deferredStory?.Status == StoryEventStatus.Pending ||
            AnnualCouncil.Prepare(w, id, extraordinary: !AnnualCouncil.Due(w, f)) is not { } session) return false;

        bool zh = t.IsTraditionalChinese;
        string L(string chinese, string english) => zh ? chinese : english;
        var ruler = w.GetOfficer(session.RulerId)!;
        var cities = w.Cities.Where(c => c.OwnerFactionId == id).OrderBy(c => c.Id).ToArray();
        var root = _storyDialog = new ColorRect { Name = "AnnualCouncil", Color = new Color("09090edb"),
            MouseFilter = Control.MouseFilterEnum.Stop, MouseForcePassScrollEvents = false };
        GetNode<Control>("Root").AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer { Size = new(1100, 650) };
        root.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);
        panel.AddThemeStyleboxOverride("panel", CreateMonthlyReportPanelStyle());
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 12);
        panel.AddChild(layout);
        QuestLabel(layout, t.FormatYearMonth(w.Year, w.Month) + (session.Extraordinary ?
            L("　臨時會議　·　", "   Special council   ·   ") : L("　年度君主會議　·　", "   Annual council   ·   ")) +
            t.GetOfficerName(ruler) + L($" 主持　重臣 {session.Proposals.Length} 人", $" presiding   ·   {session.Proposals.Length} advisers"), 25, "ffda86");
        QuestLabel(layout, L($"治下 {cities.Length} 城　金 {cities.Sum(c => (long)c.Gold):N0}　糧 {cities.Sum(c => (long)c.Food):N0}　兵 {cities.Sum(c => (long)c.Troops):N0}",
            $"{cities.Length} cities   ·   Gold {cities.Sum(c => (long)c.Gold):N0}   ·   Grain {cities.Sum(c => (long)c.Food):N0}   ·   Troops {cities.Sum(c => (long)c.Troops):N0}"), 18, "abdac4");
        var row = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 16);
        layout.AddChild(row);
        var scroll = new ScrollContainer { CustomMinimumSize = new(255, 0), FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        row.AddChild(scroll);
        var roster = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(roster);
        var floor = new VBoxContainer { CustomMinimumSize = new(330, 0) };
        row.AddChild(floor);
        var portrait = new TextureRect { CustomMinimumSize = new(0, 112), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        floor.AddChild(portrait);
        var speaker = QuestLabel(floor, "", 20, "ffda86");
        var notes = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        floor.AddChild(notes);
        var advice = QuestLabel(notes, "", 16);
        advice.Name = "CouncilReason";
        var draftScroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        row.AddChild(draftScroll);
        var draft = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        draft.AddThemeConstantOverride("separation", 8);
        draftScroll.AddChild(draft);
        var attribution = QuestLabel(draft, "", 20, "ffda86");
        OptionButton Select(string name, string caption)
        {
            var line = new HBoxContainer();
            draft.AddChild(line);
            var heading = QuestLabel(line, caption, 16);
            heading.CustomMinimumSize = new(116, 0);
            heading.SizeFlagsHorizontal = Control.SizeFlags.Fill;
            heading.VerticalAlignment = VerticalAlignment.Center;
            var select = new OptionButton { Name = name, CustomMinimumSize = new(0, 36),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FitToLongestItem = false };
            line.AddChild(select);
            return select;
        }
        var place = Select("CouncilCity", L("重點城市", "Focus city"));
        var domestic = Select("CouncilDomestic", t.T("policy.domestic"));
        var foreign = Select("CouncilForeign", t.T("policy.foreign"));
        foreach (var city in cities) place.AddItem(t.GetCityName(city), city.Id);
        foreach (var p in Enum.GetValues<DomesticPolicy>().Where(p => p != DomesticPolicy.Auto))
            domestic.AddItem(t.T("policy." + p), (int)p);
        foreach (var p in Enum.GetValues<ForeignPolicy>()) foreign.AddItem(t.T("policy." + p), (int)p);
        var targetRow = new HBoxContainer();
        draft.AddChild(targetRow);
        QuestLabel(targetRow, L("年度目標值", "Annual target"), 17);
        var target = new SpinBox { Name = "CouncilTarget", Step = 1, Rounded = true, CustomMinimumSize = new(155, 36) };
        targetRow.AddChild(target);
        var goal = QuestLabel(draft, "", 18, "abdac4");
        goal.Name = "CouncilGoal";
        var preview = QuestLabel(draft, "", 16);
        preview.TooltipText = L("全權委任城市可互調金糧、原料、馬匹和衝車。商隊只走安全或低風險路段，途中仍可能遇襲。",
            "Fully delegated cities can exchange gold, grain, materials, horses and rams. Safe or low-risk roads only. Ambushes remain possible.");
        var tally = QuestLabel(layout, "", 18, "ffda86");
        tally.Name = "CouncilTally";
        var buttons = new System.Collections.Generic.Dictionary<int, Button>();
        CouncilOpinion[] votes = [];
        Button use = null!;
        int sponsor = 0;
        AnnualCouncil.Proposal? selected = null;
        bool updating = false;
        void Preview(bool resetGoal = false)
        {
            var city = w.GetCity(place.GetSelectedId())!;
            var d = (DomesticPolicy)domestic.GetSelectedId();
            if (resetGoal)
            {
                updating = true;
                var suggested = AnnualCouncil.Goal(session, city, d);
                target.MinValue = 0;
                target.MaxValue = d == DomesticPolicy.Expansion ? int.MaxValue : 100;
                target.MinValue = suggested.Baseline;
                target.Value = suggested.Target;
                updating = false;
            }
            var p = FactionPolicyRules.Resolve(w, id, d, (ForeignPolicy)foreign.GetSelectedId());
            attribution.Text = sponsor == 0 ? L("君主草案", "Ruler's draft") :
                t.GetOfficerName(w.GetOfficer(sponsor)!) + L(" 的提案", " · proposal");
            goal.Text = L("年度目標　", "Annual goal   ") + t.GetCityName(city) + " · " + CouncilMetric(d, zh) +
                $" {AnnualCouncil.Value(city, d)} → {(int)target.Value}";
            preview.Text = t.Format("policy.preview", t.T("policy." + p.Domestic), t.T("policy." + p.Foreign),
                t.T("policy.focus." + p.Domestic), p.GoldReserve, p.FoodReserve, p.Garrison, p.AllianceRelation, p.TruceGap, p.DemandAdvantage);
            if (city.PrefectAuthorizationType == PrefectAuthorizationType.Full)
                preview.Text += d switch
                {
                    DomesticPolicy.Expansion => L("\n全權太守可動用金糧徵步兵。", "\nFull delegation allows spending gold and grain on infantry."),
                    DomesticPolicy.Balanced => L("\n全權太守可動用金或糧賑濟。", "\nFull delegation allows spending gold or grain on relief."),
                    _ => ""
                };
            votes = CouncilDeliberation.Poll(w, session, city, d, (ForeignPolicy)foreign.GetSelectedId(), sponsor);
            tally.Text = L("草案表態　", "Advisers   ") + CouncilTally(votes, zh) +
                L("　·　最終由君主裁決", "   ·   The ruler has the final say");
            tally.Visible = votes.Length > 0;
            foreach (var vote in votes)
            {
                var button = buttons[vote.OfficerId];
                button.Text = CouncilPositionName(vote.Position, zh) + "  ·  " + button.TooltipText;
                var color = new Color(vote.Position switch
                {
                    CouncilPosition.Support => "9bd39d", CouncilPosition.Oppose => "ff967b",
                    CouncilPosition.Proposer => "ffda86", _ => "c5c5d5"
                });
                foreach (var state in new[] { "font_color", "font_pressed_color", "font_focus_color", "font_hover_color" })
                    button.AddThemeColorOverride(state, color);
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
        foreach (var control in new[] { place, domestic, foreign })
            control.ItemSelected += _ => { sponsor = 0; Preview(control != foreign); };
        target.ValueChanged += _ => { if (!updating) { sponsor = 0; Preview(); } };
        use = QuestButton(floor, "CouncilUse", L("採納至草案", "Use proposal"), () =>
        {
            if (selected is { } p) Draft(p.CityId, p.Domestic, p.Foreign, p.OfficerId);
        });
        void Hear(AnnualCouncil.Proposal p)
        {
            selected = p;
            var city = w.GetCity(p.CityId)!;
            portrait.Texture = BuildOfficerPortraitTexture(p.OfficerId);
            var officer = w.GetOfficer(p.OfficerId)!;
            var vote = votes.Single(v => v.OfficerId == p.OfficerId);
            speaker.Text = t.GetAppointmentName(p.Role) + " · " + t.GetOfficerName(officer) + " · " + CouncilPositionName(vote.Position, zh);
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
            advice.Text = OfficerDecisions.Label(officer.ActionPersonality, zh) + " · " +
                OfficerDecisions.Label(CouncilDeliberation.Temperament(officer), zh) + "\n" + ability + "\n" +
                t.GetCityName(city) + " · " + evidence + "\n" + t.T("policy." + p.Domestic) + " · " + t.T("policy." + p.Foreign) +
                "\n" + L($"職責與局勢 {Points(r.Duty + r.Need)}　能力 {Points(r.Skill)}　性格 {Points(r.Action + r.Temperament)}",
                    $"Role and needs {Points(r.Duty + r.Need)}, skills {Points(r.Skill)}, personality {Points(r.Action + r.Temperament)}");
            if (r.Continuity != 0) advice.Text += L($"　沿用君主方針 {Points(r.Continuity)}", $"   Continuity {Points(r.Continuity)}");
            if (vote.Position == CouncilPosition.Proposer)
                advice.Text += L("\n\n本人提案，不另計支持票。", "\n\nThe author does not cast a separate vote.");
            else
            {
                string reason = vote.Position switch
                {
                    CouncilPosition.Support when vote.SponsorTrust >= 6 => L("我信任提案人，願附議。", "I trust the author and second this plan."),
                    CouncilPosition.Support => L("此案與我的主張相合，願附議。", "This plan fits my priorities. I support it."),
                    CouncilPosition.Oppose when vote.SponsorTrust <= -6 => L("我對提案人有所疑慮，請另議。", "I distrust the author and ask for a different plan."),
                    CouncilPosition.Oppose when vote.Policy < 0 => L("施政輕重有別，請考慮我的方案。", "Our priorities differ. Please consider my alternative."),
                    CouncilPosition.Oppose when vote.Diplomacy < 0 => L("外交取向不妥，請再斟酌。", "I object to this diplomatic stance."),
                    CouncilPosition.Oppose => L("我不贊成此案，請另議。", "I oppose this draft. Please reconsider."),
                    _ => L("此案尚有取捨，容我保留意見。", "I see trade-offs and reserve judgment.")
                };
                advice.Text += "\n\n" + reason + "\n" + L($"草案評價 {Points(vote.Total)}　施政 {Points(vote.Policy)}　城市 {Points(vote.City)}　外交 {Points(vote.Diplomacy)}",
                    $"Draft {Points(vote.Total)} · Policy {Points(vote.Policy)}, city {Points(vote.City)}, diplomacy {Points(vote.Diplomacy)}");
                advice.Text += "\n" + t.GetOfficerName(ruler) + L("（君主）", " (ruler) ") + Points(vote.RulerTrust);
                if (sponsor != 0) advice.Text += "   " + t.GetOfficerName(w.GetOfficer(sponsor)!) + L("（提案人）", " (author) ") + Points(vote.SponsorTrust);
            }
            notes.ScrollVertical = 0;
            use.Text = vote.Position == CouncilPosition.Oppose ? L("改採此人替代方案", "Use counterproposal") : L("採納至草案", "Use proposal");
            use.Disabled = vote.Position == CouncilPosition.Proposer;
        }
        var group = new ButtonGroup();
        foreach (var p in session.Proposals)
        {
            var button = QuestButton(roster, "CouncilOfficer_" + p.OfficerId, t.GetAppointmentName(p.Role) +
                " · " + t.GetOfficerName(w.GetOfficer(p.OfficerId)!), () => Hear(p));
            button.ToggleMode = true;
            button.ButtonGroup = group;
            button.ClipText = true;
            button.TooltipText = button.Text;
            buttons.Add(p.OfficerId, button);
            if (selected == null) { button.ButtonPressed = true; selected = p; }
        }
        void ResetDraft()
        {
            int home = MainCityRules.FindMainCity(w, id)!.Id;
            var prior = session.Prior;
            Draft(prior != null && w.GetCity(prior.CityId)?.OwnerFactionId == id ? prior.CityId : home,
                prior?.Domestic ?? FactionPolicyRules.Resolve(w, id).Domestic, prior?.Foreign ?? f.ForeignPolicy, 0);
        }
        ResetDraft();
        if (selected == null)
        {
            portrait.Texture = BuildOfficerPortraitTexture(ruler.Id);
            speaker.Text = t.GetOfficerName(ruler);
            advice.Text = L("本次無重臣可列席，請主公親定方針。", "No advisers are available. Set the policies directly.");
            use.Hide();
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
                (ForeignPolicy)foreign.GetSelectedId(), sponsor, _commandResolver, approvedTarget))
                AddLog(goal.Text + " · " + t.T("policy." + f.DomesticPolicy) + " · " + t.T("policy." + f.ForeignPolicy), isPlayerRelated: true);
            else AddLog(L("局勢有變，請重新召開會議。", "Conditions changed. Convene again."), isPlayerRelated: true);
            Close();
        }
        if (!session.Extraordinary) QuestButton(footer, "CouncilConfirm", L("頒布年度方針", "Ratify plan"), () => Ratify(ReadTarget()), true);
        else QuestButton(footer, "CouncilReview", L("檢視改案", "Review plan"), () =>
        {
            int reviewedTarget = ReadTarget();
            layout.Hide();
            ReviewCouncilPlan(panel, w, f, session, t, w.GetCity(place.GetSelectedId())!,
                (DomesticPolicy)domestic.GetSelectedId(), (ForeignPolicy)foreign.GetSelectedId(),
                reviewedTarget, votes, () => Ratify(reviewedTarget), layout.Show);
        }, true);
        return true;
    }
}
