using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

[JsonConverter(typeof(JsonStringEnumConverter<StoryCheckKind>))]
internal enum StoryCheckKind { Variable, FlagOn, FlagOff, Accepted, Declined, Succeeded, Failed,
    Affection, Gratitude, Grudge, Remembers, NoMemory, Loyalty, Temperament, DiscontentMonths, Defected, ActionPersonality }
[JsonConverter(typeof(JsonStringEnumConverter<StoryWrite>))]
internal enum StoryWrite { Set, Add, FlagOn, FlagOff, AddAffection, AddGratitude, AddGrudge, Remember, Forget, AddLoyalty }
[JsonConverter(typeof(JsonStringEnumConverter<StoryWhen>))]
internal enum StoryWhen { Selected, Declined, Success, Failure }

internal sealed record StoryCheck([property: JsonRequired] StoryCheckKind Kind, string Key = "",
    StoryEventPolicy.Comparison Op = StoryEventPolicy.Comparison.AtLeast, int Value = 0, StoryPair? Pair = null, int Officer = 0, int Slot = 0)
{
    internal bool Personal => Kind >= StoryCheckKind.Loyalty;
    internal bool Numeric => Kind is StoryCheckKind.Variable or StoryCheckKind.Affection or StoryCheckKind.Gratitude or StoryCheckKind.Grudge
        or StoryCheckKind.Loyalty or StoryCheckKind.DiscontentMonths;
    internal bool Event => Kind is StoryCheckKind.Accepted or StoryCheckKind.Declined or StoryCheckKind.Succeeded or StoryCheckKind.Failed;
    internal bool Matches(WorldState world, StoryEventRecord? binding = null)
    {
        if (Personal)
        {
            int id = StoryStateRules.ResolveOfficer(Officer, Slot, binding);
            if (id <= 0 || world.GetOfficer(id) is not { } o) return false;
            return Kind switch {
                StoryCheckKind.Temperament => StoryContent.Current.Rules.OfficerDecisions?.Resolve(o).Type.ToString() == Key,
                StoryCheckKind.ActionPersonality => o.ActionPersonality.ToString() == Key,
                StoryCheckKind.Defected => o.LastDefectionFrom > 0,
                _ => StoryEventPolicy.Compare(Kind == StoryCheckKind.Loyalty ? o.Loyalty : o.DiscontentMonths, Op, Value)
            };
        }
        if (Pair != null) return Pair.Matches(world, this);
        if (Kind == StoryCheckKind.Variable)
            return StoryEventPolicy.Compare(world.StoryVariables.GetValueOrDefault(Key), Op, Value);
        if (!Event) return world.StoryFlags.Contains(Key) == (Kind == StoryCheckKind.FlagOn);
        var entry = StoryEventRules.Decision(world, Key);
        if (Kind == StoryCheckKind.Declined) return entry?.Status == StoryEventStatus.Declined;
        return entry?.Status == StoryEventStatus.Accepted &&
            (Kind == StoryCheckKind.Accepted || entry.OutcomeSuccess == (Kind == StoryCheckKind.Succeeded));
    }

    internal string Describe(bool zh) => StoryStateRules.Label(Kind, zh) + " " + Pair +
        (Personal ? StoryStateRules.ActorLabel(Officer, Slot, zh) + " " : "") +
        (Kind == StoryCheckKind.Temperament && Enum.TryParse<OfficerTemperament>(Key, out var type) ? OfficerDecisions.Label(type, zh) :
         Kind == StoryCheckKind.ActionPersonality && Enum.TryParse<OfficerActionPersonality>(Key, out var action) ? OfficerDecisions.Label(action, zh) : Key) +
        (Numeric ? $" {StoryEventPolicy.Symbol(Op)} {Value}" : "");
}

internal sealed record StoryChange([property: JsonRequired] StoryWrite Action, string Key = "", int Value = 0,
    StoryWhen When = StoryWhen.Selected, string? Result = null, StoryPair? Pair = null, int Officer = 0, int Slot = 0)
{
    internal int Actor(StoryEventRecord? entry) => StoryStateRules.ResolveOfficer(Officer, Slot, entry);
    internal bool Numeric => Action is StoryWrite.Set or StoryWrite.Add or StoryWrite.AddAffection or StoryWrite.AddGratitude or StoryWrite.AddGrudge or StoryWrite.AddLoyalty;
    internal bool Applies(StoryEventRecord e)
    {
        if (When == StoryWhen.Declined) return e.Status == StoryEventStatus.Declined;
        return e.Status == StoryEventStatus.Accepted && (Result == null || e.ResultId == Result) &&
            (When == StoryWhen.Selected || e.OutcomeSuccess == (When == StoryWhen.Success));
    }
}

