using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;
using Kind = ThreeKingdom.Data.OfficerRequestKind;

namespace ThreeKingdom.Core;

internal static partial class OfficerRequests
{
    internal const int ReliefInfantry = 500;
    internal const int ReliefGrain = 100;

    internal static bool IsSortie(OfficerRequest r) => r.Kind is Kind.Sortie or Kind.Revenge or Kind.Rescue;

    private static bool Family(OfficerData o, OfficerData relative) =>
        o.Id != relative.Id && OfficerRelationshipRules.HasFamilyRelationship(o, relative);

    private static void AddFieldRequests(WorldState w, FactionData f, OfficerData o, CityData c, int now,
        List<(OfficerRequest Entry, int Score)> candidates)
    {
        void Offer(Kind kind, int score, int destination, int enemy = 0, int relative = 0, int campaign = 0)
        {
            var entry = new OfficerRequest(f.Id, f.RulerOfficerId, o.Id, c.Id, kind, now, now + 1)
                { DestinationId = destination, EnemyId = enemy, RelativeId = relative, CampaignId = campaign };
            if (Relevant(w, f, o, c, entry)) candidates.Add((entry, score));
        }
        foreach (var battle in w.ActiveBattleCampaigns.Where(b => b.DefenderFactionId == f.Id &&
            b.Stage != CampaignStage.Resolved && !b.IsCaravanEscortBattle))
            if (CanSupplyRelief(w, c))
                Offer(Kind.Reinforce, 330 + o.Leadership / 5, battle.TargetCityId, battle.AttackerFactionId, campaign: battle.Id);

        var enemies = c.ConnectedCityIds.Distinct().OrderBy(id => id).Select(w.GetCity).OfType<CityData>()
            .Where(t => t.OwnerFactionId > 0 && t.OwnerFactionId != f.Id).ToArray();
        foreach (var target in enemies)
            Offer(Kind.Sortie, 130 + o.Leadership / 4, target.Id, target.OwnerFactionId);

        foreach (var kin in w.Officers.Where(x => (x.DeathOpponentFactionId > 0 || x.CaptiveFactionId > 0 ||
            f.OfficerIds.Contains(x.Id) && x.CityId != c.Id) && Family(o, x)))
        {
            if (kin.IsDead)
            {
                foreach (var target in enemies.Where(x => x.OwnerFactionId == kin.DeathOpponentFactionId))
                    Offer(Kind.Revenge, 214, target.Id, target.OwnerFactionId, kin.Id);
            }
            else if (kin.CaptiveFactionId > 0)
                Offer(Kind.Rescue, 355, kin.JailedCityId, kin.CaptiveFactionId, kin.Id);
            else if (Unposted(f, o))
                Offer(Kind.Reunion, 171, kin.CityId, relative: kin.Id);
        }
    }

    private static bool StillRelevant(WorldState w, FactionData f, OfficerData o, CityData c, OfficerRequest r)
    {
        if (w.GetCity(r.DestinationId) is not { } dst || dst.Id == c.Id) return false;
        if (r.Kind == Kind.Reinforce) return ReliefBattle(w, r) != null;
        if (w.ActiveBattleCampaigns.Any(b => b.Stage != CampaignStage.Resolved &&
            (b.TargetCityId == c.Id || b.TargetCityId == dst.Id))) return false;
        var kin = w.GetOfficer(r.RelativeId);
        if (r.Kind == Kind.Reunion)
        {
            if (kin == null || !Family(o, kin) || !Unposted(f, o) || kin.CityId != dst.Id ||
                !AnnualCouncil.Available(w, f, kin) || !dst.OfficerIds.Contains(kin.Id) ||
                !c.ConnectedCityIds.Contains(dst.Id) || w.PendingCommands.Any(p => p.Type == CommandType.Move &&
                    (p.OfficerIds.Contains(kin.Id) || p.OfficerIds.Contains(o.Id)))) return false;
            return c.OfficerIds.Any(id => id != o.Id && w.GetOfficer(id) is { } other && other.CityId == c.Id &&
                AnnualCouncil.Available(w, f, other) && !w.PendingCommands.Any(p => p.Type == CommandType.Move &&
                    p.OfficerIds.Contains(id)));
        }
        if (r.EnemyId <= 0 || r.EnemyId == f.Id || w.GetFaction(r.EnemyId) == null ||
            dst.OwnerFactionId != r.EnemyId || !c.ConnectedCityIds.Contains(dst.Id) ||
            CommandDiplomacyRules.HasActiveDiplomacyBlock(w, f.Id, r.EnemyId) ||
            w.PendingCommands.Any(p => p.Type == CommandType.Attack && p.ActorFactionId == f.Id &&
                p.TargetCityId == dst.Id) || c.Troops <= BattleCampaignService.MinimumCityGarrison) return false;
        if (r.Kind == Kind.Rescue)
            return kin != null && Family(o, kin) && kin.IsAliveIn(w.Year) && kin.CaptiveFactionId == r.EnemyId &&
                kin.JailedCityId == dst.Id && w.CanFactionViewCity(f.Id, dst.Id);
        if (r.Kind == Kind.Revenge)
            return kin is { IsDead: true } && Family(o, kin) && kin.DeathOpponentFactionId == r.EnemyId;
        if (f.LastAnnualPlan is { Military: { } plan } annual && annual.Year == w.Year)
            return CouncilMilitary.Attacking(plan.Posture) && plan.SourceId == c.Id && plan.TargetId == dst.Id &&
                CouncilMilitary.Check(w, f.Id, plan) == CouncilMilitary.Status.Active;
        return f.ForeignPolicy != ForeignPolicy.Peaceful && o.Leadership >= 70 &&
            o.ActionPersonality is OfficerActionPersonality.Bold or OfficerActionPersonality.Reckless;
    }

