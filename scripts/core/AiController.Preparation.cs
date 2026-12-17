using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class AiController
{
    private static bool IsConsolidating(WorldState world, CityData city, FactionPolicy policy)
    {
        var elapsed = world.Year * 12 + world.Month - city.LastConquestMonth;
        var rest = policy.Domestic is DomesticPolicy.Recovery or DomesticPolicy.Defense ? 2 : 1;
        return city.LastConquerorFactionId == city.OwnerFactionId && elapsed >= 0 && elapsed <= rest;
    }

    private static int ExpansionCaution(FactionPolicy policy, CityBudget budget) =>
        (policy.Domestic switch
        {
            DomesticPolicy.Expansion => -75,
            DomesticPolicy.Defense => 150,
            DomesticPolicy.Recovery => 100,
            _ => 0
        }) + (budget.DiscretionaryGold == 0 || budget.RecruitmentFood == 0 ? 100 : 0);

    private readonly record struct PreparationGoal(CityData Base, CityData Target, int Troops, int Food, int Score);

    private static PreparationGoal? EvaluatePreparation(WorldState world, int actor, FactionPolicy policy,
        CityData? city, CityData? target, BalanceOfPower balance)
    {
        if (city == null || target == null || city.OwnerFactionId != actor || target.OwnerFactionId == actor ||
            city.OfficerIds.Count == 0 || city.Troops < policy.Garrison || IsConsolidating(world, city, policy) ||
            !city.ConnectedCityIds.Contains(target.Id) || HasActiveDiplomacyBlock(world, actor, target.OwnerFactionId) ||
            HasOutgoingPact(world, actor, target.OwnerFactionId)) return null;

        var budget = CityBudget.Calculate(world, city, policy);
        if (budget.FreeGold < policy.GoldReserve || budget.FreeFood < policy.FoodReserve / 2) return null;
        var visible = world.CanFactionViewCity(actor, target.Id);
        var caution = ExpansionCaution(policy, budget);
        var flanks = city.ConnectedCityIds.Select(world.GetCity).OfType<CityData>()
            .Where(c => c.Id != target.Id && c.OwnerFactionId > 0 && c.OwnerFactionId != actor &&
                !HasActiveDiplomacyBlock(world, actor, c.OwnerFactionId)).ToList();
        var reserve = Math.Max(policy.Garrison + balance.ExtraReserve(actor, city, target),
            flanks.Where(c => world.CanFactionViewCity(actor, c.Id))
            .Select(c => c.Troops / 2).DefaultIfEmpty().Max());
        var bonus = visible ? GetKnownResourceAttackBonus(world, actor, target) : 0;
        // Half stays home for small sorties. A known defender can require up to two thirds.
        var required = visible ? target.Troops + Math.Max(MinimumAttackTroopAdvantageThreshold,
            GetAttackTroopAdvantageThreshold(world, actor) + caution - bonus) + 1 : 0;
        var goal = Math.Max(reserve * 2, visible ? Math.Max(required + reserve, (3 * required + 1) / 2)
            : GetBlindAttackTroopThreshold(world, actor) + caution * 2 + flanks.Count * 100);
        var gap = Math.Max(0, goal - city.Troops);
        if (gap > (policy.Domestic == DomesticPolicy.Expansion ? 2400 : 1600)) return null;
        var score = (visible ? 150 - target.Defense : 0) + bonus - gap / 5 - flanks.Count * 60 +
            balance.TargetScore(actor, target);
        return new(city, target, goal, policy.FoodReserve + TurnManager.MonthlyTroopUpkeep(goal) * 2, score);
    }

    private static bool HasMilitaryCommitment(WorldState world, int actor) =>
        world.PendingCommands.Any(c => c.ActorFactionId == actor && c.Type == CommandType.Attack) ||
        world.ActiveBattleCampaigns.Any(c => c.Stage != CampaignStage.Resolved &&
            (c.AttackerFactionId == actor || c.DefenderFactionId == actor));

    private static PreparationGoal? CurrentPreparation(WorldState world, FactionData faction, FactionPolicy policy,
        BalanceOfPower balance)
    {
        if (faction.Preparation is not { } plan) return null;
        var month = world.Year * 12 + world.Month;
        var target = world.GetCity(plan.TargetCityId);
        var actor = faction.Id;
        if (!faction.IsPlayer && month >= plan.StartMonth && month - plan.StartMonth < 5 &&
            target?.OwnerFactionId == plan.TargetOwnerId &&
            !HasMilitaryCommitment(world, actor) &&
            EvaluatePreparation(world, actor, policy, world.GetCity(plan.SourceCityId), target, balance) is { } goal)
            return goal;

        faction.Preparation = null;
        faction.NextPreparationMonth = month + 1;
        return null;
    }

    private static void PlanPreparation(WorldState world, FactionData faction)
    {
        var actor = faction.Id;
        var month = world.Year * 12 + world.Month;
        var policy = FactionPolicyRules.Resolve(world, actor);
        var balance = new BalanceOfPower(world);
        if (CurrentPreparation(world, faction, policy, balance) != null || faction.IsPlayer ||
            month < faction.NextPreparationMonth || HasMilitaryCommitment(world, actor)) return;

        PreparationGoal? best = null;
        foreach (var city in world.Cities.Where(c => c.OwnerFactionId == actor).OrderBy(c => c.Id))
        foreach (var id in city.ConnectedCityIds.OrderBy(id => id))
        {
            var goal = EvaluatePreparation(world, actor, policy, city, world.GetCity(id), balance);
            if (goal is not { } candidate || (candidate.Troops <= city.Troops && city.Food >= policy.FoodReserve)) continue;
            if (best == null || candidate.Score > best.Value.Score) best = candidate;
        }
        if (best is { } chosen)
            faction.Preparation = new AiPreparationData
            {
                SourceCityId = chosen.Base.Id, TargetCityId = chosen.Target.Id,
                TargetOwnerId = chosen.Target.OwnerFactionId, StartMonth = month
            };
    }

    private static CommandRequest? PreparationShipment(WorldState world, CityData donor, FactionPolicy policy,
        PreparationGoal goal)
    {
        var actor = donor.OwnerFactionId;
        var city = goal.Base;
        if (AiConstructionRules.IsFrontlineCity(world, donor) || donor.Troops < policy.Garrison ||
            IsConsolidating(world, donor, policy) ||
            CaravanRouteRules.FindFriendlyRoute(world, donor.Id, city.Id, actor).Count == 0) return null;
        var incoming = world.PendingCommands.Where(c => c.ActorFactionId == actor && c.Type == CommandType.Move &&
            c.TargetCityId == city.Id).ToList();
        var budget = CityBudget.Calculate(world, donor, policy);
        var recruits = world.PendingCommands.Where(c => c.ActorFactionId == actor && c.Type == CommandType.Recruit &&
            c.SourceCityId == city.Id).Sum(c => c.TroopsToSend);
        var troops = Math.Clamp(goal.Troops - city.Troops - recruits - incoming.Sum(c => c.TroopsToSend), 0,
            Math.Min(800, donor.Troops - policy.Garrison));
        var food = Math.Clamp(Math.Min(goal.Food, MarketRules.GetCapacity(city, MarketProductType.Food)) -
            city.Food - incoming.Sum(c => c.FoodToSend), 0, Math.Min(800, budget.RecruitmentFood));
        if (troops == 0 && food == 0) return null;
        return new CommandRequest
        {
            Type = CommandType.Move, ActorFactionId = actor, SourceCityId = donor.Id, TargetCityId = city.Id,
            TroopsToSend = troops, FoodToSend = food
        };
    }
}
