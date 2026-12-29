using System.Collections.Generic;

namespace ThreeKingdom.Data;

public enum DomesticPolicy { Auto, Balanced, Expansion, Prosperity, Recovery, Defense }
public enum ForeignPolicy { Auto, Neutral, Assertive, Peaceful }
public enum MilitaryPosture { Rest, Defend, Limited, Offensive }
public sealed record AnnualMilitaryPlan(MilitaryPosture Posture, int EnemyId = 0, int SourceId = 0,
    int TargetId = 0, int SecondaryId = 0, int Month = 0, int AuthorId = 0);

public enum CouncilPosition { Proposer, Support, Undecided, Oppose }
public enum CouncilAttendance { Present, Travel, Memorial }
public enum CouncilSeatKind { Appointed, Adviser, Representative, Summoned }
public enum CouncilAbsence { None, GuardDuty, Distance, RoadRisk, NoRoute, FloorLimit }
public sealed record CouncilSeat(int OfficerId, int OriginCityId, string Role, CouncilSeatKind Kind,
    CouncilAttendance Attendance, CouncilAbsence Reason);
public sealed record CouncilOpinion(int OfficerId, CouncilPosition Position, int Policy, int City, int Diplomacy,
    int RulerTrust, int SponsorTrust, int AlternativeCity, DomesticPolicy AlternativeDomestic, ForeignPolicy AlternativeForeign)
{
    public int Feasibility { get; init; }
    public CouncilPosition? MilitaryPosition { get; init; }
    public int Total => Policy + City + Diplomacy + RulerTrust + SponsorTrust + Feasibility;
}

public sealed record CouncilDivision(int LeadId, int PartnerId, CityDevelopmentDirection Support);
public sealed record CityObjective(int CityId, int Start, int Target);

public sealed record AnnualPlan(int Year, int Month, int RulerId, int CityId, DomesticPolicy Domestic,
    ForeignPolicy Foreign, int Baseline, int Target, int[] Participants, int SponsorId)
{
    public CouncilOpinion[] Opinions { get; init; } = [];
    public CityObjective[] Objectives { get; init; } = [];
    public CouncilSeat[] Seats { get; init; } = [];
    public CouncilDivision? Division { get; init; }
    public AnnualMilitaryPlan? Military { get; init; }
    public bool Extraordinary { get; init; }
    public int Version { get; init; } = 1;
}

public sealed class AiPreparationData
{
    public int SourceCityId { get; set; }
    public int TargetCityId { get; set; }
    public int TargetOwnerId { get; set; }
    public int StartMonth { get; set; }
}

public enum AiObjective { Agriculture, Commerce, Fortify, Mobilize, Capture }
public enum AiReview { Initial, NewYear, Completed, Deadline, Succession, Territory, Emergency, Recovered, TargetChanged, Setback }

public sealed record AiSetback(int CityId, int OwnerId, int Until);

public sealed record AiNationalPlan(int Year, int RulerId, DomesticPolicy Domestic, ForeignPolicy Foreign,
    AiObjective Objective, int CityId, int TargetId, int TargetOwner, int Start, int Deadline,
    int Baseline, int Milestone, int Goal, int[] Territory, AiReview Reason, int Reviewed,
    bool Emergency, int StableMonths = 0, int RegroupUntil = 0, bool WaitingForRoute = false);

public class FactionData
{
    public int DiplomaticCredit { get; set; } = 50;
    public List<AiSetback> AvoidedTargets { get; set; } = new();
    public AiNationalPlan? NationalPlan { get; set; }
    public int CouncilDueYear { get; set; }
    public int CouncilDeferredYear { get; set; }
    public int CouncilClosedYear { get; set; }
    public AnnualPlan? LastAnnualPlan { get; set; }
    public GovernanceReport? Governance { get; set; }
    public GovernanceReport? LastYearReview { get; set; }
    public List<AnnualPlan> PreviousAnnualPlans { get; set; } = new();
    public AiPreparationData? Preparation { get; set; }
    public int NextPreparationMonth { get; set; }
    public DomesticPolicy DomesticPolicy { get; set; }
    public ForeignPolicy ForeignPolicy { get; set; }
    public int Id { get; set; }
    public int MissionFounderId { get; set; }
    public List<int> FormerRulers { get; set; } = new();
    public string NameEn { get; set; } = string.Empty;
    public string NameZhHant { get; set; } = string.Empty;
    public string MapColorHex { get; set; } = string.Empty;
    public int PeakCities { get; set; }
    public int QuickWins { get; set; }
    public int QuickLosses { get; set; }
    public int LastRulerId { get; set; }
    private int _rulerOfficerId;
    public int RulerOfficerId
    {
        get => _rulerOfficerId;
        set
        {
            if (value > 0) LastRulerId = value;
            _rulerOfficerId = value;
        }
    }
    public int ChancellorOfficerId { get; set; }
    public int ChiefStrategistOfficerId { get; set; }
    // A faction that accepted a surrender proposal has already transferred its
    // cities and officers.  Keep its successor so the HUD can report a
    // peaceful absorption instead of the generic "cities became neutral"
    // defeat outcome.
    public int SurrenderedToFactionId { get; set; }
    // AI voluntary ruler changes are intentionally rate-limited to prevent
    // leadership churn as officer scores fluctuate between monthly decisions.
    public int LastRulerChangeYear { get; set; }
    public int LastRulerChangeMonth { get; set; }
    public int LastLocalIntakeYear { get; set; }
    public int LastEmergencyAppointmentMonth { get; set; }
    public int VacatedByOfficerId { get; set; }
    public List<int> OfficerIds { get; set; } = new();
    public bool IsPlayer { get; set; }
}
