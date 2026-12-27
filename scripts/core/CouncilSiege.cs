using System;
using System.Linq;
using ThreeKingdom.Battle;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// A planning estimate for one objective, never a deployment or a battle result.
internal static class CouncilSiege
{
    internal const int Days = 10;
    internal enum Outlook { Unknown, Poor, Even, Favorable, Strong }
    internal enum Readiness { Hold, Scout, Prepare, Ready }
    internal sealed record Estimate(int Target, int Reserve, int Mobile, int Grain, int? Defenders, int? Walls,
        int? Required, int? FoodNeeded, int Flanks, int UnseenFlanks, int StrongestFlank, int FlankCity,
        int KnownSupport, int UnseenSupport, bool Equipment, Outlook Odds, Readiness State)
    {
        internal int TroopGap => Math.Max(0, (Required ?? 0) - Mobile);
        internal int FoodGap => Math.Max(0, (FoodNeeded ?? 0) - Grain);
    }

    internal sealed record Support(int CityId, int? Troops);

    internal static int Reserve(FactionPolicy policy, int strongest) => Math.Max(policy.Garrison, strongest / 2);

    internal static Support[] Reinforcements(WorldState w, int faction, CityData target) =>
        target.ConnectedCityIds.Distinct().Select(w.GetCity).OfType<CityData>()
            .Where(c => c.Id != target.Id && c.OwnerFactionId == target.OwnerFactionId)
            .Select(c => new Support(c.Id, w.CanFactionViewCity(faction, c.Id) ? c.Troops / 4 : null)).ToArray();

    internal static CityData[] Flanks(WorldState w, int faction, CityData home, int objective) =>
        home.ConnectedCityIds.Distinct().Select(w.GetCity).OfType<CityData>()
            .Where(c => c.Id != objective && c.OwnerFactionId > 0 && c.OwnerFactionId != faction &&
                !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, faction, c.OwnerFactionId)).ToArray();

    internal static Estimate? Assess(WorldState w, int faction, AnnualMilitaryPlan plan, FactionPolicy policy)
    {
        if (!CouncilMilitary.Attacking(plan.Posture) ||
            CouncilMilitary.Check(w, faction, plan) != CouncilMilitary.Status.Active) return null;
        var home = w.GetCity(plan.SourceId)!;
        var target = w.GetCity(plan.TargetId)!;
        var flanks = Flanks(w, faction, home, target.Id);
        var seen = flanks.Where(c => w.CanFactionViewCity(faction, c.Id)).OrderByDescending(c => c.Troops).ToArray();
        int strongest = seen.FirstOrDefault()?.Troops ?? 0;
        int reserve = Reserve(policy, strongest);
        int mobile = Math.Max(0, home.Troops - reserve);
        int grain = Math.Max(0, home.Food - policy.FoodReserve);
        bool equipment = home.RamCount > 0 || home.CatapultCount > 0 || home.LadderCount > 0;
        bool scouted = w.CanFactionViewCity(faction, target.Id);
        var allies = Reinforcements(w, faction, target);
        int support = allies.Sum(x => x.Troops ?? 0), unseen = allies.Count(x => x.Troops == null);
        // Parity benchmark. Equipment halves the wall surcharge. Nearby reserves are potential, not committed.
        int? required = scouted ? Math.Max(100, (int)Math.Ceiling(target.Troops *
            (1 + Math.Clamp(target.Defense, 0, 100) / (equipment ? 400d : 200d))) + support) : null;
        int? food = required is int n ? BattleSupplySystem.DailyFood(n) * Days : null;
        double ratio = mobile / (double)(required ?? 1);
        var odds = !scouted ? Outlook.Unknown : ratio < 0.85 ? Outlook.Poor :
            ratio < 1.15 ? Outlook.Even : ratio < 1.5 ? Outlook.Favorable : Outlook.Strong;
        var state = mobile == 0 || grain < BattleSupplySystem.DailyFood(100) * Days ? Readiness.Hold :
            !scouted ? Readiness.Scout : mobile < required || grain < food ? Readiness.Prepare : Readiness.Ready;
        return new(target.Id, reserve, mobile, grain, scouted ? target.Troops : null, scouted ? target.Defense : null,
            required, food, flanks.Length, flanks.Length - seen.Length, strongest, seen.FirstOrDefault()?.Id ?? 0,
            support, unseen, equipment, odds, state);
    }
}
