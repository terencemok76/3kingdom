using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class DynamicEdicts
{
    internal const string Defend = "court_defend", Secure = "court_secure",
        Stock = "court_stock", Aid = "court_aid";
    private const int Cooldown = 6;
    private static readonly QuestRules.Task[] Templates =
    {
        new(Defend, "court", 3, 0, Target: 1, Metric: Defend, Difficulty: 4),
        new(Secure, "court", 6, 0, Target: 1, Metric: Secure, Difficulty: 4),
        new(Stock, "court", 3, 0, Target: 400, Metric: Stock, Difficulty: 4),
        new(Aid, "court", 3, 0, Target: 400, Metric: Aid, Difficulty: 4)
    };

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

    private static bool Crisis(WorldState world, CityData seat, string kind) => kind switch
    {
        Secure => seat.OwnerFactionId <= 0,
        Defend => CityDisruption.Get(world, seat).Besieged,
        Stock => Low(world) && world.ImperialCourt!.Granary < 400,
        Aid => Low(world) || CityDisruption.Get(world, seat).Besieged,
        _ => false
    };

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
        string kind;
        if (seat.OwnerFactionId <= 0)
        {
            if (!Connected(world, id, seat)) return;
            kind = Secure;
        }
        else if (seat.OwnerFactionId == id)
            kind = CityDisruption.Get(world, seat).Besieged ? Defend : Stock;
        else
        {
            // Don't compete for the same monthly grain delivery.
            if (EdictRules.Find(world, id)?.Status is EdictStatus.Pending or EdictStatus.Accepted ||
                world.GetFaction(seat.OwnerFactionId) == null) return;
            kind = Aid;
        }
        int now = QuestRules.Date(world);
        if (!Crisis(world, seat, kind) || history.Any(e => e.Issued == now ||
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
