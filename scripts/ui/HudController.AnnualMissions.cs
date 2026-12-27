using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using Duty = ThreeKingdom.Core.AnnualMissions.Responsibility;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static bool NeedsIntervention(AnnualMissions.Task task) => task.Owner is Duty.Intervention or Duty.Lost;

    private static void AddAnnualRows(List<QuestRow> rows, WorldState w, FactionData f, LocalizationService t)
    {
        if (Governance.Goal(w, f) is not { } goal) return;
        var p = goal.Plan;
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        string City(int id) => w.GetCity(id) is { } c ? t.GetCityName(c) : $"#{id}";
        bool national = p.CityId == AnnualCouncil.Nationwide;
        string scope = national ? CouncilScope(zh) : City(p.CityId);
        string metric = CouncilMetric(p.Domestic, zh, national);
        string heading = t.T("policy." + p.Domestic) + $"  ·  #{p.Version}  ·  " +
            L($"{p.Year} 年 12 月考核", $"Review · Dec {p.Year}");
        string progress = goal.Lost ? L("重點城失守", "Focus city lost") :
            $"{p.Baseline} → {goal.Value} / {p.Target}   ({Governance.Percent(goal)}%)";
        var supply = goal.PolicyChanged ? [] : PrefectSupply.Plan(w, f, p);
        string Shipments(int? id)
        {
            var lines = supply.Where(a => a.Source != null && (id == null || a.Need.City.Id == id || a.Source.Id == id))
                .Select(a => a.Describe(t)).ToArray();
            return lines.Length == 0 ? "" : L("\n\n本月調運預估\n", "\n\nProposed transfers\n") + string.Join("\n", lines);
        }
        var tasks = AnnualMissions.Tasks(w, f, goal).ToArray();
        rows.Add(new("annual_goal", "annual", L("年度 · ", "Annual · ") + scope + " " + metric,
            goal.Lost ? QuestStatus.Failed : goal.Value >= p.Target ? QuestStatus.Completed : QuestStatus.Active,
            p.CityId, Brief: heading + $"\n{metric}   {progress}\n" +
            L($"太守執行 {tasks.Count(x => x.Owner == Duty.Governor)}　需介入 {tasks.Count(NeedsIntervention)}",
              $"Delegated {tasks.Count(x => x.Owner == Duty.Governor)} · Intervention {tasks.Count(NeedsIntervention)}") +
            (goal.PolicyChanged ? L("\n內政已改，年度優先安排暫停。", "\nPolicy changed. Priorities paused.") : "") +
            L("\n依年終實績考核，可在臨時會議改案。", "\nReviewed at year end. Revise at council.") + Shipments(null)));
        foreach (var task in tasks)
        {
            var result = task.Result;
            var q = result.Objective;
            string name = result.GovernorId > 0 && w.GetOfficer(result.GovernorId) is { } officer
                ? L("太守 ", "Governor ") + t.GetOfficerName(officer) : "";
            string category = NeedsIntervention(task) ? "help" : task.Owner == Duty.Governor ? "delegated" : "local";
            var status = task.Owner switch
            {
                Duty.Complete => QuestStatus.Completed, Duty.Superseded => QuestStatus.Abandoned,
                Duty.Lost or Duty.Intervention => QuestStatus.Urgent, _ => QuestStatus.Active
            };
            string value = result.Lost ? L("失守", "Lost") : $"{result.Value}/{q.Target}";
            string title = City(q.CityId) + " · " + CouncilMetric(p.Domestic, zh) + " " + value;
            rows.Add(new($"annual_city_{q.CityId}", category, title, status, q.CityId,
                Brief: heading + "\n" + L("起始值 ", "Initial ") + q.Start + "   " + name +
                    "\n" + L(task.Zh, task.En) + Shipments(q.CityId)));
        }
        if (p.Military is { } m && CouncilMilitary.Attacking(m.Posture) &&
            CouncilMilitary.Check(w, f.Id, m) == CouncilMilitary.Status.Active)
            rows.Add(new("annual_muster", "local", L("核定出兵 · ", "Review attack · ") + City(m.TargetId),
                QuestStatus.Active, m.SourceId, Brief: MilitaryText(w, t, m) + "\n" + AnnualReadiness.Summary(w, f, p, zh) +
                L("\n太守僅負責整備，出兵由君主決定。", "\nOnly the ruler may order the attack.")));
    }
}
