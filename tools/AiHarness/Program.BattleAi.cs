using System.IO;
using System.Reflection;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;
using ThreeKingdom.UI;
using WallOrder = ThreeKingdom.Battle.BattleAiSiegePlanner.WallOrder;

namespace AiHarness;

internal static partial class Program
{
    private static void RunBattleAiEngineeringPlannerTest()
    {
        Assert(BattleAiEngineeringPlanner.StageGateRepair(true, 5, true, false) &&
               !BattleAiEngineeringPlanner.StageGateRepair(true, 6, true, false),
            "Move before the first ram hit", "near versus distant ram");
        Assert(!BattleAiEngineeringPlanner.StageGateRepair(false, 1, true, false) &&
               !BattleAiEngineeringPlanner.StageGateRepair(true, 1, false, false) &&
               !BattleAiEngineeringPlanner.StageGateRepair(true, 1, true, true),
            "No unsafe or duplicate repair staging", "open, exposed, already covered");
        Assert(BattleAiEngineeringPlanner.CanBarricadeGate(true, true, 2, false) &&
               !BattleAiEngineeringPlanner.CanBarricadeGate(true, true, 1, false) &&
               !BattleAiEngineeringPlanner.CanBarricadeGate(true, true, 2, true),
            "Siege fences preserve a gate approach and friendly access", "open, last, cut off");
        Assert(!BattleAiEngineeringPlanner.CanBarricadeGate(false, true, 2, false) &&
               !BattleAiEngineeringPlanner.CanBarricadeGate(true, false, 2, false),
            "Build a barricade only with a threat and support", "quiet / unsupported");
        Assert(BattleAiEngineeringPlanner.ShouldClearBarricade(false, 9, 4) &&
               !BattleAiEngineeringPlanner.ShouldClearBarricade(false, 4, 4) &&
               !BattleAiEngineeringPlanner.ShouldClearBarricade(false, int.MaxValue, int.MaxValue),
            "Attackers clear fences only for a route improvement", "shortcut / unchanged / unreachable");
        Assert(BattleAiEngineeringPlanner.ShouldClearBarricade(true, int.MaxValue, 4) &&
               !BattleAiEngineeringPlanner.ShouldClearBarricade(true, 6, 4),
            "Garrison reopens a sealed approach without undoing useful defenses", "blocked / detour");
        Assert(BattleAiEngineeringPlanner.SiegeBridgePriority(true, false, false) >
               BattleAiEngineeringPlanner.SiegeBridgePriority(false, true, true) &&
               BattleAiEngineeringPlanner.SiegeBridgePriority(false, true, false) >
               BattleAiEngineeringPlanner.SiegeBridgePriority(false, false, true) &&
               BattleAiEngineeringPlanner.SiegeBridgePriority(false, false, true) >
               BattleAiEngineeringPlanner.SiegeBridgePriority(false, false, false),
            "Prioritize unfinished crossings, heavy damage and nearby engines", "siege bridge work");
        var type = typeof(BattleSceneController).Assembly.GetType("ThreeKingdom.Battle.BattleAiEngineeringPlanner")!;
        (int Score, string Reason) Bridge(int hp, int max, int repair, bool heavy, int allies) =>
            InvokePrivateStatic<(int, string)>(type, "BridgeRepair", hp, max, repair, heavy, allies);
        int Gate(int hp, int max, int repair, int threat, bool worker) =>
            InvokePrivateStatic<int>(type, "GateRepairScore", hp, max, repair, threat, worker);
        var critical = Bridge(20, 100, 10, true, 0);
        var threshold = Bridge(40, 100, 20, true, 2);
        var normal = Bridge(60, 100, 10, false, 0);
        Assert(critical.Score == 1020 && critical.Reason == "prevent critically damaged bridge from collapsing" &&
               normal.Score == 420 && normal.Reason == "maintain damaged bridge route",
            "Bridge repair values critical and ordinary damage", "critical / ordinary");
        Assert(threshold.Score == 1140 && threshold.Reason == "restore bridge above heavy-damage threshold" &&
               Bridge(40, 100, 10, true, 0).Reason == "maintain damaged bridge route",
            "Bridge threshold bonus requires repair above half health", "crossing / exactly half");
        Assert(Bridge(60, 100, 10, false, 8).Score == Bridge(60, 100, 10, false, 3).Score,
            "Bridge repair friendly support bonus is capped", "three nearby units");
        Assert(Gate(50, 100, 20, 300, true) == 2690 && Gate(51, 100, 20, 300, false) == 1540 &&
               Gate(50, 100, 20, 0, false) < Gate(50, 100, 20, 300, false),
            "Gate repair prioritizes damage, workers and threat", "half health / worker / threat");

        var pathfinder = typeof(BattleSceneController).Assembly.GetType("ThreeKingdom.Battle.BattleAiStrategicPathfinder")!;
        var start = new Godot.Vector2I(0, 1);
        var end = new Godot.Vector2I(2, 1);
        var bridge = new Godot.Vector2I(1, 1);
        Func<Godot.Vector2I, IEnumerable<Godot.Vector2I>> neighbors = point => new[]
        {
            new Godot.Vector2I(point.X - 1, point.Y), new Godot.Vector2I(point.X + 1, point.Y),
            new Godot.Vector2I(point.X, point.Y - 1), new Godot.Vector2I(point.X, point.Y + 1)
        }.Where(cell => cell.X >= 0 && cell.X < 3 && cell.Y >= 0 && cell.Y < 3);
        var approaches = new[] { end, new Godot.Vector2I(2, 2) };
        var sealedRoute = BattleAiStrategicPathfinder.Walk(approaches, null, p => p.X != 1, neighbors);
        var restoredRoute = BattleAiStrategicPathfinder.Walk(approaches, null,
            p => p.X != 1 || p == bridge, neighbors);
        Assert(!sealedRoute.ContainsKey(start) && restoredRoute[start] == 2 && restoredRoute[bridge] == 1,
            "Siege route search recognizes the first usable crossing", "closed / bridged");
        var detour = BattleAiStrategicPathfinder.Walk(approaches, null, p => p != end, neighbors);
        Assert(!detour.ContainsKey(end) && detour[start] == 3,
            "Barricaded gate approach redirects troops to the other entrance", "two gate segments");
        int Path(Func<Godot.Vector2I, bool> passable) =>
            InvokePrivateStatic<int>(pathfinder, "FindLength", start, end, passable, neighbors);
        var before = Path(point => point.X != 1);
        var after = Path(point => point.X != 1 || point == bridge);
        var improvement = InvokePrivateStatic<int>(type, "RouteImprovement", before, after);
        bool Build(int oldLength, int newLength, int congestion) =>
            InvokePrivateStatic<bool>(type, "ShouldBuildBridge", oldLength, newLength, congestion);
        bool Blocks(int oldLength, int newLength) =>
            InvokePrivateStatic<bool>(type, "BlocksFriendlyRoute", oldLength, newLength);
        Assert(before == int.MaxValue && after == 2 && improvement == 6 && Build(before, after, 0),
            "Strategic bridge opens a previously unreachable route", "3x3 map / virtual bridge");
        Assert(!Build(8, int.MaxValue, 9) && !Build(8, 6, 0) && Build(8, 8, 2) && !Build(8, 9, 2),
            "Bridge candidate requires a reachable improvement or useful congestion relief", "unreachable / threshold / congestion");
        Assert(Blocks(after, int.MaxValue) && Blocks(4, 7) && !Blocks(4, 6) && !Blocks(int.MaxValue, int.MaxValue),
            "Fence planning rejects blocking or excessive detours for friendly routes", "blocked / detour / unreachable already");
        Assert(InvokePrivateStatic<int>(type, "RouteObstruction", after, int.MaxValue) == 6 &&
               InvokePrivateStatic<int>(type, "RouteImprovement", int.MaxValue, after) == 6 &&
               InvokePrivateStatic<int>(type, "RouteImprovement", 8, 5) == 3,
            "Fence route impact values obstruction and reopening", "blocked / reopened / shorter");
        var remove = InvokePrivateStatic<int>(type, "FenceRemovalScore", 3, 1, 5);
        var removeFar = InvokePrivateStatic<int>(type, "FenceRemovalScore", 3, 2, 5);
        var fence = InvokePrivateStatic<int>(type, "FenceConstructionScore", 3, true, 2, 60, 1, 5);
        var fenceWeaker = InvokePrivateStatic<int>(type, "FenceConstructionScore", 1, true, 2, 60, 1, 5);
        var bridgeScore = InvokePrivateStatic<int>(type, "BridgeConstructionScore", 3, 0, 1, 1, 60, 20);
        var bridgeFar = InvokePrivateStatic<int>(type, "BridgeConstructionScore", 3, 0, 1, 2, 60, 20);
        Assert(remove > removeFar && fence > fenceWeaker && bridgeScore > bridgeFar,
            "Engineering scoring preserves route impact and approach costs", "fence removal / construction / bridge");
    }

