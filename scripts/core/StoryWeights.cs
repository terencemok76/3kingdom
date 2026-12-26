using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record StoryResult(string Id, string Label, [property: JsonRequired] bool Success, int Weight,
    StoryEventRules.Terms Effect, string? En = null)
{
    internal string Title(bool zh) => zh ? Label : En ?? Label;
}

internal sealed record StoryWeights(int Success, int Failure, StoryResult[] Results)
{
    internal const int Limit = 8;
    internal const int Maximum = 1000;
    internal const string Normal = "normal";
    internal static string Standard(bool won, bool zh) => won
        ? zh ? "普通成功" : "Normal success" : zh ? "普通失敗" : "Normal failure";

    internal bool Valid()
    {
        static bool Name(string? s) => !string.IsNullOrWhiteSpace(s) && s.Length <= 32 && !s.Any(char.IsControl);
        var ids = new HashSet<string> { Normal };
        var labels = new HashSet<string> { Standard(true, true), Standard(false, true) };
        var english = new HashSet<string> { Standard(true, false), Standard(false, false) };
        return Success is >= 1 and <= Maximum && Failure is >= 1 and <= Maximum &&
            Results is { Length: >= 1 and <= Limit } && Results.All(r => r != null &&
                Regex.IsMatch(r.Id ?? "", @"\A[A-Za-z0-9_]{1,48}\z") && ids.Add(r.Id!) &&
                Name(r.Label) && Name(r.Title(false)) && labels.Add(r.Label.Trim()) && english.Add(r.Title(false).Trim()) &&
                r.Weight is >= 1 and <= Maximum && StoryEventPolicy.Valid(r.Effect, null, false));
    }

    internal IEnumerable<StoryResult> Possible(int percent) => Results.Where(r => r.Success ? percent > 0 : percent < 100);
    internal int Base(bool success) => success ? Success : Failure;
    internal int Total(bool success) => Base(success) + Results.Where(r => r.Success == success).Sum(r => r.Weight);
    internal string Probability(int percent, bool success, int size) =>
        $"{(success ? percent : 100 - percent) * (double)size / Total(success):0.####}%";
    internal StoryResult? Pick(bool success, int ticket)
    {
        if (ticket < 1 || ticket > Total(success)) throw new ArgumentOutOfRangeException(nameof(ticket));
        ticket -= Base(success);
        if (ticket <= 0) return null;
        foreach (var r in Results)
            if (r.Success == success && (ticket -= r.Weight) <= 0) return r;
        throw new InvalidOperationException();
    }

    internal string Describe(int percent, bool zh, CityData? city = null)
    {
        var lines = new List<string>();
        foreach (bool success in new[] { true, false })
        {
            int start = 1;
            void Line(string label, int size, StoryEventRules.Terms? effect)
            {
                string delta = effect == null ? "" : "    " +
                    StoryEventPolicy.Describe(city == null ? effect : StoryEventPolicy.Offer(city, effect), zh);
                lines.Add($"{label}    {Probability(percent, success, size)}    [{start}–{start + size - 1}]{delta}");
                start += size;
            }
            Line(Standard(success, zh), Base(success), null);
            foreach (var r in Results.Where(r => r.Success == success)) Line(r.Title(zh), r.Weight, r.Effect);
        }
        return string.Join("\n", lines);
    }
}