    // Only the ordinary attack editor can order a sortie. Closing the editor is not an answer.
    internal static bool CanPrepare(WorldState w, OfficerRequest r)
    {
        Reconcile(w, r.FactionId);
        return IsSortie(r) && Open(r) && w.OfficerRequests.Entries.Any(x => ReferenceEquals(x, r)) &&
            w.GetFaction(r.FactionId) is { IsPlayer: true } && !w.IsBattleResolutionPhase &&
            w.GetPendingSuccession(r.FactionId) == null && w.GetOfficer(r.RulerId)?.IsAliveIn(w.Year) == true &&
            w.GetOfficer(r.OfficerId) is { } o && CommandOfficerAssignmentRules.CanReceiveOrder(w, o) &&
            o.CityId == r.CityId && w.GetCity(r.CityId) is { } source && source.OfficerIds.Contains(o.Id) &&
            source.Troops > BattleCampaignService.MinimumCityGarrison &&
            (r.Kind != Kind.Rescue || w.CanFactionViewCity(r.FactionId, r.DestinationId)) &&
            !w.ActiveBattleCampaigns.Any(b => b.Stage != CampaignStage.Resolved &&
                (b.TargetCityId == r.CityId || b.TargetCityId == r.DestinationId));
    }

    internal static bool RecordSortie(WorldState w, OfficerRequest r)
    {
        if (!Open(r) || !IsSortie(r) || !w.OfficerRequests.Entries.Any(x => ReferenceEquals(x, r)) ||
            !w.PendingCommands.Any(p => p.Type == CommandType.Attack && p.ActorFactionId == r.FactionId &&
                p.SourceCityId == r.CityId && p.TargetCityId == r.DestinationId && !p.Withdrawn &&
                p.AttackOfficerDeployments.Any(d => d.OfficerId == r.OfficerId && d.TroopCount > 0))) return false;
        Finish(w, r, RequestStatus.Approved);
        return true;
    }

    private static ActiveBattleCampaignData? ReliefBattle(WorldState w, OfficerRequest r)
    {
        if (w.GetCity(r.CityId) is not { } source || source.OwnerFactionId != r.FactionId ||
            w.GetCity(r.DestinationId)?.OwnerFactionId != r.FactionId ||
            !source.ConnectedCityIds.Contains(r.DestinationId) ||
            w.ActiveBattleCampaigns.Any(b => b.Stage != CampaignStage.Resolved &&
                (b.SourceCityId == source.Id || b.TargetCityId == source.Id))) return null;
        return w.ActiveBattleCampaigns.FirstOrDefault(b => b.Id == r.CampaignId &&
            b.Stage != CampaignStage.Resolved && !b.IsCaravanEscortBattle && b.TargetCityId == r.DestinationId &&
            b.DefenderFactionId == r.FactionId && b.AttackerFactionId == r.EnemyId &&
            !b.Reinforcements.Any(x => x.SourceCityId == r.CityId && x.Status != ReinforcementStatus.Cancelled &&
                x.DispatchYear == w.Year && x.DispatchMonth == w.Month));
    }

    internal static bool CanSupplyRelief(WorldState w, CityData source)
    {
        var moves = w.PendingCommands.Where(p => p.Type == CommandType.Move && !p.IsTraveling &&
            p.SourceCityId == source.Id && p.ActorFactionId == source.OwnerFactionId);
        int reserved = moves.Sum(p => System.Math.Max(p.TroopsToSend, p.TroopAllocation.Total));
        return source.InfantryTroops - moves.Sum(p => p.TroopAllocation.Infantry) >= ReliefInfantry &&
            source.Troops - reserved >= BattleCampaignService.MinimumCityGarrison + ReliefInfantry &&
            CityBudget.AfterPendingOrders(w, source).Food >= 1800 + ReliefGrain;
    }

    private static bool SendRelief(WorldState w, OfficerData o, OfficerRequest r)
    {
        if (!CommandOfficerAssignmentRules.CanReceiveOrder(w, o) || ReliefBattle(w, r) is not { } battle ||
            !CanSupplyRelief(w, w.GetCity(r.CityId)!)) return false;
        try
        {
            BattleCampaignService.DispatchReinforcement(w, battle, r.CityId, CampaignBattleSide.Defender,
                [new() { OfficerId = o.Id, TroopType = TroopType.Infantry, TroopCount = ReliefInfantry }], 0, ReliefGrain);
            return true;
        }
        catch (ReinforcementDispatchException) { return false; }
    }
}
