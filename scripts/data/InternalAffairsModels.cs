namespace ThreeKingdom.Data;

public enum InternalAffairsJobType
{
    Farm,
    Commercial,
    Defend,
    WaterControl,
    Construction,
    Extraction,
    Survey,
    // Kept at the end so existing save-file enum values remain stable.
    Manufacturing
}

public enum StrategicResourceType
{
    Wood,
    Metal,
    Stone
}

public enum ConstructionProjectType
{
    None = 0,
    BowWorkshop = 1,
    SiegeWorkshop = 2,
    HorsePasture = 3,
    Ram = 4,
    Catapult = 5,
    Ladder = 6,
    SupplyCart = 7,
    ResourceDepot = 8,
    Granary = 9,
    HorseStable = 10,
    Parts = 11,
    Market = 12
}

public enum InternalAffairsScheduleState
{
    Active,
    Paused,
    Terminated,
    Interrupted,
    Completed
}

public class InternalAffairsScheduleData
{
    public int Id { get; set; }
    public int CityId { get; set; }
    public int OfficerId { get; set; }
    public bool IsAuthorizedPlan { get; set; }
    public InternalAffairsJobType JobType { get; set; }
    public ConstructionProjectType ConstructionProjectType { get; set; } = ConstructionProjectType.None;
    // Zero preserves duration-only orders, including schedules in older saves.
    public int RemainingPartsToProduce { get; set; }
    public int InvestedGold { get; set; }
    public int RemainingMonths { get; set; }
    public int TotalMonths { get; set; }
    public int StartedYear { get; set; }
    public int StartedMonth { get; set; }
    public InternalAffairsScheduleState State { get; set; } = InternalAffairsScheduleState.Active;
    public string InterruptedReason { get; set; } = string.Empty;
    public int SkipExecutionYear { get; set; } = -1;
    public int SkipExecutionMonth { get; set; } = -1;
}
