using System.Collections.Generic;
using System.Linq;

namespace ThreeKingdom.Data;

public enum CampaignMode { NonHistorical, Historical }

// Auto-resolved battles have no interactive report. Keep only the recent attacker's experience.
public sealed record AiDefeat(int Date, int Actor, int Source, int Target, int Defender, bool Heavy,
    int[]? OtherSources = null);

public sealed record StoryPreferences(bool Scenes = true, bool Decisions = true, bool Missions = true,
    bool Requests = true, bool Alerts = true, bool Edicts = true, bool DelegateObjectives = false)
{
    public static readonly StoryPreferences Full = new();
    public static readonly StoryPreferences Free = new(true, true, false, false, false, false);
    public static readonly StoryPreferences Strategy = new(false, false, false, false, false, false);
}

public sealed record PausedQuest(QuestProgress Quest, int Month);
public sealed record PausedEdict(ImperialEdict Order, int Month);
public sealed record StoryDevelopment(string Source, int Occurrence, int Faction, int City, string Link, string Metric, int Goal)
{
    public bool? Outcome { get; set; }
}

public enum RulerStance { Court, Yellow, Neutral, Independent }
public sealed record StanceDecision(RulerStance Choice, int FactionId, int RulerId, int CityId, int Year, int Month);

public enum StoryEventStatus { Pending, Accepted, Declined, Expired }

public sealed record OfficerBond(int From, int To, int Affection, int Gratitude, int Grudge, string[] Memories);

public sealed record StoryReply(int Line, int Option, string Label);

public sealed record StoryProgress(string ScenarioId, string SceneId, int ViewerFactionId, int Year, int Month)
{
    public string? ResolvedVariant { get; set; }
    public int? UnifierFactionId { get; set; }
    public bool Seen { get; set; }
    public StoryReply[]? Replies { get; set; }
}

public sealed record StoryTimer(StoryEventRecord Source, int Started, int Due);

public sealed record StoryTargetBinding(int CityId, int? OfficerId, int? FactionId, int? Loyalty, int? Relation);
public sealed record StoryTargetDelta(int Slot, int Loyalty, int Relation, int Popularity, int Defense);

public sealed record StoryEventRecord(string StoryId, string EventId, int Version, int Year, int Month,
    int FactionId, int RulerId, int CityId)
{
    // Only pending decisions can be handed over. Resolved records keep their actual decision maker.
    public int RulerId { get; set; } = RulerId;
    public StoryEventStatus Status { get; set; }
    public int? OriginMonth { get; init; }
    public int? SourceCityId { get; init; }
    public int? TargetOfficerId { get; init; }
    public int? TargetFactionId { get; init; }
    public int? TargetLoyalty { get; init; }
    public int? TargetRelation { get; init; }
    public StoryTargetBinding[]? ExtraTargets { get; init; }
    public StoryTargetDelta[]? TargetChanges { get; set; }
    public int OfficerLoyaltyChange { get; set; }
    public int RelationChange { get; set; }
    public int Occurrence { get; init; } = 1;
    public bool DialogueSeen { get; set; }
    public StoryReply[]? Replies { get; set; }
    public string? ChoiceId { get; set; }
    public string? ChoiceLabel { get; set; }
    public string? ChoiceEnglish { get; set; }
    public int? SuccessPercent { get; set; }
    public int? OutcomeRoll { get; set; }
    public string? ResultId { get; set; }
    public string? ResultLabel { get; set; }
    public string? ResultEnglish { get; set; }
    public int? WeightRoll { get; set; }
    public int? WeightTotal { get; set; }
    public string? ResultTitle(bool zh) => zh ? ResultLabel : ResultEnglish ?? ResultLabel;
    public bool? OutcomeSuccess => SuccessPercent.HasValue && OutcomeRoll.HasValue
        ? OutcomeRoll.Value <= SuccessPercent.Value : null;
    public string? ChoiceTitle(bool zh) => zh ? ChoiceLabel : ChoiceEnglish ?? ChoiceLabel;
    public int FoodSpent { get; set; }
    public int GoldSpent { get; set; }
    public int LoyaltyGained { get; set; }
    public int DefenseGained { get; set; }
}

