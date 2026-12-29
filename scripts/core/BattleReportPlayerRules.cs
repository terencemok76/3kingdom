using System.Linq;
using System.Collections.Generic;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public static class BattleReportPlayerRules
{
    public static void CreditOfficer(ActiveBattleCampaignData campaign, CampaignBattleTeamData? team,
        int losses = 0, bool routed = false, bool joint = false, bool duel = false, int gateDamage = 0)
    {
        if (team == null || team.OfficerId <= 0 || losses < 0 || gateDamage < 0 ||
            (losses == 0 && !joint && !duel && gateDamage == 0)) return;
        var records = campaign.OfficerRecords;
        int index = records.FindIndex(r => r.OfficerId == team.OfficerId && r.Side == team.Side && r.FactionId == team.FactionId);
        var prior = index < 0 ? new OfficerBattleRecord(team.OfficerId, team.FactionId, team.Side) : records[index];
        var next = prior with
        {
            EnemyLosses = prior.EnemyLosses + losses,
            Routs = prior.Routs + (routed && losses > 0 ? 1 : 0),
            JointAttacks = prior.JointAttacks + (joint ? 1 : 0),
            DuelsWon = prior.DuelsWon + (duel ? 1 : 0),
            GateDamage = prior.GateDamage + gateDamage
        };
        if (index < 0) records.Add(next);
        else records[index] = next;
    }

    public static List<WorldState.BattleReportData> History(IEnumerable<WorldState.BattleReportData> reports, int player) =>
        reports.Where(r => r.PlayerAcknowledged && IsPlayerInvolved(r, player))
            .OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).ThenByDescending(r => r.Id).ToList();

    public sealed record Career(int OfficerId, int Battles, int Losses, int Routs, int Joint, int Duels, int Gate);

    public static List<Career> Careers(IEnumerable<WorldState.BattleReportData> history, int? faction = null) =>
        history.SelectMany(report => report.OfficerRecords.Where(row => row.OfficerId > 0 &&
                (faction == null || row.FactionId == faction))
                .Select(row => (report, row)))
            .GroupBy(x => x.row.OfficerId)
            .Select(g => new Career(g.Key, g.Select(x => x.report).Distinct().Count(),
                g.Sum(x => x.row.EnemyLosses), g.Sum(x => x.row.Routs), g.Sum(x => x.row.JointAttacks),
                g.Sum(x => x.row.DuelsWon), g.Sum(x => x.row.GateDamage)))
            .OrderByDescending(r => r.Losses).ThenByDescending(r => r.Routs).ThenByDescending(r => r.Duels)
            .ThenBy(r => r.OfficerId).ToList();

    public static WorldState.BattleReportData? GetNextPending(IEnumerable<WorldState.BattleReportData> reports, int factionId) =>
        reports.FirstOrDefault(report => !report.PlayerAcknowledged && IsPlayerInvolved(report, factionId));

    public static bool IsPlayerInvolved(WorldState.BattleReportData report, int factionId) =>
        factionId > 0 && (report.AttackerFactionId == factionId || report.DefenderFactionId == factionId ||
            report.ParticipantContributions.Any(item => item.FactionId == factionId));

    public static bool? DidPlayerWin(WorldState.BattleReportData report, int factionId)
    {
        if (factionId <= 0 || report.IncompleteSettlement ||
            (report.WinnerFactionId != report.AttackerFactionId && report.WinnerFactionId != report.DefenderFactionId) ||
            report.WinnerFactionId <= 0)
            return null;

        if (report.AttackerFactionId == factionId || report.DefenderFactionId == factionId)
            return report.WinnerFactionId == factionId;

        var participant = report.ParticipantContributions.FirstOrDefault(item => item.FactionId == factionId);
        if (participant == null) return null;
        return report.WinnerFactionId == (participant.Side == CampaignBattleSide.Attacker
            ? report.AttackerFactionId : report.DefenderFactionId);
    }
}
