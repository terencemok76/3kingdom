using System.Collections.Generic;

namespace ThreeKingdom.Data;

public enum RequestFrequency { Off, Occasional, Normal, Frequent }
public enum OfficerRequestKind { Audience, Farming, Trade, Appointment, Transfer, Reward, Recommend,
    Sortie, Revenge, Reunion, Rescue, Reinforce }
public enum RequestStatus { Pending, Deferred, Approved, Declined, Expired, Withdrawn, Promised, Kept, Broken, Released }
public enum PromiseRelease { None, Succession, OfficerUnavailable, CityLost, TargetChanged, Treaty, CampaignEnded }

public sealed class OfficerRequestBoard
{
    public RequestFrequency Frequency { get; set; } = RequestFrequency.Normal;
    public int LastProcessed { get; set; } = -1;
    public List<OfficerRequest> Entries { get; set; } = new();
}

public sealed record OfficerRequest(int FactionId, int RulerId, int OfficerId, int CityId,
    OfficerRequestKind Kind, int Issued, int Deadline)
{
    public RequestStatus Status { get; set; }
    public int Answered { get; set; } = -1;
    public int AffectionChange { get; set; }
    public int PromisedAt { get; set; } = -1;
    public int PromiseDue { get; set; } = -1;
    public int LoyaltyChange { get; set; }
    public int TrustChange { get; set; }
    public PromiseRelease ReleaseReason { get; set; }
    public bool PromiseResultSeen { get; set; }
    public string Post { get; init; } = "";
    public int DestinationId { get; init; }
    public int NomineeId { get; init; }
    public int RelativeId { get; init; }
    public int EnemyId { get; init; }
    public int CampaignId { get; init; }
}
