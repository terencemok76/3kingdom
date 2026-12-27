using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;
using P = ThreeKingdom.Data.ConstructionProjectType;
using M = ThreeKingdom.Core.MarketProductType;

namespace ThreeKingdom.Core;

// Forecast and dispatch share this read-only allocation pass. Actual cargo belongs to Move.
internal static class PrefectSupply
{
    internal enum Goods { Food, Gold, Wood, Metal, Stone, Horses, Ram, Infantry }
    internal sealed record Need(CityData City, Goods Item, int Gap, int Priority);
    internal sealed record Allocation(Need Need, CityData? Source, int Quantity, int Legs, bool Risk)
    {
        internal CommandRequest Order() => new()
        {
            ActorFactionId = Need.City.OwnerFactionId, Type = CommandType.Move,
            SourceCityId = Source!.Id, TargetCityId = Need.City.Id,
            HasTroopAllocation = Need.Item == Goods.Infantry,
            TroopsToSend = Need.Item == Goods.Infantry ? Quantity : 0,
            TroopAllocation = new() { Infantry = Need.Item == Goods.Infantry ? Quantity : 0 },
            FoodToSend = Need.Item == Goods.Food ? Quantity : 0,
            GoldToSend = Need.Item == Goods.Gold ? Quantity : 0,
            WoodToSend = Need.Item == Goods.Wood ? Quantity : 0,
            MetalToSend = Need.Item == Goods.Metal ? Quantity : 0,
            StoneToSend = Need.Item == Goods.Stone ? Quantity : 0,
            HorsesToSend = Need.Item == Goods.Horses ? Quantity : 0,
            SiegeEngineAllocation = new() { Ram = Need.Item == Goods.Ram ? Quantity : 0 }
        };

        internal string Describe(LocalizationService t)
        {
            bool zh = t.IsTraditionalChinese;
            string item = Need.Item switch
            {
                Goods.Gold => zh ? "金" : "Gold",
                Goods.Infantry => zh ? "步兵" : "Infantry",
                Goods.Ram => t.T(CommandResolver.ProjectNameKey(P.Ram)),
                _ => t.GetProductName(Product(Need.Item))
            };
            string target = t.GetCityName(Need.City);
            if (Source == null) return zh ? $"{target}　尚缺{item} {Need.Gap}" : $"{target} · Short {Need.Gap} {item}";
            return $"{t.GetCityName(Source)} → {target}　{item} {Quantity}/{Need.Gap}" +
                (zh ? $"　{Legs} 段" : $" · {Legs} legs") + (Risk ? zh ? "　低風險" : " · Low risk" : "");
        }
    }

    private static M Product(Goods item) => item switch
    {
        Goods.Food => M.Food, Goods.Horses => M.Horse, Goods.Wood => M.Wood,
        Goods.Metal => M.Metal, Goods.Stone => M.Stone, _ => throw new ArgumentOutOfRangeException(nameof(item))
    };

    internal static bool Participates(WorldState w, FactionData f, CityData c) =>
        c.PrefectAuthorizationType == PrefectAuthorizationType.Full && HasGovernor(w, f, c);

    internal static bool HasGovernor(WorldState w, FactionData f, CityData c) =>
        c.OwnerFactionId == f.Id &&
        c.OfficerIds.Select(w.GetOfficer).Any(o => o != null && o.CityId == c.Id && f.OfficerIds.Contains(o.Id) &&
            OfficerAppointmentRules.HasAppointment(o, OfficerAppointmentRules.Governor) &&
            o.IsAliveIn(w.Year) && o.CaptiveFactionId <= 0 && o.JailedCityId <= 0 &&
            !BattleCampaignService.IsOfficerCommitted(w, o.Id) && !OfficerAvailabilityRules.IsTravelingWithLogistics(w, o.Id));

    private static int Cargo(PendingCommandData p, Goods item) => item switch
    {
        Goods.Food => p.FoodToSend, Goods.Gold => p.GoldToSend, Goods.Wood => p.WoodToSend,
        Goods.Metal => p.MetalToSend, Goods.Stone => p.StoneToSend, Goods.Horses => p.HorsesToSend,
        Goods.Ram => p.SiegeEngineAllocation.Ram, _ => 0
    };

    internal static (int Legs, int Low) SafeRoute(WorldState w, CityData donor, CityData target)
    {
        var route = CaravanRouteRules.FindFriendlyRoute(w, donor.Id, target.Id, donor.OwnerFactionId);
        int low = 0;
        for (int i = 1; i < route.Count; i++)
        {
            var level = CaravanRoadRiskRules.Assess(w, w.GetCity(route[i - 1])!, w.GetCity(route[i])!).Level;
            if (level > CaravanRoadRiskLevel.Low) return (0, 0);
            if (level == CaravanRoadRiskLevel.Low) low++;
        }
        return (route.Count - 1, low);
    }

