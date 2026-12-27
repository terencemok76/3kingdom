using System;
using System.Linq;
using ThreeKingdom.Data;
using D = ThreeKingdom.Data.CityDevelopmentDirection;
using J = ThreeKingdom.Data.InternalAffairsJobType;
using P = ThreeKingdom.Data.ConstructionProjectType;

namespace ThreeKingdom.Core;

internal static partial class AnnualPrefectRules
{
    // All inputs are on a 0–100 scale. Stable tie order keeps the UI and month-end in sync.
    private static Decision? Coordinate(WorldState w, CityData c, OfficerData governor, AnnualPlan plan,
        Decision? priority, Decision? farm, Decision? trade, Decision? defend, Func<J, bool> free)
    {
        bool focus = c.Id == plan.CityId;
        bool front = AiConstructionRules.IsFrontlineCity(w, c);
        int links = c.ConnectedCityIds.Count(id => w.GetCity(id)?.OwnerFactionId == c.OwnerFactionId);
        var cities = w.Cities.Where(x => x.OwnerFactionId == c.OwnerFactionId).ToArray();
        int Demand(Func<CityData, bool> shortfall) => 100 * cities.Count(shortfall) / Math.Max(1, cities.Length);
        var deposit = ResourceRules.GetPreferredDeposit(c);
        bool cautious = governor.ActionPersonality is OfficerActionPersonality.Cautious or OfficerActionPersonality.Conservative;
        int best = -1;
        Decision? choice = null;
        void Consider(Decision? option, int potential, int facilities, int location, int demand)
        {
            if (option == null) return;
            var d = option.Direction;
            bool military = d is D.Workshop or D.Fortress or D.Horses;
            int skill = option.Job is { } job
                ? InternalAffairsPlanningRules.ScoreInternalAffairsOfficer(governor, job) / 5 : governor.Leadership;
            skill += governor.ActionPersonality switch
            {
                OfficerActionPersonality.Cunning when d == D.Commerce => 20,
                OfficerActionPersonality.Bold or OfficerActionPersonality.Reckless when military => 20,
                OfficerActionPersonality.Calm when d is D.Resources or D.Logistics => 20,
                _ when cautious && d is D.Fortress or D.Agriculture => 20,
                _ => 0
            };
            int policy = focus ? (option == priority ? 100 : 0) : plan.Domestic switch
            {
                DomesticPolicy.Recovery => d == D.Agriculture ? 100 : d == D.Logistics ? 65 : 10,
                DomesticPolicy.Prosperity => d == D.Commerce ? 100 : d is D.Resources or D.Workshop ? 55 : 10,
                DomesticPolicy.Defense => d == D.Fortress ? 100 : d is D.Resources or D.Logistics ? 65 : 10,
                DomesticPolicy.Expansion => military ? 100 : d is D.Resources or D.Logistics ? 75 : 45,
                _ => 50
            };
            int score = Math.Clamp(potential, 0, 100) * (focus ? 15 : 30)
                + Math.Clamp(facilities, 0, 100) * (focus ? 10 : 20)
                + policy * (focus ? 50 : 20) + location * (focus ? 10 : 15)
                + Math.Clamp(skill, 0, 100) * 10 + demand * 5;
            if (plan.Division is { } pair && pair.PartnerId == c.Id && d == pair.Support &&
                w.GetCity(pair.LeadId)?.OwnerFactionId == c.OwnerFactionId && c.ConnectedCityIds.Contains(pair.LeadId))
                score += 1200;
            if (score <= best) return;
            best = score;
            choice = option;
        }
        if (focus) Consider(priority, 100, 50, 50, 100);
        else if (priority != null)
        {
            int assets = plan.Domestic switch
            {
                DomesticPolicy.Recovery => c.GranaryLevel * 30,
                DomesticPolicy.Prosperity => c.MarketLevel * 40,
                DomesticPolicy.Expansion => governor.Leadership,
                DomesticPolicy.Defense => 100 - c.Defense,
                _ => 100 - c.Loyalty
            };
            bool military = plan.Domestic is DomesticPolicy.Defense or DomesticPolicy.Expansion;
            Consider(priority, 100, assets, front == military ? 95 : 40, 100);
        }
        // A weak civil stat raises the value of improvement without suppressing productive industries.
        Consider(farm, Math.Max(c.Farm, 80 - c.Farm), c.GranaryLevel * 30, front ? 30 : 60, Demand(x => x.Food < 1800));
        Consider(trade, Math.Max(c.Commercial, 80 - c.Commercial) + (c.HasMerchant ? 10 : 0), c.MarketLevel * 40,
            Math.Min(100, 40 + links * 15), Demand(x => x.Gold < 700));
        if (c.Defense < 85)
            Consider(defend, 100 - c.Defense + (front ? 35 : 0), c.BowWorkshopLevel * 50,
                front ? 100 : 10, Demand(x => x.Defense < 55));

        void Build(D direction, P project, int potential, int assets, int location, int demand)
        {
            if (project == P.None || !free(J.Construction) || !CityDevelopmentDirectionRules.CanBuild(c, project) ||
                w.InternalAffairsSchedules.Any(s => s.CityId == c.Id && s.ConstructionProjectType == project &&
                    s.State is InternalAffairsScheduleState.Active or InternalAffairsScheduleState.Paused)) return;
            bool started = ConstructionRules.GetProjectValue(c, project) == 0 &&
                ConstructionRules.GetProjectProgress(c, project) > 0;
            Consider(new(direction, J.Construction, Project: project), started ? 100 : potential,
                started ? 100 : assets, location, demand);
        }
        if (c.MarketProgress > 0 || c.MarketLevel == 0 && c.Commercial >= 75)
            Build(D.Commerce, P.Market, c.Commercial, 50, 65, Demand(x => x.Gold < 700));
        if (c.GranaryLevel == 0 && c.GranaryProgress > 0 || CityDevelopmentDirectionRules.WantsStorage(c, MarketProductType.Food, P.Granary))
            Build(D.Agriculture, P.Granary, c.Farm, 80, 65, Demand(x => x.Food < 1800));
        if (links >= 2)
            Build(D.Logistics, CityDevelopmentDirectionRules.LogisticsTarget(c), Math.Min(100, links * 23),
                45, 100, Demand(x => x.Food < 1800));
        if (deposit != null)
        {
            int value = Math.Min(65, deposit.MonthlyYield * 4) + Math.Min(35, deposit.RemainingReserve / 20);
            int shortage = Demand(x => (deposit.Type switch
            {
                StrategicResourceType.Metal => x.Metal, StrategicResourceType.Wood => x.Wood, _ => x.Stone
            }) < 50);
            if (c.ResourceDepotLevel == 0 && c.ResourceDepotProgress > 0)
                Build(D.Resources, P.ResourceDepot, value, 90, 70, shortage);
            if (CityDevelopmentDirectionRules.HasExtractionCapacity(c))
            {
                if (free(J.Extraction))
                    Consider(new(D.Resources, J.Extraction), value, 35 + c.ResourceDepotLevel * 25, 65, shortage);
            }
            else Build(D.Resources, P.ResourceDepot, value, 90, 70, shortage);
        }
        if (c.Horses > 0 || c.HorsePastureLevel > 0 || c.HorsePastureProgress > 0)
        {
            var stable = c.HorseStableLevel == 0 && c.HorseStableProgress > 0 || c.HorseStableLevel < c.HorsePastureLevel ||
                CityDevelopmentDirectionRules.WantsStorage(c, MarketProductType.Horse, P.HorseStable);
            Build(D.Horses, stable ? P.HorseStable : P.HorsePasture, Math.Min(100, 25 + c.Horses / 4),
                30 * (c.HorsePastureLevel + c.HorseStableLevel), front ? 45 : 70, Demand(x => x.Horses < 100));
        }
        if (c.SiegeWorkshopLevel == 0 && (deposit?.Type == StrategicResourceType.Metal || c.SiegeWorkshopProgress > 0))
            Build(D.Workshop, P.SiegeWorkshop, 75, 45, front ? 30 : 65, Demand(x => x.RamCount == 0));
        if (c.SiegeWorkshopLevel > 0 && free(J.Manufacturing))
        {
            var request = AiConstructionRules.ChooseSiegeEquipmentPlan(w, c, w.GetFaction(c.OwnerFactionId));
            var equipment = request.IsValid ? request.ProjectType : P.Ram;
            var step = AiConstructionRules.ManufacturingStep(c, equipment);
            if (!AiConstructionRules.HasReadySiegeEquipment(c, equipment) &&
                !ConstructionRules.IsAtMaximumLevel(c, step) && AiConstructionRules.CanStartManufacturing(c, equipment))
                Consider(new(D.Workshop, J.Manufacturing, Project: step), 85, 50 + c.SiegeWorkshopLevel * 20,
                    front ? 45 : 80, Demand(x => !AiConstructionRules.HasReadySiegeEquipment(x, equipment)));
        }
        return choice;
    }
}
