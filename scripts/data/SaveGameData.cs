namespace ThreeKingdom.Data;

public static class SaveSlotSettings
{
    public const int Count = 200;
    public static string GetPath(int slotIndex) => $"user://saves/slot{slotIndex:00}.json";
}

public class SaveGameData
{
    public const int CurrentVersion = 1;
    public int FormatVersion { get; set; }
    public int SlotIndex { get; set; }
    public string Description { get; set; } = string.Empty;
    public string SavedAtUtc { get; set; } = string.Empty;
    // Null preserves the historical snapshot-based interpretation of older saves.
    public bool? IsCampaignBattleSave { get; set; }
    // Older slots rely on the first resumable player campaign.
    public int BattleCampaignId { get; set; }
    public WorldState World { get; set; } = new();
}

public class SaveSlotSummary
{
    public CampaignMode Mode { get; set; }
    public bool Incompatible { get; set; }
    public bool CanLoad => Exists && !Incompatible;
    public int SlotIndex { get; set; }
    public bool Exists { get; set; }
    public string Description { get; set; } = string.Empty;
    public string SavedAtUtc { get; set; } = string.Empty;
    public string StoryNameEn { get; set; } = string.Empty;
    public string StoryNameZhHant { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public bool IsCampaignBattleSave { get; set; }
    public string BattleAttackerNameEn { get; set; } = string.Empty;
    public string BattleAttackerNameZhHant { get; set; } = string.Empty;
    public string BattleDefenderNameEn { get; set; } = string.Empty;
    public string BattleDefenderNameZhHant { get; set; } = string.Empty;
    public string BattleLocationNameEn { get; set; } = string.Empty;
    public string BattleLocationNameZhHant { get; set; } = string.Empty;
    public string PlayerRulerNameEn { get; set; } = string.Empty;
    public string PlayerRulerNameZhHant { get; set; } = string.Empty;
}
