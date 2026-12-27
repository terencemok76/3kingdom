using System.Collections.Generic;

namespace ThreeKingdom.Data;

public sealed class GovernanceReport
{
    public int Year { get; set; }
    public List<GovernorRecord> Records { get; set; } = new();
    public GoalReview? ClosingGoal { get; set; }
    public List<CityResult> CityResults { get; set; } = new();
}

public sealed record CityResult(CityObjective Objective, int Value, int GovernorId, bool Lost);

public sealed record GoalReview(AnnualPlan Plan, int Value, bool Lost, bool PolicyChanged,
    bool Delegated, bool HasGovernor, bool ShortFood, bool ShortGold, bool ShortStone, bool LowLoyalty);

public sealed class GovernorRecord
{
    public int CityId { get; set; }
    public int OfficerId { get; set; }
    public List<int> Months { get; set; } = new();
    public List<int> Productive { get; set; } = new();
    public List<int> Blocked { get; set; } = new();
    public string LastBlockZh { get; set; } = "";
    public string LastBlockEn { get; set; } = "";
    public int Farm { get; set; }
    public int Commerce { get; set; }
    public int Defense { get; set; }
    public int Water { get; set; }
    public int Loyalty { get; set; }
    public int Recruits { get; set; }
    public int Projects { get; set; }
    public int ProgressMonths { get; set; }
    public int Discoveries { get; set; }
    public Dictionary<StrategicResourceType, int> Extracted { get; set; } = new();
    public List<SupportDelivery> Deliveries { get; set; } = new();
}

public sealed record SupportDelivery(int Month, int TargetCityId, int Gold, int Food, int Horses,
    int Wood, int Metal, int Stone, int Rams, int Troops = 0);