    private static void RunBattlePeriodSupplyTest()
    {
        Assert(BattleSupplySystem.DailyFood(0) == 0 && BattleSupplySystem.DailyFood(1200) == 60 &&
            BattleSupplySystem.DailyFood(1201) == 61, "Sortie daily forecast", "empty, full and partial hundreds");
        Assert(BattleSupplySystem.EnergyCap(0, 0) == 7 && BattleSupplySystem.EnergyCap(0, 1) == 7 &&
            BattleSupplySystem.EnergyCap(0, 2) == 5 && BattleSupplySystem.EnergyCap(0, 3) == 5 &&
            BattleSupplySystem.EnergyCap(1, 3) == 10, "Sortie energy recovery", "zero food, prolonged shortage and resupply");
        const int activeTroops = 4200;
        var gold = 1000;
        var food = 1000;
        var goldRemainder = 0;
        var foodRemainder = 0;
        var totalGoldNeed = 0;
        var totalFoodNeed = 0;
        for (var period = 0; period < BattleBalanceSettings.BattleTimePeriodsPerDay; period++)
        {
            var result = BattleSupplySystem.ResolvePeriodUpkeep(
                gold,
                food,
                activeTroops,
                goldRemainder,
                foodRemainder);
            gold = result.Gold;
            food = result.Food;
            goldRemainder = result.GoldRemainder;
            foodRemainder = result.FoodRemainder;
            totalGoldNeed += result.GoldNeed;
            totalFoodNeed += result.FoodNeed;
        }

        var expectedGoldNeed = BattleSupplySystem.CalculateScaledResourceNeed(
            activeTroops,
            BattleBalanceSettings.DailyGoldPer100ActiveTroops);
        var expectedFoodNeed = BattleSupplySystem.CalculateScaledResourceNeed(
            activeTroops,
            BattleBalanceSettings.DailyFoodPer100ActiveTroops);
        Assert(
            totalGoldNeed == expectedGoldNeed && totalFoodNeed == expectedFoodNeed &&
            goldRemainder == 0 && foodRemainder == 0,
            "Battle four-period upkeep equals one day",
            $"gold={totalGoldNeed}/{expectedGoldNeed}, food={totalFoodNeed}/{expectedFoodNeed}, remainder={goldRemainder}/{foodRemainder}");
    }

