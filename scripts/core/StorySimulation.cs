using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// The editor owns this world. Never reuse a menu preview, TurnManager or saved campaign.
internal sealed class StorySimulation
{
    internal WorldState World { get; }
    internal int Player { get; }
    private readonly LocalizationService _text;
    private readonly List<string> _log = new();
    private int _changes;
    internal string History => string.Join("\n", _log.AsEnumerable().Reverse());
    internal string Date => $"{World.Year}.{World.Month:00}";
    private string L(string zh, string en) => _text.IsTraditionalChinese ? zh : en;
    internal IEnumerable<QuestProgress> Tasks => World.Quests.Where(q => q.FactionId == Player);
    internal IEnumerable<ImperialEdict> Orders => World.ImperialCourt?.Edicts.Where(e => e.FactionId == Player)
        ?? Enumerable.Empty<ImperialEdict>();
    internal IEnumerable<StoryEventRules.Definition> Due => StoryEventRules.Events.Where(d =>
        d.Key.FactionId == Player && (d.Key.Year == World.Year && d.Key.Month == World.Month ||
        d.Schedule != null && d.Schedule.Active(World, d.Key) &&
            (Current(d.Key.EventId) != null || World.StoryTimers.ContainsKey(d.Key.EventId) ||
             (Entry(d.Key.EventId) is { } last ? d.Schedule.More(last) : d.Schedule.Dynamic))));
    internal StoryEventRecord? Current(string id) => World.StoryEvents.LastOrDefault(e =>
        e.FactionId == Player && e.EventId == id && e.Year == World.Year && e.Month == World.Month);
    internal StoryEventRecord? Entry(string id) => World.StoryEvents.LastOrDefault(e =>
        e.FactionId == Player && e.EventId == id);

    internal StorySimulation(WorldRepository repo, string path, int player, LocalizationService text)
    {
        _text = text;
        Player = player;
        World = repo.LoadScenario(path, CampaignMode.Historical) ?? throw new InvalidOperationException(path);
        foreach (var f in World.Factions) f.IsPlayer = f.Id == player;
        QuestRules.Prepare(World);
        Log(L("開始模擬　", "Started    ") + text.GetFactionName(World, player));
        Collect();
    }

    private void Log(string line)
    {
        _changes++;
        _log.Add(Date + "    " + line);
        if (_log.Count > 200) _log.RemoveAt(0);
    }

    internal string Name(QuestProgress q) => EdictRules.Find(World, Player, q.Id) is { } order ?
        EdictWorkshop.Title(_text, order) : _text.T("quest." + q.Id);

    // Log transitions only, including auto-issued orders and tasks unlocked by a decision.
    private void Observe(Action action)
    {
        var before = Tasks.ToDictionary(q => q.Id, q => q.Status);
        var orders = Orders.ToDictionary(e => e.Id, e => e.Status);
        int scenes = World.Stories.Count, events = World.StoryEvents.Count;
        var variables = World.StoryVariables.ToDictionary(k => k.Key, k => k.Value);
        var flags = World.StoryFlags.ToHashSet();
        var bonds = World.OfficerBonds.ToArray();
        var waiting = World.StoryTimers.Keys.ToHashSet();
        action();
        foreach (var pair in bonds.Except(World.OfficerBonds).Concat(World.OfficerBonds.Except(bonds))
            .Select(b => new StoryPair(b.From, b.To)).Distinct()) Log(pair.Describe(World, _text));
        foreach (var (id, timer) in World.StoryTimers)
            if (!waiting.Contains(id) && timer.Source.FactionId == Player)
                Log(_text.T("story." + id) + L("　預定 ", "    Due ") + StorySchedule.Stamp(timer.Due));
        foreach (var (key, value) in World.StoryVariables)
            if (variables.GetValueOrDefault(key) != value)
                Log($"{key}    {variables.GetValueOrDefault(key)} → {value}");
        foreach (var key in World.StoryFlags.Except(flags)) Log(key + L("　旗標開啟", "    Flag on"));
        foreach (var key in flags.Except(World.StoryFlags)) Log(key + L("　旗標關閉", "    Flag off"));
        foreach (var c in World.Stories.Skip(scenes).Where(c => c.ViewerFactionId == Player))
            Log(L("章節　", "Chapter    ") + _text.T(StoryRules.ReportKey(World, c.SceneId)));
        foreach (var e in World.StoryEvents.Skip(events).Where(e => e.FactionId == Player))
            Log(L("事件　", "Event    ") + _text.T("story." + e.EventId) +
                (e.Occurrence > 1 ? $"    #{e.Occurrence}" : ""));
        foreach (var q in Tasks)
        {
            if (before.TryGetValue(q.Id, out var prior) && prior == q.Status) continue;
            string paid = q.Status == QuestStatus.Completed ? "    " +
                QuestAchievements.Paid(_text, q.Reward, q.ScoreEarned, q.PrestigeEarned) : "";
            Log(Name(q) + "    " + _text.T("quest." + q.Status) + paid);
        }
        foreach (var e in Orders)
            if (!orders.TryGetValue(e.Id, out var prior) || prior != e.Status)
                Log(EdictWorkshop.Title(_text, e) + "    " + EdictRules.Message(_text, e));
    }

