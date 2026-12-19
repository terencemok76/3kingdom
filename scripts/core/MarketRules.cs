using System;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public enum MarketProductType
{
    Food,
    Horse,
    Metal,
    Wood,
    Stone,
    Parts
}

public readonly record struct MarketStorageLoss(int Food, int Horse, int Metal, int Wood, int Stone, int Parts = 0)
{
    public bool HasLoss => Food > 0 || Horse > 0 || Metal > 0 || Wood > 0 || Stone > 0 || Parts > 0;
}

public sealed record MarketTrade(int FactionId, MarketProductType Product, bool Sold, int Quantity, int Gold);
public sealed record MarketQuote(MarketProductType Product, int Previous, int Current, string ReasonKey);
public sealed record MarketPriceFactors(int BasePrice, int Supply, int Reserves, int Demand, int Disruption, int BeforeLimit);

// Player and AI use the same prices, capacity and merchant stock.
public static class MarketRules
{
    private const int BaseFoodStorageCapacity = 5000;
    private const int GranaryCapacityPerLevel = 5000;
    private const int BaseHorseStorageCapacity = 200;
    private const int HorseStableCapacityPerLevel = 200;
    private const int BaseRawResourceStorageCapacity = 500;
    private const int ResourceDepotCapacityPerLevel = 500;
    // Shared non-debug visibility for player and AI: own city or an active spy report.
    public static bool CanFactionViewMerchantInfo(WorldState world, int viewerFactionId, CityData city) =>
        world.CanFactionViewCity(viewerFactionId, city.Id);

    internal static MerchantTradeMode TradeMode(MarketProductType product, bool selling) => product switch
    {
        MarketProductType.Food => selling ? MerchantTradeMode.SellFood : MerchantTradeMode.BuyFood,
        MarketProductType.Horse => selling ? MerchantTradeMode.SellHorse : MerchantTradeMode.BuyHorse,
        MarketProductType.Metal => selling ? MerchantTradeMode.SellMetal : MerchantTradeMode.BuyMetal,
        MarketProductType.Wood => selling ? MerchantTradeMode.SellWood : MerchantTradeMode.BuyWood,
        MarketProductType.Stone => selling ? MerchantTradeMode.SellStone : MerchantTradeMode.BuyStone,
        MarketProductType.Parts => selling ? MerchantTradeMode.SellParts : MerchantTradeMode.BuyParts,
        _ => throw new ArgumentOutOfRangeException(nameof(product))
    };

    public static int GetTradeLotSize(MarketProductType product) => product switch
    {
        MarketProductType.Food => 100,
        MarketProductType.Parts => 1,
        _ => 10
    };

    public static int GetAmount(CityData city, MarketProductType product) => product switch
    {
        MarketProductType.Food => city.Food,
        MarketProductType.Horse => city.Horses,
        MarketProductType.Metal => city.Metal,
        MarketProductType.Wood => city.Wood,
        MarketProductType.Stone => city.Stone,
        MarketProductType.Parts => city.Parts,
        _ => 0
    };

    public static void SetAmount(CityData city, MarketProductType product, int value)
    {
        value = Math.Max(0, value);
        switch (product)
        {
            case MarketProductType.Food: city.Food = value; break;
            case MarketProductType.Horse: city.Horses = value; break;
            case MarketProductType.Metal: city.Metal = value; break;
            case MarketProductType.Wood: city.Wood = value; break;
            case MarketProductType.Stone: city.Stone = value; break;
            case MarketProductType.Parts: city.Parts = value; break;
        }
    }

    public static int GetCapacity(CityData city, MarketProductType product) => product switch
    {
        MarketProductType.Food => (city.FoodStorageCapacity > 0 ? city.FoodStorageCapacity : BaseFoodStorageCapacity) + StorageConditionRules.Bonus(city, ConstructionProjectType.Granary, GranaryCapacityPerLevel),
        MarketProductType.Horse => (city.HorseStorageCapacity > 0 ? city.HorseStorageCapacity : BaseHorseStorageCapacity) + StorageConditionRules.Bonus(city, ConstructionProjectType.HorseStable, HorseStableCapacityPerLevel),
        MarketProductType.Metal => (city.MetalStorageCapacity > 0 ? city.MetalStorageCapacity : BaseRawResourceStorageCapacity) + StorageConditionRules.Bonus(city, ConstructionProjectType.ResourceDepot, ResourceDepotCapacityPerLevel),
        MarketProductType.Wood => (city.WoodStorageCapacity > 0 ? city.WoodStorageCapacity : BaseRawResourceStorageCapacity) + StorageConditionRules.Bonus(city, ConstructionProjectType.ResourceDepot, ResourceDepotCapacityPerLevel),
        MarketProductType.Parts => ConstructionRules.GetMaximumLevel(ConstructionProjectType.Parts),
        MarketProductType.Stone => (city.StoneStorageCapacity > 0 ? city.StoneStorageCapacity : BaseRawResourceStorageCapacity) + StorageConditionRules.Bonus(city, ConstructionProjectType.ResourceDepot, ResourceDepotCapacityPerLevel),
        _ => 0
    };

