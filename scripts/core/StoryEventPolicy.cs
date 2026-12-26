using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryEventPolicy
{
    [JsonConverter(typeof(JsonStringEnumConverter<Stat>))]
    internal enum Stat { Food, Gold, Loyalty, Defense, Farm, Commercial, Population, Troops, Horses }
    [JsonConverter(typeof(JsonStringEnumConverter<Comparison>))]
    internal enum Comparison { AtLeast, Below, AtMost, Above, Equal, NotEqual }
    internal sealed record Test(Stat Field, Comparison Op, int Value)
    {
        internal bool Matches(CityData city) => Compare(Read(city, Field), Op, Value);
    }
    internal static bool Compare(int actual, Comparison op, int value)
    {
        return op switch
        {
            Comparison.AtLeast => actual >= value, Comparison.Below => actual < value,
            Comparison.AtMost => actual <= value, Comparison.Above => actual > value,
            Comparison.Equal => actual == value, Comparison.NotEqual => actual != value,
            _ => false
        };
    }
    internal const int Limit = 8;
    internal sealed record Conditions(Test[]? All = null, Test[]? Any = null)
    {
        internal bool Matches(CityData city) => (All == null || All.All(t => t.Matches(city))) &&
            (Any == null || Any.Length == 0 || Any.Any(t => t.Matches(city)));
    }
    internal sealed record Settings(StoryEventRules.Terms Effect, Conditions? Conditions, StoryOdds? Odds = null,
        StoryStateRules? State = null);
    internal static int Maximum(Stat field) => field is Stat.Loyalty or Stat.Defense or Stat.Farm or Stat.Commercial ? 100 : int.MaxValue;
    internal static int Read(CityData city, Stat field) => field switch
    {
        Stat.Food => city.Food, Stat.Gold => city.Gold, Stat.Loyalty => city.Loyalty,
        Stat.Defense => city.Defense, Stat.Farm => city.Farm, Stat.Commercial => city.Commercial,
        Stat.Population => city.Population, Stat.Troops => city.Troops, Stat.Horses => city.Horses,
        _ => throw new ArgumentOutOfRangeException(nameof(field))
    };
    internal static bool Valid(StoryEventRules.Terms? effect, Conditions? conditions, bool requireGain = true)
    {
        static bool Group(Test[]? tests) => tests == null || tests.Length <= Limit && tests.All(t =>
            t != null && Enum.IsDefined(t.Field) && Enum.IsDefined(t.Op) && t.Value >= 0 && t.Value <= Maximum(t.Field));
        return effect is { Gold: >= -10000000 and <= 10000000, Food: >= -10000000 and <= 10000000,
            Loyalty: >= -100 and <= 100, Defense: >= -100 and <= 100 } &&
            (!requireGain || effect.Loyalty > 0 || effect.Defense > 0 || effect.Gold < 0 || effect.Food < 0) &&
            Group(conditions?.All) && Group(conditions?.Any);
    }
    internal static StoryEventRules.Terms Offer(CityData city, StoryEventRules.Terms effect)
    {
        static int Bounded(int n, int delta) => delta > 0 ? Math.Min(delta, Math.Max(0, 100 - n)) :
            Math.Max(delta, -Math.Max(0, n));
        static int Cost(int n, int cost, int cap) => cost >= 0 ? cost : -Math.Min(-cost, Math.Max(0, cap - Math.Max(0, n)));
        return new(Cost(city.Food, effect.Food, MarketRules.GetCapacity(city, MarketProductType.Food)),
            Cost(city.Gold, effect.Gold, int.MaxValue), Bounded(city.Loyalty, effect.Loyalty), Bounded(city.Defense, effect.Defense));
    }
    internal static string Label(Stat field, bool zh) => !zh ? field.ToString() : field switch
    {
        Stat.Food => "糧食", Stat.Gold => "金錢", Stat.Loyalty => "民忠", Stat.Defense => "城防",
        Stat.Farm => "農業", Stat.Commercial => "商業", Stat.Population => "人口", Stat.Troops => "兵力", Stat.Horses => "馬匹",
        _ => field.ToString()
    };
    internal static string Symbol(Comparison op) => op switch
    {
        Comparison.AtLeast => "≥", Comparison.Below => "<", Comparison.AtMost => "≤", Comparison.Above => ">",
        Comparison.Equal => "=", Comparison.NotEqual => "≠", _ => "?"
    };
    internal static string Describe(Conditions? conditions, bool zh)
    {
        string Clause(Test test) => $"{Label(test.Field, zh)} {Symbol(test.Op)} {test.Value}";
        var phrases = new List<string>();
        if (conditions?.All is { Length: > 0 } all) phrases.AddRange(all.Select(Clause));
        if (conditions?.Any is { Length: > 0 } any)
            phrases.Add("(" + string.Join(zh ? " 或 " : " OR ", any.Select(Clause)) + ")");
        return phrases.Count == 0 ? (zh ? "無額外條件" : "No extra conditions") : string.Join(zh ? " 且 " : " AND ", phrases);
    }
    internal static string Describe(StoryEventRules.Terms terms, bool zh)
    {
        var parts = new List<string>();
        void Add(Stat field, int delta)
        {
            if (delta != 0) parts.Add($"{Label(field, zh)} {delta:+0;−0;0}");
        }
        Add(Stat.Food, -terms.Food);
        Add(Stat.Gold, -terms.Gold);
        Add(Stat.Loyalty, terms.Loyalty);
        Add(Stat.Defense, terms.Defense);
        return parts.Count == 0 ? (zh ? "無變化" : "No change") : string.Join("　", parts);
    }
    internal static string Recorded(StoryEventRecord e, bool zh) =>
        (e.ChoiceTitle(zh) is { } title ? title + "    " : "") +
        (e.OutcomeSuccess is bool won ? (e.ResultTitle(zh) ?? (won ? zh ? "成功" : "Succeeded" : zh ? "失敗" : "Failed")) +
            $" ({e.OutcomeRoll} / {e.SuccessPercent}%)    " : "") +
        (e.WeightRoll.HasValue ? (zh ? "組內 " : "Group ") + $"{e.WeightRoll}/{e.WeightTotal}    " : "") +
        Describe(new StoryEventRules.Terms(e.FoodSpent, e.GoldSpent, e.LoyaltyGained, e.DefenseGained), zh);
}