    private static void RunBattleEnvironmentForecastTest()
    {
        const uint seed = 0x1234ABCDu;
        var first = BattleEnvironmentSystem.CreateForecast(
            seed,
            7,
            BattleTimeOfDay.Afternoon,
            BattleWeatherType.Cloudy,
            BattleWindDirection.NorthEast,
            BattleWindPower.Breeze);
        var repeated = BattleEnvironmentSystem.CreateForecast(
            seed,
            7,
            BattleTimeOfDay.Afternoon,
            BattleWeatherType.Cloudy,
            BattleWindDirection.NorthEast,
            BattleWindPower.Breeze);
        var nextPowerDistance = Math.Abs((int)first.WindPower - (int)BattleWindPower.Breeze);
        var directionIsAdjacentOrSame = first.WindDirection is
            BattleWindDirection.NorthEast or
            BattleWindDirection.NorthWest or
            BattleWindDirection.SouthEast;
        Assert(
            first == repeated &&
            first.TimeOfDay == BattleTimeOfDay.Night &&
            first.Weather == BattleWeatherType.Cloudy &&
            !first.StartsNewDay &&
            directionIsAdjacentOrSame &&
            nextPowerDistance <= 1,
            "Battle environment forecast is deterministic and bounded",
            $"forecast={first}");
    }

    private static void RunCartStockTest()
    {
        var stock = BattleCartRules.Standard;
        var cart = BattleUnitTypes.TroopSupplyCart;
        var bow = BattleUnitTypes.TroopArcher;
        var crossbow = BattleUnitTypes.TroopCrossbow;
        var engine = BattleUnitTypes.TroopCatapult;
        Assert(stock == new SupplyCartStock(1, 30, 10, 3000, 2000) &&
               BattleCartRules.Restore(cart, null) == stock && BattleCartRules.Restore(bow, null) == null,
            "Only carts start with Lv.1 supplies", "legacy and new deployment");
        var empty = new SupplyCartStock(1, 0, 0, 0, 0);
        Assert(BattleCartRules.Restore(cart, empty) == empty &&
               BattleCartRules.Restore(cart, BattleCartRules.Advanced) == stock &&
               BattleCartRules.Restore(cart, new(1, -1, -1, -1, -1)) == empty,
            "Clamp invalid or locked stock without reloading empty carts", "Lv.1 bounds");
        var used = stock.SpendAmmo(bow, 10).SpendAmmo(crossbow, 8).SpendAmmo(engine, 5);
        Assert(used == new SupplyCartStock(1, 12, 5, 3000, 2000) && stock.Arrows == 30,
            "Shared arrows and independent stones", "per-cart stock");
        foreach (var (troop, threshold) in new[] { (bow, 4), (crossbow, 3), (engine, 2) })
        {
            Assert(stock.NeedsAiAmmo(troop, threshold) && !stock.NeedsAiAmmo(troop, threshold + 1) &&
                   stock.NeedsAiAmmo(troop, 0) && !empty.NeedsAiAmmo(troop, 0),
                "Respect AI threshold and remaining stock", troop);
        }
        var team = new CampaignBattleTeamData { CartStock = used with { Medicine = 0, Parts = 73 } };
        var json = System.Text.Json.JsonSerializer.Serialize(team);
        Assert(System.Text.Json.JsonSerializer.Deserialize<CampaignBattleTeamData>(json)?.CartStock == team.CartStock,
            "Campaign stock round trip", "zero medicine and partial parts");
        var unit = new BattleOccupantInfo("Test", BattleUnitTypes.CategoryUnit, "", "", "", bow,
            500, 500, 1000, 400, 0, false, 100, 1, 10, 4, 3, null, default, 10, false, 4, false, false, 0);
        Assert(BattleMovementService.CanUseSideStair(unit) &&
               BattleMovementService.CanUseSideStair(unit with { TroopType = BattleUnitTypes.TroopWorker }) &&
               !BattleMovementService.CanUseSideStair(unit with { TroopType = BattleUnitTypes.TroopCavalry }) &&
               !BattleMovementService.CanUseSideStair(unit with { Category = BattleUnitTypes.CategorySiegeEngine }),
            "Fixed stairs admit foot troops and workers", "no cavalry or vehicles");
        var ally = unit with { FactionId = 2 };
        var enemy = ally with { TeamName = "opponent" };
        Assert(BattleMovementService.CanPassFriendly(unit, ally, true, false, false) &&
               BattleMovementService.CanPassFriendly(unit, unit, false, true, false) &&
               !BattleMovementService.CanPassFriendly(unit, enemy, true, false, false),
            "Wall transit uses battle side across factions", "allied, same side, enemy");
        Assert(!BattleMovementService.CanPassFriendly(unit, ally, false, false, false) &&
               !BattleMovementService.CanPassFriendly(unit, ally, true, false, true) &&
               !BattleMovementService.CanPassFriendly(unit, ally with { Category = BattleUnitTypes.CategorySiegeEngine }, true, false, false),
            "No ground, ladder or engine transit", "wall passage only");
        Assert(!BattleMovementService.CanExitOccupiedGate(0, false) && BattleMovementService.CanExitOccupiedGate(0, true) &&
               BattleMovementService.CanExitOccupiedGate(2, false) && !BattleMovementService.CanExitOccupiedGate(2, true),
            "Occupied ground gates require a vertical transition", "up and down");
        Assert(BattleSupplySystem.TryRefillWeaponAmmo(unit, out var partial, out var spent, 2) &&
               partial.WeaponAmmo == 3 && spent == 2 &&
               !BattleSupplySystem.TryRefillWeaponAmmo(partial, out _, out _, 0) &&
               BattleSupplySystem.TryRefillWeaponAmmo(partial, out var full, out var last, 30) &&
               full.WeaponAmmo == 10 && last == 7,
            "Partial and capped ammunition transfer", "do not consume extra stock");
        Assert(BattleSupplySystem.TryRecoverWoundedTroops(unit, 50, out var healed, out var recovered) &&
               healed.WoundedTroops == 350 && recovered == 50 &&
               BattleSupplySystem.TryRepairSiegeEngine(unit with { Category = BattleUnitTypes.CategorySiegeEngine },
                   23, out var repaired, out var parts) && repaired.HitPoints == 523 && parts == 23,
            "Support respects small remaining budgets", "medicine and parts");
    }

