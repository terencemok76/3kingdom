using System.Collections.Generic;

namespace ThreeKingdom.Data;

public enum PrefectAuthorizationType
{
    None = 0,
    Half = 1,
    Full = 2,
    Direction = 3
}

public enum CityDevelopmentDirection
{
    Balanced, Agriculture, Commerce, Horses, Resources, Workshop, Fortress, Logistics
}

public enum RoadTerrain { Plain, River, Mountain, Sea }

public class CityResourceDepositData
{
    public StrategicResourceType Type { get; set; }
    // Output before the assigned officer's monthly work bonus.
    public int MonthlyYield { get; set; }
    // Non-renewable reserves are reduced by extraction. Wood is regenerated
    // monthly up to MaxReserve by ResourceRules.
    public int RemainingReserve { get; set; }
    public int MaxReserve { get; set; }
    // Every completed survey reduces the chance and size of any later vein.
    // This keeps a rich geological region valuable without becoming infinite.
    public int SurveyAttempts { get; set; }
    // True only for a resource point discovered through an empty-city survey;
    // authored and fallback scenario deposits do not consume discovery slots.
    public bool IsDiscoveredBySurvey { get; set; }
}

public record CityStartingBonus(int Farm, int Commercial, int Defense);

// The opening stocks and completed work travel with a mid-month save. Other
// changes (including movements and recruitment) are reflected in closing stocks.
public sealed class CityEconomyMonth
{
    public int FactionId { get; init; }
    public int Gold { get; init; }
    public int Food { get; init; }
    public int Horses { get; init; }
    public int Wood { get; init; }
    public int Metal { get; init; }
    public int Stone { get; init; }
    public int Parts { get; init; }
    public int GoldSpent { get; set; }
    public int WoodProduced { get; set; }
    public int MetalProduced { get; set; }
    public int StoneProduced { get; set; }
    public int WoodUsed { get; set; }
    public int MetalUsed { get; set; }
    public int StoneUsed { get; set; }

    internal static CityEconomyMonth Open(CityData city) => new()
    {
        FactionId = city.OwnerFactionId, Gold = city.Gold, Food = city.Food, Horses = city.Horses,
        Wood = city.Wood, Metal = city.Metal, Stone = city.Stone, Parts = city.Parts
    };
}

public class CityData
{
    public Dictionary<int, RoadTerrain> RoadTerrains { get; set; } = new();
    public CityStartingBonus? StartingBonus { get; set; }
    public bool Raided { get; set; }
    public List<ThreeKingdom.Core.MarketTrade> PendingMarketTrades { get; set; } = new();
    private int _troops;

    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameZhHant { get; set; } = string.Empty;
    private int _ownerFactionId;
    internal System.Action<int>? OwnershipChanged { get; set; }
    public int OwnerFactionId
    {
        get => _ownerFactionId;
        set
        {
            if (_ownerFactionId == value) return;
            _ownerFactionId = value;
            OwnershipChanged?.Invoke(value);
            if (EconomyMonth != null && EconomyMonth.FactionId != value)
            {
                EconomyMonth = CityEconomyMonth.Open(this);
                PartsProducedThisMonth = PartsUsedThisMonth = 0;
            }
        }
    }

    public CityEconomyMonth? EconomyMonth { get; set; }
    internal CityEconomyMonth CurrentEconomyMonth => EconomyMonth ??= CityEconomyMonth.Open(this);

    public int LastConquerorFactionId { get; set; }
    public int LastConquestMonth { get; set; } = -1;

