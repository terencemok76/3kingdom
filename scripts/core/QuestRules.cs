using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class QuestRules
{
    internal const int TrackLimit = 3;
    internal sealed record Task(string Id, string Category, int Months, int Reward, string? Requires = null,
        int Target = 3, string? Metric = null, int Difficulty = 1);
    internal static Task[] Originals { get; private set; } = BaseTasks();
    internal static void ResetTasks() => Catalog = _linked = Originals = BaseTasks();
    private static Task[] BaseTasks() => StoryContent.Current.Quests
        .Concat(FactionMissions.Routes.Select(r => r.Task)).Concat(ExpeditionOrders.Routes.Select(r => r.Task)).ToArray();

    private static Task[] _linked = Originals;
    internal static Task[] Catalog { get; private set; } = Originals;
    internal static void RefreshCatalog() => Catalog = QuestWorkshop.Merge(_linked);
    internal static void Install(Task[] tasks)
    {
        _linked = tasks;
        RefreshCatalog();
    }
    internal static Task? Spec(string id) => DynamicEdicts.Spec(id) ?? Catalog.FirstOrDefault(t => t.Id == id);
    internal static int Date(WorldState world) => world.Year * 12 + world.Month - 1;

    internal static void StartTask(WorldState world, int faction, int city, Task task)
    {
        if (!StoryExperience.Allows(world, faction, task.Id)) return;
        if (world.Quests.Any(q => q.Id == task.Id && q.FactionId == faction)) return;
        var q = new QuestProgress { Id = task.Id, FactionId = faction, CityId = city,
            Metric = EdictWorkshop.Custom(task.Id) || StoryLinks.ChoiceForQuest(task.Id) != null ? task.Metric : null,
            AssignedRulerId = world.GetFaction(faction)!.RulerOfficerId, Difficulty = task.Difficulty,
            LastReportId = world.BattleReports.Select(r => r.Id).DefaultIfEmpty().Max(),
            Status = QuestStatus.Active, Reward = task.Reward, Deadline = Date(world) + task.Months };
        q.Baseline = q.Current = Measure(world, q);
        if (task.Metric == "stability") q.LastStabilityMonth = Date(world);
        q.Goal = task.Metric is "farm" or "commerce" or "defense" ?
            Math.Min(100, q.Current + task.Target) : (int)Math.Min(int.MaxValue, (long)q.Current + task.Target);
        if (DynamicEdicts.Spec(q.Id) != null) q.Goal = task.Target;
        world.Quests.Add(q);
    }
    internal static void Prepare(WorldState world)
    {
        var player = world.Factions.FirstOrDefault(f => f.IsPlayer);
        if (player == null || !StoryExperience.Options(world).Requests) return;
        int id = player.Id;
        var home = MainCityRules.FindMainCity(world, id);
        if (home == null) return;
        foreach (var task in Catalog)
        {
            if (task.Category == "court" || ExpeditionOrders.For(task.Id) != null) continue;
            if (StoryLinks.Source(task.Id) != null || FactionMissions.For(task.Id) != null) continue;
            var q = world.Quests.FirstOrDefault(q => q.Id == task.Id && q.FactionId == id);
            if (q == null)
            {
                q = new QuestProgress { Id = task.Id, FactionId = id };
                world.Quests.Add(q);
            }
            if (q.Status is not (QuestStatus.Available or QuestStatus.Locked)) continue;
            q.Reward = QuestWorkshop.Find(task.Id) == null && world.TaskRewards.TryGetValue(task.Id, out int reward) ? reward : task.Reward;
            q.Difficulty = task.Difficulty;
            q.Metric = task.Metric ?? task.Id;
            q.CityId = home.Id;
            q.Status = task.Requires == null || world.Quests.Any(p => p.Id == task.Requires &&
                p.FactionId == id && p.Status == QuestStatus.Completed) ? QuestStatus.Available : QuestStatus.Locked;
            q.Baseline = q.Current = Measure(world, q);
            q.Goal = q.Metric switch
            {
                "farm" or "commerce" or "defense" => Math.Min(100, q.Current + task.Target),
                "victory" => task.Target,
                _ => (int)Math.Min(int.MaxValue, (long)q.Current + task.Target)
            };
        }
    }

    private static int Measure(WorldState world, QuestProgress q) => (q.Metric ?? Spec(q.Id)?.Metric ?? q.Id) switch
    {
        DynamicEdicts.Defend or DynamicEdicts.Secure or DynamicEdicts.Stock or DynamicEdicts.Aid =>
            DynamicEdicts.Progress(world, q),
        "farm" => world.GetCity(q.CityId)?.Farm ?? 0,
        "food" => world.GetCity(q.CityId)?.Food ?? 0,
        "gold" => world.GetCity(q.CityId)?.Gold ?? 0,
        EdictRules.Grain => q.Current,
        "defense" => world.GetCity(q.CityId)?.Defense ?? 0,
        "commerce" => world.GetCity(q.CityId)?.Commercial ?? 0,
        "horses" => world.GetCity(q.CityId)?.Horses ?? 0,
        "troops" => world.GetCity(q.CityId)?.GetTotalTroops() ?? 0,
        "officers" => world.GetFaction(q.FactionId)?.OfficerIds.Count ?? 0,
        "expand" => world.Cities.Count(c => c.OwnerFactionId == q.FactionId),
        "stability" => q.Current,
        string metric when metric is "victory" or "against_yellow" or "against_court" =>
            WonBattle(world, q, RulerStanceRules.Enemy(metric)) ? 1 : 0,
        _ => 0
    };

    private static bool WonBattle(WorldState world, QuestProgress q, int enemy) =>
        q.Status == QuestStatus.Active && world.BattleReports.Any(r => r.Id > q.LastReportId &&
            (enemy == 0 || (r.AttackerFactionId == enemy || r.DefenderFactionId == enemy) && r.WinnerFactionId != enemy) &&
            !r.IncompleteSettlement && BattleReportPlayerRules.IsPlayerInvolved(r, q.FactionId) &&
            BattleReportPlayerRules.DidPlayerWin(r, q.FactionId) == true);

    internal static QuestStatus Display(WorldState world, QuestProgress q) =>
        q.Status == QuestStatus.Active && q.Deadline - Date(world) <= 1 ? QuestStatus.Urgent : q.Status;

    private static bool Owned(WorldState world, QuestProgress q) => world.Quests.Contains(q) &&
        world.GetFaction(q.FactionId)?.IsPlayer == true;

    internal static bool Accept(WorldState world, QuestProgress q)
    {
        Prepare(world);
        if (!StoryExperience.Allows(world, q.FactionId, q.Id) || !Owned(world, q) || q.Status != QuestStatus.Available ||
            world.GetCity(q.CityId)?.OwnerFactionId != q.FactionId ||
            StoryLinks.Source(q.Id) != null || FactionMissions.For(q.Id) != null ||
            Catalog.FirstOrDefault(t => t.Id == q.Id) is not { } task) return false;
        q.Status = QuestStatus.Active;
        q.Deadline = Date(world) + Duration(world, task);
        q.LastReportId = world.BattleReports.Select(r => r.Id).DefaultIfEmpty().Max();
        q.Seen = true;
        return true;
    }

    internal static int Duration(WorldState world, Task task) =>
        QuestWorkshop.Find(task.Id) == null && world.TaskMonths.TryGetValue(task.Id, out int months) ? months : task.Months;

    internal static bool ToggleTrack(WorldState world, QuestProgress q)
    {
        if (!Owned(world, q) || q.Status != QuestStatus.Active || (!q.Tracked &&
            world.Quests.Count(p => p.FactionId == q.FactionId && p.Tracked) >= TrackLimit)) return false;
        q.Tracked = !q.Tracked;
        return true;
    }

    internal static void Abandon(WorldState world, QuestProgress q)
    {
        if (!Owned(world, q) || q.Status != QuestStatus.Active || EdictRules.IsOrder(q.Id)) return;
        q.Status = QuestStatus.Abandoned;
        q.Tracked = false;
    }

    internal static void Update(WorldState world, bool settle)
    {
        foreach (var q in world.Quests)
        {
            if (!EdictWorkshop.Custom(q.Id) && (q.Metric != null || q.Id.StartsWith("quest_", StringComparison.Ordinal)) && Spec(q.Id) == null &&
                q.Status is QuestStatus.Available or QuestStatus.Locked or QuestStatus.Active)
            {
                q.Status = QuestStatus.Expired;
                q.Tracked = false;
                continue;
            }
            if (q.Status != QuestStatus.Active) continue;
            // A save from before the workshop measured built-in general quests by ID.
            if (q.Metric == null && QuestWorkshop.Metrics.Contains(q.Id) && Spec(q.Id) is { } spec &&
                QuestWorkshop.General(spec)) q.Metric = q.Id;
            var source = StoryLinks.Source(q.Id);
            if (source != null && world.GetPendingSuccession(q.FactionId) != null &&
                StoryEventRules.Events.Any(d => d.Key.EventId == source && StoryEventRules.Follows(d.Key))) continue;
            if (source == null && (q.Id.StartsWith("task_custom_", StringComparison.Ordinal) || q.Id.StartsWith("task_choice_", StringComparison.Ordinal)))
            {
                q.Status = QuestStatus.Expired;
                q.Tracked = false;
                continue;
            }
            if (source == null && !Owned(world, q)) continue;
            if (source != null && !settle && !Owned(world, q)) continue;
            var city = world.GetCity(q.CityId);
            bool dynamicOrder = DynamicEdicts.Spec(q.Id) != null;
            if (dynamicOrder && settle && DynamicEdicts.WithdrawIfInvalid(world, q)) continue;
            if (EdictRules.IsOrder(q.Id) && !settle)
            {
                q.Current = Measure(world, q);
                continue;
            }
            if (q.Id == EdictRules.Grain && city?.OwnerFactionId != q.FactionId)
            {
                if (!settle) continue;
                city = MainCityRules.FindMainCity(world, q.FactionId);
                if (city != null) q.CityId = city.Id;
            }
            var mission = FactionMissions.For(q.Id);
            if (mission?.FollowRuler == true && world.GetPendingSuccession(q.FactionId) != null) continue;
            if (city == null || (!dynamicOrder && city.OwnerFactionId != q.FactionId) ||
                (mission != null && !FactionMissions.Valid(world, q, mission)) ||
                (source != null && !StoryLinks.StillEligible(world, q, source))) q.Status = QuestStatus.Expired;
            else
            {
                if (mission?.FollowRuler == true) FactionMissions.Transfer(world, q);
                if (mission?.Successor == true && settle && Date(world) > q.LastStabilityMonth)
                {
                    int month = Date(world);
                    if (month != q.LastStabilityMonth + 1) q.Current = 0;
                    q.Current = StabilityForecast.MeetsGoal(city.Loyalty, city.Food) ? q.Current + 1 : 0;
                    q.LastStabilityMonth = month;
                }
                q.Current = Measure(world, q);
                int enemy = RulerStanceRules.Enemy(mission?.Task.Metric ?? ExpeditionOrders.For(q.Id)?.Metric);
                if (q.Current < q.Goal && enemy > 0 &&
                    !world.Cities.Any(c => c.OwnerFactionId == enemy)) q.Status = QuestStatus.Expired;
                else if (!settle) continue;
                else if (Date(world) <= q.Deadline && q.Current >= q.Goal)
                {
                    q.Status = QuestStatus.Completed;
                    if (q.Reward > 0) city.Gold = (int)Math.Min(int.MaxValue, (long)city.Gold + q.Reward);
                    if (world.GetFaction(q.FactionId) is { IsPlayer: true } faction)
                    {
                        var bonus = QuestAchievements.Bonus(q);
                        var order = EdictRules.Find(world, q.FactionId, q.Id);
                        q.ScoreEarned = order?.ScoreReward ?? bonus.Score;
                        q.PrestigeEarned = order?.PrestigeReward ?? bonus.Prestige;
                        q.RewardedRulerId = faction.RulerOfficerId;
                        world.History?.Missions.Add(new(world.Year * 12 + world.Month, q.Id, q.RewardedRulerId));
                    }
                }
                else if (Date(world) >= q.Deadline) q.Status = QuestStatus.Failed;
                else continue;
            }
            q.Tracked = q.Seen = false;
        }
        if (settle)
        {
            RulerStanceRules.Advance(world);
            EdictRules.Settle(world);
        }
        Prepare(world);
    }
}
