using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class OfficerDecisions
{
    internal enum Interaction { Hire, Recruit, Jail, Free }
    internal sealed record Profile(OfficerTemperament Type, int Affection, int Gratitude, int Grudge, int Memory,
        int MinAmbition = 0, int MinCharm = 0);
    internal sealed record Reaction(int Affection = 0, int Gratitude = 0, int Grudge = 0, string? Remember = null);
    internal sealed record Policy(int Limit, Profile[] Profiles, Dictionary<string, int> Memories,
        Dictionary<Interaction, Reaction> Reactions)
    {
        internal bool Valid() => Limit is >= 0 and <= 50 &&
            Profiles.Length == Enum.GetValues<OfficerTemperament>().Length - 1 &&
            Profiles.All(p => p != null && Enum.IsDefined(p.Type) && p.Type != OfficerTemperament.Auto &&
                p.MinAmbition is >= 0 and <= 100 && p.MinCharm is >= 0 and <= 100 &&
                p.Affection is >= 0 and <= 100 && p.Gratitude is >= 0 and <= 100 &&
                p.Grudge is >= 0 and <= 100 && p.Memory is >= 0 and <= 300) &&
            Profiles.Select(p => p.Type).Distinct().Count() == Profiles.Length &&
            Profiles[^1] is { MinAmbition: 0, MinCharm: 0 } &&
            Memories.All(m => StoryStateRules.KeyValid(m.Key) && m.Value is >= -100 and <= 100) &&
            Reactions.All(r => Enum.IsDefined(r.Key) && r.Value is { Affection: >= -200 and <= 200,
                Gratitude: >= -100 and <= 100, Grudge: >= -100 and <= 100 } &&
                (r.Value.Remember == null || StoryStateRules.KeyValid(r.Value.Remember)));

        internal Profile Resolve(OfficerData o) =>
            Profiles.FirstOrDefault(p => p.Type == o.Temperament) ??
            Profiles.First(p => o.Ambition >= p.MinAmbition && o.Charm >= p.MinCharm);
    }

    internal static string Label(OfficerActionPersonality type, bool zh) => !zh ? type.ToString() : type switch
    {
        OfficerActionPersonality.Reckless => "魯莽", OfficerActionPersonality.Bold => "剛猛",
        OfficerActionPersonality.Calm => "冷靜", OfficerActionPersonality.Cautious => "謹慎",
        OfficerActionPersonality.Conservative => "保守", OfficerActionPersonality.Cunning => "多謀", _ => "均衡"
    };

    internal static string Label(OfficerTemperament type, bool zh) => !zh ? type.ToString() : type switch
    {
        OfficerTemperament.Grateful => "重恩", OfficerTemperament.Vindictive => "記仇",
        OfficerTemperament.Pragmatic => "務實", OfficerTemperament.Balanced => "平衡", _ => "自動"
    };

    internal static IEnumerable<ScenarioWorkshop.Entry> Entries(WorldState world, Policy policy, bool zh)
    {
        ScenarioWorkshop.Entry Row(string key, string title,
            params (string Field, string Zh, string En, int Initial, int Min, int Max)[] fields) =>
            new("Rules", "rules/bond/" + key, title, fields.Select(f =>
                new ScenarioWorkshop.Field(f.Field, f.Zh, f.En, f.Initial, f.Min, f.Max,
                    n => world.OfficerDecisionSettings[key + "/" + f.Field] = n)).ToArray());
        yield return Row("score", zh ? "人際決策上限" : "Bond decision limit",
            ("Limit", "正負修正上限", "Absolute cap", policy.Limit, 0, 50));
        foreach (var p in policy.Profiles)
            yield return Row("type/" + p.Type, (zh ? "人際性格　" : "Personality    ") + Label(p.Type, zh),
                ("Affection", "好感權重 %", "Affection %", p.Affection, 0, 100),
                ("Gratitude", "恩情權重 %", "Gratitude %", p.Gratitude, 0, 100),
                ("Grudge", "怨恨權重 %", "Grudge %", p.Grudge, 0, 100),
                ("Memory", "記憶權重 %", "Memory %", p.Memory, 0, 300));
        foreach (var (key, weight) in policy.Memories)
            yield return Row("memory/" + key, (zh ? "人物記憶　" : "Memory    ") + key,
                ("Weight", "記憶分數", "Memory points", weight, -100, 100));
        foreach (var (action, r) in policy.Reactions)
        {
            string name = action switch { Interaction.Free => "釋放", Interaction.Jail => "收押",
                Interaction.Hire => "登用", _ => "招降" };
            yield return Row("action/" + action, zh ? "人際反應　" + name : "Reaction    " + action,
                ("Affection", "好感增減", "Affection change", r.Affection, -200, 200),
                ("Gratitude", "恩情增減", "Gratitude change", r.Gratitude, -100, 100),
                ("Grudge", "怨恨增減", "Grudge change", r.Grudge, -100, 100));
        }
    }

    // A bond belongs to the candidate and the current ruler, never the faction or its envoy.
    internal static int Score(WorldState world, OfficerData officer, int factionId)
    {
        if (world.OfficerBonds.Count == 0 || StoryContent.Current.Rules.OfficerDecisions is not { } policy ||
            world.GetFaction(factionId) is not { RulerOfficerId: > 0 } faction) return 0;
        return Towards(world, officer, faction.RulerOfficerId, policy);
    }

    internal static int Towards(WorldState world, OfficerData officer, int target, Policy policy)
    {
        var bond = world.OfficerBonds.FirstOrDefault(b => b.From == officer.Id && b.To == target);
        if (bond == null) return 0;
        var p = policy.Resolve(officer);
        var settings = world.OfficerDecisionSettings;
        long Weight(string field, int fallback) => settings.GetValueOrDefault($"type/{p.Type}/{field}", fallback);
        long memory = bond.Memories.Distinct().Sum(key => (long)settings.GetValueOrDefault("memory/" + key + "/Weight",
            policy.Memories.GetValueOrDefault(key, OfficerRequests.MemoryWeight(key))));
        long weighted = bond.Affection * Weight("Affection", p.Affection) + bond.Gratitude * Weight("Gratitude", p.Gratitude) -
            bond.Grudge * Weight("Grudge", p.Grudge) + memory * Weight("Memory", p.Memory);
        int limit = Math.Clamp(settings.GetValueOrDefault("score/Limit", policy.Limit), 0, 50);
        return (int)Math.Clamp(Math.Round(weighted / 100.0, MidpointRounding.AwayFromZero), -limit, limit);
    }

    internal static string Advice(WorldState world, OfficerData officer, int factionId, LocalizationService t, bool captive)
    {
        if (StoryContent.Current.Rules.OfficerDecisions is not { } policy ||
            world.GetFaction(factionId) is not { } faction ||
            !world.OfficerBonds.Any(b => b.From == officer.Id && b.To == faction.RulerOfficerId)) return "";
        bool zh = t.IsTraditionalChinese;
        var pair = new StoryPair(officer.Id, faction.RulerOfficerId);
        string unit = captive ? (zh ? " 百分點（限幅前）" : " pp before cap") : (zh ? " 分" : " points");
        return $"\n{Label(policy.Resolve(officer).Type, zh)}  {Score(world, officer, factionId):+0;-0;0}{unit}  {pair.Describe(world, t)}";
    }

    internal static void Record(WorldState world, OfficerData officer, int factionId, Interaction action)
    {
        if (StoryContent.Current.Rules.OfficerDecisions is not { } policy ||
            !policy.Reactions.TryGetValue(action, out var effect) || world.GetFaction(factionId) is not { } faction) return;
        var pair = new StoryPair(officer.Id, faction.RulerOfficerId);
        if (!pair.Exists(world)) return;
        int Delta(string field, int fallback) => world.OfficerDecisionSettings.GetValueOrDefault($"action/{action}/{field}", fallback);
        bool changed = pair.Apply(world, new(StoryWrite.AddAffection, Value: Delta("Affection", effect.Affection)));
        changed |= pair.Apply(world, new(StoryWrite.AddGratitude, Value: Delta("Gratitude", effect.Gratitude)));
        changed |= pair.Apply(world, new(StoryWrite.AddGrudge, Value: Delta("Grudge", effect.Grudge)));
        if (effect.Remember != null) changed |= pair.Apply(world, new(StoryWrite.Remember, effect.Remember));
        if (changed && StoryEventRules.Events.Any(d => d.State?.Pairs.Contains(pair) == true))
            StoryEventRules.DialogueChanged(world);
    }
}