    private void Collect() => Observe(() =>
    {
        StoryRules.Collect(World);
        FactionMissions.Collect(World);
        StoryEventRules.Collect(World);
        DynamicEdicts.Collect(World, Player);
    });

    internal void Advance()
    {
        if (++World.Month > 12) { World.Month = 1; World.Year++; }
        Observe(() =>
        {
            foreach (var notice in OfficerLoyalty.Settle(World)) Log(notice.Describe(World, _text));
            QuestRules.Update(World, true);
            CourtFinance.Settle(World);
            EdictRules.Issue(World, Player);
            EdictWorkshop.Collect(World, Player);
            foreach (var e in World.StoryEvents.Where(e => e.Status == StoryEventStatus.Pending))
            {
                e.Status = StoryEventStatus.Expired;
                if (e.FactionId == Player) Log(_text.T("story." + e.EventId) + "    " + _text.T("quest.Expired"));
            }
        });
        Collect();
    }

    internal bool AwaitingDecision => Due.Any(d => Entry(d.Key.EventId)?.Status == StoryEventStatus.Pending) ||
        Orders.Any(e => e.Status == EdictStatus.Pending);

    internal void UntilChange()
    {
        if (AwaitingDecision) return;
        int before = _changes;
        for (int i = 0; i < 120; i++)
        {
            Advance();
            if (_changes != before || Due.Any(d => StorySchedule.Date(d.Key) == QuestRules.Date(World))) return;
        }
        Log(L("已推進 120 個月，沒有新進展。", "No change after 120 months."));
    }

    internal void PlayDialogue(StoryEventRecord e, StoryConversation route, int roll = 0, int weight = 0) => Observe(() =>
    {
        if (e.FactionId != Player || e.DialogueSeen || !route.Owns(World, e) ||
            StoryLinks.Dialogue(e.EventId) is not { } scene || StoryEventRules.Offer(World, e) == null) return;
        if (route.Answer is { } answer &&
            !StoryEventRules.Resolve(World, e, answer.Accept, answer.Choice, roll, weight, route))
        {
            Log(L("未結算，請檢查資源及測試點數。", "Check resources and test rolls."));
            return;
        }
        StoryRules.FinishDialogue(World, e, scene, route);
        foreach (var reply in route.Replies) Log($"#{reply.Line}  →  {reply.Label}");
    });

