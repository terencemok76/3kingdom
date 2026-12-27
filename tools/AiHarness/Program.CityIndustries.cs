using ThreeKingdom.Core;
using ThreeKingdom.Data;
using D = ThreeKingdom.Data.CityDevelopmentDirection;
using J = ThreeKingdom.Data.InternalAffairsJobType;
using P = ThreeKingdom.Data.ConstructionProjectType;

namespace AiHarness;

internal static partial class Program
{
    private static void TestCityIndustries(LocalizationService locale)
    {
        var f = new FactionData { Id = 1, IsPlayer = true, RulerOfficerId = 1, DomesticPolicy = DomesticPolicy.Prosperity };
        var w = new WorldState { Year = 190, Month = 2, Factions = [f] };
        CityData City(int id)
        {
            var c = new CityData { Id = id, OwnerFactionId = 1, Gold = 5000, Food = 4000, FoodStorageCapacity = 20000,
                Wood = 150, Metal = 150, Stone = 150, Farm = 55, Commercial = 55, Defense = 65, Loyalty = 90,
                Population = 60000, OfficerIds = [id] };
            var o = new OfficerData { Id = id, CityId = id, Politics = 60, Intelligence = 60, Leadership = 60 };
            OfficerAppointmentRules.AddAppointment(o, OfficerAppointmentRules.Governor);
            w.Cities.Add(c);
            w.Officers.Add(o);
            f.OfficerIds.Add(id);
            return c;
        }
        var capital = City(1);
        var mine = City(2);
        var works = City(3);
        var pasture = City(4);
        var fields = City(5);
        var hub = City(6);
        var market = City(7);
        mine.Metal = 0;
        mine.ResourceDepotLevel = 2;
        mine.ResourceDeposits.Add(new CityResourceDepositData { Type = StrategicResourceType.Metal, MonthlyYield = 20,
            RemainingReserve = 1500, MaxReserve = 1500 });
        works.SiegeWorkshopLevel = 2;
        pasture.HorseStorageCapacity = 500;
        pasture.Horses = 400;
        pasture.HorsePastureLevel = 3;
        fields.Farm = 94;
        fields.GranaryLevel = 4;
        hub.ConnectedCityIds = [1, 2, 3, 4, 5];
        market.MarketLevel = 1;
        market.Commercial = 85;
        f.LastAnnualPlan = new(w.Year, w.Month, 1, 1, f.DomesticPolicy, ForeignPolicy.Neutral, 55, 65, [1], 0);
        AnnualPrefectRules.Decision? Pick(CityData c) =>
            AnnualPrefectRules.Decide(w, c, w.GetOfficer(c.Id), f.LastAnnualPlan);
        var choices = w.Cities.Select(Pick).ToArray();
        var summary = string.Join(", ", choices.Select(x => $"{x?.Direction}/{x?.Job}/{x?.Project}"));
        Assert(choices.Select(x => x?.Direction).Distinct().Count() >= 6 &&
            Pick(capital)?.Job == J.Commercial && Pick(market)?.Job == J.Commercial &&
            Pick(mine)?.Job == J.Extraction && Pick(works)?.Project == P.Ram &&
            Pick(pasture)?.Project == P.HorseStable && Pick(fields)?.Job == J.Farm &&
            Pick(hub)?.Direction == D.Logistics, "Industry mix under one prosperity policy", summary);
        mine.ResourceDeposits[0].RemainingReserve = 0;
        Assert(Pick(mine)?.Job != J.Extraction, "Exhausted deposits lose priority", "");
        mine.ResourceDeposits[0].RemainingReserve = 1500;
        mine.Farm = 35;
        Assert(Pick(mine)?.Job == J.Extraction, "Weak farm alone does not erase viable mining", "");
        mine.Food = 300;
        Assert(Pick(mine)?.Job == J.Farm, "Actual food crisis interrupts mining", "");
        mine.Food = 4000;
        mine.Farm = 55;
        mine.Metal = MarketRules.GetCapacity(mine, MarketProductType.Metal);
        Assert(Pick(mine)?.Project == P.ResourceDepot, "Full mine needs storage before extraction", "");
        mine.Metal = 0;
        works.RamCount = 1;
        Assert(Pick(works)?.Job != J.Manufacturing, "No surplus ram without demand", "");
        works.RamCount = 0;
        works.Metal = 0;
        Assert(Pick(works)?.Job != J.Manufacturing, "No manufacturing without materials", "");
        works.Metal = 150;
        var active = new InternalAffairsScheduleData { CityId = works.Id, JobType = J.Manufacturing,
            ConstructionProjectType = P.Ram, State = InternalAffairsScheduleState.Paused };
        w.InternalAffairsSchedules.Add(active);
        Assert(Pick(works)?.Job != J.Manufacturing, "Paused manufacture is not duplicated", "");
        w.InternalAffairsSchedules.Remove(active);
        var saved = f.LastAnnualPlan;
        f.LastAnnualPlan = saved with { CityId = mine.Id };
        Assert(Pick(mine)?.Job == J.Commercial, "Priority city pursues explicit metric", "");
        f.LastAnnualPlan = saved with { Domestic = DomesticPolicy.Recovery };
        Assert(Pick(capital)?.Job == J.Farm && Pick(mine)?.Job == J.Extraction,
            "Change policy without erasing local industry", "");
        f.LastAnnualPlan = saved;
        var (turn, resolver, _) = CreateServices(w);
        foreach (var c in w.Cities)
        {
            var choice = Pick(c)!;
            var preview = AnnualPrefectRules.Preview(w, c, saved, locale);
            Assert(resolver.ExecuteAuthorizePrefect(1, c.Id, PrefectAuthorizationType.Full).Success &&
                c.PrefectPlanJobType == choice.Job && c.PrefectPlanConstructionProjectType == choice.Project &&
                c.DevelopmentDirection == choice.Direction && preview.Length > 0, "Industry authorization " + c.Id, preview);
        }
        turn.ResolvePendingCommandsExceptAttack(resolver);
        var reports = f.Governance!.Records;
        Assert(reports.Single(r => r.CityId == mine.Id).Extracted[StrategicResourceType.Metal] == mine.Metal &&
            reports.Single(r => r.CityId == works.Id).ProgressMonths == 1 &&
            reports.Single(r => r.CityId == fields.Id).Farm == fields.Farm - 94 &&
            reports.Single(r => r.CityId == market.Id).Commerce == market.Commercial - 85,
            "Governance attributes actual local output", "");
        Assert(mine.Metal > 0 && (works.RamCount > 0 || ConstructionRules.GetProjectProgress(works, P.Ram) > 0) &&
            (pasture.HorseStableLevel > 0 || pasture.HorseStableProgress > 0) && fields.Farm > 94 &&
            market.Commercial > 85, "Industry month-end production", $"{mine.Metal}/{works.RamCount}/{pasture.HorseStableProgress}/{fields.Farm}/{market.Commercial}");
    }
}
