using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryEventRules
{
    internal sealed record Terms(int Food, int Gold, int Loyalty, int Defense);
    internal enum Branch { Start, Declined, Success, Setback }
    internal sealed record Definition(StoryEventRecord Key, Terms Effect, string? Parent = null, Branch Path = Branch.Start, string? RequiredQuest = null);
    internal static readonly Definition[] Originals =
    {
        new(new("yellow_turban_rebellion", "ye_relief", 1, 184, 2, 4, 66, 5), new(200, 0, 8, 0)),
        new(new("yellow_turban_rebellion", "luoyang_guard", 1, 184, 3, 2, 127, 9), new(0, 150, 0, 6)),
        new(new("yellow_turban_rebellion", "ye_reserve", 1, 184, 3, 4, 66, 5), new(0, 90, 0, 3), "ye_relief", Branch.Declined),
        new(new("yellow_turban_rebellion", "ye_settlement", 1, 184, 5, 4, 66, 5), new(100, 0, 6, 0), "ye_relief", Branch.Success, "ye_fields"),
        new(new("yellow_turban_rebellion", "ye_shortage", 1, 184, 5, 4, 66, 5), new(160, 0, 3, 0), "ye_relief", Branch.Setback, "ye_fields"),
        new(new("yellow_turban_rebellion", "luoyang_patrol", 1, 184, 4, 2, 127, 9), new(100, 0, 3, 0), "luoyang_guard", Branch.Declined),
        new(new("yellow_turban_rebellion", "luoyang_watch", 1, 184, 6, 2, 127, 9), new(0, 80, 0, 5), "luoyang_guard", Branch.Success, "luoyang_walls"),
        new(new("yellow_turban_rebellion", "luoyang_repairs", 1, 184, 6, 2, 127, 9), new(0, 120, 0, 2), "luoyang_guard", Branch.Setback, "luoyang_walls")
    };

    internal static Definition[] Events { get; set; } = Originals;
    internal static string? ParentOf(string eventId) => Events.FirstOrDefault(d => d.Key.EventId == eventId)?.Parent;

    private static bool StillValid(WorldState world, StoryEventRecord key) =>
        world.Mode == CampaignMode.Historical && world.StoryId == key.StoryId &&
        world.GetFaction(key.FactionId) is { } faction && faction.RulerOfficerId == key.RulerId &&
        faction.OfficerIds.Contains(key.RulerId) && world.GetOfficer(key.RulerId)?.IsAliveIn(world.Year) == true &&
        world.GetCity(key.CityId)?.OwnerFactionId == key.FactionId;

    // Presentation state and settlement amounts are not part of the event identity.
    private static bool Matches(StoryEventRecord e, StoryEventRecord key) =>
        e.StoryId == key.StoryId && e.EventId == key.EventId && e.Version == key.Version &&
        e.FactionId == key.FactionId && e.RulerId == key.RulerId && e.CityId == key.CityId &&
        e.Year == key.Year && e.Month == key.Month;

    private static StoryEventRecord? Prior(WorldState world, string id, int factionId)
    {
        var key = Events.Single(d => d.Key.EventId == id).Key;
        return world.StoryEvents.FirstOrDefault(e => e.FactionId == factionId && Matches(e, key));
    }

    internal static bool AcceptedAt(WorldState world, string source, int faction, int city) =>
        Prior(world, source, faction) is { Status: StoryEventStatus.Accepted } prior &&
        prior.CityId == city && StillValid(world, prior);

    private static bool Eligible(WorldState world, Definition definition)
    {
        var key = definition.Key;
        if (world.Year != key.Year || world.Month != key.Month || !StillValid(world, key)) return false;
        if (definition.Parent == null) return true;
        var prior = Prior(world, definition.Parent, key.FactionId);
        if (definition.Path == Branch.Declined) return prior?.Status == StoryEventStatus.Declined;
        if (prior?.Status != StoryEventStatus.Accepted) return false;
        var quest = world.Quests.FirstOrDefault(q => q.Id == definition.RequiredQuest && q.FactionId == key.FactionId);
        return quest != null && quest.CityId == prior.CityId && StillValid(world, prior) && definition.Path switch
        {
            Branch.Success => quest.Status == QuestStatus.Completed,
            Branch.Setback => quest.Status is QuestStatus.Failed or QuestStatus.Abandoned,
            _ => false
        };
    }

    // Called once the monthly economy has settled. A pending succession blocks decisions.
    internal static void Collect(WorldState world)
    {
        foreach (var definition in Events)
        {
            var key = definition.Key;
            if (Eligible(world, definition) && !world.StoryEvents.Any(e => e.StoryId == key.StoryId && e.EventId == key.EventId))
                world.StoryEvents.Add(key with { });
        }
        foreach (var entry in world.StoryEvents.Where(e => e.Status == StoryEventStatus.Pending))
        {
            if (!Validate(world, entry) || world.GetFaction(entry.FactionId)!.IsPlayer) continue;
            var city = world.GetCity(entry.CityId)!;
            var terms = Offer(world, entry);
            bool accept = terms != null && CanPay(city, terms) &&
                (terms.Loyalty > 0 && city.Loyalty < 85 && city.Food >= terms.Food + 500 ||
                terms.Defense > 0 && city.Defense < 80 && city.Gold >= terms.Gold + 300);
            Resolve(world, entry, accept);
        }
        ExpeditionOrders.Collect(world);
    }

    private static bool Validate(WorldState world, StoryEventRecord entry)
    {
        if (entry.Status != StoryEventStatus.Pending || !world.StoryEvents.Any(e => ReferenceEquals(e, entry))) return false;
        if (!Events.Any(d => Matches(entry, d.Key) && Eligible(world, d)))
        {
            entry.Status = StoryEventStatus.Expired;
            return false;
        }
        return world.GetPendingSuccession(entry.FactionId) == null;
    }

    internal static StoryEventRecord? Pending(WorldState world, int factionId) =>
        world.StoryEvents.FirstOrDefault(e => e.FactionId == factionId && Validate(world, e));

    internal static Terms? Offer(WorldState world, StoryEventRecord entry)
    {
        if (!Validate(world, entry)) return null;
        var effect = Events.Single(d => Matches(entry, d.Key)).Effect;
        var city = world.GetCity(entry.CityId)!;
        return effect with { Loyalty = Math.Clamp(100 - city.Loyalty, 0, effect.Loyalty),
            Defense = Math.Clamp(100 - city.Defense, 0, effect.Defense) };
    }

    internal static bool CanPay(CityData city, Terms terms) =>
        (terms.Food == 0 || city.Food >= terms.Food) && (terms.Gold == 0 || city.Gold >= terms.Gold) &&
        (terms.Loyalty > 0 || terms.Defense > 0);

    internal static bool Resolve(WorldState world, StoryEventRecord entry, bool accept)
    {
        if (Offer(world, entry) is not { } terms) return false;
        if (accept)
        {
            var city = world.GetCity(entry.CityId)!;
            if (!CanPay(city, terms)) return false;
            city.Food -= terms.Food;
            city.Gold -= terms.Gold;
            city.Loyalty += terms.Loyalty;
            city.Defense += terms.Defense;
            entry.FoodSpent = terms.Food;
            entry.GoldSpent = terms.Gold;
            entry.LoyaltyGained = terms.Loyalty;
            entry.DefenseGained = terms.Defense;
        }
        entry.Status = accept ? StoryEventStatus.Accepted : StoryEventStatus.Declined;
        if (accept) StoryLinks.OnAccepted(world, entry);
        if (entry.EventId == "luoyang_guard" && world.GetFaction(entry.FactionId)?.IsPlayer == true)
            ExpeditionOrders.Collect(world);
        return true;
    }
}
