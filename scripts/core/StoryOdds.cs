using System;
using System.Linq;
using System.Text.Json.Serialization;
using ThreeKingdom.Data;
using Terms = ThreeKingdom.Core.StoryEventRules.Terms;

namespace ThreeKingdom.Core;

internal sealed record StoryOdds([property: JsonRequired] int Percent, Terms Failure, StoryChanceRule[]? Rules = null,
    StoryWeights? Weights = null)
{
    internal static bool Valid(StoryOdds? odds) => odds == null ||
        odds.Percent is >= 0 and <= 100 && StoryEventPolicy.Valid(odds.Failure, null, false) &&
        (odds.Weights == null || odds.Weights.Valid()) &&
        (odds.Rules == null || odds.Rules.Length <= StoryEventPolicy.Limit && odds.Rules.All(r =>
            r != null && r.Percent is >= 0 and <= 100 && r.When != null &&
            StoryEventPolicy.Valid(odds.Failure, new([r.When]), false)));

    internal int Chance(CityData city) => Rules?.FirstOrDefault(r => r.When.Matches(city))?.Percent ?? Percent;

    // Stable across processes and independent of previews, AI ordering and retries.
    internal static int Roll(WorldState world, StoryEventRecord entry, string? choice, int? weightTotal = null)
    {
        int seed = world.StorySeed ?? world.RandomSeed;
        foreach (char c in entry.StoryId + "/" + entry.EventId + "/" + choice)
            seed = unchecked(seed * 31 + c);
        if (entry.Occurrence > 1) seed = unchecked(seed * 31 + entry.Occurrence);
        var random = new Random(seed);
        int roll = random.Next(1, 101);
        return weightTotal == null ? roll : random.Next(1, weightTotal.Value + 1);
    }

    internal string Summary(bool zh) => (zh ? $"成功率 {Percent}%" : $"Success {Percent}%") +
        string.Concat((Rules ?? []).Select(r => "    " + StoryEventPolicy.Describe(new StoryEventPolicy.Conditions([r.When]), zh) +
            $" → {r.Percent}%")) + (zh ? "    失敗 " : "    Failure ") + StoryEventPolicy.Describe(Failure, zh) +
            (Weights == null ? "" : "\n" + Weights.Describe(Percent, zh));

    internal string Preview(CityData city, bool zh) =>
        (zh ? $"成功率 {Chance(city)}%　失敗 " : $"Success {Chance(city)}%    Failure ") +
        StoryEventPolicy.Describe(StoryEventPolicy.Offer(city, Failure), zh);
}

internal sealed record StoryChanceRule(StoryEventPolicy.Test When, [property: JsonRequired] int Percent);
