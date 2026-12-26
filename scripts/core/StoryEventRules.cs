using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryEventRules
{
    internal sealed record Terms(int Food, int Gold, int Loyalty, int Defense);
    internal enum Branch { Start, Declined, Success, Setback, Accepted }
    internal sealed record Definition(StoryEventRecord Key, Terms Effect, string? Parent = null, Branch Path = Branch.Start,
        string? RequiredQuest = null, StoryEventPolicy.Conditions? Conditions = null);
    internal static readonly Definition[] Originals = StoryContent.Current.Events.Select(e =>
        new Definition(new(StoryContent.Current.Scenario, e.Id, e.Version, e.Year, e.Month, e.Faction, e.Ruler, e.City),
            e.Effect, e.Parent, e.Path, e.RequiredQuest, e.Conditions)).ToArray();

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
        if (definition.Conditions?.Matches(world.GetCity(key.CityId)!) == false) return false;
        if (definition.Parent == null) return true;
        var prior = Prior(world, definition.Parent, key.FactionId);
        if (definition.Path == Branch.Declined) return prior?.Status == StoryEventStatus.Declined;
        if (prior?.Status != StoryEventStatus.Accepted) return false;
        if (definition.Path == Branch.Accepted) return true;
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
            var rules = StoryContent.Current.Rules;
            bool accept = terms != null && CanPay(city, terms) &&
                (terms.Food <= 0 || city.Food - terms.Food >= rules.AiFoodReserve) &&
                (terms.Gold <= 0 || city.Gold - terms.Gold >= rules.AiGoldReserve) &&
                (terms.Loyalty > 0 && city.Loyalty < rules.AiLoyaltyBelow ||
                terms.Defense > 0 && city.Defense < rules.AiDefenseBelow ||
                (terms.Food < 0 || terms.Gold < 0) && terms.Loyalty >= 0 && terms.Defense >= 0);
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
        return StoryEventPolicy.Offer(city, effect);
    }

    internal static bool CanPay(CityData city, Terms terms) =>
        (terms.Food <= 0 || city.Food >= terms.Food) && (terms.Gold <= 0 || city.Gold >= terms.Gold) &&
        (terms.Loyalty > 0 || terms.Defense > 0 || terms.Food < 0 || terms.Gold < 0);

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
        if (entry.EventId == StoryContent.Current.Rules.ExpeditionDecision && world.GetFaction(entry.FactionId)?.IsPlayer == true)
            ExpeditionOrders.Collect(world);
        return true;
    }
}