    internal void Decide(StoryEventRecord e, bool yes, string? choiceId = null, int roll = 0, int weight = 0) => Observe(() =>
    {
        if (e.FactionId != Player || !StoryEventRules.Resolve(World, e, yes, choiceId, roll, weight))
        {
            Log(L("請檢查事件條件、資源及組內點數範圍。", "Check conditions, resources and the group roll range."));
            return;
        }
        Log(_text.T("story." + e.EventId) + (yes ? (e.ChoiceId == null ? L("　接受　", "    Accepted    ") : "    ") +
            StoryEventPolicy.Recorded(e, _text.IsTraditionalChinese) : L("　拒絕", "    Declined")));
    });

    internal void Reply(ImperialEdict e, bool yes) => Observe(() =>
    {
        if (e.FactionId != Player || !EdictRules.Reply(World, e, yes)) Log(L("目前無法答覆。", "Cannot reply."));
    });

    internal void Act(QuestProgress q, bool abandon) => Observe(() =>
    {
        if (!Tasks.Contains(q)) return;
        if (abandon) { QuestRules.Abandon(World, q); return; }
        if (q.Status == QuestStatus.Available) { QuestRules.Accept(World, q); return; }
        if (q.Status != QuestStatus.Active || World.GetCity(q.CityId) is not { } city) return;
        // Supply only the measured input. Success, deadlines and payment are evaluated at the next settlement.
        QuestRules.Update(World, false);
        int delta = Math.Max(0, q.Goal - q.Current);
        string metric = q.Metric ?? QuestRules.Spec(q.Id)?.Metric ?? q.Id;
        if (delta > 0) switch (metric)
        {
            case "farm": city.Farm = q.Goal; break;
            case "commerce": city.Commercial = q.Goal; break;
            case "defense": city.Defense = q.Goal; break;
            case "food": city.Food = q.Goal; break;
            case "gold": city.Gold = q.Goal; break;
            case "horses": city.Horses = q.Goal; break;
            case "troops": city.AddTroops(TroopType.Infantry, delta); break;
            case "stability":
                city.Loyalty = Math.Max(StabilityForecast.LoyaltyGoal, city.Loyalty);
                city.Food = Math.Max(StabilityForecast.FoodGoal, city.Food);
                Log(Name(q) + L("　已備妥民忠與官糧，請推進月份。", "    Loyalty and grain ready. Advance the month."));
                return;
            case "officers":
                var owner = World.GetFaction(Player)!;
                var available = World.Officers.Where(o => !owner.OfficerIds.Contains(o.Id) && o.IsAliveIn(World.Year) &&
                    !World.Factions.Any(f => f.RulerOfficerId == o.Id)).Take(delta).ToArray();
                if (available.Length == delta) owner.OfficerIds.AddRange(available.Select(o => o.Id));
                break;
            case "expand":
                var towns = World.Cities.Where(c => c.OwnerFactionId != Player).OrderBy(c => c.OwnerFactionId > 0)
                    .Take(delta).ToArray();
                if (towns.Length == delta) foreach (var town in towns) town.OwnerFactionId = Player;
                break;
            case "victory": case "against_yellow": case "against_court":
                int enemy = RulerStanceRules.Enemy(metric);
                if (enemy == 0) enemy = World.Factions.First(f => f.Id != Player && f.Id > 0).Id;
                World.BattleReports.Add(new() { Id = World.BattleReports.Select(r => r.Id).DefaultIfEmpty().Max() + 1,
                    Year = World.Year, Month = World.Month, AttackerFactionId = Player, DefenderFactionId = enemy, WinnerFactionId = Player });
                break;
            case EdictRules.Grain: case DynamicEdicts.Aid: EdictRules.CreditGrain(World, Player, delta); break;
            case DynamicEdicts.Stock: World.ImperialCourt!.Granary = q.Goal; break;
            case DynamicEdicts.Secure: city.OwnerFactionId = Player; break;
        }
        QuestRules.Update(World, false);
        Log(Name(q) + (q.Current >= q.Goal ? L("　已模擬達標，待月結", "    Goal simulated, settle next month") :
            L("　目前無法模擬達標", "    Cannot simulate this target")));
    });

