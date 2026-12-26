using System.Collections.Generic;

namespace ThreeKingdom.Data;

// Political office only. Neither the emperor nor the court participates in army and officer rosters.
public sealed record EmperorData(string Id, string NameZhHant, string NameEn);

public sealed record CourtOffering(int Year, int Month, int CityId, int OfficerId,
    int Gold, int Food, int Favor, int Merit);

// Zero denotes an unchanged track. Both can advance on the same review.
public sealed record CourtAward(int Year, int Month, int RulerId, int CityId, int Rank, int Title, int? GrainPaid = null);

public enum CourtPolicy { Suspended, Frugal, Normal, Generous }

public sealed record CourtSubsidy(int FactionId, int CityId, CourtPolicy Requested, CourtPolicy Paid,
    int Gold, int Food, int Favor);

public sealed record PalaceReport(int Guards, int Defense, int Security, int GuardChange, int DefenseChange,
    int AuthorityLost);

public sealed record CourtStatement(int Year, int Month, int GoldIncome, int FoodIncome,
    int GoldPaid, int FoodPaid, int GoldShort, int FoodShort, int Awards, int AuthorityLost,
    int Treasury, int Granary, CourtSubsidy? Subsidy = null, PalaceReport? Palace = null);

public enum EdictStatus { Pending, Accepted, Declined, Expired, Completed, Failed }
public sealed record EdictWords(string Title, string Body);
public sealed record EdictDesign(string Id, int Year, int Month, int Faction, string Trigger, string Metric,
    int Target, int ReplyMonths, int Months, int Gold, int Difficulty, int AcceptFavor, int CompletedFavor,
    int CompletedMerit, int DeclinedFavor, int DeclinedPrestige, int FailedFavor, int FailedPrestige,
    EdictWords? Zh = null, EdictWords? En = null);
public sealed record ImperialEdict(string Id, int FactionId, int RulerId, int Issued, int ReplyBy)
{
    public EdictDesign? Design { get; init; }
    public int? ScoreReward { get; init; }
    public int? PrestigeReward { get; init; }
    public int CityId { get; init; }
    public int ProtectorId { get; init; }
    public bool CrisisEnded { get; set; }
    public EdictStatus Status { get; set; }
    public int PrestigeChange { get; set; }
    public int PrestigeRulerId { get; set; }
}

public sealed record CourtStanding(int Favor = 0, int Merit = 0, CourtOffering? LastOffering = null)
{
    public int Rank { get; init; }
    public int Title { get; init; }
    public CourtAward? LastAward { get; init; }
}

public sealed class ImperialCourtData
{
    public int OfficeScale => 10;
    public int LastReviewPeriod { get; set; }
    public List<ImperialEdict> Edicts { get; set; } = new();
    public Dictionary<int, int> TitlePrestigeByRuler { get; set; } = new();
    public string DynastyZhHant { get; set; } = "";
    public string DynastyEn { get; set; } = "";
    public EmperorData? Emperor { get; set; }
    public int SeatCityId { get; set; }
    public int Authority { get; set; }
    public int ImperialGuards { get; set; } = 3000;
    public int PalaceDefense { get; set; } = 100;
    public int Treasury { get; set; } = 1200;
    public int Granary { get; set; } = 800;
    public int MonthlyGoldCost { get; set; } = 60;
    public int MonthlyFoodCost { get; set; } = 40;
    public int GoldReceived { get; set; }
    public int FoodReceived { get; set; }
    public int PolicyFactionId { get; set; }
    public CourtPolicy Policy { get; set; } = CourtPolicy.Normal;
    public CourtStatement? LastStatement { get; set; }
    public Dictionary<int, CourtStanding> Standings { get; set; } = new();
}