    private static void RunBattleAiSupplyPlannerTest()
    {
        Assert(BattleAiSupplyPlanner.ReadyToReturn(8, 2, 350, 350) &&
               BattleAiSupplyPlanner.ReadyToReturn(3, 3, 100, 350),
            "Return after real support", "arrows or wounded");
        Assert(!BattleAiSupplyPlanner.ReadyToReturn(0, 0, 100, 350) &&
               !BattleAiSupplyPlanner.ReadyToReturn(3, 3, 350, 350),
            "Avoid premature return", "empty or still waiting");
        RunCartStockTest();
        Assert(BattleAiSupplyPlanner.NeedsWallRelief(0, false, 3, false, lowAmmo: true) &&
               !BattleAiSupplyPlanner.NeedsWallRelief(0, false, 3, true, lowAmmo: true) &&
               BattleAiSupplyPlanner.NeedsWallRelief(0, false, 0, true, covered: true),
            "Wall rotation waits for melee cover", "low ammo, engaged and relieved");
        Assert(BattleAiSupplyPlanner.NeedsWallRelief(0, false, 2, true, lowAmmo: true, guardedExit: true) &&
               !BattleAiSupplyPlanner.NeedsWallRelief(600, true, null, true, guardedExit: true),
            "Guarded stair withdrawal requires a stocked ammo request", "engaged shooter vs melee");
        var rescue = BattleAiSupplyPlanner.RecoveryPriority(400, true, 70);
        Assert(BattleAiSupplyPlanner.WallAmmoPriority(0, 0) < rescue &&
               BattleAiSupplyPlanner.WallAmmoPriority(0, 1) > rescue &&
               BattleAiSupplyPlanner.WallAmmoPriority(1, 1) < rescue,
            "Empty wall unit reloads after triage", "first aid then arrows");
        var catapult = BattleAiSupplyPlanner.AmmoPriority(0, true);
        var archer = BattleAiSupplyPlanner.AmmoPriority(0, false);
        Assert(rescue > catapult && catapult > archer && archer > BattleAiSupplyPlanner.AmmoPriority(1, true),
            "Prioritize vulnerable troops and empty weapons", "rescue / catapult / archer / partial");
        Assert(BattleAiSupplyPlanner.RecoveryPriority(0, true, 100) == 0 &&
               BattleAiSupplyPlanner.RecoveryPriority(600, false, 100) > 0 &&
               BattleAiSupplyPlanner.RecoveryPriority(0, false, 30) > 0,
            "Recovery requires missing troops or low morale", "full capacity / mass wounded / low morale");
        Assert(archer > BattleAiSupplyPlanner.RepairPriority(false, true, true) &&
               BattleAiSupplyPlanner.RepairPriority(false, true, true) > BattleAiSupplyPlanner.RecoveryPriority(600, false, 100),
            "Empty ranged units before damaged engines before routine recovery", "supply priorities");
        Assert(BattleAiSupplyPlanner.RepairPriority(true, true, false) > rescue &&
               BattleAiSupplyPlanner.RepairPriority(false, true, true) >
               BattleAiSupplyPlanner.RepairPriority(false, false, true),
            "Protect a critically damaged cart and prioritize failing engines", "self / engine");
        Assert(BattleAiSupplyPlanner.NeedsWallRelief(0, false, 0, false) &&
               BattleAiSupplyPlanner.NeedsWallRelief(600, false, null, false) &&
               BattleAiSupplyPlanner.NeedsWallRelief(100, true, null, false),
            "Wall defenders request relief for empty ammo or recoverable casualties", "ammo / mass / vulnerable");
        Assert(!BattleAiSupplyPlanner.NeedsWallRelief(600, true, 0, true) &&
               !BattleAiSupplyPlanner.NeedsWallRelief(0, true, null, false) &&
               !BattleAiSupplyPlanner.NeedsWallRelief(50, false, 2, false),
            "Keep engaged or lightly depleted defenders on the wall", "melee / no wounded / partial");
        var type = typeof(BattleSceneController).Assembly.GetType("ThreeKingdom.Battle.BattleAiSupplyPlanner")!;
        bool Needs(bool self, bool siege, int hp, int maxHp, int wounded, int? morale, int? ammo, int? maxAmmo) =>
            InvokePrivateStatic<bool>(type, "NeedsSupport", self, siege, hp, maxHp, wounded, morale!, ammo!, maxAmmo!);
        int Weapon(int ammo, int maxAmmo, int attack, bool catapult, int intelligence) =>
            InvokePrivateStatic<int>(type, "WeaponScore", ammo, maxAmmo, attack, catapult, intelligence);
        Assert(!Needs(false, false, 100, 100, 0, null, null, null) &&
               Needs(false, false, 100, 100, 1, null, null, null) &&
               Needs(false, false, 100, 100, 0, 1, null, null) &&
               Needs(false, true, 99, 100, 0, null, null, null) &&
               Needs(false, false, 100, 100, 0, null, 0, 10),
            "Supply support detects wounded, morale, siege damage and missing ammo", "including nullable attributes");
        Assert(!Needs(true, false, 1, 100, 10, 1, 0, 10) &&
               Needs(true, true, 1, 100, 0, null, null, null),
            "Supply cart self-support remains limited to damaged siege engines", "self / other");
        Assert(Weapon(0, 10, 100, true, 50) > Weapon(0, 10, 100, false, 50) &&
               Weapon(0, 10, 100, false, 50) > Weapon(5, 10, 100, false, 50) &&
               Weapon(10, 10, 100, true, 50) == 0 && Weapon(0, 0, 100, true, 50) == 0,
            "Depleted catapults receive ammo priority", "empty / partial / full / no capacity");
        var morale = InvokePrivateStatic<int>(type, "MoraleScore", 80, 1f);
        var wounded = InvokePrivateStatic<int>(type, "RecoveryScore", 10, 1f);
        var repair = InvokePrivateStatic<int>(type, "RepairScore", 10, 1f);
        Assert(morale == 200 && wounded == 20 && repair == 20 &&
               InvokePrivateStatic<int>(type, "MoraleScore", 120, 1f) == 0 &&
               InvokePrivateStatic<int>(type, "RecoveryScore", 10, 1.5f) == 30,
            "Recovery and morale scoring preserve support multiplier", "morale / wounded / repair");
        var positions = new (int, int, int)[] { (200, 300, 0), (600, 50, 2), (0, 0, 1) };
        var plans = InvokePrivateStatic<List<(int Index, bool Weapon, int Score)>>(type, "BuildPlans", (object)positions);
        Assert(plans.SequenceEqual(new[] { (0, false, 200), (0, true, 300), (1, false, 400), (1, true, -150) }),
            "Direct and reachable move-then-supply plans preserve order and distance cost", "including positive raw score with negative net score");
        var approaches = new (int, int, int)[] { (20, 3, 1), (20, 2, 3), (20, 2, 2), (20, 2, 2), (19, 1, 1) };
        Assert(InvokePrivateStatic<int>(type, "SelectApproachIndex", (object)approaches) == 2 &&
               InvokePrivateStatic<int>(type, "SelectApproachIndex", (object)Array.Empty<(int, int, int)>()) == -1,
            "Reachable supply routes use score, energy, steps and stable ties", "no reachable route returns none");
    }

