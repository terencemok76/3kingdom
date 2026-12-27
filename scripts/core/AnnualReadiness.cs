using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// A current-month projection. No troop quota or reservation survives a change of intelligence.
internal static class AnnualReadiness
{
    // Leave a buffer for events between planning cycles.
    internal const int RecruitmentFloor = StabilityForecast.LoyaltyGoal + 5;
    internal sealed record Stage(CityData Base, int GrainFloor, int Infantry, bool NeedsRam, bool Scouted);

    private enum Pause { Inactive, Direct, Partial, Governor, Orders }

    internal static Stage? Project(WorldState w, FactionData f, AnnualPlan plan) => Project(w, f, plan, out _);

    private static Stage? Project(WorldState w, FactionData f, AnnualPlan plan, out Pause reason)
    {
        reason = Pause.Inactive;
        if (plan.Year != w.Year || !f.IsPlayer || w.GetPendingSuccession(f.Id) != null ||
            plan.Military is not { } order || !CouncilMilitary.Attacking(order.Posture) ||
            CouncilMilitary.Check(w, f.Id, order) != CouncilMilitary.Status.Active ||
            w.GetCity(order.SourceId) is not { } home) return null;
        if (!PrefectSupply.Participates(w, f, home))
        {
            reason = home.PrefectAuthorizationType switch
            {
                PrefectAuthorizationType.Full => Pause.Governor,
                PrefectAuthorizationType.Half => Pause.Partial,
                _ => Pause.Direct
            };
            return null;
        }
        var pending = w.PendingCommands.Where(p => p.ActorFactionId == f.Id).ToArray();
        if (pending.Any(p => p.SourceCityId == home.Id && (p.Type == CommandType.Attack ||
            p.Type == CommandType.Move && !p.IsTraveling)))
        {
            reason = Pause.Orders;
            return null;
        }
        var policy = FactionPolicyRules.Resolve(w, f.Id, plan.Domestic, plan.Foreign);
        var e = CouncilSiege.Assess(w, f.Id, order, policy)!;
        int wave = order.Posture == MilitaryPosture.Offensive ? 500 : 250;
        int incoming = pending.Where(p => p.Type == CommandType.Move && p.TargetCityId == home.Id)
            .Sum(p => Math.Max(p.TroopsToSend, p.TroopAllocation.Total));
        int recruiting = pending.Where(p => p.Type == CommandType.Recruit && p.SourceCityId == home.Id)
            .Sum(p => p.TroopsToSend);
        int gap = e.Required is int required ? Math.Max(0, e.Reserve + required - home.Troops - incoming) : 0;
        int infantry = Math.Max(0, Math.Min(wave, gap) - recruiting);
        int floor = Math.Max(2500, policy.FoodReserve + (e.FoodNeeded ?? 0));
        floor = Math.Max(floor, TurnManager.MonthlyTroopUpkeep(home.Troops + incoming + recruiting + infantry) * 2);
        bool gearOnWay = pending.Any(p => p.Type == CommandType.Move && p.TargetCityId == home.Id &&
            (p.SiegeEngineAllocation.Ram > 0 || p.SiegeEngineAllocation.Ladder > 0 || p.SiegeEngineAllocation.Catapult > 0));
        return new(home, floor, infantry, e.Walls > 0 && !e.Equipment && !gearOnWay, e.Required.HasValue);
    }

    internal static CityData? Workshop(WorldState w, FactionData f, Stage stage)
    {
        if (!stage.NeedsRam) return null;
        var sites = w.Cities.Where(c => c.SiegeWorkshopLevel > 0 && PrefectSupply.Participates(w, f, c) &&
                (c == stage.Base || !AiConstructionRules.IsFrontlineCity(w, c)))
            .Select(c => (City: c, Legs: c == stage.Base ? 0 : PrefectSupply.SafeRoute(w, c, stage.Base).Legs))
            .Where(x => x.City == stage.Base || x.Legs > 0).ToArray();
        if (sites.Any(x => x.City.RamCount > 0 || w.InternalAffairsSchedules.Any(s => s.CityId == x.City.Id &&
            s.ConstructionProjectType == ConstructionProjectType.Ram &&
            s.State is InternalAffairsScheduleState.Active or InternalAffairsScheduleState.Paused))) return null;
        return sites.Where(x => x.City.Food >= 1800 && x.City.Defense >= 25 &&
                AiConstructionRules.CanStartManufacturing(x.City, ConstructionProjectType.Ram))
            .OrderBy(x => x.Legs).ThenByDescending(x => x.City.SiegeWorkshopLevel).ThenBy(x => x.City.Id)
            .Select(x => x.City).FirstOrDefault();
    }

    internal static string Summary(WorldState w, FactionData f, AnnualPlan plan, bool zh)
    {
        if (f.DomesticPolicy != plan.Domestic) return zh ? "內政已改，暫停集結" : "Policy changed · muster paused";
        if (Project(w, f, plan, out var reason) is not { } stage)
            return reason switch
            {
                Pause.Direct => zh ? "直轄，手動整備" : "Direct control · prepare manually",
                Pause.Partial => zh ? "半權，手動整備" : "Partial control · prepare manually",
                Pause.Governor => zh ? "無可用太守" : "Governor unavailable",
                Pause.Orders => zh ? "已有調動命令" : "Movement ordered",
                _ => zh ? "未自動集結" : "No automatic muster"
            };
        if (stage.Base.Food < stage.GrainFloor)
            return stage.GrainFloor > MarketRules.GetCapacity(stage.Base, MarketProductType.Food)
                ? zh ? "糧倉不足" : "Storage short" : zh ? "優先備糧" : "Stocking grain";
        if (!stage.Scouted) return zh ? "待偵察" : "Awaiting intel";
        if (stage.Infantry > 0) return zh ? "需補兵" : "Needs troops";
        if (stage.NeedsRam) return zh ? "需器械" : "Needs siege gear";
        return zh ? "待主公核兵" : "Review forces";
    }
}
