using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;
using Project = ThreeKingdom.Data.ConstructionProjectType;
using Cost = ThreeKingdom.Core.ConstructionRules.StrategicResourceCost;

namespace ThreeKingdom.Core;

public partial class CommandResolver
{
    private sealed record RepairAid(Project Facility, CityData? Donor, Cost Cargo);

    private static bool HasIncomingMaterials(WorldState world, CityData city, Project project)
    {
        var cost = StorageConditionRules.Cost(city, project);
        return world.PendingCommands.Any(c => c.Type == CommandType.Move && c.ActorFactionId == city.OwnerFactionId &&
            c.TargetCityId == city.Id && ((city.Wood < cost.Wood && c.WoodToSend > 0) ||
                (city.Metal < cost.Metal && c.MetalToSend > 0) || (city.Stone < cost.Stone && c.StoneToSend > 0)));
    }

    // A null donor means existing shipments cover the entire shortage.
    private static RepairAid? FindRepairAid(WorldState world, CityData city)
    {
        if (city.Gold < InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(InternalAffairsJobType.Construction, 1) ||
            (city.Food < 500 && city.Farm < 100) || (city.Defense < 25 && city.Stone >= 2))
            return null;

        var local = StorageConditionRules.PlanRepair(world, city);
        if (local.Project != Project.None)
        {
            // Do not gather or buy again if the required materials are already coming.
            if (ConstructionRules.CanAffordResourceCost(city, StorageConditionRules.Cost(city, local.Project))) return null;
            var preserveWorkGold = local.Gather && !StorageConditionRules.CanFundGatherAndRepair(city);
            return FindShipment(world, city, local.Project, inboundOnly: !preserveWorkGold);
        }
        foreach (var project in StorageConditionRules.Facilities.OrderBy(p => StorageConditionRules.Health(city, p)))
        {
            if (StorageConditionRules.Health(city, project) == 100 ||
                StorageConditionRules.RepairState(world, city, project) != null) continue;
            var aid = FindShipment(world, city, project);
            if (aid != null) return aid;
        }
        var target = city.DevelopmentDirection == CityDevelopmentDirection.Commerce && city.MarketProgress > 0
            ? Project.Market
            : city.DevelopmentDirection is CityDevelopmentDirection.Workshop or CityDevelopmentDirection.Horses
            ? CityDevelopmentDirectionRules.ChooseConstruction(world, city)
            : CityDevelopmentDirectionRules.StorageTarget(city);
        if (!ConstructionRules.IsFacilityProject(target) || ConstructionRules.IsAtMaximumLevel(city, target) ||
            StorageConditionRules.Health(city, target) < 100 || CityDevelopmentDirectionRules.CanBuild(city, target) ||
            CityDevelopmentDirectionRules.CanGatherMissingMaterials(city, target) ||
            world.InternalAffairsSchedules.Any(s => s.CityId == city.Id && s.JobType == InternalAffairsJobType.Construction &&
                s.State is InternalAffairsScheduleState.Active or InternalAffairsScheduleState.Paused)) return null;
        return FindShipment(world, city, target);
    }

    private static RepairAid? FindShipment(WorldState world, CityData city, Project project, bool inboundOnly = false)
    {
        var cost = StorageConditionRules.Cost(city, project);
        var moves = world.PendingCommands.Where(c => c.Type == CommandType.Move && c.ActorFactionId == city.OwnerFactionId).ToList();
        var inbound = moves.Where(c => c.TargetCityId == city.Id).ToList();
        var cargo = new Cost(
            Math.Max(0, cost.Wood - city.Wood - inbound.Sum(c => c.WoodToSend)),
            Math.Max(0, cost.Metal - city.Metal - inbound.Sum(c => c.MetalToSend)),
            Math.Max(0, cost.Stone - city.Stone - inbound.Sum(c => c.StoneToSend)));
        if (cargo.IsEmpty) return new RepairAid(project, null, cargo);
        if (inboundOnly || cost.Wood > MarketRules.GetCapacity(city, MarketProductType.Wood) ||
            cost.Metal > MarketRules.GetCapacity(city, MarketProductType.Metal) ||
            cost.Stone > MarketRules.GetCapacity(city, MarketProductType.Stone)) return null;

        var reserve = ConstructionRules.GetResourceCost(Project.ResourceDepot);
        var player = world.GetFaction(city.OwnerFactionId)?.IsPlayer == true;
        foreach (var donor in world.Cities.OrderBy(c => c.Id))
        {
            if (donor.Id == city.Id || donor.OwnerFactionId != city.OwnerFactionId ||
                !donor.ConnectedCityIds.Contains(city.Id) || GetCityPrefect(world, donor) == null ||
                (donor.PrefectAuthorizationType != PrefectAuthorizationType.Full &&
                    (player || donor.PrefectAuthorizationType != PrefectAuthorizationType.None)) ||
                CaravanRoadRiskRules.Assess(world, donor, city).Level != CaravanRoadRiskLevel.Safe ||
                StorageConditionRules.Facilities.Any(p => StorageConditionRules.Health(donor, p) < 100)) continue;

            var outgoing = moves.Where(c => !c.IsTraveling && c.SourceCityId == donor.Id).ToList();
            if ((cargo.Wood > 0 && donor.Wood - outgoing.Sum(c => c.WoodToSend) < reserve.Wood + cargo.Wood) ||
                (cargo.Metal > 0 && donor.Metal - outgoing.Sum(c => c.MetalToSend) < reserve.Metal + cargo.Metal) ||
                (cargo.Stone > 0 && donor.Stone - outgoing.Sum(c => c.StoneToSend) < reserve.Stone + cargo.Stone)) continue;
            return new RepairAid(project, donor, cargo);
        }
        return null;
    }

    private void DispatchRepairAid(WorldState world, Dictionary<int, Project> requests,
        Dictionary<int, (string Zh, string En)> blocks, List<CommandResult> results)
    {
        // Recheck after all domestic work, so donors spend their own materials first.
        foreach (var (id, project) in requests.OrderBy(pair => pair.Key))
        {
            var city = world.GetCity(id)!;
            var aid = FindShipment(world, city, project);
            if (aid == null) continue;
            if (aid.Donor != null)
            {
                var order = Execute(new CommandRequest
                {
                    Type = CommandType.Move, ActorFactionId = city.OwnerFactionId,
                    SourceCityId = aid.Donor.Id, TargetCityId = city.Id,
                    RepairAidProject = project,
                    GovernorId = Governance.Governor(world, aid.Donor)?.Id ?? 0,
                    WoodToSend = aid.Cargo.Wood, MetalToSend = aid.Cargo.Metal, StoneToSend = aid.Cargo.Stone
                });
                if (!order.Success) continue;
                order.IsPlayerRelated = city.OwnerFactionId == _turnManager?.GetPlayerFactionId();
                var repair = StorageConditionRules.Health(city, project) < 100;
                string Aid(GameLanguage language) => _localization?.FormatForLanguage(language,
                    repair ? "fmt.aid_repairs" : "fmt.aid_construction",
                    GetCityName(city, language), GetConstructionProjectName(project, language)) ?? string.Empty;
                AppendLocalizedText(order, Aid(GameLanguage.TraditionalChinese), Aid(GameLanguage.English));
                results.Add(order);
            }
            blocks.Remove(city.Id);
        }
    }
}
