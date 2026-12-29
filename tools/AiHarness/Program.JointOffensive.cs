using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestJointOffensive(Func<WorldState> scenario)
    {
        WorldState Setup(bool three = false)
        {
            var w = scenario();
            w.InteractiveBattlesEnabled = false;
            var target = w.GetCity(2)!;
            target.InfantryTroops = three ? 4800 : 3100;
            target.Defense = 20;
            foreach (int id in three ? new[] { 3, 4 } : new[] { 4 })
            {
                var city = w.GetCity(id)!;
                city.InfantryTroops = 4000;
                city.Food = 4000;
                city.ConnectedCityIds.Add(2);
                target.ConnectedCityIds.Add(id);
            }
            return w;
        }
        static PendingCommandData[] Orders(WorldState w)
        {
            CreateServices(w).Ai.RunFactionAppointmentDecisions(1);
            return w.PendingCommands.Where(c => c.Type == CommandType.Attack).ToArray();
        }
        WorldState Equipped()
        {
            var state = Setup();
            var main = state.GetCity(1)!;
            var wing = state.GetCity(4)!;
            main.InfantryTroops = wing.InfantryTroops = 3900;
            main.EngineerTroops = wing.EngineerTroops = 100;
            main.RoadTerrains[2] = RoadTerrain.River;
            main.CatapultCount = wing.LadderCount = wing.RamCount = wing.SupplyCartCount = 1;
            state.GetCity(2)!.Defense = 60;
            state.GetCity(2)!.InfantryTroops = 2700;
            return state;
        }
        var w = Equipped();
        var workshop = w.GetCity(1)!;
        workshop.SiegeWorkshopLevel = 1;
        workshop.Wood = workshop.Metal = workshop.Stone = 100;
        workshop.CatapultCount = 0;
        Assert(AiConstructionRules.LocalSupport(w, workshop).ProjectType == ConstructionProjectType.Catapult,
            "BA10 fortified target prompts local catapult production", "");
        workshop.Wood = 15;
        Assert(AiConstructionRules.LocalSupport(w, workshop).ProjectType == ConstructionProjectType.SupplyCart,
            "BA10 limited materials allow a cart", "");
        w.CityIntelRecords.Clear();
        Assert(!AiConstructionRules.LocalSupport(w, workshop).IsValid, "BA10 no hidden wall information", "");
        w = Equipped();
        w.GetCity(2)!.Defense = 20;
        var river = Orders(w);
        Assert(river.Length == 2 && river.Sum(o => o.BattleSupport.EngineerTeamCount) == 50 &&
            river.Sum(o => o.SiegeEngineAllocation.Total) == 0, "BA10 river approach needs workers even without heavy engines", "");
        w = Equipped();
        foreach (int id in new[] { 1, 4 }) w.GetCity(id)!.EngineerTroops = 19;
        var understaffed = Orders(w);
        Assert(understaffed.Length == 2 && understaffed.All(c => c.BattleSupport.TotalEngineerCount == 0),
            "BA10 crews cannot pool across cities to launch unstaffed equipment", "");
        w = Equipped();
        var equipped = Orders(w);
        Assert(equipped.Length == 2 && equipped.All(c => c.TroopsToSend == 2666 && c.TroopAllocation.Siege == 100 &&
            c.TroopAllocation.Infantry == 2566 && w.GetCity(c.SourceCityId)!.EngineerTroops == 0) &&
            w.GetCity(1)!.CatapultCount == 0 && w.GetCity(4)! is { SupplyCartCount: 0, RamCount: 0, LadderCount: 0 },
            "BA10 reserve 200 personnel and four assets within the original march limit", $"orders={equipped.Length}");
        if (equipped.Length == 2)
        {
            var services = CreateServices(w);
            services.Turn.ResolvePendingCommands(services.Resolver);
            Assert(w.GetCity(2)! is { OwnerFactionId: 1, CatapultCount: 1, RamCount: 1, SupplyCartCount: 1,
                LadderCount: 1, EngineerTroops: > 0 }, "BA10 capture deposits equipment from both cities", "");
            w = Equipped();
            w.InteractiveBattlesEnabled = true;
            Orders(w);
            services = CreateServices(w);
            services.Turn.ResolvePendingCommands(services.Resolver);
            var campaign = w.ActiveBattleCampaigns.Single();
            var teams = campaign.Teams.Where(t => t.Side == CampaignBattleSide.Attacker).ToList();
            Assert(campaign.AttackerBattleSupport is { EquipmentCount: 4, EngineerTeamCount: 50 } &&
                teams.Count(t => t.EquipmentType != BattleEquipmentType.None) == 4 &&
                teams.Any(t => t.OriginCityId == 1 && t.EquipmentType == BattleEquipmentType.Catapult) &&
                teams.Any(t => t.OriginCityId == 1 && t.TroopType == TroopType.Engineer && t.ActiveTroops == 50) &&
                teams.Any(t => t.OriginCityId == 4 && t.EquipmentType == BattleEquipmentType.SupplyCart) &&
                teams.Sum(t => t.EquipmentType == BattleEquipmentType.None ? t.ActiveTroops :
                    BattleSupportRules.GetRequiredEngineerCount(t.EquipmentType)) == 5332,
                "BA10 tactical teams retain origins and crews", $"teams={teams.Count}");
            foreach (bool cancel in new[] { true, false })
            {
                w = Equipped();
                var sent = Orders(w);
                if (cancel) w.GetCity(2)!.OwnerFactionId = 0;
                else w.GetCity(2)!.InfantryTroops = 18000;
                services = CreateServices(w);
                services.Turn.ResolvePendingCommands(services.Resolver);
                Assert(w.GetCity(1)!.CatapultCount == 1 && w.GetCity(4)! is { SupplyCartCount: 1, RamCount: 1, LadderCount: 1 }
                    && sent.All(c => cancel ? w.GetCity(c.SourceCityId) is { Troops: 4000, EngineerTroops: 100, Food: 4000 } :
                        w.GetCity(c.SourceCityId) is { Troops: < 4000, EngineerTroops: > 0 and < 100 }),
                    "BA10 restore per-origin equipment", $"cancel={cancel}");
            }
            w = Equipped();
            w.GetCity(2)!.InfantryTroops = 3500;
            var resolver = new CombatResolver();
            CombatResult Fight(int grain, params BattleSupportDeploymentData[] support) =>
                resolver.Resolve(w, w.GetCity(1)!, w.GetCity(2)!, 5332, [11, 14],
                    attackingAllocation: new() { Infantry = 5132, Siege = 200 }, support: support, grain: grain);
            var plain = Fight(804);
            var kit = equipped.Select(c => c.BattleSupport).ToArray();
            var dry = Fight(0, kit);
            var full = Fight(804, kit);
            Assert(plain.AttackerLosses > dry.AttackerLosses && dry.AttackerLosses > full.AttackerLosses,
                "BA10 equal armies without assets / equipped without grain / supplied",
                $"losses={plain.AttackerLosses}/{dry.AttackerLosses}/{full.AttackerLosses}, wins={plain.AttackerWon}/{dry.AttackerWon}/{full.AttackerWon}");
            Assert(Fight(798, kit).AttackerLosses == dry.AttackerLosses && Fight(801, kit).AttackerLosses == full.AttackerLosses,
                "BA10 cart needs three complete days of grain", "");
            int wins = 0, equippedWins = 0;
            for (int defenders = 3000; defenders <= 5000; defenders += 100)
            {
                w.GetCity(2)!.InfantryTroops = defenders;
                if (Fight(804).AttackerWon) wins++;
                if (Fight(804, kit).AttackerWon) equippedWins++;
            }
            Assert(wins > 0 && equippedWins > wins && equippedWins < 21,
                "BA10 support changes close outcomes without guaranteeing a win",
                $"21 garrisons, plain={wins}, supplied={equippedWins}");
        }
        w = Setup();
        var orders = Orders(w);
        Assert(orders.Length == 2 && orders.All(c => c.JointSourceCount == 2 && c.TargetCityId == 2 &&
            c.TroopsToSend == 2666 && w.GetCity(c.SourceCityId)!.Troops == 1334 && c.FoodToSend > 0) &&
            Orders(w).Length == 2, "BA9 two origins reserve supplies once", $"orders={orders.Length}");
        if (orders.Length != 2) return;
        var saved = System.Text.Json.JsonSerializer.Serialize(w.PendingCommands);
        w.PendingCommands.Clear();
        w.PendingCommands.AddRange(System.Text.Json.JsonSerializer.Deserialize<List<PendingCommandData>>(saved)!);
        Assert(w.PendingCommands.Count(c => c.JointSourceCount == 2 && c.JointDefenderId == 2) == 2,
            "BA9 pending operation retains both origins on reload", "");
        var game = CreateServices(w);
        var battle = game.Turn.ResolvePendingCommands(game.Resolver).Where(r => r.AutoCapturedCity.HasValue).ToList();
        Assert(battle is [{ AutoSources: 2, AutoCapturedCity: true }] && w.GetCity(2)!.OwnerFactionId == 1 &&
            w.GetCity(2)!.Troops is > 0 and < 5332 && w.GetOfficer(14)!.CityId == 4 &&
            w.GetCity(2)!.Food == 3000 + orders.Sum(c => c.FoodToSend), "BA9 one victory and one garrison",
            $"battles={battle.Count}, owner={w.GetCity(2)!.OwnerFactionId}, food={w.GetCity(2)!.Food}");
        w = Setup(true);
        orders = Orders(w);
        Assert(orders.Length == 3 && orders.SelectMany(c => c.OfficerIds).Distinct().Count() == 3,
            "BA9 third column required for stronger city", $"orders={orders.Length}");
        if (orders.Length != 3) return;
        w.GetCity(2)!.InfantryTroops = 18000;
        game = CreateServices(w);
        battle = game.Turn.ResolvePendingCommands(game.Resolver).Where(r => r.AutoCapturedCity.HasValue).ToList();
        Assert(battle is [{ AutoSources: 3, AutoCapturedCity: false }] && w.RecentAutoDefeats.Count == 1 &&
            orders.All(c => w.GetCity(c.SourceCityId)!.Troops is > 1334 and < 4000 &&
                w.GetCity(c.SourceCityId)!.Food == 4000 - c.FoodToSend + c.FoodToSend / 2 &&
                AiFronts.RestMonths(w, w.GetCity(c.SourceCityId)!) > 0), "BA9 retreat per origin and one defeat", "");
        AiNationalPlanning.Review(w, w.GetFaction(1)!);
        Assert(w.GetFaction(1)!.AvoidedTargets.Count == 0, "BA9 one failed operation is not a repeat", "");
        w = Setup();
        w.InteractiveBattlesEnabled = true;
        orders = Orders(w);
        game = CreateServices(w);
        game.Turn.ResolvePendingCommands(game.Resolver);
        Assert(w.ActiveBattleCampaigns.Count == 1 && w.ActiveBattleCampaigns[0].AttackerFood == orders.Sum(c => c.FoodToSend) &&
            w.ActiveBattleCampaigns[0].Teams.Where(t => t.Side == CampaignBattleSide.Attacker)
                .Select(t => t.OriginCityId).Distinct().Count() == 2, "BA9 player defense gets one multi-origin campaign", "");
        w = Setup();
        orders = Orders(w);
        w.GetCity(2)!.OwnerFactionId = 0;
        game = CreateServices(w);
        game.Turn.ResolvePendingCommands(game.Resolver);
        game.Resolver.ResolvePendingCommand(orders.Last());
        Assert(orders.All(c => w.GetCity(c.SourceCityId)!.Troops == 4000 && w.GetCity(c.SourceCityId)!.Food == 4000) &&
            w.GetCity(2)!.OwnerFactionId == 0, "BA9 changed defender refunds each source once", "");
        w = Setup();
        orders = Orders(w);
        var treaty = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 2);
        treaty.Status = DiplomacyStatusType.Truce;
        treaty.RemainingMonths = 3;
        game = CreateServices(w);
        game.Turn.ResolvePendingCommands(game.Resolver);
        Assert(orders.Length == 2 && orders.All(c => c.Withdrawn && w.GetCity(c.SourceCityId)!.Troops == 4000 &&
            w.GetCity(c.SourceCityId)!.Food == 4000) && w.RecentAutoDefeats.Count == 0,
            "BA9 truce after dispatch recalls every column", "");
        foreach (string reason in new[] { "hidden", "food", "rest", "truce", "overmatch" })
        {
            w = Setup();
            if (reason == "hidden") w.CityIntelRecords.Clear();
            if (reason == "food") w.GetCity(4)!.Food = 200;
            if (reason == "rest") w.RecentAutoDefeats.Add(new(QuestRules.Date(w) - 1, 1, 4, 5, 2, false));
            if (reason == "truce") w.DiplomacyRelations.Add(new() { FactionAId = 1, FactionBId = 2,
                Status = DiplomacyStatusType.Truce, RemainingMonths = 3 });
            if (reason == "overmatch") w.GetCity(2)!.InfantryTroops = 10000;
            Assert(Orders(w).Length == 0, "BA9 respect joint eligibility", reason);
        }
        w = scenario();
        w.GetCity(4)!.ConnectedCityIds.Remove(5);
        w.GetCity(5)!.ConnectedCityIds.Remove(4);
        w.GetCity(3)!.InfantryTroops = 4000;
        w.GetCity(2)!.InfantryTroops = 3500;
        w.GetCity(2)!.Defense = 40;
        game = CreateServices(w);
        game.Ai.RunFactionAppointmentDecisions(1);
        game.Ai.RunSingleCityDecision(1, 3);
        var shipment = w.PendingCommands.FirstOrDefault(c => c.Type == CommandType.Move && c.SourceCityId == 3);
        Assert(shipment is { TargetCityId: 1, TroopsToSend: 1600 } && w.GetCity(1)!.Troops == 4000,
            "BA9 large staging shipment on friendly route without teleport", $"sent={shipment?.TroopsToSend}");
        // A separate controlled endgame, not a historical simulation result.
        w = Setup();
        w.Cities.RemoveAll(c => c.Id == 5);
        w.GetCity(4)!.ConnectedCityIds.Remove(5);
        w.GetFaction(2)!.OfficerIds.Remove(25);
        w.Officers.RemoveAll(o => o.Id == 25);
        w.GetFaction(2)!.IsPlayer = false;
        orders = Orders(w);
        game = CreateServices(w);
        var outcomes = game.Turn.ResolvePendingCommands(game.Resolver);
        Assert(orders.Length == 2 && outcomes.Count(r => r.AutoCapturedCity == true && r.AutoSources == 2) == 1 &&
            w.Cities.All(c => c.OwnerFactionId == 1), "BA9 joint attack can secure final enemy city", "");
    }
}
