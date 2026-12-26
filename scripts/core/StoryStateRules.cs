using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

[JsonConverter(typeof(JsonStringEnumConverter<StoryCheckKind>))]
internal enum StoryCheckKind { Variable, FlagOn, FlagOff, Accepted, Declined, Succeeded, Failed }
[JsonConverter(typeof(JsonStringEnumConverter<StoryWrite>))]
internal enum StoryWrite { Set, Add, FlagOn, FlagOff }
[JsonConverter(typeof(JsonStringEnumConverter<StoryWhen>))]
internal enum StoryWhen { Selected, Declined, Success, Failure }

internal sealed record StoryCheck([property: JsonRequired] StoryCheckKind Kind, string Key,
    StoryEventPolicy.Comparison Op = StoryEventPolicy.Comparison.AtLeast, int Value = 0)
{
    internal bool Event => Kind is StoryCheckKind.Accepted or StoryCheckKind.Declined or StoryCheckKind.Succeeded or StoryCheckKind.Failed;
    internal bool Matches(WorldState world)
    {
        if (Kind == StoryCheckKind.Variable)
            return StoryEventPolicy.Compare(world.StoryVariables.GetValueOrDefault(Key), Op, Value);
        if (!Event) return world.StoryFlags.Contains(Key) == (Kind == StoryCheckKind.FlagOn);
        var entry = StoryEventRules.Decision(world, Key);
        if (Kind == StoryCheckKind.Declined) return entry?.Status == StoryEventStatus.Declined;
        return entry?.Status == StoryEventStatus.Accepted &&
            (Kind == StoryCheckKind.Accepted || entry.OutcomeSuccess == (Kind == StoryCheckKind.Succeeded));
    }

    internal string Describe(bool zh) => StoryStateRules.Label(Kind, zh) + " " + Key +
        (Kind == StoryCheckKind.Variable ? $" {StoryEventPolicy.Symbol(Op)} {Value}" : "");
}

internal sealed record StoryChange([property: JsonRequired] StoryWrite Action, string Key, int Value = 0,
    StoryWhen When = StoryWhen.Selected, string? Result = null)
{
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
        .SelectMany(s => s.Checks.Where(c => !c.Event).Select(c => (c.Key, Flag: c.Kind != StoryCheckKind.Variable))
            .Concat((s.Changes ?? []).Select(c => (c.Key, Flag: c.Action is StoryWrite.FlagOn or StoryWrite.FlagOff))))
        .Distinct().OrderBy(k => k.Flag).ThenBy(k => k.Key, StringComparer.Ordinal).ToArray();
    internal bool Matches(WorldState world) => (All == null || All.All(c => c.Matches(world))) &&
        (Any == null || Any.Length == 0 || Any.Any(c => c.Matches(world)));

    internal bool Valid(StoryOdds? odds, bool choice, Func<string, bool> earlier)
    {
        bool Group(StoryCheck[]? checks) => checks == null || checks.Length <= Limit && checks.All(c =>
            c != null && Enum.IsDefined(c.Kind) && Enum.IsDefined(c.Op) &&
            (c.Event ? !string.IsNullOrWhiteSpace(c.Key) && earlier(c.Key) : KeyValid(c.Key)));
        bool ValidChange(StoryChange c)
        {
            if (c == null || !KeyValid(c.Key) || !Enum.IsDefined(c.Action) || !Enum.IsDefined(c.When)) return false;
            if (c.When == StoryWhen.Declined) return !choice && c.Result == null;
            if (c.When == StoryWhen.Selected) return c.Result == null;
            if (odds == null) return false;
            return c.Result == null || odds.Weights is { } weights && (c.Result == StoryWeights.Normal ||
                weights.Results.Any(r => r.Id == c.Result && r.Success == (c.When == StoryWhen.Success)));
        }
        return Group(All) && Group(Any) && (Changes == null || Changes.Length <= Limit && Changes.All(ValidChange));
    }

    internal static void Validate(string id, StoryStateRules? state, StoryOdds? odds, StoryEventRules.Choice[]? choices,
        Func<string, bool> earlier)
    {
        if (state?.Valid(odds, false, earlier) == false ||
            choices?.Any(c => c.State?.Valid(c.Odds, true, earlier) == false) == true)
            throw new InvalidDataException(id + " / state");
    }

    internal bool Apply(WorldState world, StoryEventRecord? entry)
    {
        bool changed = false;
        foreach (var c in Changes ?? [])
        {
            if (entry == null ? c.When != StoryWhen.Selected : !c.Applies(entry)) continue;
            switch (c.Action)
            {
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
        StoryCheckKind.Variable => "變數", StoryCheckKind.FlagOn or StoryWrite.FlagOn => "旗標開啟",
        StoryCheckKind.FlagOff or StoryWrite.FlagOff => "旗標關閉", StoryCheckKind.Accepted => "事件已接受",
        StoryCheckKind.Declined => "事件已拒絕", StoryCheckKind.Succeeded => "決策成功", StoryCheckKind.Failed => "決策失敗",
        StoryWrite.Set => "設定變數", StoryWrite.Add => "增減變數", StoryWhen.Selected => "選擇時",
        StoryWhen.Declined => "拒絕時", StoryWhen.Success => "成功時", StoryWhen.Failure => "失敗時",
        _ => kind.ToString()
    };

    internal string Describe(bool zh, WorldState? world = null)
    {
        var lines = new List<string>();
        void Checks(StoryCheck[]? checks, string prefix)
        {
            foreach (var c in checks ?? [])
            {
                string actual = world == null ? "" : c.Matches(world) ? " ✓" : " ✗";
                if (world != null && c.Kind == StoryCheckKind.Variable) actual += $" ({world.StoryVariables.GetValueOrDefault(c.Key)})";
                lines.Add(prefix + " " + c.Describe(zh) + actual);
            }
        }
        Checks(All, zh ? "全部" : "AND");
        Checks(Any, zh ? "任一" : "OR");
        foreach (var c in Changes ?? [])
            lines.Add(Label(c.When, zh) + (c.Result == null ? "" : " " + c.Result) + " → " + Label(c.Action, zh) +
                " " + c.Key + (c.Action is StoryWrite.Set or StoryWrite.Add ? $" {c.Value}" : ""));
        return string.Join("\n", lines);
    }
}
