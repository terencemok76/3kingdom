using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal static class FactionStrategyPanel
{
    internal static void Show(Button anchor, WorldState w, FactionData f, int viewer, LocalizationService t, CityData? selected = null)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string cn, string en) => zh ? cn : en;
        var s = RulerStrategy.Assess(w, f, viewer, w.ViewAllInformationEnabled);
        bool estimate = f.Id != viewer && !w.ViewAllInformationEnabled;
        var unknown = L("未知", "Unknown");
        var popup = new PopupPanel { Name = "FactionStrategy" };
        anchor.AddChild(popup);
        popup.PopupHide += popup.QueueFree;
        var frame = new StyleBoxFlat { BgColor = new("201c19"), BorderColor = new("bd9252") };
        frame.SetBorderWidthAll(2);
        frame.SetCornerRadiusAll(7);
        frame.SetContentMarginAll(20);
        popup.AddThemeStyleboxOverride("panel", frame);
        var body = new VBoxContainer { CustomMinimumSize = new(530, 0) };
        body.AddThemeConstantOverride("separation", 8);
        popup.AddChild(body);
        Label Text(Control parent, string value, string color = "f1e5ce", int size = 17)
        {
            var label = new Label { Text = value };
            label.AddThemeColorOverride("font_color", new Color(color));
            label.AddThemeFontSizeOverride("font_size", size);
            parent.AddChild(label);
            return label;
        }
        string Grade(int? score) => score switch
        {
            >= 85 => "S", >= 70 => "A", >= 55 => "B", >= 40 => "C", null => unknown, _ => "D"
        };
        var (stance, advice) = s.Stance switch
        {
            StrategicStance.Expand => (L("積極擴張", "Expansion"), L("兵力足以擴張，宜留意前線集結。", "Forces can sustain expansion. Watch the frontier.")),
            StrategicStance.Recover => (L("休養生息", "Recovery"), L("糧秣或民心不穩，補給將牽制行軍。", "Supply or unrest may hinder a campaign.")),
            StrategicStance.Hold => (L("固守防線", "Defense"), L("傾向守勢，宜先查明守軍與援路。", "Expect a defensive stance. Scout relief routes.")),
            StrategicStance.Build => (L("經營內政", "Development"), L("傾向蓄積財糧，宜觀察城池發展。", "Likely to build reserves. Monitor city growth.")),
            StrategicStance.Watch => (L("伺機而動", "Watchful"), L("攻守未定，宜追蹤邊境兵力變化。", "Watch for changes in border forces.")),
            _ => (unknown, L("尚無有效城情，請先派遣間諜偵察。", "Scout a city before drawing conclusions."))
        };
        string profile = s.Personality is { } p ? OfficerDecisions.Label(p, zh) : unknown;
        string title = estimate ? L("可見城池估算", "Visible cities only") : L("本勢力評估", "Full assessment");
        Text(body, t.GetFactionName(w, f.Id) + "   ·   " + title, "ffda8a", 22).ClipText = true;
        Text(body, L($"情報覆蓋率  {s.Coverage}%   ·   {s.Seen} / {s.Cities} 城   ·   外交信用  {f.DiplomaticCredit}",
            $"Intel coverage  {s.Coverage}%   ·   {s.Seen} / {s.Cities} cities   ·   Diplomatic credit  {f.DiplomaticCredit}"),
            "a9d8cd").Name = "StrategyCoverage";
        Text(body, L($"君主性格  {profile}    戰略傾向  {stance}    綜合國力  {Grade(s.Power)}",
            $"Ruler  {profile}    Outlook  {stance}    Power  {Grade(s.Power)}"), "ffda8a");
        body.AddChild(new HSeparator());
        void Metric(string caption, int? score, bool burden = false)
        {
            var row = new HBoxContainer();
            body.AddChild(row);
            Text(row, caption).CustomMinimumSize = new(155, 0);
            var meter = new ProgressBar { ShowPercentage = false, Value = score ?? 0,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                CustomMinimumSize = new(0, 9) };
            meter.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new("463c32") });
            meter.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new(burden ? "e39772" : "8fcbbc") });
            row.AddChild(meter);
            string value = score == null ? unknown : burden
                ? score >= 60 ? L("高", "High") : score >= 25 ? L("中", "Medium") : L("低", "Low")
                : Grade(score);
            var label = Text(row, value, "ffda8a");
            label.CustomMinimumSize = new(100, 0);
            label.HorizontalAlignment = HorizontalAlignment.Right;
        }
        Metric(L("軍事實力", "Military"), s.Military);
        Metric(L("經濟實力", "Economy"), s.Economy);
        Metric(L("人才實力", "Talent"), s.Talent);
        Metric(L("國內穩定", "Stability"), s.Stability);
        Metric(L("地理形勢", "Geography"), s.Geography);
        Metric(L("外交環境", "Diplomacy"), s.Diplomacy);
        Metric(L("戰爭負擔", "War burden"), s.WarLoad, true);
        if (w.ViewAllInformationEnabled && !f.IsPlayer && AiNationalPlanning.Current(w, f) is { } plan)
        {
            body.AddChild(new HSeparator());
            string goal = plan.Objective switch
            {
                AiObjective.Agriculture => L("農業", "Farming"),
                AiObjective.Commerce => L("商業", "Commerce"),
                AiObjective.Fortify => L("城防", "Defense"),
                AiObjective.Mobilize => L("駐軍", "Garrison"),
                _ => L("攻取", "Capture")
            };
            string city = t.GetCityName(w.GetCity(plan.CityId)!);
            string progress = plan.Objective == AiObjective.Capture ? t.GetCityName(w.GetCity(plan.TargetId)!) :
                L($"現值 {AiNationalPlanning.Value(w, f.Id, plan)}　年標 {plan.Milestone}　終標 {plan.Goal}",
                  $"Now {AiNationalPlanning.Value(w, f.Id, plan)}   Year {plan.Milestone}   Goal {plan.Goal}");
            string due = t.FormatYearMonth(plan.Deadline / 12, plan.Deadline % 12 + 1);
            int remaining = plan.RegroupUntil - QuestRules.Date(w);
            string review = remaining > 0 ? L($"重整 {remaining} 月", $"Regroup {remaining} mo") :
                f.AvoidedTargets.Count > 0 ? L($"暫緩攻打 {f.AvoidedTargets.Count} 城", $"Avoid {f.AvoidedTargets.Count} targets") :
                L("無暫緩目標", "No paused targets");
            Text(body, L("戰略檢討  ", "Review  ") + review +
                (BalanceOfPower.RemembersBreach(w, f.Id, viewer) ? L("  ·  記得我方背盟", "  ·  Recalls your breach") : ""),
                "c3b8a7", 15).Name = "StrategyReview";
            Text(body, L($"{plan.Year} 年國策", $"Policy {plan.Year}") + "   ·   " + t.T("policy." + plan.Domestic) +
                "   ·   " + t.T("policy." + (f.ForeignPolicy == ForeignPolicy.Auto ? plan.Foreign : f.ForeignPolicy)), "ffda8a").Name = "StrategyPlan";
            Text(body, $"{city}  ·  {goal}  {progress}    " + L("期限 ", "Due ") + due).AutowrapMode = TextServer.AutowrapMode.WordSmart;
            if (selected?.OwnerFactionId == f.Id && AiCityDivision.For(w, selected) is { } division)
            {
                string role = division.Role switch
                {
                    AiCityRole.Military => L("軍事", "Military"),
                    AiCityRole.Agriculture => L("農業", "Agriculture"),
                    AiCityRole.Commerce => L("商業", "Commerce"),
                    _ => L("生產", "Production")
                };
                string tags = (division.Capital ? L(" · 主城", " · Capital") : "") +
                    (division.Hub ? L(" · 轉運", " · Hub") : "") + (division.Front ? L(" · 前線", " · Front") : "");
                Text(body, t.GetCityName(selected) + "  ·  " + role + tags, "a9d8cd").Name = "StrategyCityRole";
                var policy = FactionPolicyRules.Resolve(w, f.Id);
                int rest = AiFronts.RestMonths(w, selected);
                string posture = rest > 0 ? L($"休整中（含本月 {rest} 個月）", $"Regrouping ({rest} mo. incl. now)") :
                    AiFronts.UnderPressure(w, f.Id) ? L("守城優先", "Defense first") :
                    plan.Emergency ? L("暫緩攻勢", "Offensive paused") :
                    f.Preparation?.SourceCityId == selected.Id ? L("戰前集結", "Staging") :
                    plan.Objective == AiObjective.Capture && selected.Id == plan.CityId ? L("主攻方向", "Main effort") :
                    L("待命", "Standby");
                int food = AiFronts.FoodNeeded(policy, selected.Troops);
                Text(body, posture + L($"  ·  出征備糧門檻 {food}", $"  ·  Launch food threshold {food}"), "ffda8a").Name = "StrategyFront";
            }
        }
        body.AddChild(new HSeparator());
        Text(body, L("軍師分析  ·  ", "Adviser  ·  ") + advice, "a9d8cd").AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (estimate) Text(body, L("外交與戰爭負擔未納入實情，推估不代表敵方命令。",
            "Private pacts and campaigns are unknown. Outlook is an estimate."), "c3b8a7", 15).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var close = new Button { Text = t.T("ui.close"), CustomMinimumSize = new(0, 36) };
        close.Pressed += popup.Hide;
        body.AddChild(close);
        popup.PopupCentered();
    }
}