    public static int GetMerchantStock(CityData city, MarketProductType product) => product switch
    {
        MarketProductType.Food => city.MerchantFoodStock,
        MarketProductType.Horse => city.MerchantHorseStock,
        MarketProductType.Metal => city.MerchantMetalStock,
        MarketProductType.Wood => city.MerchantWoodStock,
        MarketProductType.Stone => city.MerchantStoneStock,
        MarketProductType.Parts => city.MerchantPartsStock,
        _ => 0
    };

    // The strategic map can preview a newly created city's market without
    // mutating its lazy-initialized merchant state.
    public static int GetDisplayMerchantStock(CityData city, MarketProductType product) =>
        !city.HasMerchant
            ? 0
            : city.MarketInitialized
            ? GetMerchantStock(city, product)
            : GetBaseMerchantStock(city, product);

    public static void SetMerchantStock(CityData city, MarketProductType product, int value)
    {
        value = Math.Max(0, value);
        switch (product)
        {
            case MarketProductType.Food: city.MerchantFoodStock = value; break;
            case MarketProductType.Horse: city.MerchantHorseStock = value; break;
            case MarketProductType.Metal: city.MerchantMetalStock = value; break;
            case MarketProductType.Wood: city.MerchantWoodStock = value; break;
            case MarketProductType.Stone: city.MerchantStoneStock = value; break;
            case MarketProductType.Parts: city.MerchantPartsStock = value; break;
        }
    }

    public static void RefreshMonthlyMarket(CityData city, int supplyPercent = 100)
    {
        if (!city.HasMerchant)
        {
            return;
        }

        if (!city.MarketInitialized)
        {
            EnsureMarketInitialized(city, supplyPercent);
            return;
        }
        foreach (var product in Enum.GetValues<MarketProductType>())
        {
            SetPreviousBuyPrice(city, product, GetLastBuyPrice(city, product));
        }
        foreach (var product in Enum.GetValues<MarketProductType>())
        {
            var baseStock = GetBaseMerchantStock(city, product);
            var stock = GetMerchantStock(city, product);
            SetMerchantStock(city, product, stock + Math.Max(0, baseStock - stock) * supplyPercent / 100);
        }

        foreach (var product in Enum.GetValues<MarketProductType>())
        {
            PublishPrice(city, product, supplyPercent);
        }
    }

    public static void EnsureMarketInitialized(CityData city, int supplyPercent = 100)
    {
        if (!city.HasMerchant) return;
        if (city.MarketInitialized)
        {
            // Saves from before the cap still have this month's trade history.
            if (city.MerchantPurchaseLimits.Count == 0)
                foreach (var product in Enum.GetValues<MarketProductType>())
                    city.MerchantPurchaseLimits[product] = PurchaseLimit(city, product, supplyPercent);
            return;
        }

        foreach (var product in Enum.GetValues<MarketProductType>())
        {
            var baseStock = GetBaseMerchantStock(city, product);
            SetMerchantStock(city, product, baseStock * supplyPercent / 100);
        }

        city.MarketInitialized = true;
        foreach (var product in Enum.GetValues<MarketProductType>())
        {
            PublishPrice(city, product, supplyPercent);
        }
    }

    private static int GetBaseMerchantStock(CityData city, MarketProductType product)
    {
        var supply = Math.Max(GetTradeLotSize(product), GetCapacity(city, product) / 4 + city.Commercial * GetTradeLotSize(product) / 2);
        return supply * (100 + city.CommerceBonusPercent + FacilityBonus(city)) / 100;
    }

    internal static int FacilityBonus(CityData city) => city.MarketLevel > 0 ? 20 : 0;

