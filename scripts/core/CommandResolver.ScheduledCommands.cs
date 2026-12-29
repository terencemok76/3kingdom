using static ThreeKingdom.Core.CommandOfficerAssignmentRules;
using static ThreeKingdom.Core.CommandDiplomacyRules;
using static ThreeKingdom.Core.OfficerItemRules;
using static ThreeKingdom.Core.CommandTroopAllocationRules;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class CommandResolver
{
    private CommandResult ScheduleDevelop(WorldState world, CityData city, CommandRequest request)
    {
        if (HasUsedDevelop(world, city))
        {
            return LocalizedResult(false, "cmd.develop.already_used", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        var assignedOfficer = GetSingleAvailableOfficer(world, city, request.OfficerIds);
        if (assignedOfficer == null)
        {
            return request.OfficerIds.Count == 0
                ? LocalizedResult(false, "cmd.develop.officer_required", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English))
                : LocalizedResult(false, "cmd.develop.officer_unavailable", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        if (city.Gold < DevelopGoldCost)
        {
            return LocalizedResult(false, "cmd.develop.not_enough_gold", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        city.Gold -= DevelopGoldCost;
        MarkDevelopUsed(world, city);
        MarkOfficerAssigned(world, assignedOfficer, CommandType.Develop);
        UpsertPendingCommand(world, new PendingCommandData
        {
            Type = CommandType.Develop,
            ActorFactionId = request.ActorFactionId,
            SourceCityId = city.Id,
            OfficerIds = new List<int> { assignedOfficer.Id }
        });

        return LocalizedResult(true, "cmd.develop.scheduled", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
    }

    private CommandResult ResolveDevelop(WorldState world, CityData city, PendingCommandData pendingCommand)
    {
        var loyaltyBoost = city.Loyalty >= 80 ? 2 : 1;
        city.Farm = ClampStat(city.Farm + (2 + loyaltyBoost));
        city.Commercial = ClampStat(city.Commercial + (2 + loyaltyBoost));
        city.Defense = ClampStat(city.Defense + 1);
        city.Loyalty = ClampStat(city.Loyalty + 1);

        return LocalizedResult(
            true,
            "cmd.develop.resolved",
            new object[] { GetCityName(city, GameLanguage.TraditionalChinese), 2 + loyaltyBoost, 2 + loyaltyBoost, 1, 1 },
            new object[] { GetCityName(city, GameLanguage.English), 2 + loyaltyBoost, 2 + loyaltyBoost, 1, 1 });
    }

    private CommandResult ScheduleRecruit(WorldState world, CityData city, CommandRequest request)
    {
        if (HasUsedRecruit(world, city))
        {
            return LocalizedResult(false, "cmd.recruit.already_used", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        var assignedOfficer = GetSingleAvailableOfficer(world, city, request.OfficerIds);
        if (assignedOfficer == null)
        {
            return request.OfficerIds.Count == 0
                ? LocalizedResult(false, "cmd.recruit.officer_required", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English))
                : LocalizedResult(false, "cmd.recruit.officer_unavailable", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        var recruitTroopType = request.RecruitTroopType;
        var requestedTroopCount = Math.Max(0, request.TroopsToSend);
        if (requestedTroopCount <= 0)
        {
            return LocalizedResult(false, "cmd.recruit.count_required", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        if (!CanRecruitTroopType(city, recruitTroopType))
        {
            return LocalizedResult(false, "cmd.recruit.requirement_not_met", new object[]
            {
                GetCityName(city, GameLanguage.TraditionalChinese),
                GetTroopTypeName(recruitTroopType, GameLanguage.TraditionalChinese)
            }, new object[]
            {
                GetCityName(city, GameLanguage.English),
                GetTroopTypeName(recruitTroopType, GameLanguage.English)
            });
        }

        var maxRecruitableTroops = RecruitRules.GetMaxRecruitableCount(city, recruitTroopType);
        if (requestedTroopCount > maxRecruitableTroops)
        {
            return LocalizedResult(false, "cmd.recruit.count_exceeds_max", new object[]
            {
                GetCityName(city, GameLanguage.TraditionalChinese),
                requestedTroopCount,
                maxRecruitableTroops
            }, new object[]
            {
                GetCityName(city, GameLanguage.English),
                requestedTroopCount,
                maxRecruitableTroops
            });
        }

        var recruitGoldCost = RecruitRules.GetRecruitGoldCost(recruitTroopType, requestedTroopCount);
        var recruitFoodCost = RecruitRules.GetRecruitFoodCost(recruitTroopType, requestedTroopCount);
        if (city.Gold < recruitGoldCost || city.Food < recruitFoodCost)
        {
            return LocalizedResult(false, "cmd.recruit.not_enough_resources", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        city.Gold -= recruitGoldCost;
        city.Food -= recruitFoodCost;
        MarkRecruitUsed(world, city);
        MarkOfficerAssigned(world, assignedOfficer, CommandType.Recruit);
        UpsertPendingCommand(world, new PendingCommandData
        {
            Type = CommandType.Recruit,
            GovernorId = request.GovernorId,
            ActorFactionId = request.ActorFactionId,
            SourceCityId = city.Id,
            TroopsToSend = requestedTroopCount,
            RecruitTroopType = recruitTroopType,
            OfficerIds = new List<int> { assignedOfficer.Id }
        });

        return LocalizedResult(true, "cmd.recruit.scheduled", new object[]
        {
            GetCityName(city, GameLanguage.TraditionalChinese),
            GetTroopTypeName(recruitTroopType, GameLanguage.TraditionalChinese),
            requestedTroopCount,
            recruitGoldCost,
            recruitFoodCost
        }, new object[]
        {
            GetCityName(city, GameLanguage.English),
            GetTroopTypeName(recruitTroopType, GameLanguage.English),
            requestedTroopCount,
            recruitGoldCost,
            recruitFoodCost
        });
    }

    internal static int RecruitCharm(WorldState world, OfficerData officer) =>
        GetEffectiveStat(world, officer, o => o.Charm, item => item.CharmBonus, OfficerProgressionStat.Charm);

    private CommandResult ResolveRecruit(WorldState world, CityData city, PendingCommandData pendingCommand)
    {
        var assignedOfficer = pendingCommand.OfficerIds.Count > 0 ? world.GetOfficer(pendingCommand.OfficerIds[0]) : null;
        var charm = assignedOfficer != null
            ? RecruitCharm(world, assignedOfficer)
            : GetAverageEffectiveStat(world, city, officer => officer.Charm, item => item.CharmBonus, OfficerProgressionStat.Charm);
        var requestedTroops = Math.Max(0, pendingCommand.TroopsToSend);
        var recruits = RecruitRules.CalculateRecruitResult(requestedTroops, charm, city.Loyalty, pendingCommand.RecruitTroopType, _random);
        if (pendingCommand.RecruitTroopType == TroopType.Cavalry)
        {
            recruits = Math.Min(recruits, city.Horses);
            city.Horses = Math.Max(0, city.Horses - recruits);
        }

        recruits = Math.Min(recruits, city.Population);
        city.AddTroops(pendingCommand.RecruitTroopType, recruits);
        city.Population = Math.Max(0, city.Population - recruits);
        var loyaltyPenalty = RecruitRules.GetRecruitLoyaltyPenalty(recruits);
        city.Loyalty = ClampStat(city.Loyalty - loyaltyPenalty);
        if (recruits > 0 && Governance.Record(world, pendingCommand.ActorFactionId, city.Id, pendingCommand.GovernorId) is { } governor)
        {
            governor.Recruits += recruits;
            Governance.Produced(governor, world.Month);
        }

        return LocalizedResult(
            true,
            "cmd.recruit.resolved",
            new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetTroopTypeName(pendingCommand.RecruitTroopType, GameLanguage.TraditionalChinese), recruits, loyaltyPenalty, requestedTroops },
            new object[] { GetCityName(city, GameLanguage.English), GetTroopTypeName(pendingCommand.RecruitTroopType, GameLanguage.English), recruits, loyaltyPenalty, requestedTroops });
    }

    private CommandResult ScheduleMove(WorldState world, CityData sourceCity, CommandRequest request)
    {
        if (!request.TargetCityId.HasValue)
        {
            return LocalizedResult(false, "cmd.move.target_required");
        }

        var targetCity = world.GetCity(request.TargetCityId.Value);
        if (targetCity == null)
        {
            return LocalizedResult(false, "cmd.target_city_not_found");
        }

        var routeCityIds = CaravanRouteRules.FindFriendlyRoute(world, sourceCity.Id, targetCity.Id, sourceCity.OwnerFactionId);
        if (routeCityIds.Count == 0)
        {
            return LocalizedResult(false, "cmd.target_city_not_connected");
        }

        if (targetCity.OwnerFactionId != sourceCity.OwnerFactionId)
        {
            return LocalizedResult(false, "cmd.move.must_be_same_faction");
        }

        if (!AreOfficerIdsAvailableForPendingOrder(world, request.OfficerIds))
        {
            return LocalizedResult(false, "cmd.move.officer_already_assigned", GetCityArgs(sourceCity, GameLanguage.TraditionalChinese), GetCityArgs(sourceCity, GameLanguage.English));
        }

        var selectedOfficerIds = GetMovableOfficerIds(sourceCity, request.OfficerIds);
        var selectedCaptiveOfficerIds = GetMovableCaptiveOfficerIds(world, sourceCity, request.CaptiveOfficerIds);
        var troopAllocation = request.HasTroopAllocation
            ? ClampTroopAllocationToCity(sourceCity, request.TroopAllocation)
            : CreateTroopAllocationFromTotal(sourceCity, request.TroopsToSend);
        var movableTroops = troopAllocation.Total;
        var movableGold = GetTransferAmount(request.GoldToSend, sourceCity.Gold);
        var movableFood = GetTransferAmount(request.FoodToSend, sourceCity.Food);
        var movableHorses = GetTransferAmount(request.HorsesToSend, sourceCity.Horses);
        var movableWood = GetTransferAmount(request.WoodToSend, sourceCity.Wood);
        var movableMetal = GetTransferAmount(request.MetalToSend, sourceCity.Metal);
        var movableStone = GetTransferAmount(request.StoneToSend, sourceCity.Stone);
        var movableParts = GetTransferAmount(request.PartsToSend, sourceCity.Parts);
        var movableSiegeEngines = new SiegeEngineAllocationData
        {
            SupplyCart = GetTransferAmount(request.SiegeEngineAllocation.SupplyCart, sourceCity.SupplyCartCount),
            Ram = GetTransferAmount(request.SiegeEngineAllocation.Ram, sourceCity.RamCount),
            Catapult = GetTransferAmount(request.SiegeEngineAllocation.Catapult, sourceCity.CatapultCount),
            Ladder = GetTransferAmount(request.SiegeEngineAllocation.Ladder, sourceCity.LadderCount)
        };

        if (movableTroops <= 0 && movableGold <= 0 && movableFood <= 0 && movableHorses <= 0 && movableWood <= 0 && movableMetal <= 0 && movableStone <= 0 && movableParts <= 0 && movableSiegeEngines.Total <= 0 && selectedOfficerIds.Count == 0 && selectedCaptiveOfficerIds.Count == 0)
        {
            return LocalizedResult(false, "cmd.move.nothing_to_move");
        }

        var cargoValue = movableGold + movableFood + movableHorses + movableWood + movableMetal + movableStone + movableParts + movableSiegeEngines.Total * 100;
        var forceCaravanAmbushForDebug = request.ForceCaravanAmbushForDebug && cargoValue > 0;
        MarkOfficersAssigned(world, selectedOfficerIds, CommandType.Move);
        UpsertPendingCommand(world, new PendingCommandData
        {
            Type = CommandType.Move,
            RepairAidProject = request.RepairAidProject,
            GovernorId = request.GovernorId,
            ActorFactionId = request.ActorFactionId,
            SourceCityId = sourceCity.Id,
            TargetCityId = targetCity.Id,
            TroopsToSend = movableTroops,
            TroopAllocation = troopAllocation,
            GoldToSend = movableGold,
            FoodToSend = movableFood,
            HorsesToSend = movableHorses,
            WoodToSend = movableWood,
            MetalToSend = movableMetal,
            StoneToSend = movableStone,
            PartsToSend = movableParts,
            ForceCaravanAmbushForDebug = forceCaravanAmbushForDebug,
            RouteCityIds = routeCityIds.Count > 2 ? routeCityIds : new List<int>(),
            SiegeEngineAllocation = movableSiegeEngines,
            OfficerIds = selectedOfficerIds,
            CaptiveOfficerIds = selectedCaptiveOfficerIds
        });

        var scheduleResult = LocalizedResult(
            true,
            "cmd.move.scheduled",
            new object[] { GetCityName(sourceCity, GameLanguage.TraditionalChinese), GetCityName(targetCity, GameLanguage.TraditionalChinese), BuildMoveTransferSummary(movableTroops, movableGold, movableFood, movableHorses, movableWood, movableMetal, movableStone, movableParts, movableSiegeEngines, GameLanguage.TraditionalChinese) },
            new object[] { GetCityName(sourceCity, GameLanguage.English), GetCityName(targetCity, GameLanguage.English), BuildMoveTransferSummary(movableTroops, movableGold, movableFood, movableHorses, movableWood, movableMetal, movableStone, movableParts, movableSiegeEngines, GameLanguage.English) });
        scheduleResult.IsLogisticsOrder = true;
        if (routeCityIds.Count <= 2)
        {
            AppendMoveCaravanRisk(scheduleResult, CaravanRoadRiskRules.Assess(world, sourceCity, targetCity), cargoValue > 0);
        }
        else
        {
            AppendMoveCaravanTravelTime(scheduleResult, routeCityIds.Count - 1);
        }
        if (forceCaravanAmbushForDebug)
        {
            world.ForceNextCaravanAmbushForDebug = false;
            AppendMoveCaravanDebugForced(scheduleResult);
        }
        return scheduleResult;
    }

    private string BuildMoveTransferSummary(int troops, int gold, int food, int horses, int wood, int metal, int stone, int partCount, SiegeEngineAllocationData siegeEngines, GameLanguage language)
    {
        var parts = new List<string>();
        void Add(string label, int amount)
        {
            if (amount > 0) parts.Add($"{label} {amount}");
        }

        Add(GetLocalizedText(language, "ui.troops"), troops);
        Add(GetLocalizedText(language, "ui.gold"), gold);
        Add(GetLocalizedText(language, "ui.food"), food);
        Add(GetLocalizedText(language, "ui.horse"), horses);
        Add(GetLocalizedText(language, "ui.wood"), wood);
        Add(GetLocalizedText(language, "ui.metal"), metal);
        Add(GetLocalizedText(language, "ui.stone"), stone);
        Add(GetLocalizedText(language, "ui.parts"), partCount);
        Add(GetLocalizedText(language, "ui.supply_cart"), siegeEngines.SupplyCart);
        Add(GetLocalizedText(language, "ui.ram"), siegeEngines.Ram);
        Add(GetLocalizedText(language, "ui.catapult"), siegeEngines.Catapult);
        Add(GetLocalizedText(language, "ui.ladder"), siegeEngines.Ladder);
        return parts.Count > 0
            ? string.Join(GetLocalizedText(language, "cmd.move.transfer_separator"), parts)
            : GetLocalizedText(language, "cmd.move.transfer_empty");
    }

    private string GetLocalizedText(GameLanguage language, string key) =>
        _localization?.TForLanguage(language, key) ?? key;

    private CommandResult ScheduleSearch(WorldState world, CityData city, CommandRequest request)
    {
        if (HasUsedSearch(world, city))
        {
            return LocalizedResult(false, "cmd.search.already_used", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        var assignedOfficer = GetSingleAvailableOfficer(world, city, request.OfficerIds);
        if (assignedOfficer == null)
        {
            return request.OfficerIds.Count == 0
                ? LocalizedResult(false, "cmd.search.officer_required", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English))
                : LocalizedResult(false, "cmd.search.officer_unavailable", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        MarkSearchUsed(world, city);
        MarkOfficerAssigned(world, assignedOfficer, CommandType.Search);
        UpsertPendingCommand(world, new PendingCommandData
        {
            Type = CommandType.Search,
            ActorFactionId = request.ActorFactionId,
            SourceCityId = city.Id,
            OfficerIds = new List<int> { assignedOfficer.Id }
        });

        return LocalizedResult(true, "cmd.search.scheduled", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
    }

    private CommandResult ResolveSearch(WorldState world, CityData city, PendingCommandData pendingCommand)
    {
        var assignedOfficer = pendingCommand.OfficerIds.Count > 0 ? world.GetOfficer(pendingCommand.OfficerIds[0]) : null;
        var intelligence = assignedOfficer != null
            ? GetEffectiveStat(world, assignedOfficer, officer => officer.Intelligence, item => item.IntelligenceBonus, OfficerProgressionStat.Intelligence)
            : GetAverageEffectiveStat(world, city, officer => officer.Intelligence, item => item.IntelligenceBonus, OfficerProgressionStat.Intelligence);
        var charm = assignedOfficer != null
            ? GetEffectiveStat(world, assignedOfficer, officer => officer.Charm, item => item.CharmBonus, OfficerProgressionStat.Charm)
            : GetAverageEffectiveStat(world, city, officer => officer.Charm, item => item.CharmBonus, OfficerProgressionStat.Charm);
        var chance = 0.25f + intelligence / 250.0f + charm / 300.0f;

        if (_random.NextDouble() > chance)
        {
            if (assignedOfficer != null)
            {
                OfficerProgressionRules.AwardStrategistExperience(assignedOfficer, 8);
            }
            return LocalizedResult(true, "cmd.search.nothing_found", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        var hiddenOfficer = TryFindDiscoverableOfficer(world, city.OwnerFactionId, city.Id);
        if (hiddenOfficer != null && _random.NextDouble() < 0.35)
        {
            RecruitFreeOfficerToCity(world, city, hiddenOfficer);
            if (assignedOfficer != null)
            {
                OfficerProgressionRules.AwardStrategistExperience(assignedOfficer, 18);
            }

            return LocalizedResult(
                true,
                "cmd.search.officer_joined",
                new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetOfficerDisplayName(hiddenOfficer, GameLanguage.TraditionalChinese) },
                new object[] { GetCityName(city, GameLanguage.English), GetOfficerDisplayName(hiddenOfficer, GameLanguage.English) });
        }

        var hiddenItem = TryFindDiscoverableItem(world, city.Id);
        if (hiddenItem != null && _random.NextDouble() < 0.45)
        {
            MoveItemToFactionInventory(hiddenItem, city.OwnerFactionId);
            if (assignedOfficer != null)
            {
                OfficerProgressionRules.AwardStrategistExperience(assignedOfficer, 15);
            }
            return LocalizedResult(
                true,
                "cmd.search.found_item",
                new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetItemDisplayName(hiddenItem, GameLanguage.TraditionalChinese) },
                new object[] { GetCityName(city, GameLanguage.English), GetItemDisplayName(hiddenItem, GameLanguage.English) });
        }

        if (_random.NextDouble() < 0.5)
        {
            var foundGold = 40 + _random.Next(0, 81);
            city.Gold += foundGold;
            if (assignedOfficer != null)
            {
                OfficerProgressionRules.AwardStrategistExperience(assignedOfficer, 12);
            }
            return LocalizedResult(
                true,
                "cmd.search.found_gold",
                new object[] { GetCityName(city, GameLanguage.TraditionalChinese), foundGold },
                new object[] { GetCityName(city, GameLanguage.English), foundGold });
        }

        var foundFood = 60 + _random.Next(0, 121);
        city.Food += foundFood;
        if (assignedOfficer != null)
        {
            OfficerProgressionRules.AwardStrategistExperience(assignedOfficer, 12);
        }
        return LocalizedResult(
            true,
            "cmd.search.found_food",
            new object[] { GetCityName(city, GameLanguage.TraditionalChinese), foundFood },
            new object[] { GetCityName(city, GameLanguage.English), foundFood });
    }

    private CommandResult ScheduleCivilRelief(WorldState world, CityData city, CommandRequest request)
    {
        if (HasUsedCivilRelief(world, city))
        {
            return LocalizedResult(false, "cmd.civil_relief.already_used", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        var assignedOfficer = GetSingleAvailableOfficer(world, city, request.OfficerIds);
        if (assignedOfficer == null)
        {
            return request.OfficerIds.Count == 0
                ? LocalizedResult(false, "cmd.civil_relief.officer_required", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English))
                : LocalizedResult(false, "cmd.civil_relief.officer_unavailable", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        if (request.GoldToSend <= 0 && request.FoodToSend <= 0)
        {
            return LocalizedResult(false, "cmd.civil_relief.empty");
        }

        if (request.GoldToSend < 0 || request.FoodToSend < 0 || city.Gold < request.GoldToSend || city.Food < request.FoodToSend)
        {
            return LocalizedResult(false, "cmd.civil_relief.not_enough_resources", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        var loyaltyGain = ReliefGain(request.GoldToSend, request.FoodToSend);
        if (loyaltyGain <= 0)
        {
            return LocalizedResult(false, "cmd.civil_relief.too_small");
        }

        city.Gold -= request.GoldToSend;
        city.Food -= request.FoodToSend;
        MarkCivilReliefUsed(world, city);
        MarkOfficerAssigned(world, assignedOfficer, CommandType.CivilRelief);
        UpsertPendingCommand(world, new PendingCommandData
        {
            Type = CommandType.CivilRelief,
            GovernorId = request.GovernorId,
            ActorFactionId = request.ActorFactionId,
            SourceCityId = city.Id,
            GoldToSend = request.GoldToSend,
            FoodToSend = request.FoodToSend,
            OfficerIds = new List<int> { assignedOfficer.Id }
        });

        return LocalizedResult(true, "cmd.civil_relief.scheduled", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
    }

    private CommandResult ResolveCivilRelief(WorldState world, CityData city, PendingCommandData pendingCommand)
    {
        var loyaltyGain = ReliefGain(pendingCommand.GoldToSend, pendingCommand.FoodToSend);
        int before = city.Loyalty;
        city.Loyalty = ClampStat(city.Loyalty + loyaltyGain);
        if (city.Loyalty > before && Governance.Record(world, pendingCommand.ActorFactionId, city.Id, pendingCommand.GovernorId) is { } governor)
        {
            governor.Loyalty += city.Loyalty - before;
            Governance.Produced(governor, world.Month);
        }

        return LocalizedResult(
            true,
            "cmd.civil_relief.resolved",
            new object[] { GetCityName(city, GameLanguage.TraditionalChinese), pendingCommand.GoldToSend, pendingCommand.FoodToSend, loyaltyGain },
            new object[] { GetCityName(city, GameLanguage.English), pendingCommand.GoldToSend, pendingCommand.FoodToSend, loyaltyGain });
    }

    private CommandResult ExecuteMerchant(WorldState world, CityData city, CommandRequest request)
    {
        if (!city.HasMerchant)
        {
            return LocalizedResult(false, "cmd.merchant.unavailable", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        var amount = request.FoodToSend;
        var (product, isSelling) = request.MerchantTradeMode switch
        {
            MerchantTradeMode.SellFood => (MarketProductType.Food, true),
            MerchantTradeMode.BuyHorse => (MarketProductType.Horse, false),
            MerchantTradeMode.SellHorse => (MarketProductType.Horse, true),
            MerchantTradeMode.BuyMetal => (MarketProductType.Metal, false),
            MerchantTradeMode.SellMetal => (MarketProductType.Metal, true),
            MerchantTradeMode.BuyWood => (MarketProductType.Wood, false),
            MerchantTradeMode.SellWood => (MarketProductType.Wood, true),
            MerchantTradeMode.BuyStone => (MarketProductType.Stone, false),
            MerchantTradeMode.BuyParts => (MarketProductType.Parts, false),
            MerchantTradeMode.SellStone => (MarketProductType.Stone, true),
            MerchantTradeMode.SellParts => (MarketProductType.Parts, true),
            _ => (MarketProductType.Food, false)
        };
        if (amount <= 0)
        {
            return LocalizedResult(false, "cmd.merchant.invalid_amount", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        MarketRules.EnsureMarketInitialized(city);
        var goldAmount = amount * (isSelling ? MarketRules.GetSellUnitPrice(city, product) : MarketRules.GetBuyUnitPrice(city, product));
        if (isSelling)
        {
            if (MarketRules.GetAmount(city, product) < amount)
            {
                return LocalizedResult(false, "cmd.merchant.not_enough_product", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
            }

            var remaining = MarketRules.GetRemainingPurchases(city, product);
            if (amount > remaining)
            {
                return LocalizedResult(false, "cmd.merchant.purchase_limit",
                    new object[] { GetMarketProductName(product, GameLanguage.TraditionalChinese), remaining },
                    new object[] { GetMarketProductName(product, GameLanguage.English), remaining });
            }

            MarketRules.SetAmount(city, product, MarketRules.GetAmount(city, product) - amount);
            MarketRules.SetMerchantStock(city, product, MarketRules.GetMerchantStock(city, product) + amount);
            city.Gold += goldAmount;
            city.PendingMarketTrades.Add(new(city.OwnerFactionId, product, true, amount, goldAmount));
            return LocalizedResult(
                true,
                "cmd.merchant.sell_product_success",
                new object[] { GetCityName(city, GameLanguage.TraditionalChinese), GetMarketProductName(product, GameLanguage.TraditionalChinese), amount, goldAmount },
                new object[] { GetCityName(city, GameLanguage.English), GetMarketProductName(product, GameLanguage.English), amount, goldAmount });
        }

        if (city.Gold < goldAmount)
        {
            return LocalizedResult(false, "cmd.merchant.not_enough_gold", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        if (MarketRules.GetMerchantStock(city, product) < amount || MarketRules.GetAvailableCapacity(city, product) < amount)
        {
            return LocalizedResult(false, "cmd.merchant.stock_or_capacity_full", GetCityArgs(city, GameLanguage.TraditionalChinese), GetCityArgs(city, GameLanguage.English));
        }

        city.Gold -= goldAmount;
        city.PendingMarketTrades.Add(new(city.OwnerFactionId, product, false, amount, goldAmount));
        MarketRules.SetMerchantStock(city, product, MarketRules.GetMerchantStock(city, product) - amount);
        MarketRules.SetAmount(city, product, MarketRules.GetAmount(city, product) + amount);
        return LocalizedResult(
            true,
            "cmd.merchant.buy_product_success",
            new object[] { GetCityName(city, GameLanguage.TraditionalChinese), goldAmount, GetMarketProductName(product, GameLanguage.TraditionalChinese), amount },
            new object[] { GetCityName(city, GameLanguage.English), goldAmount, GetMarketProductName(product, GameLanguage.English), amount });
    }

    private string GetMarketProductName(MarketProductType product, GameLanguage language) =>
        _localization?.GetProductName(product, language) ?? product.ToString();

    private void AppendPartsDelivery(CommandResult result, int amount)
    {
        if (amount <= 0 || _localization == null) return;
        AppendLocalizedText(result,
            _localization.FormatForLanguage(GameLanguage.TraditionalChinese, "fmt.parts_delivery", amount),
            _localization.FormatForLanguage(GameLanguage.English, "fmt.parts_delivery", amount));
    }

    private CommandResult ScheduleAttack(WorldState world, CityData sourceCity, CommandRequest request)
    {
        if (!request.TargetCityId.HasValue)
        {
            return LocalizedResult(false, "cmd.attack.target_required");
        }

        var targetCity = world.GetCity(request.TargetCityId.Value);
        if (targetCity == null)
        {
            return LocalizedResult(false, "cmd.target_city_not_found");
        }

        if (!IsConnected(sourceCity, targetCity.Id))
        {
            return LocalizedResult(false, "cmd.target_city_not_connected");
        }

        if (targetCity.OwnerFactionId == sourceCity.OwnerFactionId)
        {
            return LocalizedResult(false, "cmd.attack.same_faction");
        }

        if (!AreOfficerIdsAvailableForPendingOrder(world, request.OfficerIds))
        {
            return LocalizedResult(false, "cmd.attack.officer_already_assigned", GetCityArgs(sourceCity, GameLanguage.TraditionalChinese), GetCityArgs(sourceCity, GameLanguage.English));
        }

        var carriedGold = GetTransferAmount(request.GoldToSend, sourceCity.Gold);
        var carriedFood = GetTransferAmount(request.FoodToSend, sourceCity.Food);
        var selectedOfficerIds = request.AttackOfficerDeployments.Count > 0
            ? GetMovableOfficerIds(sourceCity, request.AttackOfficerDeployments.Select(item => item.OfficerId).Distinct().ToList())
            : GetMovableOfficerIds(sourceCity, request.OfficerIds);
        var validDeployments = request.AttackOfficerDeployments
            .Where(item => item.TroopCount > 0 && selectedOfficerIds.Contains(item.OfficerId))
            .Select(item => new AttackOfficerDeploymentData
            {
                OfficerId = item.OfficerId,
                TroopType = item.TroopType,
                TroopCount = item.TroopCount,
                SiegeEngineType = item.TroopType == TroopType.Siege ? item.SiegeEngineType : SiegeEngineType.None
            })
            .ToList();
        var troopAllocation = validDeployments.Count > 0
            ? CreateTroopAllocationFromAttackDeployments(validDeployments)
            : CreateTroopAllocationFromTotal(sourceCity, request.TroopsToSend);
        var battleSupport = request.BattleSupport?.Clone() ?? new BattleSupportDeploymentData();
        if (battleSupport.TotalEngineerCount > sourceCity.EngineerTroops)
        {
            return LocalizedResult(false, "cmd.attack.engineer_insufficient", new object[] { GetCityName(sourceCity, GameLanguage.TraditionalChinese), battleSupport.TotalEngineerCount, sourceCity.EngineerTroops }, new object[] { GetCityName(sourceCity, GameLanguage.English), battleSupport.TotalEngineerCount, sourceCity.EngineerTroops });
        }

        troopAllocation.Siege += Math.Max(0, battleSupport.TotalEngineerCount);
        var siegeEngineAllocation = CreateSiegeEngineAllocationFromAttackDeployments(validDeployments);
        if (battleSupport.Ram) siegeEngineAllocation.Ram++;
        if (battleSupport.Catapult) siegeEngineAllocation.Catapult++;
        if (battleSupport.Ladder) siegeEngineAllocation.Ladder++;
        var attackingTroops = troopAllocation.Total;
        if (selectedOfficerIds.Count == 0)
        {
            return LocalizedResult(false, "cmd.attack.officer_required", GetCityArgs(sourceCity, GameLanguage.TraditionalChinese), GetCityArgs(sourceCity, GameLanguage.English));
        }

        if (attackingTroops <= 0)
        {
            return LocalizedResult(false, "cmd.attack.no_troops");
        }

        if (attackingTroops > sourceCity.Troops)
        {
            return LocalizedResult(false, "cmd.attack.too_many_troops", GetCityArgs(sourceCity, GameLanguage.TraditionalChinese), GetCityArgs(sourceCity, GameLanguage.English));
        }

        if (troopAllocation.Infantry > sourceCity.InfantryTroops ||
            troopAllocation.Spearman > sourceCity.SpearmanTroops ||
            troopAllocation.Cavalry > sourceCity.CavalryTroops ||
            troopAllocation.Archer > sourceCity.ArcherTroops ||
            troopAllocation.Crossbow > sourceCity.CrossbowTroops ||
            troopAllocation.Siege > sourceCity.SiegeTroops)
        {
            return LocalizedResult(false, "cmd.attack.too_many_troops", GetCityArgs(sourceCity, GameLanguage.TraditionalChinese), GetCityArgs(sourceCity, GameLanguage.English));
        }

        if (siegeEngineAllocation.Ram > sourceCity.RamCount ||
            siegeEngineAllocation.Catapult > sourceCity.CatapultCount ||
            siegeEngineAllocation.Ladder > sourceCity.LadderCount)
        {
            return LocalizedResult(false, "cmd.attack.too_many_siege_engines", GetCityArgs(sourceCity, GameLanguage.TraditionalChinese), GetCityArgs(sourceCity, GameLanguage.English));
        }
        if (battleSupport.SupplyCart && sourceCity.SupplyCartCount <= 0)
        {
            return LocalizedResult(false, "cmd.attack.too_many_siege_engines", GetCityArgs(sourceCity, GameLanguage.TraditionalChinese), GetCityArgs(sourceCity, GameLanguage.English));
        }

        var campaign = world.ActiveBattleCampaigns.FirstOrDefault(item =>
            item.Stage != CampaignStage.Resolved &&
            item.TargetCityId == targetCity.Id &&
            item.AttackerFactionId == sourceCity.OwnerFactionId);
        if (campaign != null)
        {
            try
            {
                var reinforcement = BattleCampaignService.DispatchReinforcement(
                    world,
                    campaign,
                    sourceCity.Id,
                    CampaignBattleSide.Attacker,
                    validDeployments,
                    carriedGold,
                    carriedFood);
                return LocalizedResult(
                    true,
                    "cmd.attack.reinforcement_scheduled",
                    new object[]
                    {
                        GetCityName(sourceCity, GameLanguage.TraditionalChinese),
                        GetCityName(targetCity, GameLanguage.TraditionalChinese),
                        reinforcement.RemainingBattleDays
                    },
                    new object[]
                    {
                        GetCityName(sourceCity, GameLanguage.English),
                        GetCityName(targetCity, GameLanguage.English),
                        reinforcement.RemainingBattleDays
                    });
            }
            catch (ReinforcementDispatchException exception)
            {
                return GetReinforcementFailureResult(sourceCity, targetCity, troopAllocation.Total, exception);
            }
            catch (InvalidOperationException)
            {
                return LocalizedResult(false, "cmd.attack.reinforcement_unavailable", GetCityArgs(sourceCity, GameLanguage.TraditionalChinese), GetCityArgs(sourceCity, GameLanguage.English));
            }
        }

        var petition = world.OfficerRequests.Entries.FirstOrDefault(r => OfficerRequests.Open(r) &&
            OfficerRequests.IsSortie(r) && r.FactionId == request.ActorFactionId && r.CityId == sourceCity.Id &&
            r.DestinationId == targetCity.Id && validDeployments.Any(d => d.OfficerId == r.OfficerId));
        if (petition != null && !OfficerRequests.CanPrepare(world, petition)) petition = null;
        var autoBrokePact = TryBreakDiplomacyBlockForAttack(world, sourceCity.OwnerFactionId, targetCity.OwnerFactionId);
        MarkOfficersAssigned(world, selectedOfficerIds, CommandType.Attack);
        // Reserve attack resources immediately so same-month orders see the reduced stock.
        sourceCity.RemoveTroopAllocation(troopAllocation);
        sourceCity.RemoveSiegeEngineAllocation(siegeEngineAllocation);
        if (battleSupport.SupplyCart)
        {
            sourceCity.SupplyCartCount -= 1;
        }
        sourceCity.Gold -= carriedGold;
        sourceCity.Food -= carriedFood;

        UpsertPendingCommand(world, new PendingCommandData
        {
            Type = CommandType.Attack,
            ActorFactionId = request.ActorFactionId,
            SourceCityId = sourceCity.Id,
            TargetCityId = targetCity.Id,
            TroopsToSend = attackingTroops,
            TroopAllocation = troopAllocation,
            SiegeEngineAllocation = siegeEngineAllocation,
            BattleSupport = battleSupport,
            GoldToSend = carriedGold,
            FoodToSend = carriedFood,
            AttackOfficerDeployments = validDeployments,
            DefenderBattlePlanOverride = request.DefenderBattlePlanOverride,
            OfficerIds = selectedOfficerIds
        });
        if (petition != null) OfficerRequests.RecordSortie(world, petition);

        return LocalizedResult(
            true,
            autoBrokePact ? "cmd.attack.scheduled_break_pact" : "cmd.attack.scheduled",
            new object[] { GetCityName(sourceCity, GameLanguage.TraditionalChinese), GetCityName(targetCity, GameLanguage.TraditionalChinese) },
            new object[] { GetCityName(sourceCity, GameLanguage.English), GetCityName(targetCity, GameLanguage.English) });
    }

    private CommandResult GetReinforcementFailureResult(
        CityData sourceCity,
        CityData targetCity,
        int deployedTroops,
        ReinforcementDispatchException exception)
    {
        var key = exception.Failure switch
        {
            ReinforcementDispatchFailure.AlreadyDispatchedThisMonth => "cmd.attack.reinforcement_already_dispatched",
            ReinforcementDispatchFailure.NoFriendlyRoute => "cmd.attack.reinforcement_no_route",
            ReinforcementDispatchFailure.MinimumGarrison => "cmd.attack.reinforcement_minimum_garrison",
            ReinforcementDispatchFailure.InvalidDeployment => "cmd.attack.reinforcement_invalid_deployment",
            ReinforcementDispatchFailure.InsufficientResources => "cmd.attack.reinforcement_insufficient_resources",
            ReinforcementDispatchFailure.InsufficientSiegeEngines => "cmd.attack.reinforcement_insufficient_siege_engines",
            _ => "cmd.attack.reinforcement_unavailable"
        };
        var remainingTroops = Math.Max(0, sourceCity.Troops - deployedTroops);
        var zhArgs = new object[]
        {
            GetCityName(sourceCity, GameLanguage.TraditionalChinese),
            GetCityName(targetCity, GameLanguage.TraditionalChinese),
            remainingTroops,
            BattleCampaignService.MinimumCityGarrison
        };
        var enArgs = new object[]
        {
            GetCityName(sourceCity, GameLanguage.English),
            GetCityName(targetCity, GameLanguage.English),
            remainingTroops,
            BattleCampaignService.MinimumCityGarrison
        };
        return LocalizedResult(false, key, zhArgs, enArgs);
    }

    private CommandResult ResolveMove(WorldState world, CityData sourceCity, PendingCommandData pendingCommand)
    {
        var targetCity = world.GetCity(pendingCommand.TargetCityId);
        if (targetCity == null)
        {
            return LocalizedResult(false, "cmd.move.target_not_found_resolution");
        }

        if (pendingCommand.RouteCityIds.Count > 2)
        {
            return ResolveLongRouteMove(world, pendingCommand);
        }

        if (!IsConnected(sourceCity, targetCity.Id) || targetCity.OwnerFactionId != sourceCity.OwnerFactionId)
        {
            return LocalizedResult(
                false,
                "cmd.move.cancelled",
                new object[] { GetCityName(sourceCity, GameLanguage.TraditionalChinese), GetCityName(targetCity, GameLanguage.TraditionalChinese) },
                new object[] { GetCityName(sourceCity, GameLanguage.English), GetCityName(targetCity, GameLanguage.English) });
        }

        var movableTroopAllocation = ClampTroopAllocationToCity(sourceCity, pendingCommand.TroopAllocation);
        var movableTroops = movableTroopAllocation.Total;
        var movableGold = GetTransferAmount(pendingCommand.GoldToSend, sourceCity.Gold);
        var movableFood = GetTransferAmount(pendingCommand.FoodToSend, sourceCity.Food);
        var movableHorses = GetTransferAmount(pendingCommand.HorsesToSend, sourceCity.Horses);
        var movableWood = GetTransferAmount(pendingCommand.WoodToSend, sourceCity.Wood);
        var movableMetal = GetTransferAmount(pendingCommand.MetalToSend, sourceCity.Metal);
        var movableStone = GetTransferAmount(pendingCommand.StoneToSend, sourceCity.Stone);
        var movableParts = GetTransferAmount(pendingCommand.PartsToSend, sourceCity.Parts);
        var movableSupplyCart = GetTransferAmount(pendingCommand.SiegeEngineAllocation.SupplyCart, sourceCity.SupplyCartCount);
        var movableRam = GetTransferAmount(pendingCommand.SiegeEngineAllocation.Ram, sourceCity.RamCount);
        var movableCatapult = GetTransferAmount(pendingCommand.SiegeEngineAllocation.Catapult, sourceCity.CatapultCount);
        var movableLadder = GetTransferAmount(pendingCommand.SiegeEngineAllocation.Ladder, sourceCity.LadderCount);
        var movableSiegeEngines = new SiegeEngineAllocationData
        {
            SupplyCart = movableSupplyCart,
            Ram = movableRam,
            Catapult = movableCatapult,
            Ladder = movableLadder
        };
        var dispatchedTroopAllocation = new TroopAllocationData
        {
            Infantry = movableTroopAllocation.Infantry,
            Spearman = movableTroopAllocation.Spearman,
            Cavalry = movableTroopAllocation.Cavalry,
            Archer = movableTroopAllocation.Archer,
            Crossbow = movableTroopAllocation.Crossbow,
            Siege = movableTroopAllocation.Siege
        };
        var dispatchedGold = movableGold;
        var dispatchedFood = movableFood;
        var dispatchedHorses = movableHorses;
        var dispatchedWood = movableWood;
        var dispatchedMetal = movableMetal;
        var dispatchedStone = movableStone;
        var dispatchedParts = movableParts;
        var dispatchedSiegeEngines = new SiegeEngineAllocationData
        {
            SupplyCart = movableSupplyCart,
            Ram = movableRam,
            Catapult = movableCatapult,
            Ladder = movableLadder
        };
        var cargoValue = movableGold + movableFood + movableHorses + movableWood + movableMetal + movableStone + movableParts + movableSiegeEngines.Total * 100;
        var caravanAmbush = CaravanRoadRiskRules.Resolve(world, sourceCity, targetCity, movableTroopAllocation, cargoValue, pendingCommand.ForceCaravanAmbushForDebug);
        var playerFactionId = _turnManager?.GetPlayerFactionId() ?? -1;
        if (caravanAmbush.EncounteredBandits && caravanAmbush.HasEscort &&
            world.InteractiveBattlesEnabled && sourceCity.OwnerFactionId == playerFactionId)
        {
            sourceCity.RemoveTroopAllocation(dispatchedTroopAllocation);
            sourceCity.Gold -= dispatchedGold;
            sourceCity.Food -= dispatchedFood;
            sourceCity.Horses -= dispatchedHorses;
            sourceCity.Wood -= dispatchedWood;
            sourceCity.Metal -= dispatchedMetal;
            sourceCity.Stone -= dispatchedStone;
            sourceCity.Parts -= dispatchedParts;
            sourceCity.RemoveSiegeEngineAllocation(dispatchedSiegeEngines);
            var campaign = BattleCampaignService.CreateCaravanEscortCampaign(
                world, sourceCity, targetCity, dispatchedTroopAllocation, pendingCommand.OfficerIds,
                dispatchedGold, dispatchedFood, dispatchedHorses, dispatchedWood, dispatchedMetal, dispatchedStone,
                dispatchedSiegeEngines, dispatchedParts);
            var battleResult = LocalizedResult(
                true,
                "cmd.move.scheduled",
                new object[] { GetCityName(sourceCity, GameLanguage.TraditionalChinese), GetCityName(targetCity, GameLanguage.TraditionalChinese), BuildMoveTransferSummary(dispatchedTroopAllocation.Total, dispatchedGold, dispatchedFood, dispatchedHorses, dispatchedWood, dispatchedMetal, dispatchedStone, dispatchedParts, dispatchedSiegeEngines, GameLanguage.TraditionalChinese) },
                new object[] { GetCityName(sourceCity, GameLanguage.English), GetCityName(targetCity, GameLanguage.English), BuildMoveTransferSummary(dispatchedTroopAllocation.Total, dispatchedGold, dispatchedFood, dispatchedHorses, dispatchedWood, dispatchedMetal, dispatchedStone, dispatchedParts, dispatchedSiegeEngines, GameLanguage.English) });
            battleResult.ActiveBattleCampaignId = campaign.Id;
            AppendMoveCaravanAmbushSummary(battleResult, caravanAmbush);
            return battleResult;
        }
        if (caravanAmbush.EncounteredBandits)
        {
            if (caravanAmbush.CargoLossPercent > 0 && cargoValue > 0) targetCity.Raided = true;
            movableTroopAllocation = CaravanRoadRiskRules.ApplyTroopLoss(movableTroopAllocation, caravanAmbush.TroopLossPercent);
            movableTroops = movableTroopAllocation.Total;
            movableGold = CaravanRoadRiskRules.ApplyLoss(movableGold, caravanAmbush.CargoLossPercent);
            movableFood = CaravanRoadRiskRules.ApplyLoss(movableFood, caravanAmbush.CargoLossPercent);
            movableHorses = CaravanRoadRiskRules.ApplyLoss(movableHorses, caravanAmbush.CargoLossPercent);
            movableWood = CaravanRoadRiskRules.ApplyLoss(movableWood, caravanAmbush.CargoLossPercent);
            movableMetal = CaravanRoadRiskRules.ApplyLoss(movableMetal, caravanAmbush.CargoLossPercent);
            movableStone = CaravanRoadRiskRules.ApplyLoss(movableStone, caravanAmbush.CargoLossPercent);
            movableParts = CaravanRoadRiskRules.ApplyLoss(movableParts, caravanAmbush.CargoLossPercent);
            movableSupplyCart = CaravanRoadRiskRules.ApplyLoss(movableSupplyCart, caravanAmbush.CargoLossPercent);
            movableRam = CaravanRoadRiskRules.ApplyLoss(movableRam, caravanAmbush.CargoLossPercent);
            movableCatapult = CaravanRoadRiskRules.ApplyLoss(movableCatapult, caravanAmbush.CargoLossPercent);
            movableLadder = CaravanRoadRiskRules.ApplyLoss(movableLadder, caravanAmbush.CargoLossPercent);
            movableSiegeEngines = new SiegeEngineAllocationData
            {
                SupplyCart = movableSupplyCart,
                Ram = movableRam,
                Catapult = movableCatapult,
                Ladder = movableLadder
            };
        }
        var movedOfficerCount = TransferOfficers(world, sourceCity, targetCity, pendingCommand.OfficerIds, out var sourcePrefectOutcome);
        foreach (var id in pendingCommand.OfficerIds)
            if (world.GetOfficer(id)?.CityId == targetCity.Id && targetCity.OfficerIds.Contains(id))
                OfficerRequests.ObservePromise(world, pendingCommand.ActorFactionId, id, sourceCity.Id,
                    r => r.Kind is OfficerRequestKind.Transfer or OfficerRequestKind.Reunion && r.DestinationId == targetCity.Id);
        var movedCaptiveCount = TransferCaptiveOfficers(world, sourceCity, targetCity, pendingCommand.CaptiveOfficerIds);

        if (dispatchedTroopAllocation.Total <= 0 && dispatchedGold <= 0 && dispatchedFood <= 0 && dispatchedHorses <= 0 && dispatchedWood <= 0 && dispatchedMetal <= 0 && dispatchedStone <= 0 && dispatchedParts <= 0 && dispatchedSiegeEngines.Total <= 0 && movedOfficerCount == 0 && movedCaptiveCount == 0)
        {
            return LocalizedResult(
                false,
                "cmd.move.no_effect",
                new object[] { GetCityName(sourceCity, GameLanguage.TraditionalChinese), GetCityName(targetCity, GameLanguage.TraditionalChinese) },
                new object[] { GetCityName(sourceCity, GameLanguage.English), GetCityName(targetCity, GameLanguage.English) });
        }

        sourceCity.RemoveTroopAllocation(dispatchedTroopAllocation);
        sourceCity.Gold -= dispatchedGold;
        sourceCity.Food -= dispatchedFood;
        sourceCity.Horses -= dispatchedHorses;
        sourceCity.Wood -= dispatchedWood;
        sourceCity.Metal -= dispatchedMetal;
        sourceCity.Stone -= dispatchedStone;
        sourceCity.Parts -= dispatchedParts;
        sourceCity.RemoveSiegeEngineAllocation(dispatchedSiegeEngines);

        targetCity.AddTroopAllocation(movableTroopAllocation);
        targetCity.Gold += movableGold;
        targetCity.Food += movableFood;
        targetCity.Horses += movableHorses;
        targetCity.Wood += movableWood;
        targetCity.Metal += movableMetal;
        targetCity.Stone += movableStone;
        targetCity.Parts += movableParts;
        targetCity.AddSiegeEngineAllocation(movableSiegeEngines);
        Governance.Delivered(world, pendingCommand, new(world.Month, targetCity.Id, movableGold,
            movableFood, movableHorses, movableWood, movableMetal, movableStone, movableSiegeEngines.Ram, movableTroops));

        // Only settled, direct prefect shipments belong in the report. Use cargo after losses.
        if (pendingCommand.RepairAidProject != ConstructionProjectType.None &&
            pendingCommand.ActorFactionId == playerFactionId && sourceCity.OwnerFactionId == playerFactionId &&
            (movableWood > 0 || movableMetal > 0 || movableStone > 0))
        {
            world.PendingRepairAidDeliveries.Add(new RepairAidDelivery(playerFactionId, sourceCity.Id,
                targetCity.Id, pendingCommand.RepairAidProject,
                StorageConditionRules.Health(targetCity, pendingCommand.RepairAidProject) == 0,
                movableWood, movableMetal, movableStone, StorageConditionRules.Health(targetCity, pendingCommand.RepairAidProject) == 100));
        }

        var result = LocalizedResult(
            true,
            "cmd.move.resolved",
            new object[] { GetCityName(sourceCity, GameLanguage.TraditionalChinese), movableTroops, movableGold, movableFood, movableHorses, movableWood, movableMetal, movableStone, movableSupplyCart, movableRam, movableCatapult, movableLadder, movedOfficerCount, GetCityName(targetCity, GameLanguage.TraditionalChinese) },
            new object[] { GetCityName(sourceCity, GameLanguage.English), movableTroops, movableGold, movableFood, movableHorses, movableWood, movableMetal, movableStone, movableSupplyCart, movableRam, movableCatapult, movableLadder, movedOfficerCount, GetCityName(targetCity, GameLanguage.English) });
        AppendPartsDelivery(result, movableParts);
        AppendMoveCaravanAmbushSummary(result, caravanAmbush);
        AppendMoveCaptiveSummary(result, movedCaptiveCount);
        AppendPrefectAutoAppointmentOutcome(result, sourcePrefectOutcome);
        return result;
    }

    private CommandResult ResolveLongRouteMove(WorldState world, PendingCommandData pendingCommand)
    {
        var route = pendingCommand.RouteCityIds;
        var finalCity = world.GetCity(pendingCommand.TargetCityId);
        var currentCity = pendingCommand.CurrentRouteIndex >= 0 && pendingCommand.CurrentRouteIndex < route.Count
            ? world.GetCity(route[pendingCommand.CurrentRouteIndex])
            : null;
        var nextCity = pendingCommand.CurrentRouteIndex + 1 < route.Count
            ? world.GetCity(route[pendingCommand.CurrentRouteIndex + 1])
            : null;

        if (currentCity == null || nextCity == null || finalCity == null ||
            currentCity.OwnerFactionId != pendingCommand.ActorFactionId ||
            nextCity.OwnerFactionId != pendingCommand.ActorFactionId ||
            !IsConnected(currentCity, nextCity.Id))
        {
            if (pendingCommand.IsTraveling && currentCity != null && currentCity.OwnerFactionId == pendingCommand.ActorFactionId)
            {
                DeliverLongRouteCargo(currentCity, pendingCommand);
            }

            pendingCommand.IsTraveling = false;
            return LocalizedResult(
                false,
                "cmd.move.route_blocked",
                new object[] { GetCityName(currentCity ?? finalCity!, GameLanguage.TraditionalChinese) },
                new object[] { GetCityName(currentCity ?? finalCity!, GameLanguage.English) });
        }

        if (!pendingCommand.IsTraveling)
        {
            pendingCommand.TroopAllocation = ClampTroopAllocationToCity(currentCity, pendingCommand.TroopAllocation);
            pendingCommand.TroopsToSend = pendingCommand.TroopAllocation.Total;
            pendingCommand.GoldToSend = GetTransferAmount(pendingCommand.GoldToSend, currentCity.Gold);
            pendingCommand.FoodToSend = GetTransferAmount(pendingCommand.FoodToSend, currentCity.Food);
            pendingCommand.HorsesToSend = GetTransferAmount(pendingCommand.HorsesToSend, currentCity.Horses);
            pendingCommand.WoodToSend = GetTransferAmount(pendingCommand.WoodToSend, currentCity.Wood);
            pendingCommand.MetalToSend = GetTransferAmount(pendingCommand.MetalToSend, currentCity.Metal);
            pendingCommand.StoneToSend = GetTransferAmount(pendingCommand.StoneToSend, currentCity.Stone);
            pendingCommand.PartsToSend = GetTransferAmount(pendingCommand.PartsToSend, currentCity.Parts);
            pendingCommand.SiegeEngineAllocation = new SiegeEngineAllocationData
            {
                SupplyCart = GetTransferAmount(pendingCommand.SiegeEngineAllocation.SupplyCart, currentCity.SupplyCartCount),
                Ram = GetTransferAmount(pendingCommand.SiegeEngineAllocation.Ram, currentCity.RamCount),
                Catapult = GetTransferAmount(pendingCommand.SiegeEngineAllocation.Catapult, currentCity.CatapultCount),
                Ladder = GetTransferAmount(pendingCommand.SiegeEngineAllocation.Ladder, currentCity.LadderCount)
            };

            currentCity.RemoveTroopAllocation(pendingCommand.TroopAllocation);
            currentCity.Gold -= pendingCommand.GoldToSend;
            currentCity.Food -= pendingCommand.FoodToSend;
            currentCity.Horses -= pendingCommand.HorsesToSend;
            currentCity.Wood -= pendingCommand.WoodToSend;
            currentCity.Metal -= pendingCommand.MetalToSend;
            currentCity.Stone -= pendingCommand.StoneToSend;
            currentCity.Parts -= pendingCommand.PartsToSend;
            currentCity.RemoveSiegeEngineAllocation(pendingCommand.SiegeEngineAllocation);
        }

        var cargoValue = pendingCommand.GoldToSend + pendingCommand.FoodToSend + pendingCommand.HorsesToSend +
            pendingCommand.WoodToSend + pendingCommand.MetalToSend + pendingCommand.StoneToSend + pendingCommand.PartsToSend + pendingCommand.SiegeEngineAllocation.Total * 100;
        var ambush = CaravanRoadRiskRules.Resolve(world, currentCity, nextCity, pendingCommand.TroopAllocation, cargoValue, pendingCommand.ForceCaravanAmbushForDebug);
        pendingCommand.ForceCaravanAmbushForDebug = false;
        if (ambush.EncounteredBandits)
        {
            if (ambush.CargoLossPercent > 0 && cargoValue > 0) nextCity.Raided = true;
            pendingCommand.TroopAllocation = CaravanRoadRiskRules.ApplyTroopLoss(pendingCommand.TroopAllocation, ambush.TroopLossPercent);
            pendingCommand.TroopsToSend = pendingCommand.TroopAllocation.Total;
            pendingCommand.GoldToSend = CaravanRoadRiskRules.ApplyLoss(pendingCommand.GoldToSend, ambush.CargoLossPercent);
            pendingCommand.FoodToSend = CaravanRoadRiskRules.ApplyLoss(pendingCommand.FoodToSend, ambush.CargoLossPercent);
            pendingCommand.HorsesToSend = CaravanRoadRiskRules.ApplyLoss(pendingCommand.HorsesToSend, ambush.CargoLossPercent);
            pendingCommand.WoodToSend = CaravanRoadRiskRules.ApplyLoss(pendingCommand.WoodToSend, ambush.CargoLossPercent);
            pendingCommand.MetalToSend = CaravanRoadRiskRules.ApplyLoss(pendingCommand.MetalToSend, ambush.CargoLossPercent);
            pendingCommand.StoneToSend = CaravanRoadRiskRules.ApplyLoss(pendingCommand.StoneToSend, ambush.CargoLossPercent);
            pendingCommand.PartsToSend = CaravanRoadRiskRules.ApplyLoss(pendingCommand.PartsToSend, ambush.CargoLossPercent);
            pendingCommand.SiegeEngineAllocation = new SiegeEngineAllocationData
            {
                SupplyCart = CaravanRoadRiskRules.ApplyLoss(pendingCommand.SiegeEngineAllocation.SupplyCart, ambush.CargoLossPercent),
                Ram = CaravanRoadRiskRules.ApplyLoss(pendingCommand.SiegeEngineAllocation.Ram, ambush.CargoLossPercent),
                Catapult = CaravanRoadRiskRules.ApplyLoss(pendingCommand.SiegeEngineAllocation.Catapult, ambush.CargoLossPercent),
                Ladder = CaravanRoadRiskRules.ApplyLoss(pendingCommand.SiegeEngineAllocation.Ladder, ambush.CargoLossPercent)
            };
        }

        var movedOfficerCount = TransferOfficers(world, currentCity, nextCity, pendingCommand.OfficerIds, out _);
        var movedCaptiveCount = TransferCaptiveOfficers(world, currentCity, nextCity, pendingCommand.CaptiveOfficerIds);
        pendingCommand.CurrentRouteIndex += 1;
        if (pendingCommand.CurrentRouteIndex < route.Count - 1)
        {
            pendingCommand.IsTraveling = true;
            var inTransit = LocalizedResult(
                true,
                "cmd.move.in_transit",
                new object[] { GetCityName(nextCity, GameLanguage.TraditionalChinese), pendingCommand.CurrentRouteIndex, route.Count - 1 },
                new object[] { GetCityName(nextCity, GameLanguage.English), pendingCommand.CurrentRouteIndex, route.Count - 1 });
            AppendMoveCaravanAmbushSummary(inTransit, ambush);
            return inTransit;
        }

        DeliverLongRouteCargo(nextCity, pendingCommand);
        Governance.Delivered(world, pendingCommand, new(world.Month, nextCity.Id, pendingCommand.GoldToSend,
            pendingCommand.FoodToSend, pendingCommand.HorsesToSend, pendingCommand.WoodToSend,
            pendingCommand.MetalToSend, pendingCommand.StoneToSend, pendingCommand.SiegeEngineAllocation.Ram,
            pendingCommand.TroopAllocation.Total));
        pendingCommand.IsTraveling = false;
        var result = LocalizedResult(
            true,
            "cmd.move.resolved",
            new object[] { GetCityName(route.Count > 0 ? world.GetCity(route[0])! : currentCity, GameLanguage.TraditionalChinese), pendingCommand.TroopAllocation.Total, pendingCommand.GoldToSend, pendingCommand.FoodToSend, pendingCommand.HorsesToSend, pendingCommand.WoodToSend, pendingCommand.MetalToSend, pendingCommand.StoneToSend, pendingCommand.SiegeEngineAllocation.SupplyCart, pendingCommand.SiegeEngineAllocation.Ram, pendingCommand.SiegeEngineAllocation.Catapult, pendingCommand.SiegeEngineAllocation.Ladder, movedOfficerCount, GetCityName(nextCity, GameLanguage.TraditionalChinese) },
            new object[] { GetCityName(route.Count > 0 ? world.GetCity(route[0])! : currentCity, GameLanguage.English), pendingCommand.TroopAllocation.Total, pendingCommand.GoldToSend, pendingCommand.FoodToSend, pendingCommand.HorsesToSend, pendingCommand.WoodToSend, pendingCommand.MetalToSend, pendingCommand.StoneToSend, pendingCommand.SiegeEngineAllocation.SupplyCart, pendingCommand.SiegeEngineAllocation.Ram, pendingCommand.SiegeEngineAllocation.Catapult, pendingCommand.SiegeEngineAllocation.Ladder, movedOfficerCount, GetCityName(nextCity, GameLanguage.English) });
        AppendPartsDelivery(result, pendingCommand.PartsToSend);
        AppendMoveCaravanAmbushSummary(result, ambush);
        AppendMoveCaptiveSummary(result, movedCaptiveCount);
        return result;
    }

    private static void DeliverLongRouteCargo(CityData city, PendingCommandData pendingCommand)
    {
        city.AddTroopAllocation(pendingCommand.TroopAllocation);
        city.Gold += pendingCommand.GoldToSend;
        city.Food += pendingCommand.FoodToSend;
        city.Horses += pendingCommand.HorsesToSend;
        city.Wood += pendingCommand.WoodToSend;
        city.Metal += pendingCommand.MetalToSend;
        city.Stone += pendingCommand.StoneToSend;
        city.Parts += pendingCommand.PartsToSend;
        city.AddSiegeEngineAllocation(pendingCommand.SiegeEngineAllocation);
    }

    private void AppendMoveCaravanRisk(CommandResult result, CaravanRoadRiskAssessment risk, bool carriesCargo)
    {
        if (!carriesCargo || _localization == null)
        {
            return;
        }

        result.MessageZhHant = $"{result.MessageZhHant}{_localization.FormatForLanguage(GameLanguage.TraditionalChinese, "cmd.move.caravan_risk", GetCaravanRiskName(risk.Level, GameLanguage.TraditionalChinese), risk.EncounterChancePercent)}";
        result.MessageEn = $"{result.MessageEn}{_localization.FormatForLanguage(GameLanguage.English, "cmd.move.caravan_risk", GetCaravanRiskName(risk.Level, GameLanguage.English), risk.EncounterChancePercent)}";
        result.Message = _localization.CurrentLanguage == GameLanguage.TraditionalChinese ? result.MessageZhHant : result.MessageEn;
    }

    private void AppendMoveCaravanTravelTime(CommandResult result, int travelMonths)
    {
        if (_localization == null)
        {
            return;
        }

        result.MessageZhHant = $"{result.MessageZhHant}{_localization.FormatForLanguage(GameLanguage.TraditionalChinese, "cmd.move.travel_time", travelMonths)}";
        result.MessageEn = $"{result.MessageEn}{_localization.FormatForLanguage(GameLanguage.English, "cmd.move.travel_time", travelMonths)}";
        result.Message = _localization.CurrentLanguage == GameLanguage.TraditionalChinese ? result.MessageZhHant : result.MessageEn;
    }

    private void AppendMoveCaravanAmbushSummary(CommandResult result, CaravanAmbushResolution ambush)
    {
        if (!ambush.EncounteredBandits || _localization == null)
        {
            return;
        }

        var key = !ambush.HasEscort
            ? "cmd.move.caravan_ambush_unescorted"
            : ambush.EscortWon
                ? "cmd.move.caravan_ambush_escort_won"
                : "cmd.move.caravan_ambush_escort_lost";
        result.MessageZhHant = $"{result.MessageZhHant}{_localization.FormatForLanguage(GameLanguage.TraditionalChinese, key, GetCaravanRiskName(ambush.Risk.Level, GameLanguage.TraditionalChinese), ambush.TroopLossPercent, ambush.CargoLossPercent)}";
        result.MessageEn = $"{result.MessageEn}{_localization.FormatForLanguage(GameLanguage.English, key, GetCaravanRiskName(ambush.Risk.Level, GameLanguage.English), ambush.TroopLossPercent, ambush.CargoLossPercent)}";
        result.Message = _localization.CurrentLanguage == GameLanguage.TraditionalChinese ? result.MessageZhHant : result.MessageEn;
    }

    private void AppendMoveCaravanDebugForced(CommandResult result)
    {
        if (_localization == null)
        {
            return;
        }

        result.MessageZhHant = $"{result.MessageZhHant}{_localization.TForLanguage(GameLanguage.TraditionalChinese, "cmd.move.caravan_debug_forced")}";
        result.MessageEn = $"{result.MessageEn}{_localization.TForLanguage(GameLanguage.English, "cmd.move.caravan_debug_forced")}";
        result.Message = _localization.CurrentLanguage == GameLanguage.TraditionalChinese ? result.MessageZhHant : result.MessageEn;
    }

    private string GetCaravanRiskName(CaravanRoadRiskLevel level, GameLanguage language)
    {
        var key = level switch
        {
            CaravanRoadRiskLevel.Safe => "ui.road_risk_safe",
            CaravanRoadRiskLevel.Low => "ui.road_risk_low",
            CaravanRoadRiskLevel.Medium => "ui.road_risk_medium",
            _ => "ui.road_risk_high"
        };
        return GetLocalizedText(language, key);
    }

    private static List<int> GetMovableCaptiveOfficerIds(WorldState world, CityData sourceCity, IEnumerable<int> requestedOfficerIds)
    {
        var requestedSet = requestedOfficerIds
            .Where(id => id > 0)
            .ToHashSet();
        if (requestedSet.Count == 0)
        {
            return new List<int>();
        }

        return world.Officers
            .Where(officer =>
                requestedSet.Contains(officer.Id) &&
                officer.CaptiveFactionId == sourceCity.OwnerFactionId &&
                officer.JailedCityId == sourceCity.Id)
            .Select(officer => officer.Id)
            .Distinct()
            .ToList();
    }

    private static int TransferCaptiveOfficers(WorldState world, CityData sourceCity, CityData targetCity, IEnumerable<int> captiveOfficerIds)
    {
        var movedCount = 0;
        foreach (var officerId in captiveOfficerIds.Distinct())
        {
            var officer = world.GetOfficer(officerId);
            if (officer == null ||
                officer.CaptiveFactionId != sourceCity.OwnerFactionId ||
                officer.JailedCityId != sourceCity.Id)
            {
                continue;
            }

            officer.JailedCityId = targetCity.Id;
            movedCount += 1;
        }

        return movedCount;
    }

    private void AppendMoveCaptiveSummary(CommandResult result, int movedCaptiveCount)
    {
        if (movedCaptiveCount <= 0 || _localization == null)
        {
            return;
        }

        result.MessageZhHant = $"{result.MessageZhHant}{_localization.FormatForLanguage(GameLanguage.TraditionalChinese, "cmd.move.captive_suffix", movedCaptiveCount)}";
        result.MessageEn = $"{result.MessageEn}{_localization.FormatForLanguage(GameLanguage.English, "cmd.move.captive_suffix", movedCaptiveCount)}";
        result.Message = _localization.CurrentLanguage == GameLanguage.TraditionalChinese ? result.MessageZhHant : result.MessageEn;
    }

    private static List<PendingCommandData> GetPendingJointAttacks(WorldState world, PendingCommandData primaryAttack)
    {
        if (primaryAttack.IsAwaitingPrebattleSupport) return new List<PendingCommandData>();
        return world.PendingCommands
            .Where(order =>
                order != primaryAttack &&
                !order.IsAwaitingPrebattleSupport &&
                order.Type == CommandType.Attack &&
                order.ActorFactionId == primaryAttack.ActorFactionId &&
                order.TargetCityId == primaryAttack.TargetCityId &&
                order.SourceCityId != primaryAttack.SourceCityId)
            .ToList();
    }

    private CommandResult ResolveAttack(WorldState world, CityData sourceCity, PendingCommandData pendingCommand)
    {
        var columns = new List<PendingCommandData> { pendingCommand };
        if (pendingCommand.JointSourceCount > 1)
        {
            columns.AddRange(GetPendingJointAttacks(world, pendingCommand)
                .Where(c => c.JointDefenderId == pendingCommand.JointDefenderId));
            // A changed border or a lost source invalidates the whole operation before combat.
            if (columns.Count != pendingCommand.JointSourceCount ||
                world.GetCity(pendingCommand.TargetCityId)?.OwnerFactionId != pendingCommand.JointDefenderId ||
                columns.Any(c => world.GetCity(c.SourceCityId) is not { } origin ||
                    origin.OwnerFactionId != c.ActorFactionId || !origin.ConnectedCityIds.Contains(c.TargetCityId) ||
                    c.OfficerIds.Any(id => !origin.OfficerIds.Contains(id) ||
                        world.GetOfficer(id) is not { CaptiveFactionId: 0 } o || !o.IsAliveIn(world.Year)) ||
                    world.ActiveBattleCampaigns.Any(b => b.Stage != CampaignStage.Resolved &&
                        (b.SourceCityId == c.SourceCityId || b.TargetCityId == c.SourceCityId ||
                         b.SourceCityId == c.TargetCityId || b.TargetCityId == c.TargetCityId))))
            {
                foreach (var order in columns) AiPlayerCampaignSupportRules.WithdrawPendingAttack(world, order);
                return LocalizedResult(false, "cmd.attack.withdrawn");
            }
        }
        if (_combatResolver == null)
        {
            return LocalizedResult(false, "cmd.combat_not_initialized");
        }

        var targetCity = world.GetCity(pendingCommand.TargetCityId);
        if (targetCity == null)
        {
            return LocalizedResult(false, "cmd.attack.target_not_found_resolution");
        }

        if (!IsConnected(sourceCity, targetCity.Id) || targetCity.OwnerFactionId == sourceCity.OwnerFactionId)
        {
            // If the target becomes invalid before month end, return all reserved troops and supplies.
            sourceCity.AddTroopAllocation(pendingCommand.TroopAllocation);
            sourceCity.AddSiegeEngineAllocation(pendingCommand.SiegeEngineAllocation);
            AddBattleSupportEquipment(sourceCity, pendingCommand.BattleSupport);
            sourceCity.Gold += pendingCommand.GoldToSend;
            sourceCity.Food += pendingCommand.FoodToSend;

            return LocalizedResult(
                false,
                "cmd.attack.cancelled",
                new object[]
                {
                    GetCityName(sourceCity, GameLanguage.TraditionalChinese),
                    GetCityName(targetCity, GameLanguage.TraditionalChinese),
                    pendingCommand.TroopsToSend,
                    pendingCommand.GoldToSend,
                    pendingCommand.FoodToSend
                },
                new object[]
                {
                    GetCityName(sourceCity, GameLanguage.English),
                    GetCityName(targetCity, GameLanguage.English),
                    pendingCommand.TroopsToSend,
                    pendingCommand.GoldToSend,
                    pendingCommand.FoodToSend
                });
        }

        if (world.ActiveBattleCampaigns.Any(campaign =>
                campaign.Stage != CampaignStage.Resolved &&
                (campaign.SourceCityId == sourceCity.Id || campaign.TargetCityId == sourceCity.Id ||
                 campaign.SourceCityId == targetCity.Id || campaign.TargetCityId == targetCity.Id)))
        {
            sourceCity.AddTroopAllocation(pendingCommand.TroopAllocation);
            sourceCity.AddSiegeEngineAllocation(pendingCommand.SiegeEngineAllocation);
            AddBattleSupportEquipment(sourceCity, pendingCommand.BattleSupport);
            sourceCity.Gold += pendingCommand.GoldToSend;
            sourceCity.Food += pendingCommand.FoodToSend;
            return LocalizedResult(false, "cmd.attack.campaign_conflict");
        }

        var attackingTroops = pendingCommand.TroopsToSend;
        if (attackingTroops <= 0)
        {
            return LocalizedResult(false, "cmd.attack.no_troops_resolution");
        }

        var attackingFactionId = sourceCity.OwnerFactionId;
        var defendingFactionId = targetCity.OwnerFactionId;
        // Battle log names describe who issued this attack, not the faction
        // leadership after captures, succession, or city ownership changes.
        var attackingRulerNameZh = GetRulerDisplayName(world, attackingFactionId, GameLanguage.TraditionalChinese);
        var defendingRulerNameZh = GetRulerDisplayName(world, defendingFactionId, GameLanguage.TraditionalChinese);
        var attackingRulerNameEn = GetRulerDisplayName(world, attackingFactionId, GameLanguage.English);
        var defendingRulerNameEn = GetRulerDisplayName(world, defendingFactionId, GameLanguage.English);
        var attackingRulerOfficerId = world.GetFaction(attackingFactionId)?.RulerOfficerId ?? 0;
        var defendingOfficerIds = new List<int>(targetCity.OfficerIds);
        void DescribeJoint(CommandResult result)
        {
            if (columns.Count < 2) return;
            string names(GameLanguage lang) => string.Join(" / ", columns.Select(c => GetCityName(world.GetCity(c.SourceCityId)!, lang)));
            AppendLocalizedText(result, $"聯合出征（{names(GameLanguage.TraditionalChinese)}）共 {attackingTroops} 兵。",
                $"Joint attack from {names(GameLanguage.English)} with {attackingTroops} troops.");
        }
        var selectedDefendingOfficerIds = pendingCommand.DefenderOfficerDeployments
            .Select(item => item.OfficerId)
            .Distinct()
            .Where(targetCity.OfficerIds.Contains)
            .ToList();
        var defenderAllocation = pendingCommand.DefenderOfficerDeployments.Count > 0
            ? CreateTroopAllocationFromAttackDeployments(pendingCommand.DefenderOfficerDeployments)
            : null;
        var playerFactionId = _turnManager?.GetPlayerFactionId() ?? -1;
        var playerSupport = pendingCommand.PlayerSupportRequest;
        var playerSupportAccepted = playerSupport is { Status: BattleInvitationStatus.Accepted } &&
            AiPlayerCampaignSupportRules.ValidateResponse(world, pendingCommand, playerSupport);
        if (world.InteractiveBattlesEnabled &&
            (sourceCity.OwnerFactionId == playerFactionId || defendingFactionId == playerFactionId || playerSupportAccepted))
        {
            var jointAttacks = GetPendingJointAttacks(world, pendingCommand);
            var defenderPlan = defendingFactionId == playerFactionId
                ? pendingCommand.DefenderBattlePlan
                : pendingCommand.DefenderBattlePlanOverride ?? BattleCampaignService.ChooseDefenderBattlePlan(world, targetCity, pendingCommand);
            var campaign = BattleCampaignService.CreateCampaign(world, pendingCommand, defenderPlan, jointAttacks);
            BattleCampaignService.DispatchPrewarAllies(world, campaign);
            BattleCampaignService.DispatchDefenseReinforcementRequests(world, campaign, pendingCommand);
            if (playerSupportAccepted && playerSupport != null)
            {
                var deployments = AiPlayerCampaignSupportRules.GetDeployments(playerSupport);
                var invitation = BattleCampaignService.CreateInvitation(campaign, playerSupport.InviterFactionId, playerFactionId, playerSupport.Side,
                    BattleCampaignService.GetRequestedSupportType(playerSupport.RequestedTroops, playerSupport.RequestedGold, playerSupport.RequestedFood),
                    playerSupport.EnvoyOfficerId, playerSupport.RequestedTroops, playerSupport.RequestedGold, playerSupport.RequestedFood, playerSupport.SourceCityId);
                var supportOrder = BattleCampaignService.DispatchReinforcement(world, campaign, playerSupport.SourceCityId, playerSupport.Side, deployments,
                    playerSupport.Gold, playerSupport.Food, playerSupport.Troops > 0 ? CampaignSupplyOwnership.Expedition : CampaignSupplyOwnership.Gift);
                supportOrder.InvitationId = invitation.Id;
                invitation.Status = BattleInvitationStatus.Accepted;
                invitation.DecisionReason = "Player accepted support request.";
                campaign.IsPlayerInvolved = true;
            }
            AiCampaignSupportPlanner.TryRequestSupport(world, campaign, CampaignBattleSide.Attacker);
            AiCampaignSupportPlanner.TryRequestSupport(world, campaign, CampaignBattleSide.Defender);
            foreach (var jointAttack in jointAttacks)
            {
                world.PendingCommands.Remove(jointAttack);
            }

            var jointSourceCities = jointAttacks
                .Select(order => world.GetCity(order.SourceCityId))
                .Where(city => city != null)
                .Select(city => city!)
                .Prepend(sourceCity)
                .ToList();
            var campaignResult = LocalizedResult(
                true,
                jointAttacks.Count > 0 ? "cmd.attack.joint_campaign_started" : "cmd.attack.campaign_started",
                new object[]
                {
                    string.Join(", ", jointSourceCities.Select(city => GetCityName(city, GameLanguage.TraditionalChinese))),
                    GetCityName(targetCity, GameLanguage.TraditionalChinese)
                },
                new object[]
                {
                    string.Join(", ", jointSourceCities.Select(city => GetCityName(city, GameLanguage.English))),
                    GetCityName(targetCity, GameLanguage.English)
                });
            campaignResult.ActiveBattleCampaignId = campaign.Id;
            return campaignResult;
        }

        if (columns.Count > 1)
        {
            var deployed = columns.SelectMany(c => c.AttackOfficerDeployments).ToList();
            foreach (var order in columns.Skip(1))
            {
                world.PendingCommands.Remove(order);
                order.Withdrawn = true;
            }
            attackingTroops = columns.Sum(c => c.TroopsToSend);
            pendingCommand = new PendingCommandData
            {
                Type = CommandType.Attack, ActorFactionId = attackingFactionId, SourceCityId = sourceCity.Id,
                TargetCityId = targetCity.Id, TroopsToSend = attackingTroops,
                OfficerIds = columns.SelectMany(c => c.OfficerIds).ToList(), AttackOfficerDeployments = deployed,
                TroopAllocation = CreateTroopAllocationFromAttackDeployments(deployed),
                FoodToSend = columns.Sum(c => c.FoodToSend), GoldToSend = columns.Sum(c => c.GoldToSend),
                DefenderOfficerDeployments = pendingCommand.DefenderOfficerDeployments
            };
            pendingCommand.TroopAllocation.Siege += columns.Sum(c => c.BattleSupport.TotalEngineerCount);
        }
        var combat = _combatResolver.Resolve(
            world,
            sourceCity,
            targetCity,
            attackingTroops,
            pendingCommand.OfficerIds,
            pendingCommand.AttackOfficerDeployments,
            pendingCommand.TroopAllocation,
            selectedDefendingOfficerIds,
            pendingCommand.DefenderOfficerDeployments,
            defenderAllocation,
            columns.Select(c => c.BattleSupport).ToList(), pendingCommand.FoodToSend);

        int guards = CourtSecurity.ResolveBreach(world, targetCity.Id, attackingTroops, combat);
        void AppendPalaceResult(CommandResult result)
        {
            if (guards == 0 || world.ImperialCourt is not { } court) return;
            var notice = LocalizedResult(true, "palace.result", new object[] { court.ImperialGuards, guards, court.PalaceDefense },
                new object[] { court.ImperialGuards, guards, court.PalaceDefense });
            AppendLocalizedText(result, notice.MessageZhHant, notice.MessageEn);
        }
        var effectiveAttackerLoss = combat.AttackerLosses;
        if (effectiveAttackerLoss > attackingTroops)
        {
            effectiveAttackerLoss = attackingTroops;
        }
        var attackerLossAllocation = ScaleTroopAllocationToTotal(pendingCommand.TroopAllocation, effectiveAttackerLoss);

        var defendingTroopsBeforeBattle = targetCity.Troops;
        var defenderLoss = combat.DefenderLosses;
        if (defenderLoss > targetCity.Troops)
        {
            defenderLoss = targetCity.Troops;
        }

        var defenderLossAllocation = CreateTroopAllocationFromCityProportion(targetCity, defenderLoss);
        targetCity.RemoveTroopAllocation(defenderLossAllocation);
        var battleDeathSummaries = new List<(string ZhHant, string En)>();
        var battleDeathOfficerIds = new HashSet<int>();
        var deferredRulerSuccessions = new Dictionary<int, int>();
        var deferredBattleRulerDeaths = new List<BattleRulerDeathData>();
        var attackerRulerDeath = pendingCommand.OfficerIds
            .Select(officerId => TryResolveBattleRulerDeath(
                world,
                officerId,
                targetCity.OwnerFactionId,
                attackingTroops > 0 ? effectiveAttackerLoss / (float)attackingTroops : 0.0f,
                deferredRulerSuccessions,
                deferredBattleRulerDeaths,
                battleDeathOfficerIds))
            .FirstOrDefault(summary => summary.HasValue);
        if (attackerRulerDeath.HasValue)
        {
            battleDeathSummaries.Add(attackerRulerDeath.Value);
        }

        var defendingBattleOfficerIds = selectedDefendingOfficerIds.Count > 0
            ? selectedDefendingOfficerIds
            : defendingOfficerIds;
        var defenderRulerDeath = defendingBattleOfficerIds
            .Select(officerId => TryResolveBattleRulerDeath(
                world,
                officerId,
                pendingCommand.ActorFactionId,
                defendingTroopsBeforeBattle > 0 ? defenderLoss / (float)defendingTroopsBeforeBattle : 0.0f,
                deferredRulerSuccessions,
                deferredBattleRulerDeaths,
                battleDeathOfficerIds))
            .FirstOrDefault(summary => summary.HasValue);
        if (defenderRulerDeath.HasValue)
        {
            battleDeathSummaries.Add(defenderRulerDeath.Value);
        }

        // Quick resolution produces no BattleReport. Count the battle once, even for joint attacks.
        if (world.History is { } history)
        {
            var attacker = world.GetFaction(attackingFactionId);
            var defender = world.GetFaction(defendingFactionId);
            if (attacker?.IsPlayer == true || defender?.IsPlayer == true)
            {
                history.QuickBattles.Add(new(world.Year * 12 + world.Month, sourceCity.Id, targetCity.Id,
                    attackingFactionId, defendingFactionId, attacker?.LastRulerId ?? 0, defender?.LastRulerId ?? 0,
                    combat.AttackerWon, effectiveAttackerLoss, defenderLoss));
                bool attacking = attacker?.IsPlayer == true;
                var participants = attacking ? pendingCommand.OfficerIds : defendingBattleOfficerIds;
                foreach (int officerId in participants.Distinct())
                    CampaignHistory.Credit(world, attacking ? attackingFactionId : defendingFactionId, officerId,
                        s => s with { Quick = s.Quick + 1, QuickWon = s.QuickWon + (combat.AttackerWon == attacking ? 1 : 0) });
            }
            if (world.GetFaction(attackingFactionId)?.IsPlayer == true)
            {
                history.QuickCommitted += attackingTroops;
                history.QuickLost += effectiveAttackerLoss;
            }
            else if (world.GetFaction(defendingFactionId)?.IsPlayer == true)
            {
                history.QuickCommitted += defendingTroopsBeforeBattle;
                history.QuickLost += defenderLoss;
            }
        }
        if (world.GetFaction(attackingFactionId) is { } attackingSide)
        {
            if (combat.AttackerWon) attackingSide.QuickWins++;
            else attackingSide.QuickLosses++;
        }
        if (defendingFactionId > 0 && world.GetFaction(defendingFactionId) is { } defendingSide)
        {
            if (combat.AttackerWon) defendingSide.QuickLosses++;
            else defendingSide.QuickWins++;
        }
        if (!combat.AttackerWon)
        {
            if (world.GetFaction(attackingFactionId) is { IsPlayer: false })
                world.RecentAutoDefeats.Add(new(QuestRules.Date(world), attackingFactionId, sourceCity.Id,
                    targetCity.Id, defendingFactionId, effectiveAttackerLoss * 2L >= attackingTroops,
                    columns.Count > 1 ? columns.Skip(1).Select(c => c.SourceCityId).ToArray() : null));
            var aiCapturedOfficerResults = new List<CommandResult>();
            var capturedAttackerOfficerIds = CaptureBattleLoserOfficers(
                world,
                defendingFactionId,
                targetCity.Id,
                pendingCommand.OfficerIds,
                pendingCommand.AttackOfficerDeployments,
                attackerLossAllocation,
                attackingTroops,
                effectiveAttackerLoss,
                battleDeathOfficerIds,
                deferredRulerSuccessions);
            ResolveDeferredRulerSuccessions(world, deferredRulerSuccessions);
            battleDeathSummaries.AddRange(BuildDeferredBattleRulerDeathSummaries(world, deferredBattleRulerDeaths));
            QueueCapturedOfficersForWinner(world, defendingFactionId, targetCity.Id, capturedAttackerOfficerIds);
            if (defendingFactionId != _turnManager?.GetPlayerFactionId())
            {
                aiCapturedOfficerResults.AddRange(AutoResolvePendingCapturedOfficers(world, defendingFactionId));
            }

            AwardBattleExperience(world, pendingCommand.OfficerIds, 16);
            AwardBattleExperience(world, defendingOfficerIds, 22);
            int returnedGold = 0, returnedFood = 0;
            // Only surviving attackers return; carried supply refund stays partial to preserve expedition risk.
            var returningTroops = attackingTroops - effectiveAttackerLoss;
            int assigned = 0, sent = 0;
            foreach (var order in columns)
            {
                var origin = world.GetCity(order.SourceCityId)!;
                sent += order.TroopsToSend;
                int through = (int)((long)returningTroops * sent / attackingTroops);
                origin.AddTroopAllocation(ScaleTroopAllocationToTotal(order.TroopAllocation, through - assigned));
                assigned = through;
                origin.AddSiegeEngineAllocation(order.SiegeEngineAllocation);
                AddBattleSupportEquipment(origin, order.BattleSupport);
                int gold = (int)(order.GoldToSend * FailedAttackSupplyReturnRatio);
                int grain = (int)(order.FoodToSend * FailedAttackSupplyReturnRatio);
                origin.Gold += gold;
                origin.Food += grain;
                returnedGold += gold;
                returnedFood += grain;
            }

            var failedResult = LocalizedResult(
                true,
                "cmd.attack.failed",
                new object[]
                {
                    attackingRulerNameZh,
                    GetCityName(sourceCity, GameLanguage.TraditionalChinese),
                    defendingRulerNameZh,
                    GetCityName(targetCity, GameLanguage.TraditionalChinese),
                    returningTroops,
                    returnedGold,
                    returnedFood
                },
                new object[]
                {
                    attackingRulerNameEn,
                    GetCityName(sourceCity, GameLanguage.English),
                    defendingRulerNameEn,
                    GetCityName(targetCity, GameLanguage.English),
                    returningTroops,
                    returnedGold,
                    returnedFood
                });
            failedResult.AttackerRulerOfficerId = attackingRulerOfficerId;
            failedResult.AutoCapturedCity = false;
            failedResult.AutoSources = columns.Count;
            DescribeJoint(failedResult);
            failedResult.AutoDefenderId = defendingFactionId;
            AppendPalaceResult(failedResult);
            failedResult.FollowUpResults = aiCapturedOfficerResults;
            if (battleDeathSummaries.Count > 0)
            {
                AppendLocalizedText(
                    failedResult,
                    string.Join(" ", battleDeathSummaries.Select(item => item.ZhHant)),
                    string.Join(" ", battleDeathSummaries.Select(item => item.En)));
            }
            AppendCaptureSummaryText(failedResult, world, capturedAttackerOfficerIds);

            return failedResult;
        }

        // A captured city never inherits its former owner's work orders.  This
        // applies equally to player and AI cities, including paused schedules.
        StorageConditionRules.OnCapture(targetCity);
        world.InternalAffairsSchedules.RemoveAll(schedule => schedule.CityId == targetCity.Id);
        targetCity.Capture(sourceCity.OwnerFactionId, world.Year, world.Month);
        ClearCityPrefectAuthorization(targetCity);
        var aiCapturedOfficerResultsAfterVictory = new List<CommandResult>();
        var capturedDefenderOfficerIds = CaptureBattleLoserOfficers(
            world,
            sourceCity.OwnerFactionId,
            targetCity.Id,
            defendingBattleOfficerIds,
            pendingCommand.DefenderOfficerDeployments,
            defenderLossAllocation,
            defendingTroopsBeforeBattle,
            defenderLoss,
            battleDeathOfficerIds,
            deferredRulerSuccessions);
        ResolveDeferredRulerSuccessions(world, deferredRulerSuccessions);
        battleDeathSummaries.AddRange(BuildDeferredBattleRulerDeathSummaries(world, deferredBattleRulerDeaths));
        QueueCapturedOfficersForWinner(world, sourceCity.OwnerFactionId, targetCity.Id, capturedDefenderOfficerIds);
        if (sourceCity.OwnerFactionId != _turnManager?.GetPlayerFactionId())
        {
            aiCapturedOfficerResultsAfterVictory.AddRange(AutoResolvePendingCapturedOfficers(world, sourceCity.OwnerFactionId));
        }
        AwardBattleExperience(world, pendingCommand.OfficerIds, 26);
        AwardBattleExperience(world, defendingOfficerIds, 12);
        var defendingPrefectOutcome = ResolveCapturedCityOfficers(world, targetCity, defendingFactionId);
        var garrison = attackingTroops - effectiveAttackerLoss;
        if (garrison < 100)
        {
            garrison = 100;
        }

        var garrisonAllocation = ScaleTroopAllocationToTotal(pendingCommand.TroopAllocation, garrison);
        targetCity.AddTroopAllocation(garrisonAllocation);
        targetCity.ClearSiegeEngines();
        foreach (var order in columns)
        {
            targetCity.AddSiegeEngineAllocation(order.SiegeEngineAllocation);
            AddBattleSupportEquipment(targetCity, order.BattleSupport);
        }
        targetCity.Gold += pendingCommand.GoldToSend;
        targetCity.Food += pendingCommand.FoodToSend;
        // The lead column takes command of the garrison. Supporting officers return to their posts.
        TransferOfficers(world, sourceCity, targetCity, columns[0].OfficerIds, out var attackingPrefectOutcome);
        sourceCity.Loyalty = ClampStat(sourceCity.Loyalty + 2);

        var successResult = LocalizedResult(
            true,
            "cmd.attack.success",
            new object[]
            {
                attackingRulerNameZh,
                GetCityName(sourceCity, GameLanguage.TraditionalChinese),
                defendingRulerNameZh,
                GetCityName(targetCity, GameLanguage.TraditionalChinese),
                garrison,
                pendingCommand.GoldToSend,
                pendingCommand.FoodToSend
            },
            new object[]
            {
                attackingRulerNameEn,
                GetCityName(sourceCity, GameLanguage.English),
                defendingRulerNameEn,
                GetCityName(targetCity, GameLanguage.English),
                garrison,
                pendingCommand.GoldToSend,
                pendingCommand.FoodToSend
            });
        successResult.AttackerRulerOfficerId = attackingRulerOfficerId;
        successResult.AutoCapturedCity = true;
        successResult.AutoSources = columns.Count;
        DescribeJoint(successResult);
        successResult.AutoDefenderId = defendingFactionId;
        AppendPalaceResult(successResult);
        successResult.FollowUpResults = aiCapturedOfficerResultsAfterVictory;
        if (battleDeathSummaries.Count > 0)
        {
            AppendLocalizedText(
                successResult,
                string.Join(" ", battleDeathSummaries.Select(item => item.ZhHant)),
                string.Join(" ", battleDeathSummaries.Select(item => item.En)));
        }
        AppendCaptureSummaryText(successResult, world, capturedDefenderOfficerIds);

        AppendPrefectAutoAppointmentOutcome(successResult, defendingPrefectOutcome);
        AppendPrefectAutoAppointmentOutcome(successResult, attackingPrefectOutcome);
        return successResult;
    }

    private static void AddBattleSupportEquipment(CityData city, BattleSupportDeploymentData support)
    {
        if (support.SupplyCart)
        {
            city.SupplyCartCount += 1;
        }
    }


}
