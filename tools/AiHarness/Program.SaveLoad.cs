using System.IO;
using System.Reflection;
using ThreeKingdom.Battle;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;
using ThreeKingdom.UI;

namespace AiHarness;

internal static partial class Program
{
    private static void RunCapturedAppointmentLoadTest()
    {
        var world = TestHelpers.World(year: 200);
        var captive = TestHelpers.Officer(10, "Captive", 0);
        captive.CaptiveFactionId = 2;
        captive.JailedCityId = 2;
        captive.Appointments.Add(OfficerAppointmentRules.Governor);
        captive.Appointments.Add(OfficerAppointmentRules.Chancellor);
        var serving = TestHelpers.Officer(11, "Serving", 1);
        serving.Appointments.Add(OfficerAppointmentRules.Governor);
        world.Officers.AddRange(new[] { captive, serving });
        var faction = TestHelpers.Faction(1, "Faction", false, 11, new[] { 11 });
        faction.ChancellorOfficerId = 10;
        world.Factions.Add(faction);
        world.Cities.Add(TestHelpers.City(1, "Home", 1, 0, 0, 0, new[] { 11 }, Array.Empty<int>()));
        world.Cities.Add(TestHelpers.City(2, "Jail", 2, 0, 0, 0, Array.Empty<int>(), Array.Empty<int>()));
        var path = Path.Combine(Path.GetTempPath(), "3kingdom-captive-" + Guid.NewGuid().ToString("N") + ".json");
        var repository = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        try
        {
            var saved = repository.SaveGame(path, world, "Captive", 1);
            var loaded = repository.LoadSavedGame(path);
            Assert(saved && loaded != null && loaded.GetOfficer(10)!.CaptiveFactionId == 2 &&
                   loaded.GetOfficer(10)!.Appointments.Count == 0 && loaded.GetFaction(1)!.ChancellorOfficerId == 0 &&
                   loaded.GetOfficer(11)!.Appointments.Contains(OfficerAppointmentRules.Governor),
                "legacy captive appointments", "load clears captive posts and preserves serving governor");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private static void RunExpandedSaveSlotsTest()
    {
        var slots = new[] { 1, 10, 11, 20, 21, 50, 51, 99, 100, 101, 199, 200 };
        var names = slots.Select(SaveSlotSettings.GetPath).ToArray();
        Assert(SaveSlotSettings.Count == 200 && names.SequenceEqual(new[]
        {
            "user://saves/slot01.json", "user://saves/slot10.json",
            "user://saves/slot11.json", "user://saves/slot20.json",
            "user://saves/slot21.json", "user://saves/slot50.json",
            "user://saves/slot51.json", "user://saves/slot99.json", "user://saves/slot100.json",
            "user://saves/slot101.json", "user://saves/slot199.json", "user://saves/slot200.json"
        }), "Save slot count and paths include two hundred slots", "legacy and new slot names");

        var directory = Path.Combine(Path.GetTempPath(), "3kingdom-slots-" + Guid.NewGuid().ToString("N"));
        var repository = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        try
        {
            var saved = true;
            foreach (var slot in slots)
            {
                var path = Path.Combine(directory, $"slot{slot:00}.json");
                saved &= repository.SaveGame(path, TestHelpers.World(year: 200 + slot), $"Slot {slot}", slot);
                var summary = repository.LoadSaveSlotSummary(path, slot);
                var loaded = repository.LoadSavedGame(path);
                saved &= summary.Exists && summary.SlotIndex == slot && summary.Description == $"Slot {slot}" &&
                         loaded?.Year == 200 + slot;
            }
            Assert(saved, "Legacy and new save slots round trip independently", "selected slots including 1, 100, 101, 199 and 200");
        }
        finally
        {
            foreach (var slot in slots)
            {
                var path = Path.Combine(directory, $"slot{slot:00}.json");
                if (File.Exists(path)) File.Delete(path);
            }
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    private static void RunMerchantSnapshotTest()
    {
        var world = TestHelpers.World(month: 2);
        var home = TestHelpers.City(1, "Home", 1, 2000, 3000, 0, [], []);
        var other = TestHelpers.City(2, "Other", 2, 2000, 3000, 0, [], []);
        world.Cities.AddRange([home, other]);
        world.Factions.Add(TestHelpers.Faction(1, "Home", true, 0, []));
        world.Factions.Add(TestHelpers.Faction(2, "Other", false, 0, []));
        var services = CreateServices(world);
        Assert(home.HasMerchant && other.HasMerchantSnapshot,
            "New game sets availability and guarantees one player merchant", "initialization");
        var sale = services.Resolver.Execute(new CommandRequest { Type = CommandType.Merchant,
            ActorFactionId = 1, SourceCityId = 1, MerchantTradeMode = MerchantTradeMode.SellFood, FoodToSend = 10 });
        var remaining = MarketRules.GetRemainingPurchases(home, MarketProductType.Food);
        var price = MarketRules.GetBuyUnitPrice(home, MarketProductType.Food);
        // A mid-month change of ownership can leave the player without a merchant.
        // Loading must not run the new-month guarantee or recalculate commerce bonuses.
        home.OwnerFactionId = 2;
        other.OwnerFactionId = 1;
        other.HasMerchant = false;
        home.CommerceBonusPercent = 13;
        var path = Path.Combine(Path.GetTempPath(), $"3kingdom-merchant-{Guid.NewGuid():N}.json");
        var repository = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        try
        {
            repository.SaveGame(path, world);
            var loaded = repository.LoadSavedGame(path)!;
            var (turn, resolver, _) = CreateServices(loaded);
            turn.Initialize(loaded);
            var market = loaded.GetCity(1)!;
            var absent = loaded.GetCity(2)!;
            var denied = resolver.Execute(new CommandRequest { Type = CommandType.Merchant,
                ActorFactionId = 1, SourceCityId = 2, MerchantTradeMode = MerchantTradeMode.SellFood, FoodToSend = 1 });
            Assert(!absent.HasMerchant && !denied.Success && market.HasMerchant && market.CommerceBonusPercent == 13,
                "Repeated loading keeps both absent and present merchants", "saved month");
            Assert(sale.Success && market.MerchantFoodStock == home.MerchantFoodStock &&
                MarketRules.GetBuyUnitPrice(market, MarketProductType.Food) == price &&
                MarketRules.GetRemainingPurchases(market, MarketProductType.Food) == remaining &&
                market.PendingMarketTrades.Count == 1, "Loading preserves quotes, stock and spent quota", "market");
            turn.ApplyMonthlyEconomy();
            Assert(absent.HasMerchant && market.PendingMarketTrades.Count == 0 && market.CommerceBonusPercent == 0,
                "The next settlement refreshes availability and commerce normally", "new month");
        }
        finally { if (File.Exists(path)) File.Delete(path); }

        var legacy = System.Text.Json.JsonSerializer.Deserialize<CityData>("{}")!;
        legacy.Id = 3;
        legacy.OwnerFactionId = 1;
        world.Cities.Add(legacy);
        services.Turn.Initialize(world);
        Assert(legacy.HasMerchant && !other.HasMerchant && home.CommerceBonusPercent == 13,
            "Missing legacy availability is filled without overwriting saved cities", "legacy");
    }

    private static void RunSaveLoadRoundTripTest()
    {
        RunMerchantSnapshotTest();
        var world = TestHelpers.World(year: 207, month: 9);
        world.RandomSeed = 321;
        world.ViewAllInformationEnabled = true;
        world.StoryNameEn = "SaveLoad Story";
        world.StoryNameZhHant = "存讀檔劇本";

        var sourceCity = TestHelpers.City(1, "SaveCity", 1, 888, 1666, 1333, new[] { 101, 102 }, new[] { 2 });
        sourceCity.Population = 54321;
        sourceCity.Horses = 222;
        sourceCity.Farm = 77;
        sourceCity.Commercial = 66;
        sourceCity.Defense = 55;
        sourceCity.Loyalty = 44;
        sourceCity.DisasterPrevention = 33;
        sourceCity.InfantryTroops = 500;
        sourceCity.SpearmanTroops = 200;
        sourceCity.CavalryTroops = 150;
        sourceCity.ArcherTroops = 180;
        sourceCity.CrossbowTroops = 140;
        sourceCity.SiegeTroops = 163;
        sourceCity.Troops = 1333;
        sourceCity.LastSearchYear = 207;
        sourceCity.LastSearchMonth = 8;
        world.Cities.Add(sourceCity);
        world.Cities.Add(TestHelpers.City(2, "OtherCity", 2, 500, 700, 800, new[] { 201 }, new[] { 1 }));

        world.Officers.Add(TestHelpers.Officer(101, "Ruler", 1));
        world.Officers.Add(TestHelpers.Officer(102, "General", 1, strength: 88, intelligence: 72, charm: 65, combat: 90));
        world.Officers.Add(TestHelpers.Officer(201, "Enemy", 2));
        world.Factions.Add(TestHelpers.Faction(1, "Player", true, 101, new[] { 101, 102 }));
        world.Factions.Add(TestHelpers.Faction(2, "Enemy", false, 201, new[] { 201 }));
        world.Items.Add(new ItemData
        {
            Id = 1,
            NameEn = "Seal",
            NameZhHant = "玉璽",
            ItemType = ItemType.Treasure,
            OwnerFactionId = 1,
            OwnerCityId = 1,
            EquippedOfficerId = 101,
            Rarity = "Legendary"
        });
        world.DiplomacyRelations.Add(new DiplomacyRelationData
        {
            FactionAId = 1,
            FactionBId = 2,
            Status = DiplomacyStatusType.Truce,
            RemainingMonths = 4,
            RelationScore = 28
        });
        world.PendingCommands.Add(new PendingCommandData
        {
            Type = CommandType.Spy,
            ActorFactionId = 1,
            SourceCityId = 1,
            TargetCityId = 2,
            SpyActionType = SpyActionType.Assassination,
            TargetOfficerId = 201,
            OfficerIds = new List<int> { 102 }
        });
        world.InternalAffairsSchedules.Add(new InternalAffairsScheduleData
        {
            CityId = 1,
            OfficerId = 102,
            JobType = InternalAffairsJobType.Farm,
            RemainingMonths = 2,
            State = InternalAffairsScheduleState.Active
        });
        world.CityIntelRecords.Add(new WorldState.CityIntelData
        {
            ViewerFactionId = 1,
            TargetCityId = 2,
            RemainingMonths = 3
        });
        world.PendingSuccessionRecords.Add(new WorldState.PendingSuccessionData
        {
            FactionId = 1,
            CandidateOfficerIds = new List<int> { 102 }
        });
        world.BattleReports.Add(new WorldState.BattleReportData
        {
            Id = 1,
            AttackerFactionId = 1,
            DefenderFactionId = 2,
            ParticipantContributions = new List<WorldState.BattleParticipantContributionData>
            {
                new()
                {
                    FactionId = 2,
                    Side = CampaignBattleSide.Defender,
                    TroopsCommitted = 800,
                    TroopsLost = 120,
                    GoldContribution = 90,
                    FoodContribution = 180,
                    BattleDaysParticipated = 3,
                    ContributionScore = 76,
                    RewardGold = 152,
                    RewardFood = 304,
                    RelationDelta = 8,
                    TrustDelta = 12,
                    PromiseFulfilled = true
                }
            }
        });

        // The harness deliberately has no Godot engine instance.  This test
        // verifies persisted campaign state, while authored relationship data
        // is covered by the live-game load path.
        var repository = new WorldRepository(refreshOfficerReferenceDataOnLoad: false);
        var savePath = Path.Combine(Path.GetTempPath(), "3kingdom_save_load_test.json");
        world.Factions[0].DomesticPolicy = DomesticPolicy.Recovery;
        world.Factions[0].Preparation = new AiPreparationData { SourceCityId = 1, TargetCityId = 2, TargetOwnerId = 2, StartMonth = 2492 };
        world.Factions[0].ForeignPolicy = ForeignPolicy.Assertive;
        sourceCity.Capture(1, 207, 8);
        for (int i = 0; i <= 12; i++)
        {
            world.Year = i < 4 ? 206 : 207;
            world.Month = (8 + i) % 12 + 1;
            sourceCity.GranaryLevel = 1;
            sourceCity.GranaryHealth = 50 + i;
            var month = new MonthlyEconomyResult();
            month.PlayerCityEconomyReports.Add(new MonthlyCityEconomyReport
            {
                CityId = 1, FoodDelta = -i, FoodAmount = 500 - i,
                Quotes = { new MarketQuote(MarketProductType.Food, 5, 6, "test") },
                Trades = { new MarketTrade(1, MarketProductType.Food, true, 10, 50) }
            });
            month.PlayerCityGoldIncome.Add((1, 100 + i));
            month.PlayerCityEvents.Add(new MonthlyCityEvent { CityId = 1, LoyaltyDelta = -i });
            MonthlyReportSnapshot.Capture(world, 1, month);
            MonthlyReportSnapshot.Capture(world, 1, month);
        }
        sourceCity.GranaryHealth = 100;
        sourceCity.GranaryLevel = 0;
        Assert(world.MonthlyReports.Count == 12 && world.MonthlyReports[0].Month == 9 &&
            world.MonthlyReports[^1].Year == 206 && world.MonthlyReports[^1].Month == 10,
            "Monthly archive rolls across years and replaces duplicate months", "207/09 through 206/10");
        var saved = repository.SaveGame(savePath, world, "Regression Save", 3);
        var loadedDocument = repository.LoadSaveDocument(savePath);
        var loaded = repository.LoadSavedGame(savePath);

        var loadedCity = loaded?.GetCity(1);
        var oldest = loaded!.MonthlyReports.Last().Read();
        var report = oldest.Result.PlayerCityEconomyReports.Single();
        Assert(loaded.MonthlyReports.Count == 12 && oldest.World.GetCity(1)?.GranaryHealth == 51 &&
            oldest.Result.PlayerCityGoldIncome.Single().Amount == 101 && oldest.Result.PlayerCityEvents.Single().LoyaltyDelta == -1 &&
            report.FoodAmount == 499 && report.FoodDelta == -1 && report.Quotes.Single().Current == 6 && report.TradeDelta(null) == 50,
            "Monthly archive survives save/load independently of live city changes", "storage, tax, event, stock, quote and trade");
        Assert(loaded?.GetFaction(1)?.Preparation is { SourceCityId: 1, TargetCityId: 2, TargetOwnerId: 2, StartMonth: 2492 },
            "Preparation survives save and load", savePath);
        Assert(loadedCity is { LastConquerorFactionId: 1 } && loadedCity.LastConquestMonth == 207 * 12 + 8,
            "Conquest date survives save and load", savePath);
        Assert(loaded?.GetFaction(1) is { DomesticPolicy: DomesticPolicy.Recovery, ForeignPolicy: ForeignPolicy.Assertive },
            "Faction policy survives save and load", savePath);
        var loadedPending = loaded?.PendingCommands.SingleOrDefault();
        var loadedRelation = loaded?.GetDiplomacyRelation(1, 2);
        var loadedContribution = loaded?.BattleReports.SingleOrDefault()?.ParticipantContributions.SingleOrDefault();
        var ok = saved &&
                 loaded != null &&
                 loaded.Year == 207 &&
                 loaded.Month == 9 &&
                 loaded.RandomSeed == 321 &&
                 loaded.ViewAllInformationEnabled &&
                 loaded.StoryNameZhHant == "存讀檔劇本" &&
                 loadedDocument != null &&
                 loadedDocument.Description == "Regression Save" &&
                 loadedDocument.SlotIndex == 3 &&
                 loadedCity != null &&
                 loadedCity.Population == 54321 &&
                 loadedCity.Horses == 222 &&
                 loadedCity.InfantryTroops == 500 &&
                 loadedCity.SpearmanTroops == 200 &&
                 loadedCity.CavalryTroops == 150 &&
                 loadedCity.ArcherTroops == 180 &&
                 loadedCity.CrossbowTroops == 140 &&
                 loadedCity.SiegeTroops == 163 &&
                 loadedCity.Troops == 1333 &&
                 loadedCity.OfficerIds.SequenceEqual(new[] { 101, 102 }) &&
                 loadedPending != null &&
                 loadedPending.TargetOfficerId == 201 &&
                 loadedPending.OfficerIds.SequenceEqual(new[] { 102 }) &&
                 loadedRelation != null &&
                 loadedRelation.Status == DiplomacyStatusType.Truce &&
                 loadedRelation.RemainingMonths == 4 &&
                 loadedContribution != null &&
                 loadedContribution.ContributionScore == 76 &&
                 loadedContribution.RewardGold == 152 &&
                 loadedContribution.RewardFood == 304 &&
                 loadedContribution.RelationDelta == 8 &&
                 loadedContribution.TrustDelta == 12 &&
                 loadedContribution.PromiseFulfilled &&
                 loaded.InternalAffairsSchedules.Count == 1 &&
                 loaded.CityIntelRecords.Count == 1 &&
                 loaded.PendingSuccessionRecords.Count == 1;

        Assert(ok, "Save/load round trip", loaded == null ? "loaded=null" : $"cityPop={loadedCity?.Population}, reward={loadedContribution?.RewardGold}/{loadedContribution?.RewardFood}");
    }

    private static void RunBattleSaveSlotSummaryTest()
    {
        var world = TestHelpers.World();
        var source = TestHelpers.City(1, "Wuling", 1, 0, 0, 0, Array.Empty<int>(), new[] { 2 });
        var target = TestHelpers.City(2, "Changsha", 2, 0, 0, 0, Array.Empty<int>(), new[] { 1 });
        source.NameZhHant = "武陵";
        target.NameZhHant = "長沙";
        world.Cities.AddRange(new[] { source, target });
        var playerRuler = TestHelpers.Officer(101, "Sun Jian", source.Id);
        playerRuler.NameZhHant = "孫堅";
        world.Officers.Add(playerRuler);
        world.Factions.Add(TestHelpers.Faction(1, "Sun Jian", true, playerRuler.Id, new[] { playerRuler.Id }));
        world.Factions.Add(TestHelpers.Faction(2, "Zhang Bao", false, 0, Array.Empty<int>()));
        world.Factions[0].NameZhHant = "孫堅";
        world.Factions[1].NameZhHant = "張寶";
        world.ActiveBattleCampaigns.Add(new ActiveBattleCampaignData
        {
            Id = 1,
            AttackerFactionId = 1,
            DefenderFactionId = 2,
            SourceCityId = 1,
            TargetCityId = 2,
            BattleSnapshotJson = "{}"
        });
        var summary = WorldRepository.BuildSaveSlotSummary(new SaveGameData
        {
            SlotIndex = 9,
            Description = "Battle Save",
            World = world
        }, 9);
        Assert(
            summary.IsCampaignBattleSave && summary.BattleAttackerNameZhHant == "孫堅" &&
            summary.BattleDefenderNameZhHant == "張寶" && summary.BattleLocationNameZhHant == "長沙" &&
            summary.PlayerRulerNameZhHant == "孫堅",
            "Battle save summary includes attacker, defender, location, and player ruler",
            $"attacker={summary.BattleAttackerNameZhHant}, defender={summary.BattleDefenderNameZhHant}, location={summary.BattleLocationNameZhHant}, ruler={summary.PlayerRulerNameZhHant}");
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var attack = world.ActiveBattleCampaigns.Single();
        var originalAttacker = attack.AttackerFactionId;
        attack.AttackerFactionId = 0;
        var ambush = WorldRepository.BuildSaveSlotSummary(new SaveGameData { World = world }, 9, locale);
        Assert(ambush.BattleAttackerNameZhHant == "盜賊" && ambush.BattleAttackerNameEn == "Bandits",
            "Ambush save carries both localized attacker names", ambush.BattleAttackerNameEn);
        attack.AttackerFactionId = originalAttacker;
        playerRuler.NameZhHant = string.Empty;
        world.Factions[0].NameZhHant = "舊勢力名稱";
        var mapSummary = WorldRepository.BuildSaveSlotSummary(new SaveGameData { World = world, IsCampaignBattleSave = false }, 10);
        Assert(!mapSummary.IsCampaignBattleSave && mapSummary.PlayerRulerNameEn == "Sun Jian" && mapSummary.PlayerRulerNameZhHant == "Sun Jian",
            "Map summary uses current ruler and falls back when Chinese name is missing", $"ruler={mapSummary.PlayerRulerNameZhHant}");
        world.Factions[0].RulerOfficerId = 999999;
        var missing = WorldRepository.BuildSaveSlotSummary(new SaveGameData { World = world }, 11);
        Assert(string.IsNullOrEmpty(missing.PlayerRulerNameZhHant) && missing.Exists,
            "Missing ruler does not prevent slot summary", $"exists={missing.Exists}");
    }
}