    // Set once with the quote. Reselling goods to the city does not restore the allowance.
    private static int PurchaseLimit(CityData city, MarketProductType product, int supplyPercent) =>
        Math.Min(GetCapacity(city, product) * (100 + FacilityBonus(city)) / 200,
            GetBaseMerchantStock(city, product)) * supplyPercent / 100;

    public static int GetPurchaseLimit(CityData city, MarketProductType product) =>
        !city.HasMerchant ? 0 : city.MerchantPurchaseLimits.TryGetValue(product, out var limit)
            ? limit : PurchaseLimit(city, product, 100);

    public static int GetRemainingPurchases(CityData city, MarketProductType product)
    {
        var remaining = GetPurchaseLimit(city, product);
        foreach (var trade in city.PendingMarketTrades)
            if (trade.Sold && trade.Product == product)
                remaining = Math.Max(0, remaining - trade.Quantity);
        return remaining;
    }

    public static int GetMaxSale(CityData city, MarketProductType product) =>
        Math.Min(GetAmount(city, product), GetRemainingPurchases(city, product));

    private static (int Price, string Reason, MarketPriceFactors Factors) Quote(CityData city, MarketProductType product, int supplyPercent)
    {
        var basePrice = product switch
        {
            MarketProductType.Food => 10, MarketProductType.Horse => 20, MarketProductType.Metal => 30,
            MarketProductType.Wood => 12, MarketProductType.Stone => 16, MarketProductType.Parts => 54, _ => 10
        };
        var capacity = GetCapacity(city, product);
        var target = Math.Max(GetTradeLotSize(product), capacity / 4);
        var stock = GetDisplayMerchantStock(city, product);
        var supply = (int)Math.Clamp((long)(target - stock) * 60 / target, -25, 60);
        var fill = (long)GetAmount(city, product) * 100 / capacity;
        var reserves = fill < 20 ? 15 : fill >= 75 ? -12 : 0;
        var demand = product switch
        {
            MarketProductType.Food => Math.Min(25, city.Troops / 1000 * 5),
            MarketProductType.Horse => -Math.Min(25, city.HorsePastureLevel * 5),
            MarketProductType.Metal or MarketProductType.Wood or MarketProductType.Parts => Math.Min(15, city.SiegeWorkshopLevel * 5),
            _ => 0
        };
        var disruption = (100 - supplyPercent) / 2;
        var adjustment = supply + reserves + demand + disruption;
        var raw = Math.Max(2, basePrice * (100 + adjustment) / 100);
        var previous = GetLastBuyPrice(city, product);
        var limit = Math.Max(1, previous / 4);
        var price = previous > 0 ? Math.Clamp(raw, previous - limit, previous + limit) : raw;

        var reason = price != raw ? "limit" :
            disruption > 0 ? "disruption" :
            demand < 0 ? "pasture" :
            demand > 0 ? product == MarketProductType.Food ? "garrison" : "workshop" :
            reserves > 0 ? "low_reserves" : reserves < 0 ? "full_stores" :
            supply > 0 ? "low_supply" : supply < 0 ? "high_supply" : "balanced_supply";
        return (price, "ui.market_price_reason." + reason, new(basePrice, supply, reserves, demand, disruption, raw));
    }

    // Hold each posted quote until the next restock. Splitting a trade cannot move its price.
    private static void PublishPrice(CityData city, MarketProductType product, int supplyPercent)
    {
        var quote = Quote(city, product, supplyPercent);
        SetLastBuyPrice(city, product, quote.Price);
        city.MarketPriceReasons[product] = quote.Reason;
        city.MarketPriceFactors[product] = quote.Factors;
        city.MerchantPurchaseLimits[product] = PurchaseLimit(city, product, supplyPercent);
    }

    public static int GetBuyUnitPrice(CityData city, MarketProductType product) =>
        city.MarketInitialized && GetLastBuyPrice(city, product) is > 0 and var posted
            ? posted : Quote(city, product, 100).Price;

    public static int GetDisplayBuyUnitPrice(CityData city, MarketProductType product) => GetBuyUnitPrice(city, product);

    internal static int SellPrice(int buyPrice) => Math.Max(1, buyPrice * 80 / 100);
    public static int GetSellUnitPrice(CityData city, MarketProductType product) => SellPrice(GetBuyUnitPrice(city, product));
    public static int GetDisplaySellUnitPrice(CityData city, MarketProductType product) => SellPrice(GetDisplayBuyUnitPrice(city, product));
    public static int GetAvailableCapacity(CityData city, MarketProductType product) => Math.Max(0, GetCapacity(city, product) - GetAmount(city, product));