public sealed record OpeningDecision(string StoryId, string EventId, int Version, int FactionId,
    int RulerId, int FromCityId, int ToCityId, int Infantry, int FoodCost);

public sealed record RepairAidDelivery(int FactionId, int SourceCityId, int TargetCityId,
    ConstructionProjectType Project, bool Rebuild, int Wood, int Metal, int Stone, bool Construction = false);

public class WorldState
{
    public class PendingSuccessionData
    {
        public int FactionId { get; set; }
        public int PreviousRulerOfficerId { get; set; }
        public bool TriggeredByCapture { get; set; }
        public List<int> CandidateOfficerIds { get; set; } = new();
    }

    public class CityIntelData
    {
        public int ViewerFactionId { get; set; }
        public int TargetCityId { get; set; }
        public int RemainingMonths { get; set; }
    }

    public class OfficerIntelData
    {
        public int ViewerFactionId { get; set; }
        public int OfficerId { get; set; }
        public int CityId { get; set; }
        public int Loyalty { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
    }

    public class OfficerAffectionData
    {
        public int FactionId { get; set; }
        public int OfficerId { get; set; }
        public int Score { get; set; }
        public int LastContactMonth { get; set; }
    }

    public class CovertOfficerData
    {
        public int SponsorFactionId { get; set; }
        public int OfficerId { get; set; }
        public int OriginalFactionId { get; set; }
        public bool AwaitingDefection { get; set; }
        // An unpaid annual fee suspends the agent until it can be paid.
        public bool MaintenanceUnpaid { get; set; }
        public int MaintenanceUnpaidSinceYear { get; set; }
        public int DiscordTargetOfficerId { get; set; }
        public int DiscordScheduledMonth { get; set; }
        // A city-governor covert officer may arrange a one-shot handover at
        // the next month boundary.  The city is derived from the officer so
        // that a move, dismissal, or capture cancels it safely.
        public int CitySurrenderScheduledMonth { get; set; }
        public int CitySurrenderCityId { get; set; }
    }

    public class PendingCapturedOfficerData
    {
        public int WinnerFactionId { get; set; }
        public int WinnerCityId { get; set; }
        public int OfficerId { get; set; }
        public bool IsTestOnly { get; set; }
    }

    public class BattleReportData
    {
        public int Id { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public int SourceCityId { get; set; }
        public int TargetCityId { get; set; }
        public int AttackerFactionId { get; set; }
        public int AttackerRulerOfficerId { get; set; }
        public int DefenderFactionId { get; set; }
        public int WinnerFactionId { get; set; }
        public bool IncompleteSettlement { get; set; }
        public CampaignStage Stage { get; set; }
        public int AttackerCommittedTroops { get; set; }
        public int AttackerLostTroops { get; set; }
        public int AttackerReturnedTroops { get; set; }
        public int AttackerDisbandedTroops { get; set; }
        public int AttackerActiveTroops { get; set; }
        public int AttackerWoundedTroops { get; set; }
        public int AttackerGoldSpent { get; set; }
        public int AttackerFoodSpent { get; set; }
        public int AttackerGoldGained { get; set; }
        public int AttackerFoodGained { get; set; }
        public int DefenderCommittedTroops { get; set; }
        public int PalaceGuardInitial { get; set; }
        public int PalaceGuardRemaining { get; set; }
        public int PalaceDefenseRemaining { get; set; }
        public int DefenderLostTroops { get; set; }
        public int DefenderReturnedTroops { get; set; }
        public int DefenderDisbandedTroops { get; set; }
        // Only used by road-escort reports.  Source-city withdrawals remain in
        // DefenderReturnedTroops, while this value records destination arrivals.
        public int CaravanArrivedTroops { get; set; }
        public int DefenderActiveTroops { get; set; }
        public int DefenderWoundedTroops { get; set; }
        public int DefenderGoldSpent { get; set; }
        public int DefenderFoodSpent { get; set; }
        public int DefenderGoldGained { get; set; }
        public int DefenderFoodGained { get; set; }
        // Non-None identifies a road-escort field battle so the report can
        // present transport/ambush semantics instead of siege terminology.
        public CaravanEscortOutcome CaravanEscortOutcome { get; set; }
        public int StartedYear { get; set; }
        public int StartedMonth { get; set; }
        public int BattleDays { get; set; }
        public Dictionary<int, int> RulersAtSettlement { get; set; } = new();
        public List<OfficerBattleRecord> OfficerRecords { get; set; } = new();
        public List<BattleParticipantContributionData> ParticipantContributions { get; set; } = new();
        public List<int> CapturedOfficerIds { get; set; } = new();
        public bool PlayerAcknowledged { get; set; }
    }

