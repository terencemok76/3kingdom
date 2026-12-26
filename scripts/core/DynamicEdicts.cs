using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class DynamicEdicts
{
    internal const string Defend = "court_defend", Secure = "court_secure",
        Stock = "court_stock", Aid = "court_aid";
    private static int Cooldown => StoryContent.Current.Edicts.Cooldown;
    private static readonly QuestRules.Task[] Templates = StoryContent.Current.Edicts.Emergencies;

    // Keep each occurrence in the quest ledger so later emergencies cannot erase earlier rewards.
    internal static string Key(string id)
    {
        int at = id.IndexOf("__", System.StringComparison.Ordinal);
        return at > 0 ? id[..at] : id;
    }

    internal static QuestRules.Task? Spec(string id)
    {
        int at = id.IndexOf("__", System.StringComparison.Ordinal);
        if (at <= 0 || !int.TryParse(id.AsSpan(at + 2), out _)) return null;
        string key = id[..at];
        return Templates.FirstOrDefault(t => t.Id == key) is { } task ? task with { Id = id } : null;
    }

    private static bool Low(WorldState world) =>
        world.ImperialCourt is { } court && court.Granary < court.MonthlyFoodCost;
    private static bool Attacking(WorldState world, int id, CityData seat) =>
        world.ActiveBattleCampaigns.Any(c => c.TargetCityId == seat.Id && !c.IsCaravanEscortBattle &&
            c.Stage != CampaignStage.Resolved && (c.AttackerFactionId == id ||
            c.Participants.Any(p => p.Side == CampaignBattleSide.Attacker && p.FactionId == id)));

    private static bool Connected(WorldState world, int id, CityData seat) =>
        world.Cities.Any(c => c.OwnerFactionId == id && c.ConnectedCityIds.Contains(seat.Id));

    private static bool Crisis(WorldState world, CityData seat, string kind)
    {
        var rule = StoryContent.Current.Edicts.Triggers.Single(t => t.Id == kind);
        bool Match(StoryContent.Condition condition) => condition switch
        {
            StoryContent.Condition.Unclaimed => seat.OwnerFactionId <= 0,
            StoryContent.Condition.Besieged => CityDisruption.Get(world, seat).Besieged,
            StoryContent.Condition.LowGrain => Low(world),
            StoryContent.Condition.BelowTarget => world.ImperialCourt!.Granary < Templates.Single(t => t.Id == kind).Target,
            _ => false
        };
        return (rule.All == null || rule.All.All(Match)) && (rule.Any == null || rule.Any.Any(Match));
    }

    internal static bool StillNeeded(WorldState world, ImperialEdict e) =>
        world.ImperialCourt?.SeatCityId == e.CityId && world.GetCity(e.CityId) is { } seat &&
        seat.OwnerFactionId == e.ProtectorId && Crisis(world, seat, Key(e.Id)) &&
        !Attacking(world, e.FactionId, seat) && (Key(e.Id) != Secure || Connected(world, e.FactionId, seat));

    internal static void Collect(WorldState world, int id)
    {
        if (world.ImperialCourt is not { Emperor: not null } court ||
            world.GetCity(court.SeatCityId) is not { } seat || world.GetFaction(id)?.IsPlayer != true) return;
        var history = court.Edicts.Where(e => e.FactionId == id && Spec(e.Id) != null).ToArray();
        foreach (var e in history.Where(e => !e.CrisisEnded))
        {
            if (e.CityId != seat.Id || e.ProtectorId != seat.OwnerFactionId || !Crisis(world, seat, Key(e.Id)))
                e.CrisisEnded = true;
            if (e.Status == EdictStatus.Pending && !StillNeeded(world, e)) e.Status = EdictStatus.Expired;
        }
        if (!EdictRules.Eligible(world, id) || Attacking(world, id, seat) ||
            history.Any(e => e.Status is EdictStatus.Pending or EdictStatus.Accepted)) return;
        var role = seat.OwnerFactionId <= 0 ? StoryContent.Recipient.Neighbor :
            seat.OwnerFactionId == id ? StoryContent.Recipient.Protector : StoryContent.Recipient.Other;
        if (role == StoryContent.Recipient.Neighbor && !Connected(world, id, seat) ||
            role == StoryContent.Recipient.Other && world.GetFaction(seat.OwnerFactionId) == null) return;
        var kind = StoryContent.Current.Edicts.Triggers.FirstOrDefault(t =>
            t.Recipient == role && Crisis(world, seat, t.Id))?.Id;
        if (kind == null || kind == Aid && EdictRules.Find(world, id)?.Status is EdictStatus.Pending or EdictStatus.Accepted)
            return;
        int now = QuestRules.Date(world);
        if (history.Any(e => e.Issued == now ||
            (Key(e.Id) == kind && (!e.CrisisEnded || now - e.Issued < Cooldown)))) return;
        EdictRules.IssueOrder(world, id, kind + "__" + now, seat.Id, seat.OwnerFactionId);
    }

    internal static int Progress(WorldState world, QuestProgress q)
    {
        if (world.GetCity(q.CityId) is not { } city) return 0;
        return Key(q.Id) switch
        {
            Defend => city.OwnerFactionId == q.FactionId && !CityDisruption.Get(world, city).Besieged ? 1 : 0,
            Secure => city.OwnerFactionId == q.FactionId ? 1 : 0,
            Stock => world.ImperialCourt?.Granary ?? 0,
            _ => q.Current
        };
    }

    internal static bool WithdrawIfInvalid(WorldState world, QuestProgress q)
    {
        var e = EdictRules.Find(world, q.FactionId, q.Id);
        string kind = Key(q.Id);
        if (e != null && world.ImperialCourt is { Emperor: not null } court && court.SeatCityId == q.CityId &&
            world.GetCity(q.CityId) is { } city)
        {
            if ((kind == Defend || kind == Stock) && city.OwnerFactionId != q.FactionId ||
                kind == Aid && Attacking(world, q.FactionId, city))
            {
                q.Status = QuestStatus.Failed;
                q.Tracked = q.Seen = false;
                return true;
            }
            if (kind == Secure ? city.OwnerFactionId <= 0 || city.OwnerFactionId == q.FactionId :
                city.OwnerFactionId == e.ProtectorId) return false;
        }
        if (e != null) e.Status = EdictStatus.Expired;
        q.Status = QuestStatus.Expired;
        q.Tracked = q.Seen = false;
        return true;
    }

    internal static QuestProgress? Delivery(WorldState world, int id)
    {
        if (world.ImperialCourt is not { Emperor: not null } court ||
            world.GetCity(court.SeatCityId) is not { } seat || Attacking(world, id, seat)) return null;
        return world.Quests.FirstOrDefault(q => q.FactionId == id && q.Status == QuestStatus.Active &&
            q.CityId == seat.Id && Key(q.Id) == Aid && q.Current < q.Goal && QuestRules.Date(world) < q.Deadline &&
            EdictRules.Find(world, id, q.Id) is { Status: EdictStatus.Accepted } e && e.ProtectorId == seat.OwnerFactionId);
    }
}