    private static void RunBattleAiSiegePlannerTest()
    {
        Assert(BattleAiSiegePlanner.HoldBlockedApproach(false, true, 2, 2) &&
               BattleAiSiegePlanner.HoldBlockedApproach(false, true, 2, 3) &&
               !BattleAiSiegePlanner.HoldBlockedApproach(false, true, 2, 1) &&
               !BattleAiSiegePlanner.HoldBlockedApproach(true, true, 2, 3) &&
               !BattleAiSiegePlanner.HoldBlockedApproach(false, false, 2, 3) &&
               !BattleAiSiegePlanner.HoldBlockedApproach(false, true, 5, 5),
            "Hold at a blocked choke", "avoid lateral loops, retain progress, routes, fire escapes and distant approaches");
        Assert(BattleAiSiegePlanner.NeedsGateAid(1800, 900, 3, 2) &&
               BattleAiSiegePlanner.NeedsGateAid(900, 900, 1, 1) &&
               !BattleAiSiegePlanner.NeedsGateAid(900, 900, 1, 2) &&
               !BattleAiSiegePlanner.NeedsGateAid(0, 900, 1, 1),
            "Calm engineers within timely repair distance", "stage, repair, too late, broken");
        Assert(BattleAiSiegePlanner.NeedsEmergencyPatch(900, 900, 1) &&
               !BattleAiSiegePlanner.NeedsEmergencyPatch(1500, 900, 1) &&
               !BattleAiSiegePlanner.NeedsEmergencyPatch(900, 900, 4) &&
               !BattleAiSiegePlanner.NeedsEmergencyPatch(0, 900, 1),
            "Reserve emergency work for a threatened gate", "lethal hit, repaired, distant, broken");
        Assert(BattleAiSiegePlanner.CanScreen(4, 1, 3, true) &&
               !BattleAiSiegePlanner.CanScreen(5, 1, 3, true) &&
               !BattleAiSiegePlanner.CanScreen(2, 0, 3, true) &&
               !BattleAiSiegePlanner.CanScreen(2, 1, 4, true) &&
               !BattleAiSiegePlanner.CanScreen(2, 1, 3, false),
            "Protect the rear within the defensive line", "nearby, no chasing, no overlap, city only");
        Assert(!BattleAiSiegePlanner.TimelyGateRoute(25, 2, 4) &&
               BattleAiSiegePlanner.TimelyGateRoute(4, 2, 4),
            "Avoid marching to the end of the wall for nearby support", "side detour versus direct stairs");
        Assert(BattleAiSiegePlanner.TimelyGateRoute(7, 3, 4) &&
               !BattleAiSiegePlanner.TimelyGateRoute(29, 3, 4),
            "Reject distant staircase detours to a nearby gate", "one turn of detour or twenty-nine steps");
        Assert(BattleAiSiegePlanner.AvoidStairReversal(1, false, false, false) &&
               BattleAiSiegePlanner.AvoidStairReversal(2, false, false, false) &&
               !BattleAiSiegePlanner.AvoidStairReversal(3, false, false, false),
            "Do not immediately reverse the last stair", "two turns only");
        Assert(!BattleAiSiegePlanner.AvoidStairReversal(1, true, false, false) &&
               !BattleAiSiegePlanner.AvoidStairReversal(1, false, true, false) &&
               !BattleAiSiegePlanner.AvoidStairReversal(1, false, false, true),
            "Permit tactical return", "vulnerable, resupplied, unsafe");
        foreach (var (facing, foot, wall) in new[]
        {
            (BattleStructureFacing.NorthEast, new BattleGridKey(0, 7, 0), new BattleGridKey(0, 7, 2)),
            (BattleStructureFacing.NorthEast, new BattleGridKey(24, 7, 0), new BattleGridKey(24, 7, 2)),
            (BattleStructureFacing.NorthWest, new BattleGridKey(7, 0, 0), new BattleGridKey(7, 0, 2)),
            (BattleStructureFacing.NorthWest, new BattleGridKey(7, 24, 0), new BattleGridKey(7, 24, 2))
        })
        {
            foreach (var scenarioType in new[] { BattleScenarioType.SiegeAssault, BattleScenarioType.MoatSiegeBattle })
                Assert(BattleMovementService.SideStairPeer(scenarioType, facing, foot) == wall &&
                       BattleMovementService.SideStairPeer(scenarioType, facing, wall) == foot,
                    "Bidirectional side stair", $"{scenarioType} {foot} to {wall}");
            Assert(BattleMovementService.SideStairPeer(BattleScenarioType.FieldBattle, facing, foot) == null &&
                   BattleMovementService.SideStairPeer(BattleScenarioType.SiegeAssault, facing, wall with { Level = 1 }) == null &&
                   BattleMovementService.SideStairPeer(BattleScenarioType.SiegeAssault, facing, foot with { Level = 3 }) == null,
                "No field or wrong level stair", foot.ToString());
        }
        Assert(BattleMovementService.SideStairPeer(BattleScenarioType.SiegeAssault, BattleStructureFacing.NorthEast, new(0, 8, 0)) == null &&
               BattleMovementService.SideStairPeer(BattleScenarioType.SiegeAssault, BattleStructureFacing.NorthWest, new(8, 24, 0)) == null &&
               BattleMovementService.SideStairPeer(BattleScenarioType.SiegeAssault, BattleStructureFacing.NorthEast, new(1, 7, 0)) == null &&
               BattleMovementService.SideStairPeer(BattleScenarioType.SiegeAssault, BattleStructureFacing.NorthEast, new(0, 6, 0)) == null &&
               BattleMovementService.SideStairPeer(BattleScenarioType.SiegeAssault, BattleStructureFacing.NorthWest, new(6, 24, 0)) == null,
            "No exterior or adjacent ramp", "explicit connections only");
        Assert(BattleAiSiegePlanner.PreferFlank(2, 10, false) &&
               !BattleAiSiegePlanner.PreferFlank(6, 6, false) &&
               BattleAiSiegePlanner.PreferFlank(9, 3, true),
            "Flank on the shorter side or when blocked", "gate wins ties");
        Assert(BattleAiSiegePlanner.RamRouteCost(3, 0) < BattleAiSiegePlanner.RamRouteCost(2, 1) &&
               BattleAiSiegePlanner.RamRouteCost(2, 1) < BattleAiSiegePlanner.RamRouteCost(6, 0),
            "Ram weighs detours against allied moves", "short detour or clear a blocker");
        Assert(BattleAiSiegePlanner.CanYieldForRam(BattleUnitTypes.TroopSpearman, false, false) &&
               !BattleAiSiegePlanner.CanYieldForRam(BattleUnitTypes.TroopLadder, false, false) &&
               !BattleAiSiegePlanner.CanYieldForRam(BattleUnitTypes.TroopRam, false, false) &&
               !BattleAiSiegePlanner.CanYieldForRam(BattleUnitTypes.TroopInfantry, true, false) &&
               !BattleAiSiegePlanner.CanYieldForRam(BattleUnitTypes.TroopWorker, false, true),
            "Ram yields respect equipment, orders and confusion", "eligible ally only");
        Assert(BattleAiSiegePlanner.IsRamYieldSafe(false, false, true, 1, 1) &&
               !BattleAiSiegePlanner.IsRamYieldSafe(true, false, true, 0, 1) &&
               !BattleAiSiegePlanner.IsRamYieldSafe(false, true, true, 0, 1) &&
               !BattleAiSiegePlanner.IsRamYieldSafe(false, false, false, 0, 1) &&
               !BattleAiSiegePlanner.IsRamYieldSafe(false, false, true, 2, 1),
            "Keep the breach lane clear without increasing risk", "route, bridge, fire and threat");
        Assert(BattleAiSiegePlanner.ShouldRelocateLadder(0, false) &&
               !BattleAiSiegePlanner.ShouldRelocateLadder(0, true) &&
               !BattleAiSiegePlanner.ShouldRelocateLadder(1, false),
            "Move a blocked ladder but retain a friendly foothold", "enemy, ally, open");
        Assert(BattleAiSiegePlanner.ClimberScore(BattleUnitTypes.TroopInfantry, 3, true) >
               BattleAiSiegePlanner.ClimberScore(BattleUnitTypes.TroopArcher, 1, true) &&
               BattleAiSiegePlanner.ClimberScore(BattleUnitTypes.TroopSpearman, 2, true) >
               BattleAiSiegePlanner.ClimberScore(BattleUnitTypes.TroopInfantry, 3, true),
            "Prefer melee climbers then shorter routes", "infantry, spearman, archer");
        Assert(BattleAiSiegePlanner.ClimberScore(BattleUnitTypes.TroopArcher, 1, true) >
               BattleAiSiegePlanner.ClimberScore(BattleUnitTypes.TroopSpearman, 5, false),
            "Use an immediate opening before staging a distant unit", "arrival this turn");
        foreach (var troop in new[] { BattleUnitTypes.TroopArcher, BattleUnitTypes.TroopCrossbow })
        {
            Assert(BattleAiSiegePlanner.GetWallOrder(troop, 0, true, false, false) == WallOrder.Ranged &&
                   BattleAiSiegePlanner.GetWallOrder(troop, 2, false, false, false) == WallOrder.Ranged,
                "Deploy ranged defenders before contact and maintain firing positions", troop);
            Assert(BattleAiSiegePlanner.GetWallOrder(troop, 0, false, false, false) == WallOrder.None &&
                   BattleAiSiegePlanner.GetWallOrder(troop, 0, true, false, true) == WallOrder.None,
                "Avoid redeployment from outside or during a breach", troop);
        }
        foreach (var troop in new[] { BattleUnitTypes.TroopInfantry, BattleUnitTypes.TroopSpearman })
        {
            Assert(BattleAiSiegePlanner.GetWallOrder(troop, 0, true, false, false) == WallOrder.None &&
                   BattleAiSiegePlanner.GetWallOrder(troop, 2, false, false, false) == WallOrder.Return,
                "Ground enemies alone do not justify melee wall deployment", troop);
            Assert(BattleAiSiegePlanner.GetWallOrder(troop, 0, true, true, false) == WallOrder.Support &&
                   BattleAiSiegePlanner.GetWallOrder(troop, 2, false, true, false) == WallOrder.Support &&
                   BattleAiSiegePlanner.GetWallOrder(troop, 0, true, true, true) == WallOrder.None,
                "Support wall combat unless the city needs ground defense", troop);
        }
        Assert(new[] { BattleUnitTypes.TroopWorker, BattleUnitTypes.TroopCavalry, BattleUnitTypes.TroopRam }
                .All(t => BattleAiSiegePlanner.GetWallOrder(t, 0, true, true, false) == WallOrder.None),
            "Wall orders exclude other troops", "worker, cavalry, ram");
        Assert(BattleAiSiegePlanner.WallPositionScore(true, true, 3, 4) >
               BattleAiSiegePlanner.WallPositionScore(false, false, 1, 0) &&
               BattleAiSiegePlanner.WallPositionScore(true, false, 3, 4) >
               BattleAiSiegePlanner.WallPositionScore(true, true, 3, 4),
            "Prefer legal shots and avoid blocking gate access", "range, gate");
        Assert(BattleAiSiegePlanner.WallPositionScore(true, true, 3, 4, supplied: true) >
               BattleAiSiegePlanner.WallPositionScore(true, false, 3, 4, supplied: true) &&
               BattleAiSiegePlanner.WallPositionScore(false, true, 2, 1, supplied: true) <
               BattleAiSiegePlanner.WallPositionScore(true, false, 3, 4, supplied: true),
            "Guard a supply stair without losing a firing opportunity", "ranged rotation");

        var type = typeof(BattleSceneController).Assembly.GetType("ThreeKingdom.Battle.BattleAiSiegePlanner")!;
        bool Hold(bool siege, bool defender, bool inside, bool route, bool insideEnemy) =>
            InvokePrivateStatic<bool>(type, "HoldBlockedInnerCityPursuit", siege, defender, inside, route, insideEnemy);
        Assert(Hold(true, true, true, false, false) && !Hold(false, true, true, false, false) &&
               !Hold(true, false, true, false, false) && !Hold(true, true, false, false, false) &&
               !Hold(true, true, true, true, false) && !Hold(true, true, true, false, true),
            "Garrison holds when an outside enemy is unreachable", "siege, side, position, route and enemy location");
        bool Needs(bool passable) => InvokePrivateStatic<bool>(type, "NeedsSealedGateBreach", passable);
        bool Attack(bool ram, bool unit, bool outside, bool needs, int turns, int damage, int repair) =>
            InvokePrivateStatic<bool>(type, "CanAttackGate", ram, unit, outside, needs, turns, damage, repair);
        bool Move(bool ram, bool unit, bool outside, bool needs, bool canAttack, int damage) =>
            InvokePrivateStatic<bool>(type, "CanApproachGate", ram, unit, outside, needs, canAttack, damage);
        Assert(Needs(false) && !Needs(true),
            "Attackers breach sealed gates, including outside allied turns", "closed / open or broken");
        Assert(Attack(false, true, true, true, 8, 100, 100) && !Attack(false, true, false, true, 8, 100, 100),
            "Attacking units outside attack sealed gates even against repairs", "outside / inside");
        Assert(!Attack(false, true, true, false, 3, 100, 0) && Attack(false, true, true, false, 2, 100, 0) &&
               !Attack(false, true, true, false, 2, 100, 100) && Attack(false, true, true, false, 1, 100, 100),
            "Ordinary gate attacks preserve finishing and repair rules", "long / finish / repair / final blow");
        Assert(Attack(true, false, true, false, 4, 100, 0) && !Attack(true, false, true, false, 4, 100, 100),
            "Ram attacks preserve repair stalemate rule", "unrepaired / repaired");
        Assert(Move(true, false, false, false, false, 0) && Move(false, true, true, true, true, 10) &&
               !Move(false, true, false, true, true, 10) && !Move(false, true, true, true, false, 10) &&
               !Move(false, true, true, true, true, 0) && !Move(false, true, true, false, true, 10),
            "Only eligible attackers and rams approach gates", "position / attack / damage / gate state");
        var attackCandidates = new (int, int, int, int)[] { (10, 5, 2, 2), (10, 6, 3, 1), (10, 6, 1, 3), (10, 6, 1, 2), (10, 6, 1, 2) };
        var moveCandidates = new (int, int, int, int, int)[] { (20, 3, 1, 1, 1), (20, 2, 3, 1, 1), (20, 2, 2, 2, 1), (20, 2, 2, 1, 2), (20, 2, 2, 1, 1), (20, 2, 2, 1, 1) };
        Assert(InvokePrivateStatic<int>(type, "SelectAttackIndex", (object)attackCandidates) == 3 &&
               InvokePrivateStatic<int>(type, "SelectAttackIndex", (object)Array.Empty<(int, int, int, int)>()) == -1,
            "Breach attack ranking preserves tie order", "damage, gate coordinates, stable ties, empty");
        Assert(InvokePrivateStatic<int>(type, "SelectMoveIndex", (object)moveCandidates) == 4 &&
               InvokePrivateStatic<int>(type, "SelectMoveIndex", (object)Array.Empty<(int, int, int, int, int)>()) == -1,
            "Breach movement ranking preserves tie order", "energy, steps, gate coordinates, stable ties, empty");
        var ordinary = InvokePrivateStatic<int>(type, "AttackScore", 3, 100, false, 0, 50);
        var ramScore = InvokePrivateStatic<int>(type, "AttackScore", 3, 100, true, 0, 50);
        var move = InvokePrivateStatic<int>(type, "MoveScore", false, 2, 1, 3, 4, 50, 60);
        Assert(ramScore - ordinary == 4000 && move == 0 + 1400 - 110 - 900 - 160 - 27,
            "Breach scoring retains ram priority and movement costs", "attack and movement scores");
    }

