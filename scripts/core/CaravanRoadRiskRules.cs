using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public enum CaravanRoadRiskLevel
{
    Safe,
    Low,
    Medium,
    High
}

public sealed class CaravanRoadRiskAssessment
{
    public CaravanRoadRiskLevel Level { get; init; }
    public RoadTerrain Terrain { get; init; }
    public int BorderThreats { get; init; }
    public int Score { get; init; }
    public int EncounterChancePercent { get; init; }
}

public sealed class CaravanAmbushResolution
{
    public CaravanRoadRiskAssessment Risk { get; init; } = new();
    public bool EncounteredBandits { get; init; }
    public bool HasEscort { get; init; }
    // The first road-risk slice resolves this small field engagement at month end.
    // Keeping it explicit lets a later standalone battle scene consume the same data.
    public bool FieldBattleResolved { get; init; }
    public bool EscortWon { get; init; }
    public int TroopLossPercent { get; init; }
    public int CargoLossPercent { get; init; }
}

public static class CaravanRoadRiskRules
{
    public const int DefenseSafetyThreshold = 45;
    public const int LoyaltySafetyThreshold = 65;
    public const int MinimumEscortTroops = 100;

    public static int EscortShortfall(int troops) => Math.Max(0, MinimumEscortTroops - troops);

    // Preserve the player's draft and add only the missing escort, in the order shown in the dialog.
    internal static bool TryFillEscort(CityData city, TroopAllocationData draft)
    {
        var missing = EscortShortfall(draft.Total);
        if (missing == 0 || city.GetTotalTroops() < MinimumEscortTroops) return false;

        int Fill(int selected, int stock)
        {
            var added = Math.Min(missing, Math.Max(0, stock - selected));
            missing -= added;
            return selected + added;
        }

        draft.Infantry = Fill(draft.Infantry, city.InfantryTroops);
        draft.Spearman = Fill(draft.Spearman, city.SpearmanTroops);
        draft.Cavalry = Fill(draft.Cavalry, city.CavalryTroops);
        draft.Archer = Fill(draft.Archer, city.ArcherTroops);
        draft.Crossbow = Fill(draft.Crossbow, city.CrossbowTroops);
        draft.Siege = Fill(draft.Siege, city.EngineerTroops);
        return true;
    }

    public static CaravanRoadRiskAssessment Assess(WorldState world, CityData sourceCity, CityData targetCity)
    {
        var sourceWeakness = GetCityWeakness(sourceCity);
        var targetWeakness = GetCityWeakness(targetCity);
        var terrain = sourceCity.RoadTerrains.GetValueOrDefault(targetCity.Id);
        var terrainCost = terrain switch
        {
            RoadTerrain.River => 6,
            RoadTerrain.Mountain => 12,
            RoadTerrain.Sea => 18,
            _ => 0
        };
        var owner = sourceCity.OwnerFactionId;
        var threats = sourceCity.ConnectedCityIds.Concat(targetCity.ConnectedCityIds)
            .Where(id => id != sourceCity.Id && id != targetCity.Id)
            .Select(id => world.GetCity(id)?.OwnerFactionId ?? 0).Distinct()
            .Count(id => id > 0 && id != owner && !CommandDiplomacyRules.HasActiveDiplomacyBlock(world, owner, id));
        var score = (sourceWeakness + targetWeakness) / 2 + terrainCost + Math.Min(2, threats) * 10;
        var level = score switch
        {
            <= 0 => CaravanRoadRiskLevel.Safe,
            <= 15 => CaravanRoadRiskLevel.Low,
            <= 35 => CaravanRoadRiskLevel.Medium,
            _ => CaravanRoadRiskLevel.High
        };
        var encounterChance = level switch
        {
            CaravanRoadRiskLevel.Safe => 0,
            CaravanRoadRiskLevel.Low => 10,
            CaravanRoadRiskLevel.Medium => 30,
            _ => 60
        };
        return new CaravanRoadRiskAssessment
        {
            Terrain = terrain,
            BorderThreats = threats,
            Level = level,
            Score = score,
            EncounterChancePercent = encounterChance
        };
    }

    public static CaravanAmbushResolution Resolve(
        WorldState world,
        CityData sourceCity,
        CityData targetCity,
        TroopAllocationData escort,
        int cargoValue,
        bool forceEncounterForDebug = false)
    {
        var risk = Assess(world, sourceCity, targetCity);
        var hasEscort = EscortShortfall(escort.Total) == 0;
        if (cargoValue <= 0 || (risk.EncounterChancePercent <= 0 && !forceEncounterForDebug))
        {
            return new CaravanAmbushResolution { Risk = risk, HasEscort = hasEscort };
        }

        var random = new Random(HashCode.Combine(
            world.RandomSeed,
            world.Year,
            world.Month,
            sourceCity.Id,
            targetCity.Id,
            cargoValue,
            escort.Total,
            451));
        if (!forceEncounterForDebug && random.Next(100) >= risk.EncounterChancePercent)
        {
            return new CaravanAmbushResolution { Risk = risk, HasEscort = hasEscort };
        }

        if (!hasEscort)
        {
            return new CaravanAmbushResolution
            {
                Risk = risk,
                EncounteredBandits = true,
                HasEscort = false,
                CargoLossPercent = risk.Level == CaravanRoadRiskLevel.High ? 50 : 35
            };
        }

        var banditStrength = 120 + risk.Score * 12 + Math.Min(280, cargoValue / 30);
        var escortStrength = escort.Total + random.Next(0, 81);
        var escortWon = escortStrength >= banditStrength;
        return new CaravanAmbushResolution
        {
            Risk = risk,
            EncounteredBandits = true,
            HasEscort = true,
            FieldBattleResolved = true,
            EscortWon = escortWon,
            TroopLossPercent = escortWon ? 8 : 25,
            CargoLossPercent = escortWon ? 0 : 40
        };
    }

    public static int ApplyLoss(int amount, int lossPercent) =>
        Math.Max(0, amount - (int)Math.Ceiling(Math.Max(0, amount) * Math.Clamp(lossPercent, 0, 100) / 100.0));

    public static TroopAllocationData ApplyTroopLoss(TroopAllocationData allocation, int lossPercent) => new()
    {
        Infantry = ApplyLoss(allocation.Infantry, lossPercent),
        Spearman = ApplyLoss(allocation.Spearman, lossPercent),
        Cavalry = ApplyLoss(allocation.Cavalry, lossPercent),
        Archer = ApplyLoss(allocation.Archer, lossPercent),
        Crossbow = ApplyLoss(allocation.Crossbow, lossPercent),
        Siege = ApplyLoss(allocation.Siege, lossPercent)
    };

    private static int GetCityWeakness(CityData city) =>
        Math.Max(0, DefenseSafetyThreshold - city.Defense) +
        Math.Max(0, LoyaltySafetyThreshold - city.Loyalty);
}
