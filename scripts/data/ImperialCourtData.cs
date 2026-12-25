using System.Collections.Generic;

namespace ThreeKingdom.Data;

// Political office only. Neither the emperor nor the court participates in army and officer rosters.
public sealed record EmperorData(string Id, string NameZhHant, string NameEn);

public sealed record CourtOffering(int Year, int Month, int CityId, int OfficerId,
    int Gold, int Food, int Favor, int Merit);

// Zero denotes an unchanged track. Both can advance on the same review.
public sealed record CourtAward(int Year, int Month, int RulerId, int CityId, int Rank, int Title);

public enum EdictStatus { Pending, Accepted, Declined, Expired, Completed, Failed }
public sealed record ImperialEdict(string Id, int FactionId, int RulerId, int Issued, int ReplyBy)
{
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
    public Dictionary<int, CourtStanding> Standings { get; set; } = new();
}