internal sealed record StoryStateRules(StoryCheck[]? All = null, StoryCheck[]? Any = null, StoryChange[]? Changes = null)
{
    internal const int Limit = 8;
    internal static int ResolveOfficer(int id, int slot, StoryEventRecord? entry) =>
        slot == 0 ? id : StoryTargets.Binding(entry, slot)?.OfficerId ?? 0;
    internal static string ActorLabel(int id, int slot, bool zh) =>
        slot == 0 ? $"#{id}" : (zh ? $"對象武將 {slot}" : $"Target {slot}");
    internal IEnumerable<int> Officers => Checks.Where(c => c.Personal && c.Slot == 0).Select(c => c.Officer)
        .Concat((Changes ?? []).Where(c => c.Action == StoryWrite.AddLoyalty && c.Slot == 0).Select(c => c.Officer)).Distinct();
    internal IEnumerable<StoryPair> Pairs => Checks.Select(c => c.Pair).Concat((Changes ?? []).Select(c => c.Pair))
        .OfType<StoryPair>().Distinct();
    internal static bool KeyValid(string? key) => key != null && Regex.IsMatch(key, @"\A[\p{L}\p{Nd}_.-]{1,48}\z");
    internal bool HasAction => Changes?.Any(c => c != null && c.When != StoryWhen.Declined) == true;
    internal static IEnumerable<StoryStateRules> For(StoryEventRules.Definition d) =>
        (d.Choices ?? []).Select(c => c.State).Prepend(d.State).OfType<StoryStateRules>()
            .Concat((StoryWorkshop.Find(d.Key.EventId)?.Performance ??
                StoryContent.Current.Events.FirstOrDefault(a => a.Id == d.Key.EventId)?.Performance)?.States ?? []);
    internal IEnumerable<StoryCheck> Checks => (All ?? []).Concat(Any ?? []);
    internal static IEnumerable<StoryStateRules> ChapterStates() => StoryRules.Chapters.SelectMany(c =>
        StoryDialogue.ChapterPerformance(c.Id)?.States ?? []);
    internal static (string Key, bool Flag)[] Keys() => StoryEventRules.Events.SelectMany(For).Concat(ChapterStates())
        .SelectMany(s => s.Checks.Where(c => !c.Event && c.Pair == null && !c.Personal).Select(c => (c.Key, Flag: c.Kind != StoryCheckKind.Variable))
            .Concat((s.Changes ?? []).Where(c => c.Pair == null && c.Officer == 0 && c.Slot == 0).Select(c => (c.Key, Flag: c.Action is StoryWrite.FlagOn or StoryWrite.FlagOff))))
        .Distinct().OrderBy(k => k.Flag).ThenBy(k => k.Key, StringComparer.Ordinal).ToArray();
    internal bool Matches(WorldState world, StoryEventRecord? entry = null) => (All == null || All.All(c => c.Matches(world, entry))) &&
        (Any == null || Any.Length == 0 || Any.Any(c => c.Matches(world, entry)));

    internal bool Valid(StoryOdds? odds, bool choice, Func<string, bool> earlier, StoryTargets? targets = null)
    {
        bool Actor(int id, int slot) => slot == 0 ? id > 0 : id == 0 && slot is >= 1 and <= 4 &&
            targets?.Slot(slot) is { Officer: not StoryOfficer.None };
        bool Group(StoryCheck[]? checks) => checks == null || checks.Length <= Limit && checks.All(c =>
            c != null && Enum.IsDefined(c.Kind) && Enum.IsDefined(c.Op) &&
            (c.Personal ? c.Pair == null && Actor(c.Officer, c.Slot) && (c.Kind == StoryCheckKind.Temperament ?
                c.Key != nameof(OfficerTemperament.Auto) && Enum.GetNames<OfficerTemperament>().Contains(c.Key) :
                c.Kind == StoryCheckKind.ActionPersonality ? Enum.GetNames<OfficerActionPersonality>().Contains(c.Key) :
                c.Key == "" && (c.Kind != StoryCheckKind.Loyalty || c.Value is >= 0 and <= 100) &&
                (c.Kind != StoryCheckKind.DiscontentMonths || c.Value is >= 0 and <= 120)) :
            c.Officer == 0 && c.Slot == 0 && (c.Kind >= StoryCheckKind.Affection ? c.Pair is { Valid: true } &&
                (c.Numeric ? c.Key == "" : KeyValid(c.Key)) :
                c.Pair == null && (c.Event ? !string.IsNullOrWhiteSpace(c.Key) && earlier(c.Key) : KeyValid(c.Key)))));
        bool ValidChange(StoryChange c)
        {
            if (c == null || !Enum.IsDefined(c.Action) || !Enum.IsDefined(c.When)) return false;
            if (c.Action == StoryWrite.AddLoyalty)
            {
                if (!Actor(c.Officer, c.Slot) || c.Pair != null || c.Key != "" || c.Value is < -100 or > 100) return false;
            }
            else if (c.Officer != 0 || c.Slot != 0) return false;
            else if (c.Action >= StoryWrite.AddAffection)
            {
                if (c.Pair is not { Valid: true } || (c.Numeric ? c.Key != "" : !KeyValid(c.Key))) return false;
            }
            else if (c.Pair != null || !KeyValid(c.Key)) return false;
            if (c.When == StoryWhen.Declined) return !choice && c.Result == null;
            if (c.When == StoryWhen.Selected) return c.Result == null;
            if (odds == null) return false;
            return c.Result == null || odds.Weights is { } weights && (c.Result == StoryWeights.Normal ||
                weights.Results.Any(r => r.Id == c.Result && r.Success == (c.When == StoryWhen.Success)));
        }
        return Group(All) && Group(Any) && (Changes == null || Changes.Length <= Limit && Changes.All(ValidChange));
    }

