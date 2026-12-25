using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Completed tasks are the ledger. Reopening the journal or loading a save never grants a reward.
internal static class QuestAchievements
{
    internal static readonly (int Minimum, string Grade)[] Ranks =
    {
        (0, "E"), (100, "D"), (300, "C"), (600, "B"), (1000, "A"), (1500, "S"), (2500, "SS")
    };

    internal static int RankIndex(int score) => Array.FindLastIndex(Ranks, rank => score >= rank.Minimum);

    internal static int Difficulty(QuestProgress q) => q.Difficulty > 0 ? q.Difficulty :
        QuestRules.Catalog.FirstOrDefault(t => t.Id == q.Id)?.Difficulty ?? 1;

    internal static (int Score, int Prestige) Bonus(QuestProgress q) => Difficulty(q) switch
    {
        1 => (10, 1),
        2 => (25, 2),
        3 => (50, 5),
        4 => (100, 10),
        5 => (200, 20),
        _ => throw new ArgumentOutOfRangeException(nameof(q))
    };

    internal static string Paid(LocalizationService text, int gold, int score, int prestige) =>
        score > 0 ? text.Format("ach.paid", gold, score, prestige) : text.Format("quest.paid", gold);

    internal static int Score(WorldState world, int faction) =>
        world.Quests.Where(q => q.FactionId == faction && q.Status == QuestStatus.Completed).Sum(q => q.ScoreEarned);

    internal static int Prestige(WorldState world, int ruler) =>
        world.Quests.Where(q => q.RewardedRulerId == ruler && q.Status == QuestStatus.Completed).Sum(q => q.PrestigeEarned)
        + (world.ImperialCourt?.TitlePrestigeByRuler.TryGetValue(ruler, out int earned) == true ? earned : 0)
        + (world.ImperialCourt?.Edicts.Where(e => e.PrestigeRulerId == ruler).Sum(e => e.PrestigeChange) ?? 0);
}
