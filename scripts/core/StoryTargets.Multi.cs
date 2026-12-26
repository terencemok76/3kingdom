using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record StoryImpact(int Slot, StoryWhen When = StoryWhen.Success, string? Choice = null,
    string? Result = null, int Loyalty = 0, int Relation = 0, int Popularity = 0, int Defense = 0)
{
    internal bool Applies(StoryEventRecord e) => Choice == e.ChoiceId && (Result == null || Result == e.ResultId) &&
        (When == StoryWhen.Declined ? e.Status == StoryEventStatus.Declined :
        e.Status == StoryEventStatus.Accepted && (When == StoryWhen.Selected ||
            (e.OutcomeSuccess != false) == (When == StoryWhen.Success)));

    internal string Describe(bool zh)
    {
        string Add(int n, string label) => n == 0 ? "" : $" {label}{n:+0;-0}";
        return $"#{Slot} " + StoryStateRules.Label(When, zh) + (Result == null ? "" : " " + Result) +
            Add(Loyalty, zh ? "忠誠" : "Loyalty") + Add(Relation, zh ? "關係" : "Relations") +
            Add(Popularity, zh ? "民忠" : "Popularity") + Add(Defense, zh ? "城防" : "Defense");
    }
}

internal sealed partial record StoryTargets
{
    internal const int MaxSlots = 4, MaxEffects = 16;
    internal bool UsesMemory => City == StoryCity.Remembered || Officer == StoryOfficer.Remembered || Faction == StoryFaction.Remembered;
    internal StoryTargets? Slot(int n) => n == 1 ? this : n > 1 && n <= (Extra?.Length ?? 0) + 1 ? Extra![n - 2] : null;
    internal IEnumerable<StoryTargets> Slots => (Extra ?? []).Prepend(this);

    internal static StoryTargetBinding? Binding(StoryEventRecord? e, int n) => e == null ? null :
        n == 1 ? new(e.CityId, e.TargetOfficerId, e.TargetFactionId, e.TargetLoyalty, e.TargetRelation) :
        n > 1 && n <= (e.ExtraTargets?.Length ?? 0) + 1 ? e.ExtraTargets![n - 2] : null;

    internal bool HasEffectFor(string? choice) =>
        choice == null && Slots.Any(s => s != null && (s.LoyaltyDelta != 0 || s.RelationDelta != 0)) ||
        Effects?.Any(x => x != null && x.Choice == choice && x.When != StoryWhen.Declined) == true;

    internal bool Beneficial(string? choice) =>
        choice == null && Slots.Any(s => s.LoyaltyDelta > 0 || s.RelationDelta > 0) ||
        Effects?.Any(x => x.Choice == choice && x.When is StoryWhen.Success or StoryWhen.Selected &&
            (x.Loyalty > 0 || x.Relation > 0 || x.Popularity > 0 || x.Defense > 0)) == true;

    internal bool Valid() => ValidSlot() && (Extra == null || Extra.Length < MaxSlots &&
        Extra.All(s => s is { Extra: null, Effects: null } && s.ValidSlot())) &&
        (Effects == null || Effects.Length <= MaxEffects && Effects.All(x => x != null && Enum.IsDefined(x.When) &&
            Slot(x.Slot) is { } s && (x.Loyalty == 0 || s.Officer != StoryOfficer.None) &&
            (x.Relation == 0 || s.Faction != StoryFaction.None) &&
            x.Loyalty is >= -100 and <= 100 && x.Relation is >= -100 and <= 100 &&
            x.Popularity is >= -100 and <= 100 && x.Defense is >= -100 and <= 100 &&
            (x.Loyalty != 0 || x.Relation != 0 || x.Popularity != 0 || x.Defense != 0)));

    internal bool ValidLinks(StoryOdds? odds, StoryEventRules.Choice[]? choices, Func<string, int, StoryTargets?> earlier)
    {
        foreach (var s in Slots.Where(s => s.UsesMemory))
        {
            var original = earlier(s.FromEvent!, s.FromSlot);
            if (original == null || s.Officer == StoryOfficer.Remembered && original.Officer == StoryOfficer.None ||
                s.Faction == StoryFaction.Remembered && original.Faction == StoryFaction.None) return false;
        }
        foreach (var x in Effects ?? [])
        {
            var option = choices?.FirstOrDefault(c => c.Id == x.Choice);
            if (x.Choice != null && (option == null || x.When == StoryWhen.Declined)) return false;
            var roll = option == null ? odds : option.Odds;
            if (x.When == StoryWhen.Failure && roll == null) return false;
            if (x.Result != null && (x.When is StoryWhen.Selected or StoryWhen.Declined ||
                roll?.Weights is not { } weights || x.Result != StoryWeights.Normal &&
                !weights.Results.Any(r => r.Id == x.Result && r.Success == (x.When == StoryWhen.Success)))) return false;
        }
        return true;
    }

