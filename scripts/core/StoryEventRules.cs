using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryEventRules
{
    internal sealed record Terms(int Food, int Gold, int Loyalty, int Defense);
    internal sealed record Choice(string Id, string Label, Terms Effect, StoryEventPolicy.Conditions? Conditions = null,
        string? Task = null, int Target = 1, string? En = null, StoryOdds? Odds = null, StoryStateRules? State = null,
        StoryAiPreference? Ai = null)
    {
        internal string Title(bool zh) => zh ? Label : En ?? Label;
    }
    internal static Choice[] Options(string id) => Events.FirstOrDefault(e => e.Key.EventId == id)?.Choices ?? [];
    // '@' cannot occur in a workshop choice ID. Limited funding follows the main route.
    internal const string Limited = "@limited";
    internal static string? RouteChoice(string? id) => id == Limited ? null : id;

    private static bool KeepsReserve(CityData city, Terms terms)
    {
        var rules = StoryContent.Current.Rules;
        return (terms.Food <= 0 || city.Food - terms.Food >= rules.AiFoodReserve) &&
            (terms.Gold <= 0 || city.Gold - terms.Gold >= rules.AiGoldReserve);
    }

    private static Choice? LimitedOffer(WorldState world, StoryEventRecord entry)
    {
        var source = StoryContent.Current.Events.FirstOrDefault(e => e.Id == entry.EventId);
        if (source?.Limited is not { } plan || world.GetCity(entry.CityId) is not { } city ||
            Events.FirstOrDefault(d => d.Key.EventId == entry.EventId) is not
                { Odds: null, State: null, Targets: null, Choices: null or { Length: 0 } } definition ||
            definition.Effect != source.Effect || KeepsReserve(city, definition.Effect)) return null;
        var t = definition.Effect;
        if (t.Food < 0 || t.Gold < 0 || t.Loyalty < 0 || t.Defense < 0 ||
            Math.Max(t.Food, t.Gold) < 2 || Math.Max(t.Loyalty, t.Defense) < 2) return null;
        return new(Limited, plan.Label, new((t.Food + 1) / 2, (t.Gold + 1) / 2, t.Loyalty / 2, t.Defense / 2),
            En: plan.En);
    }

    internal static Choice[] AvailableOptions(WorldState world, StoryEventRecord entry) =>
        LimitedOffer(world, entry) is { } limited ? [limited] : Options(entry.EventId);
    internal enum Branch { Start, Declined, Success, Setback, Accepted, RollSuccess, RollFailure }
    internal sealed record Definition(StoryEventRecord Key, Terms Effect, string? Parent = null, Branch Path = Branch.Start,
        string? RequiredQuest = null, StoryEventPolicy.Conditions? Conditions = null,
        StoryEventRules.Choice[]? Choices = null, string? ParentChoice = null, StoryOdds? Odds = null, string? ParentResult = null,
        StoryStateRules? State = null, StorySchedule? Schedule = null, StoryGroup? Group = null, StoryTargets? Targets = null);
    internal static Definition[] Originals { get; private set; } = Definitions();
    internal static void ResetDefinitions() => Events = Originals = Definitions();
    private static Definition[] Definitions() => StoryContent.Current.Events.Select(e =>
        new Definition(new(StoryContent.Current.Scenario, e.Id, e.Version, e.Year, e.Month, e.Faction, e.Ruler, e.City),
            e.Effect, e.Parent, e.Path, e.RequiredQuest, e.Conditions, e.Choices, e.ParentChoice, e.Odds, e.ParentResult, e.State, e.Schedule, e.Group, e.Targets)).ToArray();

    internal static Definition[] Events { get; set; } = Originals;
    internal static StoryTargets? TargetsFor(string id) => Events.FirstOrDefault(d => d.Key.EventId == id)?.Targets;
    internal static StoryStateRules? StateFor(string id, string? choice = null) => choice == null
        ? Events.FirstOrDefault(d => d.Key.EventId == id)?.State
        : Options(id).FirstOrDefault(c => c.Id == choice)?.State;
    internal static StoryEventRecord? Decision(WorldState world, string id) =>
        Events.FirstOrDefault(d => d.Key.EventId == id) is { } source ? Prior(world, id, source.Key.FactionId) : null;
    internal static StoryOdds? OddsFor(string id, string? choice = null) => choice == null
        ? Events.FirstOrDefault(d => d.Key.EventId == id)?.Odds
        : Options(id).FirstOrDefault(c => c.Id == choice)?.Odds;
    internal static string? ParentOf(string eventId) => Events.FirstOrDefault(d => d.Key.EventId == eventId)?.Parent;

    internal static bool Follows(StoryEventRecord key) => StoryContent.Current.Events.Any(e =>
        e.Id == key.EventId && e.FollowRuler && e.Faction == key.FactionId && e.Ruler == key.RulerId);

    private static bool StillValid(WorldState world, StoryEventRecord key) =>
        world.Mode == CampaignMode.Historical && world.StoryId == key.StoryId &&
        world.GetFaction(key.FactionId) is { } faction &&
        (faction.RulerOfficerId == key.RulerId || key.Status != StoryEventStatus.Pending &&
            Events.Any(d => d.Key.EventId == key.EventId && Follows(d.Key)) &&
            StoryRules.CurrentRuler(world, faction.Id, 0) == faction.RulerOfficerId) &&
        faction.OfficerIds.Contains(faction.RulerOfficerId) &&
        world.GetOfficer(faction.RulerOfficerId) is { CaptiveFactionId: <= 0 } ruler && ruler.IsAliveIn(world.Year) &&
        world.GetCity(key.CityId)?.OwnerFactionId == key.FactionId;

    // Presentation state and settlement amounts are not part of the event identity.
    private static bool Matches(StoryEventRecord e, StoryEventRecord key) =>
        e.StoryId == key.StoryId && e.EventId == key.EventId && e.Version == key.Version &&
        e.FactionId == key.FactionId && (e.RulerId == key.RulerId || Follows(key)) && (e.SourceCityId ?? e.CityId) == key.CityId &&
        (e.OriginMonth ?? StorySchedule.Date(e)) == StorySchedule.Date(key);

    private static StoryEventRecord? Prior(WorldState world, string id, int factionId)
    {
        var key = Events.Single(d => d.Key.EventId == id).Key;
        return world.StoryEvents.LastOrDefault(e => e.FactionId == factionId && Matches(e, key) &&
            e.Status is StoryEventStatus.Accepted or StoryEventStatus.Declined);
    }

    internal static bool AcceptedAt(WorldState world, string source, int faction, int city, string? choiceId = null)
    {
        var key = Events.Single(d => d.Key.EventId == source).Key;
        return world.StoryEvents.Any(e => e.FactionId == faction && Matches(e, key) && e.Status == StoryEventStatus.Accepted &&
            e.OutcomeSuccess != false && RouteChoice(e.ChoiceId) == RouteChoice(choiceId) && e.CityId == city && StillValid(world, e));
    }

    private static bool Eligible(WorldState world, Definition definition, StoryEventRecord key)
    {
        if (!StillValid(world, key) || definition.Targets?.ValidBinding(world, key) == false) return false;
        if (definition.Conditions?.Matches(world.GetCity(key.CityId)!) == false) return false;
        if (definition.State?.Matches(world, key) == false) return false;
        if (definition.Parent == null) return true;
        var prior = Prior(world, definition.Parent, key.FactionId);
        if (RouteChoice(prior?.ChoiceId) != definition.ParentChoice) return false;
        if (definition.ParentResult != null && prior?.ResultId != definition.ParentResult) return false;
        if (definition.Path == Branch.Declined) return prior?.Status == StoryEventStatus.Declined;
        if (prior?.Status != StoryEventStatus.Accepted) return false;
        if (definition.Path == Branch.Accepted) return true;
        if (definition.Path == Branch.RollSuccess) return prior.OutcomeSuccess == true;
        if (definition.Path == Branch.RollFailure) return prior.OutcomeSuccess == false;
        if (prior.OutcomeSuccess == false) return false;
        if (StoryExperience.Development(world, prior, definition.RequiredQuest) is { } development)
            return StillValid(world, prior) && (definition.Path == Branch.Success) == StoryExperience.Improved(world, development);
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
        Discover(world, monthly: true);
        SettlePending(world);
    }

    internal static void DialogueChanged(WorldState world)
    {
        Discover(world, stateChanged: true);
        SettlePending(world);
    }

    internal static void CheckDynamic(WorldState world)
    {
        if (!Events.Any(d => d.Schedule?.Dynamic == true)) return;
        Discover(world);
        SettlePending(world);
    }

    internal static void ResumeSuccession(WorldState world, int faction)
    {
        Discover(world, monthly: true, succession: faction);
        foreach (var e in world.StoryEvents.Where(e => e.FactionId == faction && e.Status == StoryEventStatus.Pending))
            Validate(world, e);
        ExpeditionOrders.Collect(world);
    }

    private static void Discover(WorldState world, bool monthly = false, bool stateChanged = false, int? succession = null)
    {
        foreach (string id in world.StoryTimers.Keys.Where(id => !Events.Any(d => d.Key.EventId == id &&
            d.Schedule is { Delay: > 0 })).ToArray()) world.StoryTimers.Remove(id);
        var candidates = new System.Collections.Generic.List<(Definition Definition, StoryEventRecord Entry)>();
        foreach (var definition in Events)
        {
            if (succession != null && (definition.Key.FactionId != succession || !Follows(definition.Key))) continue;
            if (!monthly && !(stateChanged && definition.State != null) && definition.Schedule?.Dynamic != true) continue;
            var key = definition.Key;
            if (definition.Group is { Named: true } group && group.Status(world, key.FactionId).Winner is { } winner &&
                winner != key.EventId)
            {
                world.StoryTimers.Remove(key.EventId);
                continue;
            }
            StoryEventRecord? bound = null;
            bool Ready()
            {
                var actor = Follows(key) ? key with { RulerId = StoryRules.CurrentRuler(world, key.FactionId, key.RulerId) } : key;
                bound = definition.Targets == null ? actor : definition.Targets.Bind(world, actor, definition.Conditions);
                return bound != null && Eligible(world, definition, bound);
            }
            if (definition.Schedule is { } schedule)
                schedule.Discover(world, key, Ready, entry => candidates.Add((definition, bound! with {
                    Year = entry.Year, Month = entry.Month, OriginMonth = entry.OriginMonth, Occurrence = entry.Occurrence })));
            else if (world.Year == key.Year && world.Month == key.Month && Ready() &&
                !world.StoryEvents.Any(e => e.StoryId == key.StoryId && e.EventId == key.EventId))
                candidates.Add((definition, bound! with { }));
        }
        int before = world.StoryEvents.Count;
        StoryGroup.Issue(world, candidates);
        // Lock only branches actually issued, never a preview or a losing group candidate.
        foreach (var issued in world.StoryEvents.Skip(before))
            if (Events.First(d => Matches(issued, d.Key)) is { Parent: { } parent, RequiredQuest: { } link } &&
                Prior(world, parent, issued.FactionId) is { } prior && StoryExperience.Development(world, prior, link) is { } d)
                d.Outcome ??= StoryExperience.Improved(world, d);
    }

    private static void SettlePending(WorldState world)
    {
        // AI decisions can unlock more events this month. Each identity is added at most once.
        for (int i = 0; i < world.StoryEvents.Count; i++)
        {
            var entry = world.StoryEvents[i];
            if (entry.Status != StoryEventStatus.Pending) continue;
            if (!Validate(world, entry) || world.GetFaction(entry.FactionId)!.IsPlayer) continue;
            var plan = Plan(world, entry, out var route);
            Resolve(world, entry, plan.Accept, plan.Choice, conversation: route);
        }
        ExpeditionOrders.Collect(world);
    }

    // The ruler's preference shifts the need threshold without competing with authored choice scores.
    internal static (int Loyalty, int Defense) MainThresholds(WorldState world, StoryEventRecord entry, StoryAiPreference? ai)
    {
        var rules = StoryContent.Current.Rules;
        int shift = ai?.Score(world, entry) ?? 0;
        return (Math.Clamp(rules.AiLoyaltyBelow + shift, 0, 101), Math.Clamp(rules.AiDefenseBelow + shift, 0, 101));
    }

    // Use the same ranking in the simulator and the campaign. Ties retain the main choice, then author order.
    internal static StoryAnswer Plan(WorldState world, StoryEventRecord entry, out StoryConversation? route)
    {
        var city = world.GetCity(entry.CityId)!;
        StoryConversation? playback = null;
        route = null;

        var rules = StoryContent.Current.Rules;
        var source = StoryContent.Current.Events.FirstOrDefault(e => e.Id == entry.EventId);
        var main = MainThresholds(world, entry, source?.MainAi);
        bool Reserve(Terms terms) => KeepsReserve(city, terms);
        bool Will(string? token, int score)
        {
            var odds = OddsFor(entry.EventId, token);
            if (odds != null && (odds.Chance(city) == 0 || odds.Chance(city) < 100 && !Reserve(odds.Failure))) return false;
            if (odds?.Weights is { } weights && weights.Possible(odds.Chance(city)).Any(r => !Reserve(r.Effect))) return false;
            var state = StateFor(entry.EventId, token);
            var targets = TargetsFor(entry.EventId);
            return Offer(world, entry, token, playback?.State) is { } terms && CanPay(city, terms, odds, state, targets, token) && Reserve(terms) &&
            (score > 0 || targets?.Beneficial(token) == true ||
            state?.HasAction == true && terms == new Terms(0, 0, 0, 0) ||
            terms.Loyalty > 0 && city.Loyalty < (RouteChoice(token) == null ? main.Loyalty : rules.AiLoyaltyBelow) ||
            terms.Defense > 0 && city.Defense < (RouteChoice(token) == null ? main.Defense : rules.AiDefenseBelow) ||
            (terms.Food < 0 || terms.Gold < 0) && terms.Loyalty >= 0 && terms.Defense >= 0);
        }
        var script = StoryWorkshop.Find(entry.EventId)?.Performance ?? source?.Performance;
        if (!entry.DialogueSeen && script?.Lines.Any(c => c.Choices?.Any(j => j.Ai != null) == true) == true)
        {
            playback = new(script, world, entry, null, true);
            playback.SelectReplies(Will);
            if (playback.Replies.Length > 0) route = playback;
            if (playback.Answer != null) return playback.Answer;
        }
        var answer = new StoryAnswer(Will(null, 0));
        int best = 0;
        foreach (var option in AvailableOptions(world, entry))
        {
            int score = option.Ai?.Score(playback?.State ?? world, entry) ?? 0;
            if (score < best || score == best && answer.Accept || !Will(option.Id, score)) continue;
            best = score;
            answer = new(true, option.Id);
        }
        return answer;
    }

    private static bool Validate(WorldState world, StoryEventRecord entry)
    {
        if (entry.Status != StoryEventStatus.Pending || !world.StoryEvents.Any(e => ReferenceEquals(e, entry))) return false;
        if (world.GetPendingSuccession(entry.FactionId) != null) return false;
        if (Events.FirstOrDefault(d => Matches(entry, d.Key)) is { } source && Follows(source.Key))
            entry.RulerId = StoryRules.CurrentRuler(world, entry.FactionId, source.Key.RulerId);
        if (entry.Year != world.Year || entry.Month != world.Month ||
            !Events.Any(d => Matches(entry, d.Key) && Eligible(world, d, entry)))
        {
            entry.Status = StoryEventStatus.Expired;
            return false;
        }
        return true;
    }

    internal static StoryEventRecord? Pending(WorldState world, int factionId) =>
        world.StoryEvents.FirstOrDefault(e => e.FactionId == factionId && Validate(world, e));

    internal static Terms? Offer(WorldState world, StoryEventRecord entry, string? choiceId = null, WorldState? dialogueState = null)
    {
        if (!Validate(world, entry)) return null;
        var effect = Events.Single(d => Matches(entry, d.Key)).Effect;
        var city = world.GetCity(entry.CityId)!;
        if (choiceId != null)
        {
            var option = AvailableOptions(world, entry).SingleOrDefault(c => c.Id == choiceId);
            if (option == null || option.Conditions?.Matches(city) == false || option.State?.Matches(dialogueState ?? world, entry) == false) return null;
            effect = option.Effect;
        }
        return StoryEventPolicy.Offer(city, effect);
    }

    internal static string Preview(WorldState world, StoryEventRecord entry, Choice option, bool zh, out bool enabled)
    {
        var offer = Offer(world, entry, option.Id);
        var city = world.GetCity(entry.CityId)!;
        var targets = TargetsFor(entry.EventId);
        enabled = offer != null && CanPay(city, offer, option.Odds, option.State, targets, option.Id);
        var label = (option.Id == Limited ? zh ? "縮減方案　" : "Limited funding    " : "") +
            option.Title(zh) + "    " + (option.Odds == null ? "" : zh ? "成功 " : "Success ") +
            StoryEventPolicy.Describe(offer ?? option.Effect, zh);
        if (option.Odds != null) label += "    " + option.Odds.Preview(city, zh);
        if (targets?.EffectsText(option.Id, zh) is { Length: > 0 } impacts) label += "    " + impacts;
        if (StoryExperience.Options(world).Requests && (option.Task != null || option.Id == Limited) && StoryLinks.Tasks(entry.EventId, option.Id).FirstOrDefault() is { } task)
            label += "    " + QuestWorkshop.Objective(task.Metric!, task.Target, zh);
        if (option.State?.Matches(world, entry) == false) label += zh ? "    劇情條件未符合" : "    Story conditions unmet";
        else if (offer == null) label += "    " + StoryEventPolicy.Describe(option.Conditions, zh);
        else if (!enabled) label += zh ? "    資源不足或已達上限" : "    Unaffordable or capped";
        return label;
    }

    internal static bool CanPay(CityData city, Terms terms, StoryOdds? odds = null, StoryStateRules? state = null,
        StoryTargets? targets = null, string? choice = null)
    {
        bool Affordable(Terms t) => (t.Food <= 0 || city.Food >= t.Food) && (t.Gold <= 0 || city.Gold >= t.Gold);
        int chance = odds?.Chance(city) ?? 100;
        if (chance < 100 && !Affordable(odds!.Failure)) return false;
        if (odds?.Weights is { } weights && weights.Possible(chance).Any(r => !Affordable(r.Effect))) return false;
        return chance == 0 || Affordable(terms) &&
            (targets?.HasEffectFor(choice) == true || state?.HasAction == true || terms.Loyalty > 0 || terms.Defense > 0 || terms.Food < 0 || terms.Gold < 0);
    }

    internal static bool Resolve(WorldState world, StoryEventRecord entry, bool accept, string? choiceId = null,
        int simulationRoll = 0, int simulationWeight = 0, StoryConversation? conversation = null)
    {
        if (conversation != null && (entry.DialogueSeen || !conversation.Owns(world, entry) ||
            (conversation.Answer != null || world.GetFaction(entry.FactionId)?.IsPlayer != false && StoryExperience.Options(world).Decisions) &&
            conversation.Answer != new StoryAnswer(accept, choiceId))) return false;
        if (!accept && choiceId != null || Offer(world, entry, choiceId, conversation?.State) is not { } terms) return false;
        if (accept)
        {
            var city = world.GetCity(entry.CityId)!;
            var odds = OddsFor(entry.EventId, choiceId);
            if (!CanPay(city, terms, odds, StateFor(entry.EventId, choiceId), TargetsFor(entry.EventId), choiceId) ||
                simulationRoll is < 0 or > 100) return false;
            if (odds != null)
            {
                int percent = odds.Chance(city);
                int roll = simulationRoll == 0 ? StoryOdds.Roll(world, entry, choiceId) : simulationRoll;
                bool won = roll <= percent;
                if (!won) terms = StoryEventPolicy.Offer(city, odds.Failure);
                if (odds.Weights is { } weights)
                {
                    int total = weights.Total(won);
                    if (simulationWeight < 0 || simulationWeight > total) return false;
                    int ticket = simulationWeight == 0 ? StoryOdds.Roll(world, entry, choiceId, total) : simulationWeight;
                    var result = weights.Pick(won, ticket);
                    entry.WeightRoll = ticket;
                    entry.WeightTotal = total;
                    entry.ResultId = result?.Id ?? StoryWeights.Normal;
                    entry.ResultLabel = result?.Label ?? StoryWeights.Standard(won, true);
                    entry.ResultEnglish = result?.Title(false) ?? StoryWeights.Standard(won, false);
                    if (result != null) terms = StoryEventPolicy.Offer(city, result.Effect);
                }
                entry.SuccessPercent = percent;
                entry.OutcomeRoll = roll;
            }
            var chosen = choiceId == null ? null : AvailableOptions(world, entry).Single(c => c.Id == choiceId);
            city.Food -= terms.Food;
            city.Gold -= terms.Gold;
            city.Loyalty += terms.Loyalty;
            city.Defense += terms.Defense;
            entry.ChoiceId = choiceId;
            if (chosen != null)
            {
                entry.ChoiceLabel = chosen.Label;
                entry.ChoiceEnglish = chosen.En;
            }
            entry.FoodSpent = terms.Food;
            entry.GoldSpent = terms.Gold;
            entry.LoyaltyGained = terms.Loyalty;
            entry.DefenseGained = terms.Defense;
        }
        entry.Status = accept ? StoryEventStatus.Accepted : StoryEventStatus.Declined;
        TargetsFor(entry.EventId)?.Apply(world, entry);
        bool changed = conversation?.Apply(world) == true;
        if (conversation != null)
        {
            entry.Replies = conversation.Replies;
            if (world.GetFaction(entry.FactionId)?.IsPlayer == false) entry.DialogueSeen = true;
        }
        changed |= StateFor(entry.EventId, choiceId)?.Apply(world, entry) == true;
        if (accept) StoryLinks.OnAccepted(world, entry);
        if (changed || Events.Any(d => d.Schedule?.Dynamic == true))
        {
            Discover(world, stateChanged: changed);
            if (world.GetFaction(entry.FactionId)?.IsPlayer == true) SettlePending(world);
        }
        if (entry.EventId == StoryContent.Current.Rules.ExpeditionDecision && world.GetFaction(entry.FactionId)?.IsPlayer == true)
            ExpeditionOrders.Collect(world);
        return true;
    }
}