    internal static List<Allocation> Plan(WorldState w, FactionData f, AnnualPlan plan)
    {
        var result = new List<Allocation>();
        if (plan.Year != w.Year || !f.IsPlayer || w.GetPendingSuccession(f.Id) != null) return result;
        var cities = w.Cities.Where(c => Participates(w, f, c)).OrderBy(c => c.Id).ToArray();
        if (cities.Length < 2) return result;
        var policy = FactionPolicyRules.Resolve(w, f.Id, plan.Domestic, plan.Foreign);
        var stage = AnnualReadiness.Project(w, f, plan);
        var moves = w.PendingCommands.Where(p => p.ActorFactionId == f.Id && p.Type == CommandType.Move).ToArray();
        var needs = new List<Need>();
        var surplus = new Dictionary<(int, Goods), int>();
        bool national = plan.CityId == AnnualCouncil.Nationwide &&
            AnnualCouncil.NationalValue(w.Cities.Where(c => c.OwnerFactionId == f.Id), plan.Domestic) < plan.Target;
        foreach (var c in cities)
        {
            bool front = AiConstructionRules.IsFrontlineCity(w, c);
            bool priority = plan.CityId == c.Id || national && AnnualMissions.NeedsWork(c, plan);
            bool muster = stage?.Base == c;
            bool staging = muster || front || priority && plan.Domestic == DomesticPolicy.Expansion;
            var inbound = moves.Where(p => p.TargetCityId == c.Id).ToArray();
            var budget = CityBudget.Calculate(w, c, policy);
            int upkeep = TurnManager.MonthlyTroopUpkeep(c.Troops);
            int foodFloor = Math.Max(1800, Math.Max(policy.FoodReserve, upkeep * 2));
            if (muster) foodFloor = Math.Max(foodFloor, stage!.GrainFloor);
            int goldFloor = Math.Max(CityDevelopmentDirectionRules.DevelopmentReserve, policy.GoldReserve);
            void Balance(Goods item, int stock, int target, int spare, int rank)
            {
                if (item is not (Goods.Gold or Goods.Ram))
                    target = Math.Min(target, MarketRules.GetCapacity(c, Product(item)));
                int gap = target - stock - inbound.Sum(p => Cargo(p, item));
                if (gap > 0) needs.Add(new(c, item, gap, rank + (priority ? 5 : 0) + (front ? 3 : 0)));
                if (spare > 0 && gap <= 0 && !inbound.Any(p => Cargo(p, item) > 0))
                    surplus[(c.Id, item)] = spare;
            }
            Balance(Goods.Food, c.Food, staging ? Math.Max(2500, foodFloor) : foodFloor,
                Math.Min(1500, Math.Min(budget.RecruitmentFood, budget.FreeFood - Math.Max(2500, foodFloor))),
                c.Food < Math.Max(500, upkeep) ? 100 : muster ? 80 : 65);
            if (stage is { Infantry: > 0 } && stage.Base.Food >= stage.GrainFloor)
            {
                if (muster) needs.Add(new(c, Goods.Infantry, stage.Infantry, 73));
                else if (!front && c.Loyalty >= StabilityForecast.LoyaltyGoal && budget.RecruitmentFood > 0)
                {
                    int reserve = Math.Max(policy.Garrison, BattleCampaignService.MinimumCityGarrison);
                    int spare = Math.Min(c.InfantryTroops, c.Troops - reserve);
                    if (spare > 0) surplus[(c.Id, Goods.Infantry)] = spare;
                }
            }
            Balance(Goods.Gold, c.Gold, goldFloor,
                Math.Min(500, Math.Min(budget.DiscretionaryGold, budget.FreeGold - goldFloor)), c.Gold < 100 ? 90 : 45);
            Balance(Goods.Horses, c.Horses, staging && plan.Domestic == DomesticPolicy.Expansion ? 100 : 0,
                Math.Min(100, c.Horses - 150), 30);
            Balance(Goods.Ram, c.RamCount, muster ? (stage!.NeedsRam ? 1 : 0) :
                staging && plan.Domestic == DomesticPolicy.Expansion ? 1 : 0,
                !staging && c.SiegeWorkshopLevel > 0 ? Math.Min(1, c.RamCount) : 0, muster ? 74 : 55);

            var projects = w.InternalAffairsSchedules.Where(s => s.CityId == c.Id &&
                s.State is InternalAffairsScheduleState.Active or InternalAffairsScheduleState.Paused)
                .Select(s => s.ConstructionProjectType).Where(p => p != P.None).ToList();
            if (c.PrefectPlanRemainingMonths > 0 && c.PrefectPlanConstructionProjectType != P.None &&
                !projects.Contains(c.PrefectPlanConstructionProjectType)) projects.Add(c.PrefectPlanConstructionProjectType);
            if (c.SiegeWorkshopLevel > 0 && !projects.Any(ConstructionRules.IsSiegeEngineProject))
            {
                var request = AiConstructionRules.ChooseSiegeEquipmentPlan(w, c, f);
                var equipment = request.IsValid ? request.ProjectType : P.Ram;
                if (!AiConstructionRules.HasReadySiegeEquipment(c, equipment)) projects.Add(equipment);
            }
            var costs = projects.Select(p => StorageConditionRules.Cost(c, p)).ToArray();
            int wood = costs.Sum(x => x.Wood), metal = costs.Sum(x => x.Metal);
            int stone = costs.Sum(x => x.Stone) + (c.Defense < 55 || plan.Domestic == DomesticPolicy.Defense && priority ? 20 : 0);
            Balance(Goods.Wood, c.Wood, wood, Math.Min(100, c.Wood - wood - 60), 60);
            Balance(Goods.Metal, c.Metal, metal, Math.Min(100, c.Metal - metal - 45), 60);
            Balance(Goods.Stone, c.Stone, stone, Math.Min(100, c.Stone - stone - 35), c.Defense < 25 ? 80 : 60);
        }

        // Only a cash-starved emergency grain donor may also receive gold from a third city.
        var busy = w.PendingCommands.Where(p => p.ActorFactionId == f.Id &&
            (p.Type == CommandType.Attack || p.Type == CommandType.Move && !p.IsTraveling))
            .Select(p => p.SourceCityId).ToHashSet();
        var rescueDonors = new HashSet<int>();
        var routes = new Dictionary<(int, int), (int Legs, int Low)>();
        (int Legs, int Low) Route(CityData donor, CityData target)
        {
            var key = (donor.Id, target.Id);
            if (routes.TryGetValue(key, out var known)) return known;
            return routes[key] = SafeRoute(w, donor, target);
        }
        foreach (var need in needs.OrderByDescending(n => n.Priority).ThenBy(n => n.City.Id).ThenBy(n => n.Item))
        {
            var target = need.City;
            bool canReceive = !busy.Contains(target.Id) || need.Item == Goods.Gold && rescueDonors.Remove(target.Id);
            int shortfall = need.Item == Goods.Food ? TurnManager.MonthlyTroopUpkeep(target.Troops) - target.Food : 0;
            Allocation? best = null;
            int bestScore = int.MinValue;
            foreach (var donor in cities)
            {
                if (!canReceive || busy.Contains(donor.Id) || donor.Id == target.Id ||
                    !surplus.TryGetValue((donor.Id, need.Item), out int available) ||
                    donor.Food < 1800 || donor.Defense < 25 ||
                    StorageConditionRules.Facilities.Any(p => StorageConditionRules.Health(donor, p) < 100)) continue;
                var (legs, low) = Route(donor, target);
                if (legs <= 0) continue;
                int amount = Math.Min(available, need.Gap);
                // Grain-only transport costs no treasury funds. Keep all food and project reserves.
                bool immediate = legs == 1 && shortfall > 0 && amount >= shortfall;
                if (donor.Gold < CityDevelopmentDirectionRules.DevelopmentReserve && !immediate) continue;
                int score = amount * 100 / need.Gap + Specialty(donor, need.Item) - legs * 8 - low * 40;
                // A large, distant convoy cannot prevent this month's troop losses.
                if (immediate) score += 160;
                if (score <= bestScore) continue;
                bestScore = score;
                best = new(need, donor, amount, legs, low > 0);
            }
            result.Add(best ?? new(need, null, 0, 0, false));
            if (best == null) continue;
            if (shortfall > 0 && best.Legs == 1 && best.Quantity >= shortfall && best.Source!.Gold < 100)
                rescueDonors.Add(best.Source.Id);
            busy.Add(best.Source!.Id);
            busy.Add(target.Id);
        }
        return result;
    }

    private static int Specialty(CityData c, Goods item) => item switch
    {
        Goods.Food => c.Farm / 10 + c.GranaryLevel * 2,
        Goods.Gold => c.Commercial / 10 + c.MarketLevel * 8,
        Goods.Horses => c.HorsePastureLevel * 4,
        Goods.Ram => c.SiegeWorkshopLevel * 5,
        _ => c.ResourceDeposits.Any(d => d.RemainingReserve > 0 && d.MonthlyYield > 0 &&
            (d.Type, item) is (StrategicResourceType.Wood, Goods.Wood) or
                (StrategicResourceType.Stone, Goods.Stone) or (StrategicResourceType.Metal, Goods.Metal)) ? 20 : 0
    };
}
