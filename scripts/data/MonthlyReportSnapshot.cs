using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;

namespace ThreeKingdom.Data;

// Only player-facing settlement data belongs in history. Keep numbers and names
// rather than rendered strings so old reports follow the current language.
public sealed class MonthlyReportSnapshot
{
    public const int Limit = 12;
    public int Year { get; init; }
    public int Month { get; init; }
    public int FactionId { get; init; }
    public CourtAward? Award { get; init; }
    public CourtStatement? CourtAccounts { get; init; }
    public MonthlyAdvisorSpeakerSelection Speaker { get; init; } = new();
    public string SpeakerName { get; init; } = "";
    public string SpeakerNameZhHant { get; init; } = "";
    public List<CityEntry> Cities { get; init; } = new();
    public List<MonthlyCityEvent> Events { get; init; } = new();
    public List<RepairAidDelivery> Deliveries { get; init; } = new();
    public List<Repair> Repairs { get; init; } = new();
    public List<DeliveryCity> OtherDeliveryCities { get; init; } = new();
    public sealed record DeliveryCity(int Id, string Name, string NameEn, string NameZhHant);

    public sealed record Repair(int CityId, ConstructionProjectType Project, InternalAffairsScheduleState State);
    public sealed record CityEntry(MonthlyCityEconomyReport Report, string Name, string NameEn, string NameZhHant,
        int Tax, int Harvest, int Births, int Granary, int Stable, int Depot, int GranaryHealth, int StableHealth, int DepotHealth);

    internal static MonthlyReportSnapshot Capture(WorldState world, int factionId, MonthlyEconomyResult result)
    {
        var speaker = MonthlyAdvisorSpeakerRules.Select(world, factionId);
        var officer = world.GetOfficer(speaker.OfficerId);
        var snapshot = new MonthlyReportSnapshot
        {
            Year = world.Year, Month = world.Month, FactionId = factionId,
            Award = CourtOfficeRules.ThisMonth(world, factionId),
            CourtAccounts = world.ImperialCourt?.LastStatement is { } accounts &&
                accounts.Year == world.Year && accounts.Month == world.Month ? accounts : null,
            Speaker = speaker, SpeakerName = officer?.Name ?? "", SpeakerNameZhHant = officer?.NameZhHant ?? "",
            Events = result.PlayerCityEvents.ToList(), Deliveries = result.PlayerRepairAidDeliveries.ToList()
        };
        foreach (var report in result.PlayerCityEconomyReports)
        {
            if (world.GetCity(report.CityId) is not { } city) continue;
            snapshot.Cities.Add(new(report, city.Name, city.NameEn, city.NameZhHant,
                result.PlayerCityGoldIncome.Find(i => i.CityId == city.Id).Amount,
                result.PlayerCityFoodIncome.Find(i => i.CityId == city.Id).Amount,
                result.PlayerCityHorseBirths.Find(i => i.CityId == city.Id).Amount,
                city.GranaryLevel, city.HorseStableLevel, city.ResourceDepotLevel,
                city.GranaryHealth, city.HorseStableHealth, city.ResourceDepotHealth));
            foreach (var project in StorageConditionRules.Facilities)
                if (StorageConditionRules.RepairState(world, city, project) is { } state)
                    snapshot.Repairs.Add(new(city.Id, project, state));
        }
        // Aid may have departed from a city lost before this settlement.
        foreach (var id in snapshot.Deliveries.SelectMany(d => new[] { d.SourceCityId, d.TargetCityId }).Distinct())
            if (!snapshot.Cities.Any(c => c.Report.CityId == id) && world.GetCity(id) is { } endpoint)
                snapshot.OtherDeliveryCities.Add(new(id, endpoint.Name, endpoint.NameEn, endpoint.NameZhHant));
        var history = world.MonthlyReports;
        history.RemoveAll(r => r.Year == world.Year && r.Month == world.Month && r.FactionId == factionId);
        history.Insert(0, snapshot);
        if (history.Count > Limit) history.RemoveRange(Limit, history.Count - Limit);
        return snapshot;
    }

    // Rebuild just the inputs used by the report and localized storage advice.
    internal (WorldState World, MonthlyEconomyResult Result) Read()
    {
        var world = new WorldState { Year = Year, Month = Month };
        var result = new MonthlyEconomyResult();
        result.PlayerCityEvents.AddRange(Events);
        result.PlayerRepairAidDeliveries.AddRange(Deliveries);
        if (Speaker.OfficerId > 0)
            world.Officers.Add(new OfficerData { Id = Speaker.OfficerId, Name = SpeakerName, NameZhHant = SpeakerNameZhHant });
        foreach (var entry in Cities)
        {
            var r = entry.Report;
            result.PlayerCityEconomyReports.Add(r);
            result.PlayerCityGoldIncome.Add((r.CityId, entry.Tax));
            result.PlayerCityFoodIncome.Add((r.CityId, entry.Harvest));
            result.PlayerCityHorseBirths.Add((r.CityId, entry.Births));
            world.Cities.Add(new CityData
            {
                Id = r.CityId, OwnerFactionId = FactionId, Name = entry.Name, NameEn = entry.NameEn, NameZhHant = entry.NameZhHant,
                GranaryLevel = entry.Granary, HorseStableLevel = entry.Stable, ResourceDepotLevel = entry.Depot,
                GranaryHealth = entry.GranaryHealth, HorseStableHealth = entry.StableHealth, ResourceDepotHealth = entry.DepotHealth
            });
        }
        foreach (var city in OtherDeliveryCities)
            world.Cities.Add(new CityData { Id = city.Id, Name = city.Name, NameEn = city.NameEn, NameZhHant = city.NameZhHant });
        foreach (var repair in Repairs)
            world.InternalAffairsSchedules.Add(new InternalAffairsScheduleData
            {
                CityId = repair.CityId, JobType = InternalAffairsJobType.Construction,
                ConstructionProjectType = repair.Project, State = repair.State
            });
        return (world, result);
    }
}
