using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record StoryActionScores(int Balanced = 0, int Reckless = 0, int Bold = 0, int Calm = 0,
    int Cautious = 0, int Conservative = 0, int Cunning = 0)
{
    internal int For(OfficerActionPersonality type) => type switch
    {
        OfficerActionPersonality.Balanced => Balanced,
        OfficerActionPersonality.Reckless => Reckless,
        OfficerActionPersonality.Bold => Bold,
        OfficerActionPersonality.Calm => Calm,
        OfficerActionPersonality.Cautious => Cautious,
        OfficerActionPersonality.Conservative => Conservative,
        OfficerActionPersonality.Cunning => Cunning,
        _ => 0
    };

    internal bool Valid() => System.Array.TrueForAll(System.Enum.GetValues<OfficerActionPersonality>(),
        type => For(type) is >= -100 and <= 100);
}

// Slot zero uses the event ruler. Other slots use the officer bound when this occurrence was issued.
internal sealed record StoryAiPreference(int Slot = 0, int Balanced = 0, int Grateful = 0,
    int Vindictive = 0, int Pragmatic = 0, int BondWeight = 0, StoryActionScores? Action = null)
{
    internal bool Valid(StoryTargets? targets) =>
        (Slot == 0 && BondWeight == 0 || Slot is >= 1 and <= 4 &&
            targets?.Slot(Slot) is { Officer: not StoryOfficer.None }) &&
        Action?.Valid() != false &&
        Balanced is >= -100 and <= 100 && Grateful is >= -100 and <= 100 &&
        Vindictive is >= -100 and <= 100 && Pragmatic is >= -100 and <= 100 && BondWeight is >= -5 and <= 5;

    private OfficerData? Actor(WorldState world, StoryEventRecord entry) => world.GetOfficer(Slot == 0 ?
        entry.RulerId : StoryTargets.Binding(entry, Slot)?.OfficerId ?? 0);

    internal int Score(WorldState world, StoryEventRecord entry)
    {
        if (Actor(world, entry) is not { } actor) return 0;
        int action = Action?.For(actor.ActionPersonality) ?? 0;
        if (StoryContent.Current.Rules.OfficerDecisions is not { } policy) return action;
        int preference = policy.Resolve(actor).Type switch
        {
            OfficerTemperament.Grateful => Grateful, OfficerTemperament.Vindictive => Vindictive,
            OfficerTemperament.Pragmatic => Pragmatic, _ => Balanced
        };
        return action + preference + BondWeight * OfficerDecisions.Towards(world, actor, entry.RulerId, policy);
    }

    internal string Describe(WorldState world, StoryEventRecord entry, LocalizationService t)
    {
        if (Actor(world, entry) is not { } actor) return "";
        bool zh = t.IsTraditionalChinese;
        string temperament = StoryContent.Current.Rules.OfficerDecisions is { } policy ?
            OfficerDecisions.Label(policy.Resolve(actor).Type, zh) + "  " : "";
        string action = OfficerDecisions.Label(actor.ActionPersonality, zh);
        return $"AI  {t.GetOfficerName(actor)}  {temperament}{action} ({Action?.For(actor.ActionPersonality) ?? 0:+0;-0;0})  " +
            (zh ? "合計 " : "Total ") + $"{Score(world, entry):+0;-0;0}";
    }
}
