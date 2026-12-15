using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunRepairBalanceTest()
    {
        foreach (var scenario in new[] { "market", "aid", "gather", "tight-market", "tight-aid" })
        {
            var player = SimulateRepairs(scenario, true);
            var ai = SimulateRepairs(scenario, false);
            Assert(player == ai, "Player and AI prefects have identical repair outcomes", scenario);
        }
    }

    private sealed record RepairMetrics(int Repairs, int FirstMonths, int WorstMonths, int UnfundedMonths, int Purchases,
        int PurchaseGold, int Shipments, int GatherMonths, int MinGold, int EndGold);

    private static RepairMetrics SimulateRepairs(string scenario, bool player)
    {
        // Start immediately after taxation and isolate maintenance from other development.
        var world = TestHelpers.World(month: 5);
        var tight = scenario.StartsWith("tight-");
        var merchant = scenario.EndsWith("market");
        var aid = scenario.EndsWith("aid");
        var target = TestHelpers.City(1, "Target", 1, tight ? 120 : 2000, 3000, 1000, [101], [2]);
        var donor = TestHelpers.City(2, "Donor", 1, 2000, 3000, 1000, [102], [1]);
        world.Cities.AddRange([target, donor]);
        foreach (var city in world.Cities)
        {
            var officer = TestHelpers.Officer(100 + city.Id, "Governor", city.Id);
            officer.Appointments.Add(OfficerAppointmentRules.Governor);
            world.Officers.Add(officer);
            city.Commercial = city.Farm = city.Defense = city.DisasterPrevention = 100;
            city.GranaryLevel = city.HorseStableLevel = city.ResourceDepotLevel = city.HorsePastureLevel = 5;
            city.SiegeWorkshopLevel = 3;
            city.BowWorkshopLevel = 1;
            city.Metal = 0;
            city.PrefectAuthorizationType = player ? PrefectAuthorizationType.Full : PrefectAuthorizationType.None;
        }
        world.Factions.Add(TestHelpers.Faction(1, "Owner", player, 101, [101, 102]));
        donor.Wood = donor.Stone = aid ? 200 : 0;
        target.Wood = tight ? 11 : 0;
        target.Stone = tight || scenario == "gather" ? 400 : 0;
        if (tight || scenario == "gather")
            target.ResourceDeposits.Add(new CityResourceDepositData
                { Type = StrategicResourceType.Wood, MonthlyYield = 12, RemainingReserve = 500, MaxReserve = 500 });
        var services = CreateServices(world);
        var repairs = 0;
        var first = 0;
        var worst = 0;
        var age = 0;
        var unfunded = 0;
        var fundedAge = 0;
        var worstFunded = 0;
        var purchases = 0;
        var purchaseGold = 0;
        var shipments = 0;
        var gathered = 0;
        var minimum = target.Gold;
        var balanced = true;
        for (var month = 0; month < 36; month++)
        {
            // A second hit while waiting for gold compounds the damage.
            if (month % 6 == 0) target.GranaryHealth = Math.Max(0, target.GranaryHealth - 30);
            if (target.GranaryHealth < 100)
            {
                age++;
                if (target.Gold < 100) unfunded++;
                else fundedAge++;
            }
            target.HasMerchant = merchant;
            MarketRules.EnsureMarketInitialized(target);
            var opening = target.Gold;
            var reserve = target.ResourceDeposits.FirstOrDefault()?.RemainingReserve ?? 0;
            var wood = target.MerchantWoodStock;
            var stone = target.MerchantStoneStock;
            var woodPrice = MarketRules.GetBuyUnitPrice(target, MarketProductType.Wood);
            var stonePrice = MarketRules.GetBuyUnitPrice(target, MarketProductType.Stone);
            var donorWood = donor.Wood;
            var donorStone = donor.Stone;
            services.Turn.ResolvePendingCommands(services.Resolver);
            var spend = (wood - target.MerchantWoodStock) * woodPrice + (stone - target.MerchantStoneStock) * stonePrice;
            if (spend > 0) purchases++;
            purchaseGold += spend;
            if (donor.Wood < donorWood || donor.Stone < donorStone) shipments++;
            if ((target.ResourceDeposits.FirstOrDefault()?.RemainingReserve ?? 0) < reserve)
            {
                gathered++;
                spend += 75;
            }
            if (age > 0 && target.GranaryHealth == 100)
            {
                repairs++;
                if (first == 0) first = age;
                worst = Math.Max(worst, age);
                worstFunded = Math.Max(worstFunded, fundedAge);
                fundedAge = 0;
                age = 0;
                spend += 100;
            }
            minimum = Math.Min(minimum, target.Gold);
            balanced &= opening - target.Gold == spend && target.Gold >= 0 && target.Wood >= 0 && target.Stone >= 0;
            services.Turn.AdvanceMonth();
            // HashCode.Combine varies by process. Select a quiet month for both cities
            // so only the scripted shocks affect this comparison.
            world.RandomSeed = Enumerable.Range(1, 1000).First(seed => world.Cities.All(c =>
            {
                var rng = new Random(HashCode.Combine(seed, world.Year, world.Month, c.Id, 991));
                return rng.NextDouble() > .1 && rng.NextDouble() > .1;
            }));
            var report = services.Turn.ApplyMonthlyEconomy();
            balanced &= report.AllCityEvents.Count == 0;
        }
        var metrics = new RepairMetrics(repairs, first, worst, unfunded, purchases, purchaseGold, shipments, gathered, minimum, target.Gold);
        // 120 gold can fund only the first repair before April. The second shock
        // occurs in November, five months before the first tax payment.
        var expectedFirst = merchant ? 1 : 2;
        // The May shock overlaps the delayed repair. Two months of gathering
        // supply the combined 24 wood before the granary is restored in June.
        Assert(balanced && target.GranaryHealth == 100 && repairs == (tight ? 5 : 6) &&
            first == expectedFirst && worstFunded <= (tight ? 3 : 2) &&
            unfunded == (tight ? 5 : 0) && worst == (tight ? 8 : expectedFirst) &&
            shipments == (aid ? (tight ? 1 : 6) : 0) && purchases == (merchant ? (tight ? 1 : 6) : 0),
            $"36-month repair balance {scenario} player={player}", metrics.ToString());
        return metrics;
    }
}