    public class BattleParticipantContributionData
    {
        public int FactionId { get; set; }
        public CampaignBattleSide Side { get; set; }
        public int TroopsCommitted { get; set; }
        public int TroopsLost { get; set; }
        public int GoldContribution { get; set; }
        public int FoodContribution { get; set; }
        public int TroopsReturned { get; set; }
        public int TroopsDisbanded { get; set; }
        public int ActiveTroops { get; set; }
        public int WoundedTroops { get; set; }
        public int BattleDaysParticipated { get; set; }
        public int ContributionScore { get; set; }
        public int RewardGold { get; set; }
        public int RewardFood { get; set; }
        public int RelationDelta { get; set; }
        public int TrustDelta { get; set; }
        public bool PromiseFulfilled { get; set; }
        // Null preserves the presentation of reports written before this field existed.
        public bool? SupportArrived { get; set; }
    }

    public string StoryId { get; set; } = string.Empty;
    // Consumed when building a new campaign. Saves keep each officer's current loyalty.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? InitialOfficerLoyalty { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int[]? InitialDeadOfficerIds { get; set; }
    public List<OpeningDecision> OpeningDecisions { get; set; } = new();
    public List<StoryEventRecord> StoryEvents { get; set; } = new();
    public Dictionary<string, StoryTimer> StoryTimers { get; set; } = new();
    public Dictionary<string, int> StoryVariables { get; set; } = new();
    public HashSet<string> StoryFlags { get; set; } = new();
    public List<OfficerBond> OfficerBonds { get; set; } = new();
    public Dictionary<string, int> OfficerDecisionSettings { get; set; } = new();
    public int LastLoyaltyMonth { get; set; }
    public List<StoryProgress> Stories { get; set; } = new();
    public StanceDecision? CustomStance { get; set; }
    public ImperialCourtData? ImperialCourt { get; set; }
    public List<StoryRecording> StoryRecordings { get; set; } = new();
    public List<QuestProgress> Quests { get; set; } = new();
    public OfficerRequestBoard OfficerRequests { get; set; } = new();
    public Dictionary<string, int> TaskMonths { get; set; } = new();
    public Dictionary<string, int> TaskRewards { get; set; } = new();
    public Dictionary<string, int> EdictReplyMonths { get; set; } = new();
    public bool QuestTrackerCollapsed { get; set; }
    public bool CouncilTrackerCollapsed { get; set; }
    public StoryPreferences StoryOptions { get; set; } = StoryPreferences.Full;
    public List<PausedQuest> PausedQuests { get; set; } = new();
    public List<PausedEdict> PausedEdicts { get; set; } = new();
    public List<StoryDevelopment> StoryDevelopments { get; set; } = new();
    [System.Text.Json.Serialization.JsonInclude]
    public CampaignMode Mode { get; internal set; } = CampaignMode.NonHistorical;
    public string StoryNameEn { get; set; } = string.Empty;
    public int? CampaignStartMonth { get; set; }
    public CampaignHistory? History { get; set; }
    internal void TrackTerritory(int factionId)
    {
        if (factionId > 0 && GetFaction(factionId) is { IsPlayer: true } side)
            side.PeakCities = System.Math.Max(side.PeakCities, Cities.Count(c => c.OwnerFactionId == factionId));
    }
    public string StoryNameZhHant { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public int RandomSeed { get; set; }
    public int? StorySeed { get; set; }
    public bool InteractiveBattlesEnabled { get; set; } = true;
    // One-shot Debug/Test Tools switch. Consumed only after a Move with cargo is scheduled.
    public bool ForceNextCaravanAmbushForDebug { get; set; }
    // One-shot Debug/Test Tools switch. It guarantees the next safe player-led
    // surrender proposal so the absorption flow can be tested.
    public bool ForceNextSurrenderSuccessForDebug { get; set; }
    // Consumed by the next valid player-sponsored governor handover.
    public bool ForceNextCitySurrenderSuccessForDebug { get; set; }
    // One-shot: the next valid player covert recruitment succeeds without exposure.
    public bool ForceNextCovertRecruitmentForDebug { get; set; }
    public bool ResumeAttackResolutionAfterCampaign { get; set; }
    public bool IsBattleResolutionPhase { get; set; }
    public List<CityData> Cities { get; set; } = new();
    public List<OfficerData> Officers { get; set; } = new();
    public List<ItemData> Items { get; set; } = new();
    public List<FactionData> Factions { get; set; } = new();
    public List<DiplomacyRelationData> DiplomacyRelations { get; set; } = new();
    public List<CityStartData> CityStarts { get; set; } = new();
    public List<FactionStartData> FactionStarts { get; set; } = new();
    public List<PendingCommandData> PendingCommands { get; set; } = new();
    public List<RepairAidDelivery> PendingRepairAidDeliveries { get; set; } = new();
    public List<InternalAffairsScheduleData> InternalAffairsSchedules { get; set; } = new();
    public List<CityIntelData> CityIntelRecords { get; set; } = new();
    public List<OfficerIntelData> OfficerIntelRecords { get; set; } = new();
    public List<OfficerAffectionData> OfficerAffectionRecords { get; set; } = new();
    public List<CovertOfficerData> CovertOfficerRecords { get; set; } = new();
    public List<PendingSuccessionData> PendingSuccessionRecords { get; set; } = new();
    public List<PendingCapturedOfficerData> PendingCapturedOfficerRecords { get; set; } = new();
    public List<MonthlyReportSnapshot> MonthlyReports { get; set; } = new();
    public List<BattleReportData> BattleReports { get; set; } = new();
    public List<AiDefeat> RecentAutoDefeats { get; set; } = new();
    public List<ActiveBattleCampaignData> ActiveBattleCampaigns { get; set; } = new();
    public List<PrewarAllianceRequestData> PrewarAllianceRequests { get; set; } = new();
    public bool ViewAllInformationEnabled { get; set; }

    public CityData? GetCity(int cityId)
    {
        return Cities.FirstOrDefault(c => c.Id == cityId);
    }

    // Neutral cities do not contest the realm. Zero also covers a completely unclaimed map.
    internal int SoleCityOwnerId()
    {
        int owner = 0;
        foreach (var city in Cities)
        {
            if (city.OwnerFactionId <= 0) continue;
            if (owner != 0 && owner != city.OwnerFactionId) return 0;
            owner = city.OwnerFactionId;
        }
        return owner;
    }

    public FactionData? GetFaction(int factionId)
    {
        return Factions.FirstOrDefault(f => f.Id == factionId);
    }

    public OfficerData? GetOfficer(int officerId)
    {
        return Officers.FirstOrDefault(o => o.Id == officerId);
    }

    public ItemData? GetItem(int itemId)
    {
        return Items.FirstOrDefault(item => item.Id == itemId);
    }

    public DiplomacyRelationData? GetDiplomacyRelation(int factionAId, int factionBId)
    {
        var low = factionAId < factionBId ? factionAId : factionBId;
        var high = factionAId < factionBId ? factionBId : factionAId;
        return DiplomacyRelations.FirstOrDefault(relation =>
            relation.FactionAId == low &&
            relation.FactionBId == high);
    }

    public CityIntelData? GetCityIntel(int viewerFactionId, int cityId)
    {
        return CityIntelRecords.FirstOrDefault(record =>
            record.ViewerFactionId == viewerFactionId &&
            record.TargetCityId == cityId &&
            record.RemainingMonths > 0);
    }

    public OfficerIntelData? GetOfficerIntel(int viewerFactionId, int officerId) =>
        OfficerIntelRecords.FirstOrDefault(record => record.ViewerFactionId == viewerFactionId && record.OfficerId == officerId);

    public OfficerAffectionData? GetOfficerAffection(int factionId, int officerId) =>
        OfficerAffectionRecords.FirstOrDefault(record => record.FactionId == factionId && record.OfficerId == officerId);

    public void RecordCityOfficerIntel(int viewerFactionId, int cityId)
    {
        var city = GetCity(cityId);
        if (viewerFactionId <= 0 || city == null) return;
        foreach (var id in city.OfficerIds)
        {
            var officer = GetOfficer(id);
            if (officer == null || officer.CityId != cityId || officer.CaptiveFactionId > 0) continue;
            var record = GetOfficerIntel(viewerFactionId, id);
            if (record == null)
            {
                record = new OfficerIntelData { ViewerFactionId = viewerFactionId, OfficerId = id };
                OfficerIntelRecords.Add(record);
            }
            record.CityId = cityId;
            record.Loyalty = officer.Loyalty;
            record.Year = Year;
            record.Month = Month;
        }
    }

    public PendingSuccessionData? GetPendingSuccession(int factionId)
    {
        return PendingSuccessionRecords.FirstOrDefault(record => record.FactionId == factionId);
    }

    public List<PendingCapturedOfficerData> GetPendingCapturedOfficers(int factionId)
    {
        return PendingCapturedOfficerRecords
            .Where(record => record.WinnerFactionId == factionId)
            .ToList();
    }

    public PendingCapturedOfficerData? GetNextPendingCapturedOfficer(int factionId)
    {
        return PendingCapturedOfficerRecords.FirstOrDefault(record => record.WinnerFactionId == factionId);
    }

    public bool HasActiveCityIntel(int viewerFactionId, int cityId)
    {
        return GetCityIntel(viewerFactionId, cityId) != null;
    }

    public bool CanFactionViewCity(int viewerFactionId, int cityId)
    {
        if (viewerFactionId <= 0 || cityId <= 0)
        {
            return false;
        }

        var city = GetCity(cityId);
        if (city == null)
        {
            return false;
        }

        return city.OwnerFactionId == viewerFactionId ||
               HasActiveCityIntel(viewerFactionId, cityId);
    }

    public void UpsertCityIntel(int viewerFactionId, int cityId, int durationMonths)
    {
        if (viewerFactionId <= 0 || cityId <= 0 || durationMonths <= 0)
        {
            return;
        }

        var existing = GetCityIntel(viewerFactionId, cityId);
        if (existing != null)
        {
            existing.RemainingMonths = existing.RemainingMonths < durationMonths
                ? durationMonths
                : existing.RemainingMonths;
            return;
        }

        CityIntelRecords.Add(new CityIntelData
        {
            ViewerFactionId = viewerFactionId,
            TargetCityId = cityId,
            RemainingMonths = durationMonths
        });
    }
}
