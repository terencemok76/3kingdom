using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class AiController
{
    private sealed record Column(CityData City, List<AttackOfficerDeploymentData> Units, int Strength, int Grain)
    {
        public BattleSupportDeploymentData Support { get; init; } = new();
    }

    private static List<Column> EquipJointForce(List<Column> columns, CityData target)
    {
        // Plan each candidate independently. Crews replace field troops within the
        // original garrison and grain limits, and must depart with their equipment.
        var force = columns.Select(c => c with { Support = new() }).ToList();
        int Available(Column c) => Math.Min(c.City.EngineerTroops, c.Strength - 600) - c.Support.TotalEngineerCount;
        void Assign(BattleEquipmentType type, Func<CityData, int> stock)
        {
            var provider = force.Where(c => stock(c.City) > 0 && Available(c) >= BattleSupportRules.GetRequiredEngineerCount(type))
                .OrderByDescending(Available).FirstOrDefault();
            if (provider != null) BattleSupportRules.SetEquipmentSelected(provider.Support, type, true);
        }
        void Workers()
        {
            var provider = force.Where(c => Available(c) >= AiFieldEngineerTeamCount).OrderByDescending(Available).FirstOrDefault();
            if (provider != null) provider.Support.EngineerTeamCount = AiFieldEngineerTeamCount;
        }
        bool crossing = force.Any(c => c.City.RoadTerrains.GetValueOrDefault(target.Id) == RoadTerrain.River);
        if (target.Defense >= 55) Assign(BattleEquipmentType.Catapult, c => c.CatapultCount);
        Assign(BattleEquipmentType.SupplyCart, c => c.SupplyCartCount);
        if (target.Defense >= 40) Assign(BattleEquipmentType.Ram, c => c.RamCount);
        if (target.Defense >= 30) Assign(BattleEquipmentType.Ladder, c => c.LadderCount);
        if (crossing || force.Any(c => c.Support.Ram || c.Support.Catapult || c.Support.Ladder)) Workers();
        return force.Select(c =>
        {
            int remaining = c.Strength - c.Support.TotalEngineerCount;
            var units = new List<AttackOfficerDeploymentData>();
            foreach (var unit in c.Units)
            {
                if (remaining == 0) break;
                int count = Math.Min(unit.TroopCount, remaining);
                units.Add(new() { OfficerId = unit.OfficerId, TroopType = unit.TroopType, TroopCount = count });
                remaining -= count;
            }
            return c with { Units = units };
        }).ToList();
    }

    private static Column? GatherColumn(WorldState w, CityData city, CityData target, FactionPolicy policy, BalanceOfPower balance)
    {
        int actor = city.OwnerFactionId;
        if (balance.RegroupBeforeExpansion(city) ||
            city.Loyalty < 55 || IsConsolidating(w, city, policy) || AiFronts.RestMonths(w, city) > 0 ||
            w.ActiveBattleCampaigns.Any(b => b.Stage != CampaignStage.Resolved &&
                (b.SourceCityId == city.Id || b.TargetCityId == city.Id)) ||
            w.PendingCommands.Any(c => c.ActorFactionId == actor && c.SourceCityId == city.Id &&
                !c.IsTraveling && c.Type is CommandType.Move or CommandType.Attack)) return null;
        var budget = CityBudget.Calculate(w, city, policy);
        int reserve = AiFronts.FlankReserve(w, city, target.Id,
            policy.Garrison + balance.ExtraReserve(actor, city, target));
        int cap = Math.Min(city.Troops - reserve, city.Troops * 2 / 3);
        if (cap < 600 || budget.FreeGold < policy.GoldReserve ||
            budget.FreeFood < AiFronts.FoodNeeded(policy, city.Troops)) return null;
        var officers = GetAvailableOfficerIds(w, city)
            .Where(id => w.GetOfficer(id) is { CaptiveFactionId: 0 } o && o.CityId == city.Id && o.IsAliveIn(w.Year))
            .OrderBy(id => OfficerAppointmentRules.HasAppointment(w.GetOfficer(id)!, OfficerAppointmentRules.Governor))
            .ThenByDescending(id => w.GetOfficer(id)!.Leadership).Take(Math.Clamp(city.OfficerIds.Count - 1, 1, 4)).ToList();
        var units = CreateAiAttackDeployments(w, city, officers, cap, Array.Empty<SiegeEngineType>());
        units.RemoveAll(u => u.TroopType is TroopType.Siege or TroopType.Engineer);
        int strength = units.Sum(u => u.TroopCount);
        int grain = (strength * 5 + 99) / 100 * 3;
        return strength >= 600 && budget.RecruitmentFood >= grain ? new(city, units, strength, grain) : null;
    }

    private void ScheduleJointOffensive(WorldState w, FactionData f, List<CommandResult> results)
    {
        int actor = f.Id;
        if (_commandResolver == null || AiNationalPlanning.Current(w, f) is not { Emergency: false } plan ||
            plan.RegroupUntil > QuestRules.Date(w) || HasMilitaryCommitment(w, actor)) return;
        var policy = FactionPolicyRules.Resolve(w, actor);
        if (policy.Foreign == ForeignPolicy.Peaceful || policy.Domestic == DomesticPolicy.Recovery) return;
        var balance = new BalanceOfPower(w);
        var bases = w.Cities.Where(c => c.OwnerFactionId == actor).ToList();
        var fronts = bases.SelectMany(c => c.ConnectedCityIds.Distinct().Select(id => (City: c, Target: id)))
            .GroupBy(x => x.Target).Where(g => g.Count() >= 2);
        List<Column>? best = null;
        CityData? objective = null;
        int bestScore = int.MinValue;
        foreach (var front in fronts.OrderBy(g => g.Key))
        {
            var target = w.GetCity(front.Key);
            if (target == null || target.OwnerFactionId <= 0 || target.OwnerFactionId == actor ||
                !w.CanFactionViewCity(actor, target.Id) || HasActiveDiplomacyBlock(w, actor, target.OwnerFactionId) ||
                HasOutgoingPact(w, actor, target.OwnerFactionId) || AiStrategicMemory.Avoid(w, f, target) ||
                w.ActiveBattleCampaigns.Any(b => b.Stage != CampaignStage.Resolved &&
                    (b.SourceCityId == target.Id || b.TargetCityId == target.Id))) continue;
            var columns = front.Select(x => GatherColumn(w, x.City, target, policy, balance)).OfType<Column>()
                .OrderByDescending(x => x.Strength).ThenBy(x => x.City.Id).Take(3).ToList();
            if (columns.Count < 2 || columns[0].Strength >= AiSiegeAssessment.DesiredForce(target)) continue;
            for (int count = 2; count <= columns.Count; count++)
            {
                var force = columns.Take(count).OrderByDescending(x => x.City.OfficerIds.Count > 1).ToList();
                int strength = force.Sum(x => x.Strength);
                if (strength <= target.Troops) continue;
                force = EquipJointForce(force, target);
                int score = AiSiegeAssessment.Score(w, force[0].City, target, force.SelectMany(x => x.Units).ToList(),
                    force.Select(c => c.Support).ToList(), force.Sum(c => c.Grain));
                if (score <= 0) continue;
                score += (plan.TargetId == target.Id ? 160 : 0) + balance.TargetScore(actor, target)
                    + (balance.Size(target.OwnerFactionId) == 1 ? 80 : 0) - 30 * count;
                if (score > bestScore) { best = force; objective = target; bestScore = score; }
                break;
            }
        }
        if (best == null || objective == null) return;
        var issued = new List<PendingCommandData>();
        var messages = new List<CommandResult>();
        foreach (var part in best)
        {
            var result = _commandResolver.Execute(new CommandRequest
            {
                Type = CommandType.Attack, ActorFactionId = actor, SourceCityId = part.City.Id,
                TargetCityId = objective.Id, FoodToSend = part.Grain, TroopsToSend = part.Strength,
                BattleSupport = part.Support,
                OfficerIds = part.Units.Select(u => u.OfficerId).ToList(), AttackOfficerDeployments = part.Units
            });
            if (!result.Success)
            {
                foreach (var prior in issued) AiPlayerCampaignSupportRules.WithdrawPendingAttack(w, prior);
                return;
            }
            var order = w.PendingCommands.Single(c => c.Type == CommandType.Attack && c.SourceCityId == part.City.Id);
            order.JointDefenderId = objective.OwnerFactionId;
            order.JointSourceCount = best.Count;
            issued.Add(order);
            messages.Add(result);
        }
        f.Preparation = null;
        results.AddRange(messages);
    }
}
