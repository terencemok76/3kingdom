using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Orders already paid for are reflected in the city balance. Only deduct outstanding costs here.
internal readonly record struct CityBudget(int FreeGold, int FreeFood, int DiscretionaryGold, int RecruitmentFood)
{
    internal static (int Gold, int Food) AfterPendingOrders(WorldState world, CityData city)
    {
        var gold = city.Gold;
        var food = city.Food;
        foreach (var order in world.PendingCommands.Where(c => c.SourceCityId == city.Id &&
            c.ActorFactionId == city.OwnerFactionId && !c.IsTraveling))
        {
            if (order.Type == CommandType.Move ||
                order.Type == CommandType.Diplomacy && CourtOfferingRules.IsOffering(order.DiplomacyActionType))
            {
                gold -= order.GoldToSend;
                food -= order.FoodToSend;
            }
            if (order.Type == CommandType.Spy && order.SpyActionType == SpyActionType.RecruitCovertOfficer)
                gold -= 300;
            if (order.Type == CommandType.HireOfficer)
            {
                gold -= CommandResolver.HireOfficerGoldCost + order.GoldToSend;
                food -= order.FoodToSend;
            }
        }
        return (gold, food);
    }

    internal static CityBudget Calculate(WorldState world, CityData city, FactionPolicy policy)
    {
        // The month-end charges precede April tax and August harvest income.
        int Until(int month) => (month - world.Month + 11) % 12 + 1;
        var months = Until(4);
        var (gold, food) = AfterPendingOrders(world, city);
        var committed = 0;
        var scheduled = false;
        foreach (var job in world.InternalAffairsSchedules.Where(s => s.CityId == city.Id &&
            s.State == InternalAffairsScheduleState.Active))
        {
            scheduled |= job.IsAuthorizedPlan;
            var skip = job.SkipExecutionYear == world.Year && job.SkipExecutionMonth == world.Month;
            committed += InternalAffairsPlanningRules.GetInternalAffairsMonthlyGoldCost(job) *
                Math.Min(job.RemainingMonths, months - (skip ? 1 : 0));
        }
        if (!scheduled && city.PrefectPlanRemainingMonths > 0)
            committed += city.PrefectPlanInvestedGold * Math.Min(months, city.PrefectPlanRemainingMonths);

        var monthly = policy.Domestic switch
        {
            DomesticPolicy.Expansion => 40,
            DomesticPolicy.Prosperity => 80,
            DomesticPolicy.Recovery => 70,
            DomesticPolicy.Defense => 80,
            _ => 60
        };
        var discretionary = gold - policy.GoldReserve - Math.Max(committed, monthly * months);
        var foodFloor = Math.Max(policy.FoodReserve, TurnManager.MonthlyTroopUpkeep(city.Troops) * (Until(8) - 1));
        return new(Math.Max(0, gold - committed), Math.Max(0, food), Math.Max(0, discretionary), Math.Max(0, food - foodFloor));
    }

    internal int RecruitCount(CityData city)
    {
        // Replacing a depleted garrison may use reserves, but cannot spend a shipment or project funds.
        var shortage = Math.Max(0, BattleCampaignService.MinimumCityGarrison - city.Troops);
        var normal = RecruitRules.AffordableInfantry(DiscretionaryGold, RecruitmentFood);
        var urgent = Math.Min(shortage, RecruitRules.AffordableInfantry(FreeGold, Math.Max(0, FreeFood - 200)));
        return Math.Min(Math.Max(normal, urgent), Math.Min(200, RecruitRules.GetMaxRecruitableCount(city, TroopType.Infantry)));
    }

    internal static int PrefectMonths(WorldState world, CityData city, InternalAffairsJobType job,
        OfficerData? prefect, ConstructionProjectType project)
    {
        var requested = InternalAffairsPlanningRules.ChooseAuthorizedPlanDuration(city, job, prefect, project);
        if (requested == 1) return 1;
        var policy = FactionPolicyRules.Resolve(world, city.OwnerFactionId);
        var budget = Calculate(world, city, policy);
        var cost = InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(job, requested);
        // Keep the normal one-month affordability and interruption checks, including emergency repairs.
        return Math.Clamp((budget.FreeGold - policy.GoldReserve) / cost, 1, requested);
    }
}