    internal void Capture(int factionId, int year, int month)
    {
        OwnerFactionId = LastConquerorFactionId = factionId;
        LastConquestMonth = year * 12 + month;
    }
    // Used only before a city discovers its first strategic resource point.
    // It prevents repeated empty-ground surveys from becoming an infinite roll.
    public int UndiscoveredResourceSurveyAttempts { get; set; }
    public int Gold { get; set; }
    public int Food { get; set; }
    public int Horses { get; set; }
    public int Metal { get; set; }
    public int Wood { get; set; }
    public int Stone { get; set; }
    public int Parts { get; set; }
    public int PartsProgress { get; set; }
    public int PartsActivityFactionId { get; set; }
    public int PartsProducedThisMonth { get; set; }
    public int PartsUsedThisMonth { get; set; }
    public int FoodStorageCapacity { get; set; }
    public int HorseStorageCapacity { get; set; }
    public int MetalStorageCapacity { get; set; }
    public int WoodStorageCapacity { get; set; }
    public int StoneStorageCapacity { get; set; }
    public int MerchantFoodStock { get; set; }
    public int MerchantHorseStock { get; set; }
    public int MerchantMetalStock { get; set; }
    public int MerchantWoodStock { get; set; }
    public int MerchantStoneStock { get; set; }
    public int MerchantPartsStock { get; set; }
    public Dictionary<ThreeKingdom.Core.MarketProductType, string> MarketPriceReasons { get; set; } = new();
    public Dictionary<ThreeKingdom.Core.MarketProductType, ThreeKingdom.Core.MarketPriceFactors> MarketPriceFactors { get; set; } = new();
    public int CommerceBonusPercent { get; set; }
    public Dictionary<ThreeKingdom.Core.MarketProductType, int> MerchantPurchaseLimits { get; set; } = new();
    public bool MarketInitialized { get; set; }
    // A missing field (new scenario or legacy save) differs from a saved absence.
    private bool? _hasMerchant;
    internal bool HasMerchantSnapshot => _hasMerchant.HasValue;
    public bool HasMerchant
    {
        get => _hasMerchant ?? false;
        set => _hasMerchant = value;
    }
    // A strategic-map snapshot of the city event resolved in the current month.
    // Store the enum name to keep save data independent from the rule namespace.
    public string CurrentMonthlyEventType { get; set; } = string.Empty;
    public int CurrentMonthlyEventYear { get; set; }
    public int CurrentMonthlyEventMonth { get; set; }
    public int PreviousFoodBuyPrice { get; set; }
    public int PreviousHorseBuyPrice { get; set; }
    public int PreviousMetalBuyPrice { get; set; }
    public int LastFoodBuyPrice { get; set; }
    public int LastHorseBuyPrice { get; set; }
    public int LastMetalBuyPrice { get; set; }
    public int PreviousWoodBuyPrice { get; set; }
    public int PreviousStoneBuyPrice { get; set; }
    public int PreviousPartsBuyPrice { get; set; }
    public int LastWoodBuyPrice { get; set; }
    public int LastStoneBuyPrice { get; set; }
    public int LastPartsBuyPrice { get; set; }
    public int Population { get; set; }

    // Shared map and siege artwork tiers. No effect on income or combat strength.
    public int VisualTier(bool courtSeat) =>
        courtSeat || NameZhHant?.Trim() == "洛陽" || Name?.Trim() == "洛陽" || NameEn?.Trim() == "Luoyang"
            ? 4
            : Population switch { >= 80000 => 3, >= 45000 => 2, >= 25000 => 1, _ => 0 };

    public int BowWorkshopLevel { get; set; }
    public int BowWorkshopProgress { get; set; }
    public int MarketLevel { get; set; }
    public int MarketProgress { get; set; }
    public int SiegeWorkshopLevel { get; set; }
    public int SiegeWorkshopProgress { get; set; }
    public int HorsePastureLevel { get; set; }
    public int HorsePastureProgress { get; set; }
    public int ResourceDepotLevel { get; set; }
    public int ResourceDepotProgress { get; set; }
    public int GranaryHealth { get; set; } = 100;
    public int HorseStableHealth { get; set; } = 100;
    public int ResourceDepotHealth { get; set; } = 100;
    public int GranaryLevel { get; set; }
    public int GranaryProgress { get; set; }
    public int HorseStableLevel { get; set; }
    public int HorseStableProgress { get; set; }
    public int RamCount { get; set; }
    public int RamProgress { get; set; }
    public int CatapultCount { get; set; }
    public int CatapultProgress { get; set; }
    public int LadderCount { get; set; }
    public int LadderProgress { get; set; }
    public int SupplyCartCount { get; set; }
    public int SupplyCartProgress { get; set; }
    public bool HasBowWorkshop
    {
        get => BowWorkshopLevel > 0;
        set
        {
            if (value && BowWorkshopLevel <= 0)
            {
                BowWorkshopLevel = 1;
            }
            else if (!value)
            {
                BowWorkshopLevel = 0;
            }
        }
    }

