using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class AnnualMissions
{
    // Commit quotas only at adoption. Delegation and journal reads never change the plan.
    internal static CityObjective[] Assign(WorldState w, FactionData f, int scope, DomesticPolicy policy,
        int baseline, int target)
    {
        if (scope != AnnualCouncil.Nationwide) return [new(scope, baseline, target)];
        if (f.LastAnnualPlan is { } prior && prior.Year == w.Year && prior.CityId == scope &&
            prior.Domestic == policy && prior.Target == target && prior.Objectives.Length > 0)
            return prior.Objectives;
        bool troops = policy == DomesticPolicy.Expansion;
        var cities = w.Cities.Where(c => c.OwnerFactionId == f.Id)
            .OrderByDescending(c => troops ? c.Loyalty : 100 - AnnualCouncil.Value(c, policy))
            .ThenBy(c => c.Id).ToArray();
        var rows = cities.Select(c => new CityObjective(c.Id, AnnualCouncil.Value(c, policy),
            AnnualCouncil.Value(c, policy))).ToArray();
        long remaining = (long)target * (troops ? 1 : rows.Length) - rows.Sum(x => (long)x.Start);
        int cap = troops ? int.MaxValue : 100;
        // Redistribute the share of cities already at capacity.
        while (remaining > 0)
        {
            int count = rows.Count(x => x.Target < cap);
            if (count == 0) break;
            long share = (remaining + count - 1) / count;
            for (int i = 0; i < rows.Length && remaining > 0; i++)
            {
                var row = rows[i];
                int add = (int)Math.Min(Math.Min(remaining, share), Math.Max(0, cap - row.Target));
                rows[i] = row with { Target = row.Target + add };
                remaining -= add;
            }
        }
        return rows;
    }

    internal static bool NeedsWork(CityData c, AnnualPlan plan) =>
        plan.Objectives.FirstOrDefault(x => x.CityId == c.Id) is { } quota
            ? AnnualCouncil.Value(c, plan.Domestic) < quota.Target
            : plan.Domestic == DomesticPolicy.Expansion || AnnualCouncil.Value(c, plan.Domestic) < plan.Target;

    internal static IEnumerable<CityResult> Results(WorldState w, FactionData f)
    {
        if (f.LastAnnualPlan is not { } p || p.Year != w.Year) yield break;
        foreach (var quota in p.Objectives)
        {
            var c = w.GetCity(quota.CityId);
            if (c == null || c.OwnerFactionId != f.Id) yield return new(quota, 0, 0, true);
            else yield return new(quota, AnnualCouncil.Value(c, p.Domestic),
                c.PrefectAuthorizationType == PrefectAuthorizationType.None ? 0 : Governance.Governor(w, c)?.Id ?? 0, false);
        }
    }

    internal enum Responsibility { Ruler, Governor, Intervention, Complete, Lost, Superseded }
    internal sealed record Task(CityResult Result, Responsibility Owner, string Zh, string En);

    internal static IEnumerable<Task> Tasks(WorldState w, FactionData f, GoalReview goal)
    {
        var p = goal.Plan;
        foreach (var row in Results(w, f))
        {
            var c = w.GetCity(row.Objective.CityId);
            if (row.Lost || c == null)
            {
                yield return new(row, Responsibility.Lost, "城市失守，請重新議定方針。", "City lost. Review the plan.");
                continue;
            }
            if (row.Value >= row.Objective.Target)
            {
                yield return new(row, Responsibility.Complete, "本城已達標。", "Local target met.");
                continue;
            }
            if (goal.Value >= p.Target)
            {
                yield return new(row, Responsibility.Superseded, "全國已達標，免除剩餘分工。", "National goal met. Quota waived.");
                continue;
            }
            Task Help(string zh, string en) => new(row, Responsibility.Intervention, zh, en);
            if (goal.PolicyChanged)
                yield return Help("內政方針已變更，請召開臨時會議。", "Domestic policy changed. Review the plan.");
            else if (c.PrefectAuthorizationType == PrefectAuthorizationType.None)
                yield return new(row, Responsibility.Ruler, "直轄，請下達城市命令。", "Direct rule. Issue local orders.");
            else if (!PrefectSupply.HasGovernor(w, f, c))
                yield return Help("太守缺位或無法執行，請檢查人事。", "Governor unavailable. Check appointments.");
            else if (w.ActiveBattleCampaigns.Any(b => b.TargetCityId == c.Id && b.DefenderFactionId == f.Id &&
                b.Stage != CampaignStage.Resolved))
                yield return Help("城市受攻，請檢查守備。", "Under attack. Review defenses.");
            else if (c.Food < 1800)
                yield return Help("官糧不足，請檢查調糧。", "Low grain. Check shipments.");
            else if (c.Gold < CityDevelopmentDirectionRules.DevelopmentReserve)
                yield return Help("庫金不足，請檢查調款。", "Low treasury. Check transfers.");
            else if (p.Domestic == DomesticPolicy.Defense && c.Stone < 2)
                yield return Help("城防缺石，請檢查採集或調運。", "Stone needed. Check extraction or transfers.");
            else if (p.Domestic == DomesticPolicy.Expansion && c.Loyalty <= StabilityForecast.LoyaltyGoal)
                yield return Help("民忠限制徵兵，請先賑濟。", "Low loyalty blocks recruitment. Provide relief.");
            else if (w.Month == 12)
                yield return Help("本月到期，請確認最後進度。", "Due this month. Check final progress.");
            else if (!w.InternalAffairsSchedules.Any(s => s.CityId == c.Id && s.IsAuthorizedPlan &&
                s.State == InternalAffairsScheduleState.Active) &&
                !w.PendingCommands.Any(o => o.SourceCityId == c.Id && o.ActorFactionId == f.Id &&
                    o.Type is CommandType.Recruit or CommandType.CivilRelief) &&
                !c.OfficerIds.Select(w.GetOfficer).Any(o => o != null && o.CityId == c.Id && f.OfficerIds.Contains(o.Id) &&
                    o.CaptiveFactionId <= 0 && o.JailedCityId <= 0 && CommandOfficerAssignmentRules.CanReceiveOrder(w, o)))
                yield return Help("本月無可用武將，請調派人手或等候空缺。", "No free officers. Reassign staff or wait.");
            else if (c.PrefectAuthorizationType == PrefectAuthorizationType.Half &&
                !w.InternalAffairsSchedules.Any(s => s.CityId == c.Id && s.IsAuthorizedPlan &&
                    s.State == InternalAffairsScheduleState.Active && (p.Domestic, s.JobType) is
                        (DomesticPolicy.Recovery, InternalAffairsJobType.Farm) or
                        (DomesticPolicy.Prosperity, InternalAffairsJobType.Commercial) or
                        (DomesticPolicy.Defense, InternalAffairsJobType.Defend)))
                yield return new(row, Responsibility.Ruler, "半權，現行工作未涵蓋此項。", "Partial delegation. Task not covered.");
            else if (f.Governance?.Year == w.Year && f.Governance.Records.FirstOrDefault(r =>
                r.CityId == c.Id && r.OfficerId == row.GovernorId && r.Blocked.Contains(w.Month - 1)) is { } record)
                yield return Help(record.LastBlockZh, record.LastBlockEn);
            else yield return new(row, Responsibility.Governor, "由太守按月執行。", "Managed monthly by the governor.");
        }
    }
}
