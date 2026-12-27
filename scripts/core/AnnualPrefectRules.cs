using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static partial class AnnualPrefectRules
{
    internal sealed record Decision(CityDevelopmentDirection Direction, InternalAffairsJobType? Job = null,
        int Infantry = 0, int ReliefGold = 0, int ReliefFood = 0,
        ConstructionProjectType Project = ConstructionProjectType.None)
    {
        internal bool IsOrder => Infantry > 0 || ReliefGold + ReliefFood > 0;
        internal static ConstructionProjectType ProjectFor(WorldState w, CityData c, InternalAffairsJobType job, Decision? choice) =>
            choice is { Project: not ConstructionProjectType.None } ? choice.Project :
            InternalAffairsPlanningRules.IsConstructionProjectJob(job) ? CityDevelopmentDirectionRules.ChooseConstruction(w, c) :
            ConstructionProjectType.None;
    }

    internal static AnnualPlan? Current(WorldState w, CityData c) =>
        w.GetFaction(c.OwnerFactionId) is { LastAnnualPlan: { } plan } f &&
        plan.Year == w.Year && plan.Domestic == f.DomesticPolicy ? plan : null;

    internal static string Preview(WorldState w, CityData c, AnnualPlan? plan, LocalizationService t)
    {
        var governor = c.OfficerIds.Select(w.GetOfficer).FirstOrDefault(o => o != null &&
            OfficerAppointmentRules.HasAppointment(o, OfficerAppointmentRules.Governor));
        if (governor == null) return t.IsTraditionalChinese ? "尚未任命太守" : "No governor";
        var decision = Decide(w, c, governor, plan);
        if (decision == null) return t.GetDirectionName(CityDevelopmentDirectionRules.Choose(w, c, plan?.Domestic));
        if (decision.Infantry > 0) return t.IsTraditionalChinese ? $"徵步兵 {decision.Infantry}" : $"Recruit {decision.Infantry} infantry";
        if (decision.ReliefGold > 0) return t.IsTraditionalChinese ? $"賑濟金 {decision.ReliefGold}" : $"Relief · {decision.ReliefGold} gold";
        if (decision.ReliefFood > 0) return t.IsTraditionalChinese ? $"賑濟糧 {decision.ReliefFood}" : $"Relief · {decision.ReliefFood} grain";
        string work = decision.Job == InternalAffairsJobType.WaterControl
            ? t.T("command.internal_affairs.disaster_prevention")
            : decision.Project != ConstructionProjectType.None
            ? t.T(CommandResolver.ProjectNameKey(decision.Project))
            : t.T("command.internal_affairs." + decision.Job.ToString()!.ToLowerInvariant());
        if (decision.Job == InternalAffairsJobType.Extraction && ResourceRules.GetPreferredDeposit(c) is { } deposit)
            work += " " + t.T("product." + deposit.Type.ToString().ToLowerInvariant());
        string direction = t.GetDirectionName(decision.Direction);
        return direction == work ? work : direction + " · " + work;
    }

    // A projection is also used by the council before adoption. Never reserve resources here.
    internal static Decision? Decide(WorldState w, CityData c, OfficerData? governor, AnnualPlan? plan)
    {
        if (plan == null || governor == null || governor.CityId != c.Id || !governor.IsAliveIn(w.Year) ||
            governor.CaptiveFactionId > 0 || governor.JailedCityId > 0 ||
            BattleCampaignService.IsOfficerCommitted(w, governor.Id) ||
            OfficerAvailabilityRules.IsTravelingWithLogistics(w, governor.Id)) return null;
        var repair = StorageConditionRules.PlanRepair(w, c);
        if (repair.Gather || repair.Project != ConstructionProjectType.None) return null;
        bool Free(InternalAffairsJobType job) => !w.InternalAffairsSchedules.Any(s =>
            s.CityId == c.Id && s.JobType == job && s.State is InternalAffairsScheduleState.Active or InternalAffairsScheduleState.Paused);
        Decision? Farm() => c.Farm < 100 && Free(InternalAffairsJobType.Farm)
            ? new(CityDevelopmentDirection.Agriculture, InternalAffairsJobType.Farm) : null;
        Decision? Trade() => c.Commercial < 100 && Free(InternalAffairsJobType.Commercial)
            ? new(CityDevelopmentDirection.Commerce, InternalAffairsJobType.Commercial) : null;
        Decision? Defend() => c.Defense < 100 && c.Stone >= 2 && Free(InternalAffairsJobType.Defend)
            ? new(CityDevelopmentDirection.Fortress, InternalAffairsJobType.Defend) : null;

        if (c.Food < 500) return Farm();
        if (c.Defense < 25) return Defend();
        if (c.Gold < CityDevelopmentDirectionRules.DevelopmentReserve) return Trade();
        if (c.Food < 1800) return Farm();
        bool national = plan.CityId == AnnualCouncil.Nationwide;
        int local = AnnualCouncil.Value(c, plan.Domestic);
        int gap = plan.Target - (national ? AnnualCouncil.NationalValue(
            w.Cities.Where(x => x.OwnerFactionId == c.OwnerFactionId), plan.Domestic) : local);
        bool focus = c.Id == plan.CityId;
        var policy = FactionPolicyRules.Resolve(w, c.OwnerFactionId, plan.Domestic, plan.Foreign);
        var budget = CityBudget.Calculate(w, c, policy);
        int cash = Math.Max(0, Math.Min(budget.DiscretionaryGold,
            budget.FreeGold - CityDevelopmentDirectionRules.DevelopmentReserve));
        int grain = budget.RecruitmentFood;
        var action = governor.ActionPersonality;
        bool cautious = action is OfficerActionPersonality.Cautious or OfficerActionPersonality.Conservative;
        int loyaltyFloor = StabilityForecast.LoyaltyGoal;
        if (plan.Military != null && w.GetFaction(c.OwnerFactionId) is { } faction &&
            w.GetPendingSuccession(faction.Id) == null && plan.Year == w.Year)
        {
            if (plan.Military.Posture == MilitaryPosture.Defend && AiConstructionRules.IsFrontlineCity(w, c) &&
                c.Defense < 65 && Defend() is { } fortify) return fortify;
            var stage = plan.Military.SourceId == c.Id || c.SiegeWorkshopLevel > 0
                ? AnnualReadiness.Project(w, faction, plan) : null;
            if (stage?.Base == c)
            {
                loyaltyFloor = AnnualReadiness.RecruitmentFloor;
                if (c.Loyalty < StabilityForecast.LoyaltyGoal && cash >= CommandResolver.CivilReliefGoldPerTenLoyalty)
                    return new(CityDevelopmentDirection.Balanced, ReliefGold: CommandResolver.CivilReliefGoldPerTenLoyalty);
                if (c.Food < stage.GrainFloor) return Farm();
                grain = Math.Min(grain, Math.Max(0, budget.FreeFood - stage.GrainFloor));
                if (stage.Infantry > 0 && c.Loyalty > loyaltyFloor)
                {
                    int recruits = Math.Min(Math.Min(stage.Infantry, cautious ? 200 : 300),
                        Math.Min(RecruitRules.AffordableInfantry(cash, grain),
                            RecruitRules.GetMaxRecruitableCount(c, TroopType.Infantry)));
                    recruits = Math.Min(recruits, (c.Loyalty - loyaltyFloor) * 100);
                    if (recruits > 0) return new(CityDevelopmentDirection.Fortress, Infantry: recruits);
                }
            }
            if (stage != null && c.SiegeWorkshopLevel > 0 && cash > 0 && Free(InternalAffairsJobType.Manufacturing) &&
                AnnualReadiness.Workshop(w, faction, stage) == c)
            {
                var step = AiConstructionRules.ManufacturingStep(c, ConstructionProjectType.Ram);
                if (!ConstructionRules.IsAtMaximumLevel(c, step))
                    return new(CityDevelopmentDirection.Workshop, InternalAffairsJobType.Manufacturing, Project: step);
            }
        }
        if (national && plan.Domestic == DomesticPolicy.Expansion)
            gap -= w.PendingCommands.Where(x => x.ActorFactionId == c.OwnerFactionId && x.Type == CommandType.Recruit)
                .Sum(x => x.TroopsToSend);
        if ((focus || national) && gap <= 0) return null;
        if (!focus)
        {
            // Supporting cities shore up local weaknesses before pursuing national priorities.
            if (c.Defense < (cautious ? 55 : 40) && Defend() is { } defense) return defense;
            if (grain == 0) return Farm();
            if (cash == 0) return Trade();
        }
        Decision? Priority()
        {
            switch (plan.Domestic)
            {
                case DomesticPolicy.Recovery: return Farm();
                case DomesticPolicy.Prosperity: return Trade();
                case DomesticPolicy.Defense:
                    if (c.Stone < 2 && ResourceRules.GetPreferredDeposit(c)?.Type == StrategicResourceType.Stone &&
                        CityDevelopmentDirectionRules.HasExtractionCapacity(c) && Free(InternalAffairsJobType.Extraction))
                        return new(CityDevelopmentDirection.Resources, InternalAffairsJobType.Extraction);
                    return Defend();
                case DomesticPolicy.Balanced:
                    if (cash >= CommandResolver.CivilReliefGoldPerTenLoyalty)
                        return new(CityDevelopmentDirection.Balanced, ReliefGold: CommandResolver.CivilReliefGoldPerTenLoyalty);
                    if (grain >= CommandResolver.CivilReliefFoodPerTenLoyalty)
                        return new(CityDevelopmentDirection.Balanced, ReliefFood: CommandResolver.CivilReliefFoodPerTenLoyalty);
                    return Trade() ?? Farm();
                case DomesticPolicy.Expansion:
                    int cap = cautious ? 200 : action is OfficerActionPersonality.Bold or OfficerActionPersonality.Reckless ? 500 : 300;
                    int count = Math.Min(Math.Min(gap, cap), Math.Min(RecruitRules.AffordableInfantry(cash, grain),
                        RecruitRules.GetMaxRecruitableCount(c, TroopType.Infantry)));
                    count = Math.Min(count, (c.Loyalty - loyaltyFloor) * 100);
                    if (count > 0) return new(CityDevelopmentDirection.Fortress, Infantry: count);
                    // Further farming cannot remove the loyalty constraint. Water works also raise loyalty.
                    if (c.Loyalty <= loyaltyFloor && c.DisasterPrevention < 100 &&
                        c.Wood >= 1 && c.Stone >= 2 && Free(InternalAffairsJobType.WaterControl))
                        return new(CityDevelopmentDirection.Balanced, InternalAffairsJobType.WaterControl);
                    return cash < RecruitRules.GetRecruitGoldCost(TroopType.Infantry, 100) ? Trade() : Farm();
                default: return null;
            }
        }
        bool contribute = national && AnnualMissions.NeedsWork(c, plan);
        if (contribute && plan.Objectives.FirstOrDefault(x => x.CityId == c.Id) is { } quota)
        {
            gap = Math.Min(gap, quota.Target - local);
            if (Priority() is { } work) return work;
        }
        return Coordinate(w, c, governor, plan, focus || contribute ? Priority() : null, Farm(), Trade(), Defend(), Free);
    }
}