    public bool HasSiegeWorkshop
    {
        get => SiegeWorkshopLevel > 0;
        set
        {
            if (value && SiegeWorkshopLevel <= 0)
            {
                SiegeWorkshopLevel = 1;
            }
            else if (!value)
            {
                SiegeWorkshopLevel = 0;
            }
        }
    }
    public int InfantryTroops { get; set; }
    public int SpearmanTroops { get; set; }
    public int CavalryTroops { get; set; }
    public int ArcherTroops { get; set; }
    public int CrossbowTroops { get; set; }
    // Serialized name is retained for existing scenarios and saves; its game
    // meaning is now engineering personnel rather than a combat troop type.
    [System.Text.Json.Serialization.JsonPropertyName("siegeTroops")]
    public int EngineerTroops { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public int SiegeTroops
    {
        get => EngineerTroops;
        set => EngineerTroops = value;
    }
    public int Troops
    {
        get
        {
            var total = GetTotalTroops();
            return total > 0 ? total : _troops;
        }
        set
        {
            _troops = value < 0 ? 0 : value;
        }
    }

    // Phase 1 city development attributes (kept with requested naming)
    public int Farm { get; set; }
    public int Commercial { get; set; }
    public int Defense { get; set; }
    public int DisasterPrevention { get; set; }
    public int Loyalty { get; set; }
    public int LastDevelopYear { get; set; } = -1;
    public int LastDevelopMonth { get; set; } = -1;
    public int LastRecruitYear { get; set; } = -1;
    public int LastRecruitMonth { get; set; } = -1;
    public int LastSearchYear { get; set; } = -1;
    public int LastSearchMonth { get; set; } = -1;
    public int LastCivilReliefYear { get; set; } = -1;
    public int LastCivilReliefMonth { get; set; } = -1;
    private PrefectAuthorizationType _prefectAuthorizationType;
    public PrefectAuthorizationType PrefectAuthorizationType
    {
        get => _prefectAuthorizationType;
        set => _prefectAuthorizationType = value == PrefectAuthorizationType.Direction ? PrefectAuthorizationType.Half : value;
    }
    public CityDevelopmentDirection DevelopmentDirection { get; set; } = CityDevelopmentDirection.Balanced;
    public InternalAffairsJobType PrefectPlanJobType { get; set; } = InternalAffairsJobType.Farm;
    public ConstructionProjectType PrefectPlanConstructionProjectType { get; set; } = ConstructionProjectType.None;
    public int PrefectPlanInvestedGold { get; set; }
    public int PrefectPlanTotalMonths { get; set; }
    public int PrefectPlanRemainingMonths { get; set; }
    public bool PrefectPlanIsPlayerDirected { get; set; }
    // Consecutive months a delegated task could not progress, persisted across saves.
    public int AuthorityBlockedMonths { get; set; }
    public int AuthorityBlockedLastYear { get; set; } = -1;
    public int AuthorityBlockedLastMonth { get; set; } = -1;
    public int AuthorityBlockedOwnerFactionId { get; set; }
    public string AuthorityBlockedPlanKey { get; set; } = string.Empty;
    public bool AuthorityBlockedNotified { get; set; }

    public List<CityResourceDepositData> ResourceDeposits { get; set; } = new();

    public List<int> OfficerIds { get; set; } = new();
    public List<int> ConnectedCityIds { get; set; } = new();
    public float MapX { get; set; }
    public float MapY { get; set; }

    public int GetTotalTroops()
    {
        return InfantryTroops + SpearmanTroops + CavalryTroops + ArcherTroops + CrossbowTroops + SiegeTroops;
    }

    public void EnsureTroopTypesInitialized()
    {
        if (GetTotalTroops() > 0 || _troops <= 0)
        {
            SyncLegacyTroops();
            return;
        }

        InfantryTroops = _troops;
        SyncLegacyTroops();
    }

    public void SyncLegacyTroops()
    {
        _troops = GetTotalTroops();
    }

    public int GetTroops(TroopType troopType)
    {
        return troopType switch
        {
            TroopType.Infantry => InfantryTroops,
            TroopType.Spearman => SpearmanTroops,
            TroopType.Cavalry => CavalryTroops,
            TroopType.Archer => ArcherTroops,
            TroopType.Crossbow => CrossbowTroops,
            TroopType.Engineer => EngineerTroops,
            _ => 0
        };
    }

    public void AddTroops(TroopType troopType, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        switch (troopType)
        {
            case TroopType.Infantry:
                InfantryTroops += amount;
                break;
            case TroopType.Spearman:
                SpearmanTroops += amount;
                break;
            case TroopType.Cavalry:
                CavalryTroops += amount;
                break;
            case TroopType.Archer:
                ArcherTroops += amount;
                break;
            case TroopType.Crossbow:
                CrossbowTroops += amount;
                break;
            case TroopType.Engineer:
                EngineerTroops += amount;
                break;
        }

        SyncLegacyTroops();
    }

    public void RemoveTroops(TroopType troopType, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        switch (troopType)
        {
            case TroopType.Infantry:
                InfantryTroops = System.Math.Max(0, InfantryTroops - amount);
                break;
            case TroopType.Spearman:
                SpearmanTroops = System.Math.Max(0, SpearmanTroops - amount);
                break;
            case TroopType.Cavalry:
                CavalryTroops = System.Math.Max(0, CavalryTroops - amount);
                break;
            case TroopType.Archer:
                ArcherTroops = System.Math.Max(0, ArcherTroops - amount);
                break;
            case TroopType.Crossbow:
                CrossbowTroops = System.Math.Max(0, CrossbowTroops - amount);
                break;
            case TroopType.Engineer:
                EngineerTroops = System.Math.Max(0, EngineerTroops - amount);
                break;
        }

        SyncLegacyTroops();
    }

    public void AddTroopAllocation(TroopAllocationData allocation)
    {
        InfantryTroops += allocation.Infantry;
        SpearmanTroops += allocation.Spearman;
        CavalryTroops += allocation.Cavalry;
        ArcherTroops += allocation.Archer;
        CrossbowTroops += allocation.Crossbow;
        SiegeTroops += allocation.Siege;
        SyncLegacyTroops();
    }

    public void RemoveTroopAllocation(TroopAllocationData allocation)
    {
        InfantryTroops = System.Math.Max(0, InfantryTroops - allocation.Infantry);
        SpearmanTroops = System.Math.Max(0, SpearmanTroops - allocation.Spearman);
        CavalryTroops = System.Math.Max(0, CavalryTroops - allocation.Cavalry);
        ArcherTroops = System.Math.Max(0, ArcherTroops - allocation.Archer);
        CrossbowTroops = System.Math.Max(0, CrossbowTroops - allocation.Crossbow);
        SiegeTroops = System.Math.Max(0, SiegeTroops - allocation.Siege);
        SyncLegacyTroops();
    }

    public int GetSiegeEngineCount(SiegeEngineType siegeEngineType)
    {
        return siegeEngineType switch
        {
            SiegeEngineType.Ram => RamCount,
            SiegeEngineType.Catapult => CatapultCount,
            SiegeEngineType.Ladder => LadderCount,
            _ => 0
        };
    }

    public int GetSiegeEngineProgress(SiegeEngineType siegeEngineType)
    {
        return siegeEngineType switch
        {
            SiegeEngineType.Ram => RamProgress,
            SiegeEngineType.Catapult => CatapultProgress,
            SiegeEngineType.Ladder => LadderProgress,
            _ => 0
        };
    }

    public void SetSiegeEngineProgress(SiegeEngineType siegeEngineType, int value)
    {
        switch (siegeEngineType)
        {
            case SiegeEngineType.Ram:
                RamProgress = System.Math.Max(0, value);
                break;
            case SiegeEngineType.Catapult:
                CatapultProgress = System.Math.Max(0, value);
                break;
            case SiegeEngineType.Ladder:
                LadderProgress = System.Math.Max(0, value);
                break;
        }
    }

    public void AddSiegeEngine(SiegeEngineType siegeEngineType, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        switch (siegeEngineType)
        {
            case SiegeEngineType.Ram:
                RamCount += amount;
                break;
            case SiegeEngineType.Catapult:
                CatapultCount += amount;
                break;
            case SiegeEngineType.Ladder:
                LadderCount += amount;
                break;
        }
    }

    public void RemoveSiegeEngine(SiegeEngineType siegeEngineType, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        switch (siegeEngineType)
        {
            case SiegeEngineType.Ram:
                RamCount = System.Math.Max(0, RamCount - amount);
                break;
            case SiegeEngineType.Catapult:
                CatapultCount = System.Math.Max(0, CatapultCount - amount);
                break;
            case SiegeEngineType.Ladder:
                LadderCount = System.Math.Max(0, LadderCount - amount);
                break;
        }
    }

    public void AddSiegeEngineAllocation(SiegeEngineAllocationData allocation)
    {
        SupplyCartCount += allocation.SupplyCart;
        RamCount += allocation.Ram;
        CatapultCount += allocation.Catapult;
        LadderCount += allocation.Ladder;
    }

    public void RemoveSiegeEngineAllocation(SiegeEngineAllocationData allocation)
    {
        SupplyCartCount = System.Math.Max(0, SupplyCartCount - allocation.SupplyCart);
        RamCount = System.Math.Max(0, RamCount - allocation.Ram);
        CatapultCount = System.Math.Max(0, CatapultCount - allocation.Catapult);
        LadderCount = System.Math.Max(0, LadderCount - allocation.Ladder);
    }

    public void ClearSiegeEngines()
    {
        RamCount = 0;
        RamProgress = 0;
        CatapultCount = 0;
        CatapultProgress = 0;
        LadderCount = 0;
        LadderProgress = 0;
        SupplyCartCount = 0;
        SupplyCartProgress = 0;
    }
}