    // Capacity applies after monthly production, upkeep, and city events. This
    // keeps player and AI inventories on the same loss rule.
    public static MarketStorageLoss ApplyMonthlyStorageLoss(CityData city)
    {
        var food = TrimToCapacity(city, MarketProductType.Food);
        var horse = TrimToCapacity(city, MarketProductType.Horse);
        var metal = TrimToCapacity(city, MarketProductType.Metal);
        var wood = TrimToCapacity(city, MarketProductType.Wood);
        var stone = TrimToCapacity(city, MarketProductType.Stone);
        return new MarketStorageLoss(food, horse, metal, wood, stone, TrimToCapacity(city, MarketProductType.Parts));
    }

    private static int TrimToCapacity(CityData city, MarketProductType product)
    {
        var amount = GetAmount(city, product);
        var loss = Math.Max(0, amount - GetCapacity(city, product));
        if (loss > 0)
        {
            SetAmount(city, product, amount - loss);
        }

        return loss;
    }
    public static int GetPreviousBuyPrice(CityData city, MarketProductType product) => product switch
    {
        MarketProductType.Food => city.PreviousFoodBuyPrice,
        MarketProductType.Horse => city.PreviousHorseBuyPrice,
        MarketProductType.Metal => city.PreviousMetalBuyPrice,
        MarketProductType.Wood => city.PreviousWoodBuyPrice,
        MarketProductType.Parts => city.PreviousPartsBuyPrice,
        _ => city.PreviousStoneBuyPrice
    };

    public static string GetStatusKey(CityData city, MarketProductType product)
    {
        var stock = GetMerchantStock(city, product);
        var target = Math.Max(GetTradeLotSize(product), GetCapacity(city, product) / 4);
        return stock < target / 2 ? "ui.market_status.shortage" : stock > target * 3 / 2 ? "ui.market_status.surplus" : "ui.market_status.normal";
    }

    public static string GetDisplayStatusKey(CityData city, MarketProductType product)
    {
        var stock = GetDisplayMerchantStock(city, product);
        var target = Math.Max(GetTradeLotSize(product), GetCapacity(city, product) / 4);
        return stock < target / 2 ? "ui.market_status.shortage" : stock > target * 3 / 2 ? "ui.market_status.surplus" : "ui.market_status.normal";
    }

    public static string GetDisplayPriceReasonKey(CityData city, MarketProductType product) =>
        city.MarketInitialized && city.MarketPriceReasons.TryGetValue(product, out var reason)
            ? reason : Quote(city, product, 100).Reason;

    private static int GetLastBuyPrice(CityData city, MarketProductType product) => product switch
    {
        MarketProductType.Food => city.LastFoodBuyPrice,
        MarketProductType.Horse => city.LastHorseBuyPrice,
        MarketProductType.Metal => city.LastMetalBuyPrice,
        MarketProductType.Wood => city.LastWoodBuyPrice,
        MarketProductType.Parts => city.LastPartsBuyPrice,
        _ => city.LastStoneBuyPrice
    };

    private static void SetPreviousBuyPrice(CityData city, MarketProductType product, int value)
    {
        switch (product) { case MarketProductType.Food: city.PreviousFoodBuyPrice = value; break; case MarketProductType.Horse: city.PreviousHorseBuyPrice = value; break; case MarketProductType.Metal: city.PreviousMetalBuyPrice = value; break; case MarketProductType.Wood: city.PreviousWoodBuyPrice = value; break; case MarketProductType.Parts: city.PreviousPartsBuyPrice = value; break; default: city.PreviousStoneBuyPrice = value; break; }
    }

    private static void SetLastBuyPrice(CityData city, MarketProductType product, int value)
    {
        switch (product) { case MarketProductType.Food: city.LastFoodBuyPrice = value; break; case MarketProductType.Horse: city.LastHorseBuyPrice = value; break; case MarketProductType.Metal: city.LastMetalBuyPrice = value; break; case MarketProductType.Wood: city.LastWoodBuyPrice = value; break; case MarketProductType.Parts: city.LastPartsBuyPrice = value; break; default: city.LastStoneBuyPrice = value; break; }
    }
}
