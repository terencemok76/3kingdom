namespace ThreeKingdom.Data;

public enum QuestStatus { Available, Active, Completed, Failed, Expired, Abandoned, Locked, Pending, Urgent }

public sealed class QuestProgress
{
    public string Id { get; set; } = "";
    public int FactionId { get; set; }
    public int AssignedRulerId { get; set; }
    public int OriginalRulerId { get; set; }
    public int HandoverCount { get; set; }
    public int LastStabilityMonth { get; set; }
    public int CityId { get; set; }
    public int Goal { get; set; }
    public string? Metric { get; set; }
    public int Baseline { get; set; }
    public int Current { get; set; }
    public int Deadline { get; set; }
    public int LastReportId { get; set; }
    public int Reward { get; set; }
    public int Difficulty { get; set; }
    public int ScoreEarned { get; set; }
    public int PrestigeEarned { get; set; }
    public int RewardedRulerId { get; set; }
    public QuestStatus Status { get; set; }
    public bool Tracked { get; set; }
    public bool Seen { get; set; }
}
