using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class AiController
{
    private sealed record Objective(int City, string Metric, int Target, int Deadline, int Priority);

    // Plan with the same public orders and officer availability checks as manual play.
    internal List<CommandResult> RunStoryPlanning(int id)
    {
        var results = new List<CommandResult>();
        if (_commandResolver is not { } resolver || _turnManager?.World is not { Mode: CampaignMode.Historical } w ||
            w.IsBattleResolutionPhase || w.GetFaction(id) is not { } faction ||
            faction.IsPlayer && !StoryExperience.Options(w).DelegateObjectives ||
            w.GetPendingSuccession(id) != null || w.GetOfficer(faction.RulerOfficerId) is not { } ruler) return results;

        int now = QuestRules.Date(w);
        var active = w.Quests.Where(q => q.FactionId == id && q.Status == QuestStatus.Active && q.Deadline > now &&
            (!EdictRules.IsOrder(q.Id) || EdictRules.Find(w, id, q.Id)?.Status == EdictStatus.Accepted)).ToArray();
        var targets = new List<Objective>();
        foreach (var q in active)
        {
            bool linked = StoryLinks.Source(q.Id) != null;
            bool edict = EdictRules.IsOrder(q.Id);
            if (!linked && !edict && FactionMissions.For(q.Id) == null) continue;
            // The introductory grain edict uses its ID as the metric.
            var metric = q.Metric ?? QuestRules.Spec(q.Id)?.Metric ?? DynamicEdicts.Key(q.Id);
            targets.Add(new(q.CityId, metric, q.Goal, q.Deadline, linked ? 0 : edict ? 1 : 2));
        }
        foreach (var d in w.StoryDevelopments.Where(d => d.Faction == id && d.Outcome == null))
        {
            // Stop planning when the original opportunity has passed, even if the branch never fired.
            var parent = w.StoryEvents.LastOrDefault(e => e.FactionId == id && e.EventId == d.Source);
            if (parent == null || parent.Occurrence != d.Occurrence || parent.CityId != d.City ||
                QuestRules.Spec(d.Link) is not { } task) continue;
            int due = StorySchedule.Date(parent) + task.Months;
            if (due > now) targets.Add(new(d.City, d.Metric, d.Goal, due, 0));
        }
        if (targets.Count == 0) return results;

        var policy = FactionPolicyRules.Resolve(w, id);
        int cushion = ruler.ActionPersonality switch
        {
            OfficerActionPersonality.Conservative => 2,
            OfficerActionPersonality.Cautious or OfficerActionPersonality.Calm => 1,
            OfficerActionPersonality.Bold or OfficerActionPersonality.Reckless => 0,
            _ => ruler.Temperament == OfficerTemperament.Pragmatic ? 1 : 0
        };
        bool Safe(CityData c) => c.OwnerFactionId == id && CityDisruption.Get(w, c) is { Besieged: false, Raided: false } &&
            !w.ActiveBattleCampaigns.Any(b => b.TargetCityId == c.Id && b.Stage != CampaignStage.Resolved && !b.IsCaravanEscortBattle) &&
            !(c.PrefectPlanIsPlayerDirected && c.PrefectPlanRemainingMonths > 0);
        bool Exposed(CityData c) => AiConstructionRules.IsFrontlineCity(w, c) &&
            (c.Troops < policy.Garrison || c.Defense < 25);
        (int Gold, int Food) Funds(CityData c, bool urgent)
        {
            var budget = CityBudget.Calculate(w, c, policy);
            int margin = urgent ? 0 : cushion;
            return (Math.Max(0, budget.FreeGold - policy.GoldReserve - 40 * margin),
                Math.Max(0, Math.Min(budget.RecruitmentFood, budget.FreeFood - StabilityForecast.FoodGoal) - 200 * margin));
        }
        var used = new HashSet<int>();
        // The resolver credits emergency aid before the introductory grain order.
        var grain = DynamicEdicts.Delivery(w, id) ?? active.FirstOrDefault(q => q.Id == EdictRules.Grain && q.Current < q.Goal)
            ?? active.FirstOrDefault(q => DynamicEdicts.Key(q.Id) == DynamicEdicts.Stock && w.ImperialCourt?.Granary < q.Goal);
        if (grain != null)
        {
            int gap = grain.Goal - (DynamicEdicts.Key(grain.Id) == DynamicEdicts.Stock ? w.ImperialCourt!.Granary : grain.Current);
            const DiplomacyActionType type = DiplomacyActionType.CourtGrain;
            int unit = CourtOfferingRules.Unit(type);
            int wanted = Math.Min(CourtOfferingRules.MaxUnits, (gap + unit - 1) / unit);
            foreach (var donor in w.Cities.Where(c => Safe(c) && !Exposed(c))
                .Select(c => (City: c, Units: Funds(c, grain.Deadline == now + 1).Food / unit))
                .Where(x => x.Units > 0).OrderByDescending(x => x.Units).ThenBy(x => x.City.Id))
            {
                int food = Math.Min(wanted, donor.Units) * unit;
                var city = donor.City;
                int officer = city.OfficerIds.Order().FirstOrDefault(n =>
                    CourtOfferingRules.Quote(w, id, city, n, type, 0, food, out _) == null);
                if (officer <= 0) continue;
                var order = resolver.Execute(new CommandRequest { ActorFactionId = id, SourceCityId = city.Id,
                    Type = CommandType.Diplomacy, DiplomacyActionType = type, FoodToSend = food, OfficerIds = [officer] });
                if (!order.Success) continue;
                results.Add(order);
                used.Add(city.Id);
                break;
            }
        }

        foreach (var target in targets.OrderBy(t => t.Deadline).ThenBy(t => t.Priority))
        {
            if (used.Contains(target.City) || w.GetCity(target.City) is not { } city || !Safe(city)) continue;
            var (gold, food) = Funds(city, target.Deadline == now + 1);
            var metric = target.Metric;
            if (Exposed(city) && metric is not ("defense" or "stability" or "troops")) continue;
            CommandResult? action = null;
            InternalAffairsJobType? job = metric switch
            {
                "farm" when city.Farm < target.Target => InternalAffairsJobType.Farm,
                "defense" when city.Defense < target.Target => InternalAffairsJobType.Defend,
                "commerce" when city.Commercial < target.Target => InternalAffairsJobType.Commercial,
                _ => null
            };
            if (job.HasValue && gold >= InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(job.Value, 1))
            {
                int officer = resolver.GetRecommendedInternalAffairsOfficerId(id, city.Id, job.Value);
                if (officer > 0) action = resolver.ScheduleInternalAffairs(id, city.Id, officer, job.Value, 1);
            }
            else if (metric == "stability" && StabilityForecast.For(w, id) is { Used: false, TooLate: false, LoyaltyGap: > 0 } risk)
            {
                int units = (risk.LoyaltyGap + 9) / 10;
                int cash = Math.Min(units, gold / CommandResolver.CivilReliefGoldPerTenLoyalty);
                int grainUnits = Math.Min(units - cash, food / CommandResolver.CivilReliefFoodPerTenLoyalty);
                int officer = GetAvailableOfficerIds(w, city).FirstOrDefault();
                if (officer > 0 && cash + grainUnits == units && risk.FoodGap == 0)
                    action = resolver.ExecuteCivilRelief(id, city.Id, officer, cash * CommandResolver.CivilReliefGoldPerTenLoyalty,
                        grainUnits * CommandResolver.CivilReliefFoodPerTenLoyalty);
            }
            else if (metric == "troops" && city.Troops < target.Target)
            {
                int count = Math.Min(target.Target - city.Troops, Math.Min(RecruitRules.AffordableInfantry(gold, food),
                    RecruitRules.GetMaxRecruitableCount(city, TroopType.Infantry)));
                int officer = GetAvailableOfficerIds(w, city).OrderByDescending(n => w.GetOfficer(n)!.Charm).FirstOrDefault();
                if (officer > 0 && count > 0 && city.Loyalty - RecruitRules.GetRecruitLoyaltyPenalty(count) >= StabilityForecast.LoyaltyGoal)
                    action = resolver.Execute(new CommandRequest { ActorFactionId = id, SourceCityId = city.Id,
                        Type = CommandType.Recruit, RecruitTroopType = TroopType.Infantry, TroopsToSend = count, OfficerIds = [officer] });
            }
            else if (metric == "horses" && city.HasMerchant && city.Horses < target.Target)
            {
                const MarketProductType horse = MarketProductType.Horse;
                int amount = Math.Min(target.Target - city.Horses, Math.Min(MarketRules.GetAvailableCapacity(city, horse),
                    Math.Min(MarketRules.GetMerchantStock(city, horse), gold / Math.Max(1, MarketRules.GetBuyUnitPrice(city, horse)))));
                if (amount > 0) action = resolver.Execute(new CommandRequest { ActorFactionId = id, SourceCityId = city.Id,
                    Type = CommandType.Merchant, MerchantTradeMode = MerchantTradeMode.BuyHorse, FoodToSend = amount });
            }
            if (action?.Success != true) continue;
            used.Add(city.Id);
            results.Add(action);
        }
        return results;
    }
}
