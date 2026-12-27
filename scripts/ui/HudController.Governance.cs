using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static void ShowGovernance(PanelContainer panel, WorldState w, FactionData f,
        LocalizationService t, bool previous, Action back)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string chinese, string english) => zh ? chinese : english;
        string City(int id) => w.GetCity(id) is { } c ? t.GetCityName(c) : $"#{id}";
        string NameOf(int id) => w.GetOfficer(id) is { } o ? t.GetOfficerName(o) : $"#{id}";
        var report = previous ? f.LastYearReview : f.Governance?.Year == w.Year ? f.Governance : null;
        var goal = previous ? report?.ClosingGoal : Governance.Goal(w, f);
        var page = new VBoxContainer { Name = "GovernanceReport" };
        panel.AddChild(page);
        page.AddThemeConstantOverride("separation", 12);
        int year = report?.Year ?? w.Year;
        QuestLabel(page, previous ? L($"{year} 年　年終會議考核", $"{year} · Year-end review") :
            t.FormatYearMonth(year, w.Month) + L("　施政報告", " · Governance report"), 25, "ffda86");
        string heading = L("本年度未頒布方針，僅列地方實績。", "No annual plan. Local results only.");
        if (goal != null)
        {
            var p = goal.Plan;
            string progress = goal.Lost ? L("重點城失守", "Focus city lost") :
                $"{p.Baseline} → {goal.Value} / {p.Target}　·　{Governance.Percent(goal)}%";
            bool national = p.CityId == AnnualCouncil.Nationwide;
            heading = $"#{p.Version}　{(national ? CouncilScope(zh) : City(p.CityId))}　{t.T("policy." + p.Domestic)}　{CouncilMetric(p.Domestic, zh, national)}　{progress}";
        }
        QuestLabel(page, heading, 20, "abdac4").Name = "GovernanceGoal";
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        page.AddChild(scroll);
        var body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(body);
        if (goal?.Plan.Military is { } orders)
        {
            string warning = previous ? "" : MilitaryWarning(w, f.Id, orders, zh);
            QuestLabel(body, L("軍事戰略　", "Military strategy   ") + MilitaryText(w, t, orders) +
                (warning == "" ? "" : " · " + warning), 18, "ffda86").Name = "GovernanceMilitary";
            if (!previous && SiegeReport(w, t, f.Id, orders, FactionPolicyRules.Resolve(w, f.Id)) is { Length: > 0 } siegeReport)
                QuestLabel(body, AnnualReadiness.Summary(w, f, goal.Plan, zh) +
                    L("　·　每月依軍情調整，由主公下令出兵。\n", " · Monthly review. Only the ruler orders an attack.\n") +
                    siegeReport, 16, "abdac4").Name = "GovernanceSiege";
        }
        if (goal is { Lost: false })
        {
            int gap = Math.Max(0, goal.Plan.Target - goal.Value);
            if (gap == 0) QuestLabel(body, L("已達年度目標", "Goal achieved"), 18, "abdac4");
            else
            {
                var flags = new List<string>();
                if (goal.PolicyChanged) flags.Add(L("內政已改", "Policy changed"));
                if (!goal.Delegated) flags.Add(L("未全權委任", "Not fully delegated"));
                if (!goal.HasGovernor) flags.Add(L("缺太守", "No governor"));
                if (goal.ShortFood) flags.Add(L("官糧不足", "Low grain"));
                if (goal.ShortGold) flags.Add(L("庫金不足", "Low gold"));
                if (goal.ShortStone) flags.Add(L("缺石", "Low stone"));
                if (goal.LowLoyalty) flags.Add(L("民忠限制徵兵", "Loyalty limits recruitment"));
                QuestLabel(body, L($"尚差 {gap}", $"Gap {gap}") + (flags.Count > 0 ?
                    L("　城況　", " · Conditions · ") + string.Join(" · ", flags) : ""), 18, "ffb18a");
            }
        }
        if (goal != null)
        {
            var outcomes = previous ? report!.CityResults : AnnualMissions.Results(w, f);
            foreach (var result in outcomes)
            {
                var q = result.Objective;
                string who = result.GovernorId > 0 ? " · " + NameOf(result.GovernorId) : "";
                string value = result.Lost ? L("失守", "Lost") : $"{q.Start} → {result.Value} / {q.Target}";
                QuestLabel(body, $"{City(q.CityId)} · {CouncilMetric(goal.Plan.Domestic, zh)}  {value}{who}",
                    17, !result.Lost && result.Value >= q.Target ? "abdac4" : "ffdc89");
            }
        }
        QuestLabel(body, L("依太守與任城統計全年委任成果，改案保留實績。支援按到貨月記給發運太守。",
            "Delegated work by governor and city across plan revisions. Deliveries credit the sender on arrival."), 16);
        QuestLabel(body, L("有成果月份占紀錄月份達 75% 為優異，達 50% 為穩健，其餘待檢討。未滿三月暫不評等。",
            "Productive months · Excellent ≥75%, steady ≥50%, otherwise review. Minimum three recorded months."), 16, "c5c5d5");
        var rows = report?.Records ?? new List<GovernorRecord>();
        if (rows.Count == 0) QuestLabel(body, L("尚無委任月結紀錄。", "No delegated results recorded yet."), 18);
        foreach (var r in rows.OrderByDescending(r => r.CityId == goal?.Plan.CityId).ThenBy(r => r.CityId).ThenBy(r => r.OfficerId))
        {
            var grade = Governance.Assess(r) switch
            {
                Governance.Rating.Excellent => L("優異", "Excellent"),
                Governance.Rating.Steady => L("穩健", "Steady"),
                Governance.Rating.Review => L("待檢討", "Review"),
                _ => L("暫不評等", "Pending")
            };
            body.AddChild(new HSeparator());
            QuestLabel(body, $"{City(r.CityId)}　{ NameOf(r.OfficerId)}　·　{grade}　" +
                L($"成果 {r.Productive.Count}/{r.Months.Count} 月　受阻 {r.Blocked.Count} 月",
                    $"Productive {r.Productive.Count}/{r.Months.Count} months · Blocked {r.Blocked.Count}"), 19, "ffda86");
            var items = new List<string>();
            void Add(string label, int amount) { if (amount > 0) items.Add($"{label} +{amount}"); }
            Add(L("農業", "Farm"), r.Farm);
            Add(L("商業", "Commerce"), r.Commerce);
            Add(L("城防", "Defense"), r.Defense);
            Add(L("防災", "Prevention"), r.Water);
            Add(L("民忠", "Loyalty"), r.Loyalty);
            Add(L("徵兵", "Recruits"), r.Recruits);
            Add(L("工程推進月數", "Project months"), r.ProgressMonths);
            Add(L("建造及修復", "Built or repaired"), r.Projects);
            Add(L("探勘發現", "Discoveries"), r.Discoveries);
            foreach (var pair in r.Extracted) Add(t.T("product." + pair.Key.ToString().ToLowerInvariant()), pair.Value);
            if (items.Count > 0) QuestLabel(body, string.Join("　", items), 17);
            if (r.Blocked.Count > 0) QuestLabel(body, L($"最近受阻　{r.Blocked.Last()} 月　{r.LastBlockZh}",
                $"Last block · Month {r.Blocked.Last()} · {r.LastBlockEn}"), 16, "ffb18a");
            foreach (var d in r.Deliveries)
            {
                items.Clear();
                Add(L("金", "Gold"), d.Gold);
                Add(L("糧", "Grain"), d.Food);
                Add(L("馬", "Horses"), d.Horses);
                Add(L("木", "Wood"), d.Wood);
                Add(L("金屬", "Metal"), d.Metal);
                Add(L("石", "Stone"), d.Stone);
                Add(L("衝車", "Rams"), d.Rams);
                Add(L("兵力", "Troops"), d.Troops);
                QuestLabel(body, L($"{d.Month} 月送達", $"Month {d.Month} delivered") +
                    $" → {City(d.TargetCityId)}　" + string.Join("　", items), 16, "abdac4");
            }
        }
        if (goal?.Plan is { Seats.Length: > 0 } ratified)
        {
            QuestLabel(body, L("定案時出席與奏議", "Attendance and memorials at ratification"), 18, "ffda86").Name = "CouncilSeatHistory";
            foreach (var seat in ratified.Seats)
            {
                var vote = ratified.Opinions.FirstOrDefault(v => v.OfficerId == seat.OfficerId);
                QuestLabel(body, $"{NameOf(seat.OfficerId)}　·　{SeatTitle(seat, t)}　·　{City(seat.OriginCityId)}　·　{AttendanceText(seat, zh)}" +
                    (vote == null ? "" : L("　·　施政 ", " · Policy ") + CouncilPositionName(vote.Position, zh)) +
                    (vote?.MilitaryPosition is { } stance ? L("　·　軍議 ", " · Military ") + CouncilPositionName(stance, zh) : ""), 16);
            }
        }
        QuestButton(page, "CouncilBack", L("返回會議", "Back to council"), () =>
        {
            panel.RemoveChild(page);
            page.QueueFree();
            back();
        });
    }
}