    internal void SetGrain(int amount)
    {
        if (World.ImperialCourt is not { } court || amount < 0) return;
        court.Granary = amount;
        Log(L("御倉存糧 ", "Imperial grain ") + amount);
        Observe(() =>
        {
            EdictWorkshop.Collect(World, Player);
            DynamicEdicts.Collect(World, Player);
            QuestRules.Update(World, false);
        });
    }

    internal void SetStoryState((string Key, bool Flag) key, int value)
    {
        if (!StoryStateRules.KeyValid(key.Key)) return;
        if (!key.Flag) World.StoryVariables[key.Key] = value;
        else if (value == 0) World.StoryFlags.Remove(key.Key);
        else World.StoryFlags.Add(key.Key);
        Log($"{key.Key} = {value}");
        RefreshConditions();
    }

    internal void ChangeRuler(int officerId) => Observe(() =>
    {
        var turn = new TurnManager();
        turn.Initialize(World);
        var resolver = new CommandResolver();
        resolver.Initialize(turn, new CombatResolver(), _text);
        if (!resolver.ResolvePlayerRulerChange(Player, officerId).Success)
        {
            Log(L("該武將目前無法繼任。", "This officer cannot take office now."));
            return;
        }
        Log(L("繼任君主　", "Successor    ") + _text.GetOfficerName(World.GetOfficer(officerId)!));
        QuestRules.Update(World, false);
        foreach (var e in World.StoryEvents.Where(e => e.FactionId == Player && e.Status == StoryEventStatus.Pending))
            StoryEventRules.Offer(World, e);
    });

    internal void SetLoyalty(int id, int value)
    {
        if (World.GetOfficer(id) is not { } officer || value is < 0 or > 100) return;
        officer.Loyalty = value;
        Log(_text.GetOfficerName(officer) + L("　忠誠 ", "    Loyalty ") + value);
        RefreshConditions();
    }

    private void RefreshConditions()
    {
        World.StoryEvents.RemoveAll(e => e.FactionId == Player && e.Status == StoryEventStatus.Pending &&
            Due.Any(d => d.Targets == null && d.Schedule == null && d.Group?.Named != true && d.Key.EventId == e.EventId && d.State?.Matches(World) == false));
        Collect();
    }

    internal void SetValue(int cityId, StoryEventPolicy.Stat field, int value)
    {
        if (World.GetCity(cityId) is not { } city || value < 0 || value > StoryEventPolicy.Maximum(field)) return;
        switch (field)
        {
            case StoryEventPolicy.Stat.Food: city.Food = value; break;
            case StoryEventPolicy.Stat.Gold: city.Gold = value; break;
            case StoryEventPolicy.Stat.Loyalty: city.Loyalty = value; break;
            case StoryEventPolicy.Stat.Defense: city.Defense = value; break;
            case StoryEventPolicy.Stat.Farm: city.Farm = value; break;
            case StoryEventPolicy.Stat.Commercial: city.Commercial = value; break;
            case StoryEventPolicy.Stat.Horses: city.Horses = value; break;
            case StoryEventPolicy.Stat.Population: city.Population = value; break;
            case StoryEventPolicy.Stat.Troops:
                city.InfantryTroops = value;
                city.CavalryTroops = city.ArcherTroops = city.CrossbowTroops = city.SpearmanTroops = city.EngineerTroops = 0;
                city.SyncLegacyTroops();
                break;
        }
        Log(_text.GetCityName(city) + "    " + StoryEventPolicy.Label(field, _text.IsTraditionalChinese) + " = " + value);
        // Re-evaluate only undecided cases for the edited city. A prior decision must never pay twice.
        World.StoryEvents.RemoveAll(e => e.FactionId == Player && e.CityId == cityId &&
            e.Year == World.Year && e.Month == World.Month && e.Status == StoryEventStatus.Pending &&
            Due.Any(d => d.Targets == null && d.Schedule == null && d.Group?.Named != true && d.Key.EventId == e.EventId && d.Conditions?.Matches(city) == false));
        Collect();
        QuestRules.Update(World, false);
    }
}
