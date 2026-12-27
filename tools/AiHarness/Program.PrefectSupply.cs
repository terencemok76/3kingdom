using ThreeKingdom.Core;
using ThreeKingdom.Data;
using Goods = ThreeKingdom.Core.PrefectSupply.Goods;

namespace AiHarness;

internal static partial class Program
{
    private static void TestPrefectSupply(LocalizationService locale)
    {
        var f = new FactionData { Id = 1, IsPlayer = true, RulerOfficerId = 1, DomesticPolicy = DomesticPolicy.Expansion };
        var w = new WorldState { Year = 190, Month = 2, Factions = [f] };
        CityData City(int id, params int[] links)
        {
            var c = new CityData { Id = id, Name = $"City{id}", OwnerFactionId = 1, Food = 4000, Gold = 2000,
                Farm = 60, Commercial = 60, Defense = 70, Loyalty = 90, Metal = 120, Wood = 120, Stone = 120,
                Population = 60000, PrefectAuthorizationType = PrefectAuthorizationType.Full,
                OfficerIds = [id], ConnectedCityIds = links.ToList() };
            var o = new OfficerData { Id = id, CityId = id, Politics = 65, Intelligence = 60, Leadership = 55 };
            OfficerAppointmentRules.AddAppointment(o, OfficerAppointmentRules.Governor);
            f.OfficerIds.Add(id);
            w.Officers.Add(o);
            w.Cities.Add(c);
            return c;
        }
        var source = City(1, 2);
        var relay = City(2, 1, 3);
        relay.PrefectAuthorizationType = PrefectAuthorizationType.None;
        var target = City(3, 2);
        var plan = new AnnualPlan(w.Year, w.Month, 1, 3, f.DomesticPolicy, ForeignPolicy.Neutral, 0, 500, [1], 0);
        f.LastAnnualPlan = plan;
        var (turn, resolver, _) = CreateServices(w);
        List<PrefectSupply.Allocation> Forecast() => PrefectSupply.Plan(w, f, plan);
        PrefectSupply.Allocation? Send() => Forecast().SingleOrDefault(a => a.Source != null);
        target.Food = 100;
        var aid = Send();
        Assert(aid is { Need.Item: Goods.Food, Quantity: 1500, Legs: 2, Risk: false } &&
            aid.Describe(locale).Contains("1500") && w.PendingCommands.Count == 0 && source.Food == 4000,
            "Supply forecast prioritizes hunger without changing stocks", "");
        relay.PrefectAuthorizationType = PrefectAuthorizationType.Full;
        relay.Food = 2750;
        target.InfantryTroops = 8800;
        Assert(Send() is { Source.Id: 2, Legs: 1, Quantity: 250 }, "Emergency food arrives before upkeep", "");
        relay.Gold = 60;
        Assert(Forecast().Any(a => a.Source == relay && a.Need.Item == Goods.Food &&
            a.Order().GoldToSend == 0 && relay.Food - a.Quantity >= 2500), "Surplus grain can rescue a neighbor without gold", "");
        Assert(Forecast().Any(a => a.Source == source && a.Need.City == relay && a.Need.Item == Goods.Gold) &&
            Forecast().Count(a => a.Source != null) == 2, "Emergency donor receives working capital from a third city", "");
        relay.Gold = 2000;
        relay.Food = 2550;
        Assert(Send() is { Source.Id: 1, Legs: 2 }, "Insufficient local shipment has no emergency bonus", "");
        target.InfantryTroops = 0;
        relay.Food = 4000;
        relay.PrefectAuthorizationType = PrefectAuthorizationType.None;
        source.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        Assert(Send() == null, "Supply respects partial donor", "");
        source.PrefectAuthorizationType = PrefectAuthorizationType.Full;
        target.PrefectAuthorizationType = PrefectAuthorizationType.None;
        Assert(Forecast().Count == 0, "Supply respects direct recipient", "");
        target.PrefectAuthorizationType = PrefectAuthorizationType.Full;
        relay.RoadTerrains[3] = RoadTerrain.Sea;
        Assert(Send() == null, "Supply rejects hazardous intermediate leg", "");
        relay.RoadTerrains[3] = RoadTerrain.River;
        Assert(Send()?.Risk == true, "Supply identifies low risk", "");
        relay.RoadTerrains.Clear();
        relay.OwnerFactionId = 2;
        Assert(Send() == null, "Supply requires friendly path", "");
        relay.OwnerFactionId = 1;
        w.PendingCommands.Add(new PendingCommandData { Type = CommandType.Move, ActorFactionId = 1, SourceCityId = 1,
            TargetCityId = 3, FoodToSend = 1400 });
        Assert(Send() == null && Forecast().Single(a => a.Need.Item == Goods.Food).Need.Gap == 1000,
            "Supply protects manual order and deducts incoming cargo", "");
        w.PendingCommands.Clear();
        target.Food = 4000;
        target.Gold = 0;
        Assert(Send() is { Need.Item: Goods.Gold, Quantity: 500 }, "Supply transfers operating gold", "");
        target.Gold = 2000;
        source.Horses = 200;
        Assert(Send() is { Need.Item: Goods.Horses, Quantity: 50 }, "Supply retains horse reserve", "");
        source.SiegeWorkshopLevel = 1;
        source.RamCount = 1;
        Assert(Send() is { Need.Item: Goods.Ram, Quantity: 1 }, "Supply equips expansion focus", "");
        source.Horses = source.RamCount = source.SiegeWorkshopLevel = 0;
        target.SiegeWorkshopLevel = 1;
        target.Metal = 0;
        source.Metal = 55;
        Assert(Send() is { Need.Item: Goods.Metal, Quantity: 10 }, "Supply protects raw reserves", "");
        source.Metal = 120;
        var mine = City(4, 2);
        relay.ConnectedCityIds.Add(4);
        mine.ResourceDeposits.Add(new CityResourceDepositData { Type = StrategicResourceType.Metal, MonthlyYield = 5, RemainingReserve = 500 });
        Assert(Send()?.Source == mine, "Supply prefers matching industry", "");
        mine.PrefectAuthorizationType = PrefectAuthorizationType.None;
        var results = turn.ResolvePendingCommandsExceptAttack(resolver);
        Assert(results.Any(r => r.IsLogisticsOrder && r.IsPlayerRelated == true) &&
            w.PendingCommands.SingleOrDefault() is { IsTraveling: true, MetalToSend: 30, CurrentRouteIndex: 1 } &&
            source.Metal == 90 && target.Metal == 0 && relay.Metal == 120, "Supply first leg deducts once",
            $"{source.Metal}/{relay.Metal}/{target.Metal}/{w.PendingCommands.Count}");
        Assert(Send() == null, "Supply does not duplicate goods in transit", "");
        Assert(f.Governance!.Records.All(r => r.Deliveries.Count == 0), "Governance excludes transit", "");
        var sender = w.PendingCommands.Single().GovernorId;
        Assert(sender == source.Id, "Governance preserves dispatch governor", "");
        w.Month++;
        turn.ResolvePendingCommandsExceptAttack(resolver);
        Assert(source.Metal == 90 && target.Metal == 30 && w.PendingCommands.Count == 0,
            "Supply arrives after second leg", $"{source.Metal}/{target.Metal}");
        Assert(f.Governance.Records.Single(r => r.OfficerId == sender).Deliveries.Single() is
            { Metal: 30, Month: 3, TargetCityId: 3 }, "Governance delivery counted once", "");
        source.SiegeWorkshopLevel = source.RamCount = 1;
        var ram = Send();
        var request = ram!.Order();
        request.GovernorId = sender;
        Assert(ram.Need.Item == Goods.Ram && resolver.Execute(request).Success,
            "Supply schedules siege cargo", "");
        var order = w.PendingCommands.Single();
        Assert(resolver.ResolvePendingCommand(order).Success && order.IsTraveling && source.RamCount == 0 &&
            target.RamCount == 0 && Send() == null, "Supply ram leaves workshop and is counted in transit", "");
        relay.ConnectedCityIds.Remove(target.Id);
        Assert(!resolver.ResolvePendingCommand(order).Success && !order.IsTraveling &&
            relay.RamCount == 1 && target.RamCount == 0 && source.RamCount == 0,
            "Supply interruption unloads at last friendly city", "");
        w.PendingCommands.Clear();
        relay.ConnectedCityIds.Add(target.Id);
        Assert(f.Governance.Records.Sum(r => r.Deliveries.Count) == 1, "Governance excludes interrupted cargo", "");
        source.SiegeWorkshopLevel = 0;
        target.FoodStorageCapacity = 1200;
        target.GranaryLevel = 0;
        target.Food = 100;
        Assert(Send() is { Need.Item: Goods.Food, Quantity: 1100 }, "Supply caps shipment at storage capacity", "");
        w.PendingCommands.Add(new PendingCommandData { Type = CommandType.Attack, ActorFactionId = 1,
            SourceCityId = source.Id, TargetCityId = 5 });
        Assert(Send() == null, "Supply preserves a pending campaign source", "");
        w.PendingCommands.Clear();
        target.FoodStorageCapacity = 5000;
        target.Food = 4000;
        target.InfantryTroops = 1500;
        source.InfantryTroops = 3000;
        source.Food = 4000;
        target.SiegeWorkshopLevel = 0;
        target.ConnectedCityIds.Add(5);
        var enemy = new CityData { Id = 5, OwnerFactionId = 2, InfantryTroops = 3000, Defense = 40, ConnectedCityIds = [3] };
        w.Cities.Add(enemy);
        w.Factions.Add(new FactionData { Id = 2 });
        var campaign = new AnnualMilitaryPlan(MilitaryPosture.Limited, 2, 3, 5);
        plan = plan with { Military = campaign, Domestic = DomesticPolicy.Prosperity, Target = 50 };
        f.DomesticPolicy = plan.Domestic;
        f.LastAnnualPlan = plan;
        AnnualReadiness.Stage? Stage() => AnnualReadiness.Project(w, f, plan);
        Assert(Stage() is { Infantry: 0, Scouted: false, NeedsRam: false } &&
            !Forecast().Any(a => a.Need.Item == Goods.Infantry), "Muster waits for reconnaissance", "");
        w.UpsertCityIntel(f.Id, enemy.Id, 6);
        Assert(Stage() is { Infantry: 250, NeedsRam: true } &&
            AnnualPrefectRules.Decide(w, target, w.GetOfficer(target.Id), plan) is { Infantry: > 0 and <= 250 },
            "Muster recruits independently of completed domestic goal", Stage()?.Infantry.ToString() ?? "inactive");
        source.SiegeWorkshopLevel = 1;
        Assert(AnnualPrefectRules.Decide(w, source, w.GetOfficer(1), plan) is { Job: InternalAffairsJobType.Manufacturing },
            "Muster assigns a rear workshop", "");
        source.SiegeWorkshopLevel = 0;
        Assert(AnnualReadiness.Project(w, f, plan with { Military = campaign with { Posture = MilitaryPosture.Offensive } })
            is { Infantry: 500 }, "Muster scales with posture", "");
        target.Food = 1900;
        Assert(Send() is { Need.Item: Goods.Food } && !Forecast().Any(a => a.Need.Item == Goods.Infantry),
            "Muster stocks grain before troops", "");
        target.Food = 4000;
        target.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        Assert(Stage() == null, "Muster respects partial control", "");
        target.PrefectAuthorizationType = PrefectAuthorizationType.Full;
        var targetGovernor = w.GetOfficer(target.Id)!;
        targetGovernor.CaptiveFactionId = 2;
        Assert(Stage() == null && AnnualReadiness.Summary(w, f, plan, true) == "無可用太守",
            "Muster explains unavailable governor", "");
        targetGovernor.CaptiveFactionId = 0;
        w.PendingCommands.Add(new PendingCommandData { Type = CommandType.Move, ActorFactionId = f.Id,
            SourceCityId = target.Id, TargetCityId = source.Id, FoodToSend = 100 });
        Assert(Stage() == null && AnnualReadiness.Summary(w, f, plan, false) == "Movement ordered",
            "Muster explains conflicting manual movement", "");
        w.PendingCommands.Clear();
        f.DomesticPolicy = DomesticPolicy.Defense;
        Assert(AnnualPrefectRules.Current(w, target) == null &&
            AnnualReadiness.Summary(w, f, plan, true).Contains("內政已改"), "Muster explains superseded policy", "");
        f.DomesticPolicy = plan.Domestic;
        var treaty = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 2);
        treaty.Status = DiplomacyStatusType.Truce;
        treaty.RemainingMonths = 2;
        Assert(Stage() == null, "Muster pauses during truce", "");
        treaty.RemainingMonths = 0;
        enemy.InfantryTroops = 100;
        target.InfantryTroops = 2500;
        Assert(Stage() is { Infantry: 0 }, "Muster stops when enemy weakens", "");
        enemy.InfantryTroops = 3000;
        target.Loyalty = AnnualReadiness.RecruitmentFloor + 1;
        Assert(AnnualPrefectRules.Decide(w, target, w.GetOfficer(3), plan) is { Infantry: 100 },
            "Muster keeps a loyalty buffer", "");
        target.Loyalty = StabilityForecast.LoyaltyGoal - 1;
        Assert(AnnualPrefectRules.Decide(w, target, w.GetOfficer(3), plan) is { ReliefGold: > 0, Infantry: 0 },
            "Muster prioritizes relief below the stability threshold", "");
        target.Loyalty = StabilityForecast.LoyaltyGoal;
        Assert(Stage() is { Infantry: 250 } && AnnualPrefectRules.Decide(w, target, w.GetOfficer(3), plan)?.Infantry is not > 0,
            "Muster adjusts to enemy reinforcements without draining loyalty", "");
        Assert(Send() is { Need.Item: Goods.Infantry, Source.Id: 1, Quantity: 250 },
            "Muster chooses rear infantry", Send()?.Describe(locale) ?? "none");
        turn.ResolvePendingCommandsExceptAttack(resolver);
        Assert(w.PendingCommands.Any(p => p.Type == CommandType.Move && p.TroopAllocation.Infantry == 250 && p.IsTraveling)
            && source.InfantryTroops == 2750 && target.InfantryTroops == 2500, "Muster dispatches through normal movement", "");
        enemy.InfantryTroops = 1100;
        Assert(Stage() is { Infantry: 70 }, "Muster deducts transit after wall adjustment", Stage()?.Infantry.ToString() ?? "inactive");
        enemy.InfantryTroops = 1000;
        Assert(Stage() is { Infantry: 0 }, "Muster counts troops in transit", "");
        plan = plan with { Military = new(MilitaryPosture.Defend) };
        f.LastAnnualPlan = plan;
        w.Month++;
        turn.ResolvePendingCommandsExceptAttack(resolver);
        Assert(Stage() == null && target.InfantryTroops == 2750 && source.InfantryTroops == 2750 &&
            f.Governance.Records.SelectMany(r => r.Deliveries).Any(d => d.Troops == 250 && d.TargetCityId == 3) &&
            !w.PendingCommands.Any(p => p.Type == CommandType.Attack), "Muster honors existing transfers after plan change", "");
        w.Year++;
        Assert(Forecast().Count == 0, "Supply expires with annual plan", "");
    }
}