    internal StoryEventRecord? Bind(WorldState w, StoryEventRecord key, StoryEventPolicy.Conditions? conditions)
    {
        var picks = new List<StoryTargetBinding>();
        foreach (var slot in Slots)
        {
            if (slot.Pick(w, key, picks.Count == 0 ? conditions : null, picks) is not { } pick) return null;
            picks.Add(pick);
        }
        var first = picks[0];
        return key with { SourceCityId = key.CityId, CityId = first.CityId, TargetOfficerId = first.OfficerId,
            TargetFactionId = first.FactionId, TargetLoyalty = first.Loyalty, TargetRelation = first.Relation,
            ExtraTargets = picks.Count > 1 ? picks.Skip(1).ToArray() : null };
    }

    internal bool ValidBinding(WorldState w, StoryEventRecord e)
    {
        if ((Extra?.Length ?? 0) != (e.ExtraTargets?.Length ?? 0)) return false;
        int index = 0;
        foreach (var slot in Slots)
        {
            if (Binding(e, ++index) is not { } pick || w.GetCity(pick.CityId) is not { } city ||
                city.OwnerFactionId != e.FactionId ||
                slot.Officer != StoryOfficer.None && (pick.OfficerId is not int id || w.GetOfficer(id) is not { } o ||
                    !slot.Available(w, e, city, o)) ||
                slot.Faction != StoryFaction.None && (pick.FactionId is not int f || !slot.Foreign(w, e.FactionId, f))) return false;
        }
        return true;
    }

    // Compute all deltas for a slot before clamping. Eligibility of every slot was checked by Offer.
    internal void Apply(WorldState w, StoryEventRecord e)
    {
        var changes = new List<StoryTargetDelta>();
        bool primary = e.Status == StoryEventStatus.Accepted && e.ChoiceId == null && e.OutcomeSuccess != false;
        int i = 0;
        foreach (var slot in Slots)
        {
            var pick = Binding(e, ++i)!;
            var effects = (Effects ?? []).Where(x => x.Slot == i && x.Applies(e)).ToArray();
            int loyalty = (primary ? slot.LoyaltyDelta : 0) + effects.Sum(x => x.Loyalty);
            int relation = (primary ? slot.RelationDelta : 0) + effects.Sum(x => x.Relation);
            int popularity = effects.Sum(x => x.Popularity), defense = effects.Sum(x => x.Defense);
            if (loyalty == 0 && relation == 0 && popularity == 0 && defense == 0) continue;
            if (loyalty != 0 && w.GetOfficer(pick.OfficerId!.Value) is { } o)
            {
                loyalty = Math.Clamp(o.Loyalty + loyalty, 0, 100) - o.Loyalty;
                o.Loyalty += loyalty;
            }
            if (relation != 0)
            {
                var r = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, e.FactionId, pick.FactionId!.Value);
                relation = Math.Clamp(r.RelationScore + relation, -100, 100) - r.RelationScore;
                r.RelationScore += relation;
            }
            var city = w.GetCity(pick.CityId)!;
            popularity = Math.Clamp(city.Loyalty + popularity, 0, 100) - city.Loyalty;
            defense = Math.Clamp(city.Defense + defense, 0, 100) - city.Defense;
            city.Loyalty += popularity;
            city.Defense += defense;
            if (i == 1) { e.OfficerLoyaltyChange = loyalty; e.RelationChange = relation; }
            changes.Add(new(i, loyalty, relation, popularity, defense));
        }
        if (changes.Count > 0) e.TargetChanges = changes.ToArray();
    }

    internal string Describe(bool zh) => string.Join("    ", Slots.Select((s, i) =>
        (Extra?.Length > 0 ? $"#{i + 1} " : "") + s.DescribeSlot(zh) +
        (s.FromEvent == null ? "" : $" ← {s.FromEvent} #{s.FromSlot}"))) +
        (Effects?.Length > 0 ? (zh ? "    進階效果 " : "    Effects ") + Effects.Length : "");

    internal string EffectsText(string? choice, bool zh) => string.Join("    ", (Effects ?? [])
        .Where(x => x.Choice == choice).Select(x => x.Describe(zh)));

    internal static string Summary(WorldState w, StoryEventRecord e, LocalizationService t, StoryTargets? rule = null)
    {
        var lines = new List<string>();
        for (int i = 1; i <= MaxSlots && Binding(e, i) is { } target; i++)
        {
            var actual = e.TargetChanges?.FirstOrDefault(x => x.Slot == i);
            if (actual == null && i == 1) actual = new(1, e.OfficerLoyaltyChange, e.RelationChange, 0, 0);
            lines.Add((e.ExtraTargets?.Length > 0 ? $"#{i} " : "") + SlotSummary(w, target, t, rule?.Slot(i), actual));
        }
        if (rule?.EffectsText(null, t.IsTraditionalChinese) is { Length: > 0 } effects) lines.Add(effects);
        return string.Join("\n", lines);
    }
}
