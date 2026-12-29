using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class AiStrategicMemory
{
    internal static System.Collections.Generic.IEnumerable<AiDefeat> Losses(WorldState w, int actor) =>
        w.RecentAutoDefeats.Where(x => x.Actor == actor).Concat(
            w.BattleReports.Where(r => r.AttackerFactionId == actor && r.DefenderFactionId > 0 &&
                r.WinnerFactionId == r.DefenderFactionId && !r.IncompleteSettlement &&
                r.CaravanEscortOutcome == CaravanEscortOutcome.None)
            .Select(r => new AiDefeat(r.Year * 12 + r.Month - 1, actor, r.SourceCityId, r.TargetCityId,
                r.DefenderFactionId, r.AttackerCommittedTroops > 0 && 2L * r.AttackerLostTroops >= r.AttackerCommittedTroops)));

    internal static bool RecentDefeat(WorldState w, int actor, CityData target) =>
        Losses(w, actor).Any(x => x.Target == target.Id && x.Defender == target.OwnerFactionId &&
            QuestRules.Date(w) - x.Date is >= 0 and < 6);

    internal static bool Avoid(WorldState w, FactionData f, CityData city) =>
        f.AvoidedTargets.Any(x => x.CityId == city.Id && x.OwnerId == city.OwnerFactionId &&
            x.Until > QuestRules.Date(w));

    // Derive expiry from the event month. Repeated reviews and reloads never extend a setback.
    internal static int Review(WorldState w, FactionData f, AiNationalPlan? old)
    {
        int now = QuestRules.Date(w);
        f.AvoidedTargets.RemoveAll(x => x.Until <= now || w.GetCity(x.CityId)?.OwnerFactionId != x.OwnerId);
        void Pause(int city, int owner, int until)
        {
            if (until <= now || w.GetCity(city)?.OwnerFactionId != owner ||
                f.AvoidedTargets.Any(x => x.CityId == city && x.Until >= until)) return;
            f.AvoidedTargets.RemoveAll(x => x.CityId == city);
            f.AvoidedTargets.Add(new(city, owner, until));
        }
        if (old is { Objective: AiObjective.Capture } && now > old.Deadline)
            Pause(old.TargetId, old.TargetOwner, old.Deadline + 4);

        // A pair up to five months apart may still matter three months after its second loss.
        var losses = Losses(w, f.Id).Where(x => x.Target > 0)
            .Where(x => now - x.Date is >= 0 and <= 8)
            .OrderByDescending(x => x.Date).ToArray();
        foreach (var group in losses.GroupBy(x => (x.Target, x.Defender)))
        {
            int latest = group.First().Date;
            if (group.Skip(1).Any(x => latest - x.Date < 6))
                Pause(group.Key.Target, group.Key.Defender, latest + 4);
        }
        var heavy = losses.Where(x => x.Heavy).Take(2).ToArray();
        return heavy.Length == 2 && heavy[0].Date - heavy[1].Date < 6 && heavy[0].Date + 3 > now
            ? heavy[0].Date + 3 : 0;
    }
}
