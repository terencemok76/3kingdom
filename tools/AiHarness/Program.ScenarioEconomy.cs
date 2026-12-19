using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static readonly MarketProductType[] EconomyProducts = Enum.GetValues<MarketProductType>();

    private static string EconomyHeader(LocalizationService locale, GameLanguage language)
    {
        var groups = new List<string> { locale.TForLanguage(language, "csv.scenario_economy.header"),
            locale.TForLanguage(language, "csv.scenario_economy.activity") };
        foreach (var product in EconomyProducts)
            groups.Add(locale.FormatForLanguage(language, "csv.scenario_economy.product",
                locale.TForLanguage(language, $"product.{product.ToString().ToLowerInvariant()}")));
        return string.Join(",", groups);
    }

    private static string EconomyCsvField(object value)
    {
        var text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        return text.IndexOfAny([',', '"', '\r', '\n']) < 0 ? text : "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    // Capture flows before monthly settlement replaces the city ledger and clears trade and parts counters.
    private sealed record EconomyActivity(int Produced, int Used, int Scheduled, CityEconomyMonth Ledger, MarketTrade[] Trades)
    {
        public static EconomyActivity Capture(CityData city, int scheduled) =>
            new(city.PartsProducedThisMonth, city.PartsUsedThisMonth, scheduled,
                city.EconomyMonth ?? new CityEconomyMonth(), city.PendingMarketTrades.ToArray());

        public int Spending => Trades.Where(t => !t.Sold).Sum(t => t.Gold);
        public int Revenue => Trades.Where(t => t.Sold).Sum(t => t.Gold);

        public object[] Fields(CityData city, int openingLevel, bool merchant, int openingParts)
        {
            var sales = Trades.Count(t => t.Sold);
            var fields = new List<object>
            {
                openingLevel, merchant ? 1 : 0, city.MarketLevel, city.MarketProgress, city.HasMerchant ? 1 : 0,
                city.Parts, city.PartsProgress, city.Parts - openingParts, Produced, Used, Scheduled,
                Ledger.WoodProduced, Ledger.MetalProduced, Ledger.StoneProduced,
                Ledger.WoodUsed, Ledger.MetalUsed, Ledger.StoneUsed, Ledger.GoldSpent,
                Trades.Length - sales, sales, Spending, Revenue, Revenue - Spending
            };
            foreach (var product in EconomyProducts)
            {
                var buys = Trades.Where(t => t.Product == product && !t.Sold);
                var sells = Trades.Where(t => t.Product == product && t.Sold);
                fields.AddRange([buys.Sum(t => t.Quantity), sells.Sum(t => t.Quantity),
                    buys.Sum(t => t.Gold), sells.Sum(t => t.Gold)]);
                if (city.HasMerchant)
                    fields.AddRange([MarketRules.GetDisplayBuyUnitPrice(city, product),
                        MarketRules.GetDisplaySellUnitPrice(city, product), MarketRules.GetDisplayMerchantStock(city, product)]);
                else
                    fields.AddRange(["", "", ""]);
            }
            return fields.ToArray();
        }
    }

    private static void RunScenarioEconomy()
    {
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var scenario = Path.Combine(data, "scenarios");
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var world = WorldRepository.LoadScenarioFiles(Path.Combine(scenario, "story1_scenario.json"),
            Path.Combine(data, "person", "officer_data.json"), Path.Combine(scenario, "map_locations.json"),
            Path.Combine(scenario, "map_roads.json"), locale);
        foreach (var faction in world.Factions) faction.IsPlayer = false;
        world.InteractiveBattlesEnabled = false;
        var (turn, resolver, ai) = CreateServices(world);
        foreach (var faction in world.Factions)
        {
            var policy = FactionPolicyRules.Resolve(world, faction.Id);
            Console.WriteLine($"Policy {faction.Id} {world.GetOfficer(faction.RulerOfficerId)?.Name} {policy.Domestic}/{policy.Foreign}");
        }
        Assert(world.Cities.Count == 47 && world.Factions.Count == 10 && world.Officers.Count > 0 &&
            world.Cities.All(c => c.ConnectedCityIds.Count > 0), "Official scenario initialized",
            $"{world.Cities.Count} cities, {world.Factions.Count} factions, {world.Officers.Count} officers");

        // Restore the editor exclusion after a clean of the temporary build directory.
        // Otherwise Godot imports every simulation CSV as a translation table.
        var scratch = Directory.CreateDirectory(Path.Combine(data, "..", "tmpbuild"));
        var ignore = Path.Combine(scratch.FullName, ".gdignore");
        if (!File.Exists(ignore))
        {
            using var marker = File.Open(ignore, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
        }
        var output = scratch.CreateSubdirectory("phase5-economy");
        var path = Path.Combine(output.FullName, $"story1-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Environment.ProcessId}.csv");
        using var csv = new StreamWriter(path, false, new System.Text.UTF8Encoding(true));
        var header = EconomyHeader(locale, GameLanguage.TraditionalChinese);
        var width = header.Split(',').Length;
        csv.WriteLine(header);
        foreach (var language in Enum.GetValues<GameLanguage>())
        {
            var columns = EconomyHeader(locale, language).Split(',');
            Assert(columns.Length == width && columns.Distinct().Count() == width &&
                columns.All(c => !string.IsNullOrWhiteSpace(c) && !c.StartsWith("product.")),
                "Economy CSV unique localized columns", $"{language} columns={columns.Length}");
        }
        var valid = true;
        var attacks = 0;
        var searches = 0;
        var hires = 0;
        var joined = 0;
        static int CivilSkill(OfficerData o) => new[] { o.FarmRank, o.CommercialRank, o.DefendRank,
            o.DisasterPreventionRank, o.ConstructionRank }.Max();
        var initialCivil = world.Officers.ToDictionary(o => o.Id, CivilSkill);
        var initialStrategy = world.Officers.ToDictionary(o => o.Id, o => o.StrategistRank);
        var allianceMonths = 0;
        var truceMonths = 0;
        var changes = 0;
        var events = 0;
        var foodBuys = 0;
        var marketsStarted = new HashSet<int>();
        var marketsBuilt = new HashSet<int>();
        var marketMonths = 0;
        var marketRevenue = 0;
        var marketSpending = 0;
        var marketTrades = 0;
        var tradesByProduct = new Dictionary<MarketProductType, int>();
        var partsDispatched = 0;
        var expandedBuys = 0;
        var depleted = 0;
        var recruitmentGold = 0;
        var grainGold = 0;
        var giftGold = 0;
        var preparations = 0;
        var preparedAttacks = 0;
        var workshop = ConstructionRules.GetResourceCost(ConstructionProjectType.SiegeWorkshop);
        var granary = ConstructionRules.GetResourceCost(ConstructionProjectType.Granary);
        for (var step = 0; step <= 60; step++)
        {
            var previous = world.Cities.ToDictionary(c => c.Id,
                c => (c.Gold, c.Food, c.OwnerFactionId, c.Parts, c.MarketLevel, c.HasMerchant));
            var scheduled = new Dictionary<int, int>();
            var moves = new HashSet<int>();
            var offensives = new HashSet<int>();
            Dictionary<int, EconomyActivity> activity;
            if (step > 0)
            {
                foreach (var faction in world.Factions.ToList())
                {
                    var previousPlan = faction.Preparation;
                    ai.RunFactionAppointmentDecisions(faction.Id);
                    var plan = faction.Preparation;
                    if (plan != null && previousPlan == null) preparations++;
                    foreach (var city in world.Cities.Where(c => c.OwnerFactionId == faction.Id).ToList())
                    {
                        var stock = MarketRules.GetDisplayMerchantStock(city, MarketProductType.Food);
                        var food = city.Food;
                        var gold = city.Gold;
                        var price = MarketRules.GetDisplayBuyUnitPrice(city, MarketProductType.Food);
                        ai.RunSingleCityDecision(faction.Id, city.Id);
                        if (plan?.SourceCityId == city.Id && world.PendingCommands.Any(c => c.Type == CommandType.Attack &&
                            c.ActorFactionId == faction.Id && c.SourceCityId == city.Id && c.TargetCityId == plan.TargetCityId))
                            preparedAttacks++;
                        var bought = stock - MarketRules.GetDisplayMerchantStock(city, MarketProductType.Food);
                        if (bought <= 0) continue;
                        if (step <= 12) grainGold += bought * price;
                        foodBuys++;
                        if (city.GranaryLevel > 0 && food >= 1250) expandedBuys++;
                        if (gold - bought * price < 100 && food >= 500) depleted++;
                    }
                }
                foreach (var order in world.PendingCommands)
                {
                    if (step <= 12 && order.Type == CommandType.Recruit)
                        recruitmentGold += RecruitRules.GetRecruitGoldCost(order.RecruitTroopType, order.TroopsToSend);
                    if (step <= 12 && order.Type == CommandType.Diplomacy && order.DiplomacyActionType == DiplomacyActionType.Gift)
                        giftGold += order.GoldToSend;
                    if (order.Type == CommandType.Attack) { attacks++; offensives.Add(order.SourceCityId); }
                    if (order.Type == CommandType.Move && !order.IsTraveling)
                    {
                        moves.Add(order.SourceCityId);
                        scheduled[order.SourceCityId] = scheduled.GetValueOrDefault(order.SourceCityId) + order.PartsToSend;
                        partsDispatched += order.PartsToSend;
                    }
                }
                var offers = world.PendingCommands.Where(c => c.Type == CommandType.HireOfficer).ToList();
                hires += offers.Count;
                searches += world.PendingCommands.Count(c => c.Type == CommandType.Search);
                foreach (var job in world.InternalAffairsSchedules.Where(s => s.ConstructionProjectType == ConstructionProjectType.Market))
                    marketsStarted.Add(job.CityId);
                turn.ResolvePendingCommands(resolver);
                activity = world.Cities.ToDictionary(c => c.Id, c => EconomyActivity.Capture(c, scheduled.GetValueOrDefault(c.Id)));
                foreach (var (id, month) in activity)
                {
                    foreach (var trade in month.Trades)
                        tradesByProduct[trade.Product] = tradesByProduct.GetValueOrDefault(trade.Product) + 1;
                    var opening = previous[id];
                    if (opening.OwnerFactionId <= 0 || opening.MarketLevel == 0 || !opening.HasMerchant) continue;
                    marketMonths++;
                    marketTrades += month.Trades.Length;
                    marketRevenue += month.Revenue;
                    marketSpending += month.Spending;
                }
                foreach (var city in world.Cities.Where(c => c.MarketLevel > 0)) marketsBuilt.Add(city.Id);
                joined += offers.Count(c => world.GetFaction(c.ActorFactionId)?.OfficerIds.Contains(c.TargetOfficerId) == true);
                turn.AdvanceMonth();
                events += turn.ApplyMonthlyEconomy().AllCityEvents.Count;
                allianceMonths += world.DiplomacyRelations.Count(r => r.Status == DiplomacyStatusType.Alliance && r.RemainingMonths > 0);
                truceMonths += world.DiplomacyRelations.Count(r => r.Status == DiplomacyStatusType.Truce && r.RemainingMonths > 0);
            }
            else
                activity = world.Cities.ToDictionary(c => c.Id, _ => new EconomyActivity(0, 0, 0, new CityEconomyMonth(), []));
            var surrenders = world.Factions.Count(f => f.SurrenderedToFactionId > 0);
            foreach (var c in world.Cities)
            {
                var start = previous[c.Id];
                if (start.OwnerFactionId != c.OwnerFactionId) changes++;
                var name = world.GetFaction(c.OwnerFactionId)?.NameZhHant ??
                    locale.TForLanguage(GameLanguage.TraditionalChinese, "ui.strategic_map.relation.unclaimed");
                object[] row = [step, world.Year, world.Month, c.Id, c.NameZhHant, c.OwnerFactionId, name,
                    c.Gold, c.Food, c.Troops, c.Horses, c.Wood, c.Metal, c.Stone, c.Farm, c.Commercial, c.Defense, c.DisasterPrevention,
                    c.GranaryLevel, c.HorseStableLevel, c.ResourceDepotLevel, c.HorsePastureLevel, c.SiegeWorkshopLevel, c.BowWorkshopLevel,
                    c.GranaryHealth, c.HorseStableHealth, c.ResourceDepotHealth, c.Gold - start.Gold, c.Food - start.Food, c.CurrentMonthlyEventType,
                    ConstructionRules.CanAffordResourceCost(c, workshop) ? 1 : 0, ConstructionRules.CanAffordResourceCost(c, granary) ? 1 : 0,
                    c.SiegeWorkshopProgress, c.GranaryProgress,
                    string.Join("+", world.InternalAffairsSchedules.Where(s => s.CityId == c.Id && s.State == InternalAffairsScheduleState.Active &&
                        s.JobType == InternalAffairsJobType.Construction).Select(s => s.ConstructionProjectType)),
                    surrenders, moves.Contains(c.Id) ? 1 : 0, offensives.Contains(c.Id) ? 1 : 0, c.OfficerIds.Count,
                    .. activity[c.Id].Fields(c, start.MarketLevel, start.HasMerchant, start.Parts)];
                if (row.Length != width) throw new InvalidDataException($"Economy CSV expected {width} fields, got {row.Length}");
                csv.WriteLine(string.Join(",", row.Select(EconomyCsvField)));
                valid &= c.Gold >= 0 && c.Troops >= 0 && Enum.GetValues<MarketProductType>().All(p =>
                    MarketRules.GetAmount(c, p) >= 0 && (step == 0 || MarketRules.GetAmount(c, p) <= MarketRules.GetCapacity(c, p)));
            }
            if (step % 12 == 0)
            {
                var owned = world.Cities.Where(c => c.OwnerFactionId > 0).ToList();
                var holdings = owned.GroupBy(c => c.OwnerFactionId).OrderByDescending(g => g.Count()).ThenBy(g => g.Key);
                Console.WriteLine($"M{step} cities by faction: {string.Join(", ", holdings.Select(g => $"{g.Key}={g.Count()}"))}");
                Console.WriteLine($"M{step} cities={owned.Count} factions={owned.Select(c => c.OwnerFactionId).Distinct().Count()} gold={owned.Sum(c => c.Gold)} food={owned.Sum(c => c.Food)} gold<100={owned.Count(c => c.Gold < 100)} emptyFood={owned.Count(c => c.Food == 0)} workshops={owned.Count(c => c.SiegeWorkshopLevel > 0)}");
            }
        }
        var civil = world.Officers.Count(o => initialCivil.GetValueOrDefault(o.Id) < 2 && CivilSkill(o) >= 2);
        var strategy = world.Officers.Count(o => initialStrategy.GetValueOrDefault(o.Id) < 2 && o.StrategistRank >= 2);
        Console.WriteLine($"Talent offers={hires} joined={joined} searches={searches} civil={civil} strategy={strategy}");
        Console.WriteLine($"Year1 recruit={recruitmentGold} grain={grainGold} gift={giftGold}");
        Console.WriteLine($"Pacts: allianceMonths={allianceMonths} truceMonths={truceMonths}");
        Console.WriteLine($"Food trades: buys={foodBuys} aboveBaseThreshold={expandedBuys} nonEmergencyBelow100={depleted}");
        Console.WriteLine($"AI markets started={marketsStarted.Count} built={marketsBuilt.Count} merchantMonths={marketMonths} trades={marketTrades} revenue={marketRevenue} spending={marketSpending}");
        Console.WriteLine($"AI decisions partsDispatched={partsDispatched} trades={string.Join(",", tradesByProduct.OrderBy(t => t.Key).Select(t => $"{t.Key}={t.Value}"))}");
        Console.WriteLine($"Prep starts={preparations} attacks={preparedAttacks}");
        Assert(valid, "Monthly balances and storage limits", $"attacks={attacks} ownership changes={changes} events={events}");
        Assert(world.Year == 189 && world.Month == 1 && world.ActiveBattleCampaigns.Count == 0,
            "Five years completed without interactive battles", path);
    }
}
