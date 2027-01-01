using System.Collections.Generic;

namespace ThreeKingdom.Data;

public sealed record SupplyCartStock(int Level, int Arrows, int Stones, int Medicine, int Parts);

public enum CampaignStage
{
    FieldBattle,
    SiegePreparation,
    CityBattle,
    Resolved
}

public enum CaravanEscortOutcome
{
    None,
    Delivered,
    ReturnedToSource,
    Plundered
}

public enum CampaignBattleSide
{
    Attacker,
    Defender
}

public enum DefenderBattlePlan
{
    FieldIntercept,
    CityDefense
}

public enum PostFieldBattleDecision
{
    None,
    ImmediateAssault,
    PrepareNextMonthSiege,
    Withdraw
}

public enum CampaignControllerType
{
    Player,
    Ai
}

public enum CampaignTeamLocation
{
    Field,
    InnerCity,
    Traveling,
    Reserve,
    NeighborCity,
    Eliminated,
    Captured
}

public enum ReinforcementStatus
{
    Traveling,
    Arrived,
    Reserve,
    Deployed,
    Returning,
    Returned,
    Cancelled
}

public enum BattleInvitationSupportType
{
    Troops,
    Resources,
    FullSupport
}

public enum BattleInvitationStatus
{
    Pending,
    Accepted,
    Declined,
    Cancelled
}

public enum CampaignSupplyOwnership
{
    MainFaction,
    Gift,
    Expedition
}

public class CampaignBattleTeamData
{
    public int Id { get; set; }
    public int FactionId { get; set; }
    public CampaignBattleSide Side { get; set; }
    public CampaignControllerType ControllerType { get; set; }
    public int OfficerId { get; set; }
    public TroopType TroopType { get; set; } = TroopType.Infantry;
    public BattleEquipmentType EquipmentType { get; set; } = BattleEquipmentType.None;
    public SiegeEngineType SiegeEngineType { get; set; } = SiegeEngineType.None;
    public int ActiveTroops { get; set; }
    public int WoundedTroops { get; set; }
    // A zero value denotes a legacy save; OriginCityId remains the fallback.
    public int WoundedOriginCityId { get; set; }
    public List<CampaignTroopOriginData> TroopOrigins { get; set; } = new();
    public int MaximumTroops { get; set; }
    // Zero in older saves until the officer's reorganization capacity is initialized.
    public int ReorganizationCapacity { get; set; }
    public bool AwaitingEnvoyReserveTroops { get; set; }
    // Survivors already returned to a strategic city remain attributable to
    // this battle when its final report is assembled.
    public int ReturnedTroops { get; set; }
    public int DisbandedTroops { get; set; }
    public bool HasEnteredBattle { get; set; }
    public int Morale { get; set; } = 100;
    // Null means a campaign created before these fields existed or a team that has not fought yet.
    public int? MessTurns { get; set; }
    public int? Energy { get; set; }
    public int? WeaponAmmo { get; set; }
    public int? MaxWeaponAmmo { get; set; }
    public SupplyCartStock? CartStock { get; set; }
    public int ReinforcementOrderId { get; set; }
    // Each team may originate from a different city when it is a reinforcement.
    // This is used when an unattended support piece leaves through a retreat exit.
    public int OriginCityId { get; set; }
    // Loaned allied troops return to OriginCity while their envoy returns home.
    public int OfficerReturnCityId { get; set; }
    // A positive value means the team has already been returned to this city during
    // the campaign and must not be returned a second time at campaign resolution.
    public int RetreatDestinationCityId { get; set; }
    public CampaignTeamLocation Location { get; set; } = CampaignTeamLocation.Field;
    public string CooperationObjective { get; set; } = string.Empty;
}

public class CampaignTroopOriginData
{
    public int CityId { get; set; }
    public int ActiveTroops { get; set; }
    public int WoundedTroops { get; set; }
}

public class BattleParticipantData
{
    public int FactionId { get; set; }
    public CampaignBattleSide Side { get; set; }
    public bool IsMainFaction { get; set; }
    public CampaignControllerType ControllerType { get; set; }
    public int GoldContribution { get; set; }
    public int FoodContribution { get; set; }
    public int TroopsCommitted { get; set; }
    public int TroopsLost { get; set; }
    public int BattleDaysParticipated { get; set; }
    public bool ForeignHostilityApplied { get; set; }
}

public class ReinforcementOrderData
{
    public int Id { get; set; }
    public int CampaignId { get; set; }
    public int FactionId { get; set; }
    public CampaignBattleSide Side { get; set; }
    // Zero denotes an order that was not created by an invitation.
    public int InvitationId { get; set; }
    public int SourceCityId { get; set; }
    public int TargetCityId { get; set; }
    public int DispatchYear { get; set; }
    public int DispatchMonth { get; set; }
    public int RouteLinks { get; set; }
    public int RemainingBattleDays { get; set; }
    public int Gold { get; set; }
    public int Food { get; set; }
    public CampaignSupplyOwnership SupplyOwnership { get; set; } = CampaignSupplyOwnership.MainFaction;
    public ReinforcementStatus Status { get; set; } = ReinforcementStatus.Traveling;
    // Null is a legacy save: a deployed order had already delivered supplies.
    public bool? SuppliesDelivered { get; set; }
    public bool SuppliesPendingPlacement { get; set; }
    public List<CampaignBattleTeamData> Teams { get; set; } = new();
}