    private static void RunBattleAiStrategyScoringTest()
    {
        var type = typeof(BattleSceneController).Assembly.GetType("ThreeKingdom.Battle.BattleAiScoring")!;
        bool Worthwhile(int damage, int enemy, int threat, int combat, int intelligence) =>
            InvokePrivateStatic<bool>(type, "IsWorthwhileWeakTeamAttack", damage, enemy, threat, combat, intelligence);
        Assert(Worthwhile(30, 100, 50, 50, 50) && !Worthwhile(5, 100, 50, 50, 50) &&
               !Worthwhile(30, 100, 100, 50, 50) && Worthwhile(27, 100, 50, 90, 90) &&
               !Worthwhile(27, 100, 50, 40, 40) && !Worthwhile(0, 1, 0, 100, 100),
            "Weak team evaluates attack value", "enemy strength, projected damage, risk and bounded officer attributes");
        int Expected(int value, float chance) => InvokePrivateStatic<int>(type, "GetExpectedStrategyScore", value, chance);
        int ConfusionValue(int troops, bool officer) => InvokePrivateStatic<int>(type, "GetConfusionValue", troops, officer);
        var targetValue = ConfusionValue(1200, true);
        Assert(Expected(targetValue, 63f) > Expected(targetValue, 60f), "Chief support increases expected strategy value", "63% vs 60%");
        Assert(Expected(targetValue, 0f) == 0 && Expected(targetValue, 120f) == targetValue,
            "Strategy scoring respects probability bounds", "0%-100%");
        Assert(ConfusionValue(1500, true) > ConfusionValue(1500, false) &&
               ConfusionValue(1500, true) > ConfusionValue(500, true) &&
               ConfusionValue(5000, true) == ConfusionValue(3000, true),
            "Confusion values meaningful threats with bounded troop influence", "officer and troop strength");
        Assert(Expected(3000, 73f) > Expected(3000, 70f), "Extinguishing score considers higher success", "73% vs 70%");

        var planner = typeof(BattleSceneController).Assembly.GetType("ThreeKingdom.Battle.BattleAiPlanner")!;
        var random = new Random(741);
        var matchesOriginal = true;
        for (var trial = 0; trial < 200; trial++)
        {
            var choices = Enumerable.Range(0, trial % 13)
                .Select(_ => (Final: random.Next(-5, 6), Base: random.Next(-5, 6), Noise: random.Next(-3, 4)))
                .ToArray();
            var expected = choices.Select((choice, index) => (choice, index))
                .OrderByDescending(entry => entry.choice.Final + entry.choice.Noise)
                .ThenByDescending(entry => entry.choice.Final)
                .ThenByDescending(entry => entry.choice.Base)
                .ThenByDescending(entry => entry.choice.Noise)
                .Select(entry => entry.index).DefaultIfEmpty(-1).First();
            if (InvokePrivateStatic<int>(planner, "SelectOffensiveActionIndex", (object)choices) != expected)
            {
                matchesOriginal = false;
                break;
            }
        }
        var tie = new[] { (Final: 10, Base: 5, Noise: 0), (Final: 10, Base: 5, Noise: 0) };
        Assert(matchesOriginal && InvokePrivateStatic<int>(planner, "SelectOffensiveActionIndex", (object)tie) == 0,
            "Offensive action ranking matches original priority and stable ties", "200 candidate sets and equal scores");

        var visited = new List<int>();
        Func<bool>[] stages =
        {
            () => { visited.Add(1); return false; },
            () => { visited.Add(2); return true; },
            () => { visited.Add(3); return true; }
        };
        var acted = InvokePrivateStatic<bool>(planner, "TryExecuteFirstAction", (object)stages);
        var none = InvokePrivateStatic<bool>(planner, "TryExecuteFirstAction", (object)new Func<bool>[] { () => false, () => false });
        Assert(acted && visited.SequenceEqual(new[] { 1, 2 }) && !none,
            "AI turn stages stop after the first successful action", "ordered execution / no action");
    }
}