    internal static void Validate(string id, StoryStateRules? state, StoryOdds? odds, StoryEventRules.Choice[]? choices,
        Func<string, bool> earlier, StoryTargets? targets = null)
    {
        if (state?.Valid(odds, false, earlier, targets) == false ||
            choices?.Any(c => c.State?.Valid(c.Odds, true, earlier, targets) == false) == true)
            throw new InvalidDataException(id + " / state");
    }

    internal bool Apply(WorldState world, StoryEventRecord? entry, StoryEventRecord? binding = null)
    {
        bool changed = false;
        foreach (var c in Changes ?? [])
        {
            if (entry == null ? c.When != StoryWhen.Selected : !c.Applies(entry)) continue;
            if (c.Pair != null) { changed |= c.Pair.Apply(world, c); continue; }
            switch (c.Action)
            {
                case StoryWrite.AddLoyalty:
                    int id = c.Actor(binding ?? entry);
                    if (id > 0 && world.GetOfficer(id) is { } officer)
                    {
                        int prior = officer.Loyalty;
                        officer.Loyalty = Math.Clamp(prior + c.Value, 0, 100);
                        changed |= officer.Loyalty != prior;
                    }
                    break;
                case StoryWrite.FlagOn: changed |= world.StoryFlags.Add(c.Key); break;
                case StoryWrite.FlagOff: changed |= world.StoryFlags.Remove(c.Key); break;
                default:
                    int old = world.StoryVariables.GetValueOrDefault(c.Key);
                    int value = c.Action == StoryWrite.Set ? c.Value :
                        (int)Math.Clamp((long)old + c.Value, int.MinValue, int.MaxValue);
                    world.StoryVariables[c.Key] = value;
                    changed |= old != value;
                    break;
            }
        }
        return changed;
    }

    internal static string Label(Enum kind, bool zh) => !zh ? kind.ToString() : kind switch
    {
        StoryCheckKind.Loyalty => "武將忠誠", StoryCheckKind.Temperament => "人際性格",
        StoryCheckKind.ActionPersonality => "行動性格",
        StoryCheckKind.DiscontentMonths => "離心月數", StoryCheckKind.Defected => "曾叛變",
        StoryWrite.AddLoyalty => "增減武將忠誠",
        StoryCheckKind.Affection => "好感度", StoryCheckKind.Gratitude => "恩情", StoryCheckKind.Grudge => "怨恨",
        StoryCheckKind.Remembers => "記得", StoryCheckKind.NoMemory => "沒有記憶",
        StoryWrite.AddAffection => "增減好感度", StoryWrite.AddGratitude => "增減恩情", StoryWrite.AddGrudge => "增減怨恨",
        StoryWrite.Remember => "記住", StoryWrite.Forget => "忘記",
        StoryCheckKind.Variable => "變數", StoryCheckKind.FlagOn or StoryWrite.FlagOn => "旗標開啟",
        StoryCheckKind.FlagOff or StoryWrite.FlagOff => "旗標關閉", StoryCheckKind.Accepted => "事件已接受",
        StoryCheckKind.Declined => "事件已拒絕", StoryCheckKind.Succeeded => "決策成功", StoryCheckKind.Failed => "決策失敗",
        StoryWrite.Set => "設定變數", StoryWrite.Add => "增減變數", StoryWhen.Selected => "選擇時",
        StoryWhen.Declined => "拒絕時", StoryWhen.Success => "成功時", StoryWhen.Failure => "失敗時",
        _ => kind.ToString()
    };

    internal string Describe(bool zh, WorldState? world = null, StoryEventRecord? binding = null)
    {
        var lines = new List<string>();
        void Checks(StoryCheck[]? checks, string prefix)
        {
            foreach (var c in checks ?? [])
            {
                string actual = world == null ? "" : c.Matches(world, binding) ? " ✓" : " ✗";
                if (world != null && c.Kind == StoryCheckKind.Variable) actual += $" ({world.StoryVariables.GetValueOrDefault(c.Key)})";
                lines.Add(prefix + " " + c.Describe(zh) + actual);
            }
        }
        Checks(All, zh ? "全部" : "AND");
        Checks(Any, zh ? "任一" : "OR");
        foreach (var c in Changes ?? [])
            lines.Add(Label(c.When, zh) + (c.Result == null ? "" : " " + c.Result) + " → " + Label(c.Action, zh) +
                " " + c.Pair + (c.Action == StoryWrite.AddLoyalty ? ActorLabel(c.Officer, c.Slot, zh) : c.Key) + (c.Numeric ? $" {c.Value}" : ""));
        return string.Join("\n", lines);
    }
}
