using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class CourtSecurity
{
    internal const int Capacity = 3000;

    // Snapshot IDs depend on this order. Slot zero also identifies the legacy archer.
    private static readonly (TroopType Type, int Strength)[] Companies =
    {
        (TroopType.Archer, 500), (TroopType.Infantry, 800), (TroopType.Spearman, 600),
        (TroopType.Cavalry, 500), (TroopType.Crossbow, 400), (TroopType.Engineer, 200)
    };

    internal static int CompanyCount => Companies.Length;

    internal static (TroopType Type, int Count)[] Muster(int strength)
    {
        strength = Math.Clamp(strength, 0, Capacity);
        var units = Companies.Select(c => (c.Type, Count: c.Strength * strength / Capacity)).ToArray();
        int extra = strength - units.Sum(c => c.Count);
        foreach (int i in Enumerable.Range(0, units.Length)
            .OrderByDescending(i => Companies[i].Strength * strength % Capacity).Take(extra))
            units[i].Count++;
        return units;
    }
    internal static float DamageFactor(int defense) => 1f - Math.Clamp(defense, 0, 100) / 400f;
    internal static bool CanDefend(WorldState world, ActiveBattleCampaignData campaign) =>
        !campaign.IsCaravanEscortBattle && !campaign.SettlementCompleted &&
        world.ImperialCourt is { Emperor: not null, ImperialGuards: > 0 } court &&
        court.SeatCityId == campaign.TargetCityId &&
        world.GetCity(court.SeatCityId)?.OwnerFactionId == campaign.DefenderFactionId &&
        !world.ActiveBattleCampaigns.Any(other => other != campaign && other.TargetCityId == court.SeatCityId &&
            other.PalaceGuardInitial != null && !other.SettlementCompleted);

    internal static bool Deploy(WorldState world, ActiveBattleCampaignData campaign)
    {
        if (campaign.Stage != CampaignStage.CityBattle || campaign.PalaceGuardInitial != null ||
            !CanDefend(world, campaign)) return false;
        var court = world.ImperialCourt!;
        campaign.PalaceGuardInitial = Math.Min(Capacity, court.ImperialGuards);
        campaign.PalaceDefenseInitial = Math.Clamp(court.PalaceDefense, 0, 100);
        return true;
    }

    internal static void RecordDefense(WorldState world, ActiveBattleCampaignData campaign, int remaining)
    {
        if (campaign.PalaceGuardInitial is not int initial || campaign.Stage != CampaignStage.CityBattle ||
            campaign.SettlementCompleted || world.ImperialCourt is not { } court ||
            court.SeatCityId != campaign.TargetCityId) return;
        ApplyLosses(court, initial, campaign.PalaceDefenseInitial, remaining);
    }

    private static void ApplyLosses(ImperialCourtData court, int initial, int defense, int remaining)
    {
        court.ImperialGuards = Math.Clamp(remaining, 0, initial);
        int damage = (initial - court.ImperialGuards) / 100 + (court.ImperialGuards == 0 ? 20 : 0);
        court.PalaceDefense = Math.Min(court.PalaceDefense, Math.Max(0, defense - damage));
    }

    // Non-interactive campaigns only reach the palace after the city garrison breaks.
    internal static int ResolveBreach(WorldState world, int cityId, int attackers, CombatResult combat)
    {
        if (!combat.AttackerWon || world.ImperialCourt is not { Emperor: not null, ImperialGuards: > 0 } court ||
            court.SeatCityId != cityId || attackers <= combat.AttackerLosses) return 0;
        int initial = Math.Min(Capacity, court.ImperialGuards);
        int assault = attackers - combat.AttackerLosses;
        float factor = DamageFactor(court.PalaceDefense);
        int losses = Math.Clamp((int)Math.Floor(assault * factor), 1, initial);
        int resistance = (int)Math.Ceiling(initial / factor);
        combat.AttackerWon = assault > resistance;
        combat.AttackerLosses += Math.Min(assault, resistance);
        ApplyLosses(court, initial, court.PalaceDefense, initial - losses);
        return initial;
    }
    internal static string Level(int score) => score < 30 ? "palace.critical" :
        score < 70 ? "palace.alert" : "palace.secure";

    internal static bool InBattle(WorldState world) => world.ActiveBattleCampaigns.Any(c =>
        c.TargetCityId == world.ImperialCourt?.SeatCityId && c.Stage == CampaignStage.CityBattle &&
        !c.SettlementCompleted && c.PalaceGuardInitial != null);

    internal static PalaceReport? Assess(WorldState world, bool projectMonth = false)
    {
        if (world.ImperialCourt is not { Emperor: not null } court ||
            world.GetCity(court.SeatCityId) is not { } seat) return null;
        var threat = CityDisruption.Get(world, seat);
        bool protectedSeat = ImperialCourtRules.Protector(world) != null;
        int guards = Math.Clamp(court.ImperialGuards, 0, Capacity);
        int defense = Math.Clamp(court.PalaceDefense, 0, 100);
        int initialGuards = guards, initialDefense = defense;
        int loss = 0;
        // A live siege snapshot accounts for actual casualties, including across monthly pauses.
        if (projectMonth)
        {
            bool deployed = InBattle(world);
            // Project before Collect so the policy and reserve downgrade match the actual payment.
            var payment = CourtProtection.Preview(world);
            bool unpaid = court.Treasury + (payment?.Gold ?? 0) < court.MonthlyGoldCost;
            bool hungry = court.Granary + (payment?.Food ?? 0) < court.MonthlyFoodCost;
            int gaps = (unpaid ? 1 : 0) + (hungry ? 1 : 0);
            if (!deployed) guards = Math.Max(0, guards - 150 * gaps);
            int attack = threat.Besieged ? 600 : threat.Raided ? 200 : 0;
            if (attack > 0 && !deployed)
            {
                // Each hundred guards missing from the defense exposes another five points of palace damage.
                int exposed = Math.Max(0, attack - guards);
                defense -= attack / 50 + 5 * ((exposed + 99) / 100);
                guards = Math.Max(0, guards - attack);
            }
            else if (!deployed && protectedSeat && gaps == 0)
            {
                guards = Math.Min(Capacity, guards + 200);
                defense += 8;
            }
            else if (!deployed && !protectedSeat) defense -= 5;
            defense = Math.Clamp(defense, 0, 100);
            loss = Math.Clamp(court.Authority - gaps, 0, 2);
        }
        int score = Math.Max(0, guards / 60 + defense * 30 / 100 + (protectedSeat ? 20 : -15)
            - (threat.Besieged ? 35 : threat.Raided ? 15 : 0));
        return new(guards, defense, score, guards - initialGuards, defense - initialDefense, score < 30 ? loss : 0);
    }
}
