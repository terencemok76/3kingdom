using System;
using System.Collections.Generic;
using System.Linq;

namespace ThreeKingdom.Data;

// Month uses the same one-based calendar as WorldState.CampaignStartMonth.
public sealed record CampaignSnapshot(int Month, int PlayerId, int RulerId,
    Dictionary<int, int> CityOwners, int Cities, long Population, long Garrison,
    long Gold, long Food, long Farm, long Commerce, long Defense, long Loyalty,
    int QuickWins, int QuickLosses, CampaignIndicators? Indicators = null,
    Dictionary<int, int>? Rulers = null);

public sealed record CampaignIndicators(int Credit, int[] Partners, int Officers, int Loyalty,
    int Ranked, int Buildings, int Relief, long Materials);

// A missing field in older saves means that only subsequent orders can be observed.
public sealed record RulingDecisions(bool Partial, int Conquest = 0, int Governance = 0, int Defense = 0,
    int Diplomacy = 0, int Benevolence = 0, int Wealth = 0, int Talent = 0, int Strategy = 0, int Force = 0);

public sealed record ReignTotals(int Cities, int Wins, int Losses, int Undecided, int Tasks, int Prestige)
{
    internal static ReignTotals Capture(WorldState w, FactionData side)
    {
        int id = side.Id;
        var reports = w.BattleReports.Where(b => !b.IncompleteSettlement &&
            (b.AttackerFactionId == id || b.DefenderFactionId == id)).ToArray();
        var tasks = w.Quests.Where(q => q.FactionId == id && q.Status == QuestStatus.Completed).ToArray();
        return new(w.Cities.Count(c => c.OwnerFactionId == id),
            side.QuickWins + reports.Count(b => b.WinnerFactionId == id),
            side.QuickLosses + reports.Count(b => b.WinnerFactionId > 0 && b.WinnerFactionId != id),
            reports.Count(b => b.WinnerFactionId <= 0), tasks.Length, tasks.Sum(q => q.PrestigeEarned));
    }
}

public sealed record CrownChange(int Date, int From, int To, string Cause, ReignTotals Totals,
    int ReportCount = 0, int QuickCount = 0);
public sealed record QuickBattle(int Date, int Source, int Target, int Attacker, int Defender,
    int AttackerRuler, int DefenderRuler, bool AttackerWon, int AttackerLoss, int DefenderLoss);
public sealed record RealmFall(int Date, int Side, int Ruler, int SurrenderTo);
public sealed record MissionEnd(int Date, string Id, int Ruler);
public sealed record OfficerService(int Affairs = 0, int Searches = 0, int Diplomacy = 0, int Spy = 0,
    int Quick = 0, int QuickWon = 0);

public sealed class CampaignHistory
{
    public bool ServiceFromStart { get; init; }
    public Dictionary<int, OfficerService> Service { get; init; } = new();

    internal static void Credit(WorldState world, int faction, int officer, Func<OfficerService, OfficerService> add)
    {
        if (officer <= 0 || world.History is not { } h || world.GetFaction(faction)?.IsPlayer != true) return;
        h.Service[officer] = add(h.Service.GetValueOrDefault(officer) ?? new());
    }
    public ReignTotals? InitialTotals { get; init; }
    public List<CrownChange> Changes { get; init; } = new();
    public List<QuickBattle> QuickBattles { get; init; } = new();
    public List<RealmFall> Falls { get; init; } = new();
    public List<MissionEnd> Missions { get; init; } = new();
    public Guid CampaignId { get; init; } = Guid.NewGuid();
    public string ModId { get; set; } = "";
    public bool Automated { get; set; }
    public bool DebugRun { get; set; }
    public RulingDecisions Decisions { get; set; } = new(true);
    public long QuickCommitted { get; set; }
    public long QuickLost { get; set; }
    public int CitySettlements { get; set; }
    public int Shortages { get; set; }
    // A legacy save has no known opening, even if its start date is available.
    public CampaignSnapshot? Opening { get; init; }
    public List<CampaignSnapshot> Months { get; init; } = new();

    internal static void Begin(WorldState world)
    {
        if (world.Factions.FirstOrDefault(f => f.IsPlayer) is not { } player) return;
        var opening = Snapshot(world, player);
        world.History = new CampaignHistory { Opening = opening, Months = { opening }, Decisions = new(false),
            InitialTotals = ReignTotals.Capture(world, player), ServiceFromStart = true };
    }

    internal static void Record(WorldState world)
    {
        if (world.Factions.FirstOrDefault(f => f.IsPlayer) is not { } player) return;
        var months = (world.History ??= new CampaignHistory()).Months;
        var current = Snapshot(world, player);
        // The current month is provisional until rollover or the final outcome.
        if (months.Count > 0 && months[^1].Month == current.Month)
            months[^1] = current;
        else
            months.Add(current);
    }

    private static CampaignSnapshot Snapshot(WorldState world, FactionData player)
    {
        var owners = new Dictionary<int, int>();
        int cities = 0, buildings = 0, relief = 0;
        long materials = 0;
        long population = 0, garrison = 0, gold = 0, food = 0, farm = 0, commerce = 0, defense = 0, loyalty = 0;
        foreach (var city in world.Cities)
        {
            owners[city.Id] = city.OwnerFactionId;
            if (city.OwnerFactionId != player.Id) continue;
            cities++;
            population += city.Population;
            garrison += city.Troops;
            gold += city.Gold;
            food += city.Food;
            farm += city.Farm;
            commerce += city.Commercial;
            defense += city.Defense;
            loyalty += city.Loyalty;
            buildings += city.MarketLevel + city.GranaryLevel + city.ResourceDepotLevel + city.HorseStableLevel +
                city.HorsePastureLevel + city.BowWorkshopLevel + city.SiegeWorkshopLevel;
            materials += (long)city.Wood + city.Metal + city.Stone + city.Parts;
            if (city.LastCivilReliefYear == world.Year && city.LastCivilReliefMonth == world.Month) relief++;
        }
        var partners = world.DiplomacyRelations.Where(r => r.Status is DiplomacyStatusType.Alliance or DiplomacyStatusType.Truce &&
            (r.FactionAId == player.Id || r.FactionBId == player.Id))
            .Select(r => r.FactionAId == player.Id ? r.FactionBId : r.FactionAId).ToArray();
        var roster = player.OfficerIds.ToHashSet();
        roster.Add(player.RulerOfficerId);
        string allegiance = player.Id.ToString();
        int members = 0, morale = 0, ranked = 0;
        foreach (var o in world.Officers)
        {
            if ((!roster.Contains(o.Id) && o.Belongs != allegiance) || !o.IsAliveIn(world.Year)) continue;
            members++;
            morale += o.Loyalty;
            if (o.FarmRank + o.CommercialRank + o.DefendRank + o.DisasterPreventionRank + o.ConstructionRank +
                o.MilitaryRank + o.StrategistRank + o.SpyRank + o.DiplomacyRank > 0) ranked++;
        }
        return new(world.Year * 12 + world.Month, player.Id, player.RulerOfficerId, owners,
            cities, population, garrison, gold, food, farm, commerce, defense, loyalty,
            player.QuickWins, player.QuickLosses,
                new(player.DiplomaticCredit, partners, members, morale, ranked, buildings, relief, materials),
            world.Factions.Where(f => f.Id > 0).ToDictionary(f => f.Id,
                f => f.RulerOfficerId > 0 ? f.RulerOfficerId : f.LastRulerId));
    }
}