public class BattleInvitationData
{
    public int Id { get; set; }
    public int CampaignId { get; set; }
    public int InviterFactionId { get; set; }
    public int InvitedFactionId { get; set; }
    public int RequestedSourceCityId { get; set; }
    public CampaignBattleSide Side { get; set; }
    public BattleInvitationSupportType SupportType { get; set; }
    public BattleInvitationStatus Status { get; set; } = BattleInvitationStatus.Pending;
    public int EnvoyOfficerId { get; set; }
    public int RequestedGold { get; set; }
    public int RequestedFood { get; set; }
    // Optional compensation pledged by the inviting faction.  If omitted, the
    // campaign settlement calculates a bounded contribution award instead.
    public int PromisedGold { get; set; }
    public int PromisedFood { get; set; }
    public int RequestedTroops { get; set; }
    public int ResponseBattleDays { get; set; } = 1;
    public int RequestYear { get; set; }
    public int RequestMonth { get; set; }
    public string DecisionReason { get; set; } = string.Empty;
}

public class PrewarAllianceRequestData
{
    public bool IsPending { get; set; }
    public int AcceptedYear { get; set; }
    public int AcceptedMonth { get; set; }
    public int InviterFactionId { get; set; }
    public int AllyFactionId { get; set; }
    public int SourceCityId { get; set; }
    public int TargetCityId { get; set; }
    public int TargetFactionId { get; set; }
    public int EnvoyOfficerId { get; set; }
    public int RequestedTroops { get; set; }
    public int RequestedGold { get; set; }
    public int RequestedFood { get; set; }
    public int PromisedGold { get; set; }
    public int PromisedFood { get; set; }
}

public sealed record OfficerBattleRecord(int OfficerId, int FactionId, CampaignBattleSide Side,
    int EnemyLosses = 0, int Routs = 0, int JointAttacks = 0, int DuelsWon = 0, int GateDamage = 0);

public class ActiveBattleCampaignData
{
    // The palace detachment never enters the faction troop or officer ledgers.
    public int? PalaceGuardInitial { get; set; }
    public int PalaceDefenseInitial { get; set; }
    public bool PalaceLastStand { get; set; }
    // Remains with the campaign across field battles, reorganizations and month boundaries.
    public List<OfficerBattleRecord> OfficerRecords { get; set; } = new();
    public int Id { get; set; }
    public int AttackerFactionId { get; set; }
    public int AttackerRulerOfficerId { get; set; }
    public int DefenderFactionId { get; set; }
    public int SourceCityId { get; set; }
    public int TargetCityId { get; set; }
    public int StartedYear { get; set; }
    public int StartedMonth { get; set; }
    public int CurrentYear { get; set; }
    public int CurrentMonth { get; set; }
    public int BattleDaysThisMonth { get; set; }
    public int TotalBattleDays { get; set; }
    public CampaignStage Stage { get; set; } = CampaignStage.FieldBattle;
    public bool SettlementCompleted { get; set; }
    public DefenderBattlePlan DefenderPlan { get; set; } = DefenderBattlePlan.CityDefense;
    public PostFieldBattleDecision PostFieldDecision { get; set; }
    public bool IsPlayerInvolved { get; set; }
    public bool IsAwaitingPlayerDecision { get; set; }
    public bool IsAwaitingPlayerSupportResponse { get; set; }
    public bool AttackerWonFieldBattle { get; set; }
    public int AttackerGold { get; set; }
    public int AttackerFood { get; set; }
    public int DefenderGold { get; set; }
    public int DefenderFood { get; set; }
    public int AttackerGoldInvested { get; set; }
    public int AttackerFoodInvested { get; set; }
    public int DefenderGoldInvested { get; set; }
    public int DefenderFoodInvested { get; set; }
    public int AttackerGoldSpent { get; set; }
    public int AttackerFoodSpent { get; set; }
    public int AttackerGoldGained { get; set; }
    public int AttackerFoodGained { get; set; }
    public int DefenderGoldSpent { get; set; }
    public int DefenderFoodSpent { get; set; }
    public int DefenderGoldGained { get; set; }
    public int DefenderFoodGained { get; set; }
    public int AttackerGoldUpkeepRemainder { get; set; }
    public int AttackerFoodUpkeepRemainder { get; set; }
    public int DefenderGoldUpkeepRemainder { get; set; }
    public int DefenderFoodUpkeepRemainder { get; set; }
    public string BattleSnapshotJson { get; set; } = string.Empty;
    public string FieldMapId { get; set; } = string.Empty;
    // Null for direct sieges and older saves that predate direction inheritance.
    public bool? FieldBattleWest { get; set; }
    // A road ambush is a self-contained field battle.  It deliberately never
    // advances into the siege/city stages used by normal attack campaigns.
    public bool IsCaravanEscortBattle { get; set; }
    public CaravanEscortOutcome CaravanEscortOutcome { get; set; }
    public int CaravanGold { get; set; }
    public int CaravanFood { get; set; }
    public int CaravanHorses { get; set; }
    public int CaravanWood { get; set; }
    public int CaravanMetal { get; set; }
    public int CaravanStone { get; set; }
    public int CaravanParts { get; set; }
    public SiegeEngineAllocationData CaravanEquipment { get; set; } = new();
    public List<CampaignBattleTeamData> Teams { get; set; } = new();
    // One uncommanded engineering detachment and its shared equipment per side.
    public BattleSupportDeploymentData AttackerBattleSupport { get; set; } = new();
    public BattleSupportDeploymentData DefenderBattleSupport { get; set; } = new();
    public List<BattleParticipantData> Participants { get; set; } = new();
    public List<ReinforcementOrderData> Reinforcements { get; set; } = new();
    public List<BattleInvitationData> Invitations { get; set; } = new();
}
