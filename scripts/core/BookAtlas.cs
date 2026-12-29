using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record AtlasCity(int Id, float X, float Y, string Zh, string En);
internal sealed record AtlasName(string Zh, string En);
internal sealed record BookAtlas(AtlasCity[] Cities, Dictionary<int, AtlasName> Rulers, Dictionary<int, string> Colors)
{
    internal static BookAtlas Capture(WorldState world, CampaignHistory history)
    {
        var ids = history.Months.Prepend(history.Opening).OfType<CampaignSnapshot>()
            .SelectMany(m => (m.Rulers?.Values.AsEnumerable() ?? []).Append(m.RulerId)).ToHashSet();
        return new(world.Cities.Select(c => new AtlasCity(c.Id, c.MapX, c.MapY,
                string.IsNullOrEmpty(c.NameZhHant) ? c.Name : c.NameZhHant,
                string.IsNullOrEmpty(c.NameEn) ? c.Name : c.NameEn)).ToArray(),
            world.Officers.Where(o => ids.Contains(o.Id)).ToDictionary(o => o.Id, o =>
                new AtlasName(string.IsNullOrEmpty(o.NameZhHant) ? o.Name : o.NameZhHant,
                    string.IsNullOrEmpty(o.Name) ? o.NameZhHant : o.Name)),
            world.Factions.Where(f => f.Id > 0).ToDictionary(f => f.Id, f => f.MapColorHex));
    }
}

internal sealed record AtlasFrame(CampaignSnapshot Snapshot, bool Opening)
{
    internal Dictionary<int, int> Counts { get; } = Snapshot.CityOwners.Values
        .GroupBy(id => Math.Max(0, id)).ToDictionary(g => g.Key, g => g.Count());
    internal int Realms => Counts.Count - (Counts.ContainsKey(0) ? 1 : 0);
    internal int Count(int side) => Counts.GetValueOrDefault(side);
}

internal sealed class AtlasPlayback
{
    internal readonly AtlasFrame[] Frames;
    internal readonly int[] Sides;
    internal int Index { get; private set; }
    internal bool Playing { get; private set; }
    private double _elapsed;

    internal AtlasPlayback(CampaignHistory? history)
    {
        var months = (history?.Months ?? []).Where(m => m is { Month: > 0, CityOwners.Count: > 0 })
            .GroupBy(m => m.Month).Select(g => g.Last()).OrderBy(m => m.Month)
            .Select(m => new AtlasFrame(m, false)).ToList();
        if (history?.Opening is { Month: > 0, CityOwners.Count: > 0 } start &&
            (months.Count == 0 || start.Month < months[0].Snapshot.Month ||
                start.Month == months[0].Snapshot.Month && Different(start, months[0].Snapshot)))
            months.Insert(0, new(start, true));
        Frames = months.ToArray();
        int player = Frames.FirstOrDefault()?.Snapshot.PlayerId ?? 0;
        Sides = Frames.SelectMany(f => f.Counts.Keys).Append(player).Where(id => id > 0).Distinct()
            .OrderByDescending(id => id == player).ThenByDescending(id => Frames.Max(f => f.Count(id)))
            .ThenBy(id => id).ToArray();
    }

    private static bool Different(CampaignSnapshot a, CampaignSnapshot b) =>
        a.RulerId != b.RulerId || a.CityOwners.Count != b.CityOwners.Count ||
        a.CityOwners.Any(p => !b.CityOwners.TryGetValue(p.Key, out int id) || p.Value != id);

    internal void Seek(int index)
    {
        Playing = false;
        _elapsed = 0;
        Index = Math.Clamp(index, 0, Math.Max(0, Frames.Length - 1));
    }

    internal void Toggle()
    {
        if (Frames.Length < 2) return;
        if (Index == Frames.Length - 1) Seek(0);
        Playing = !Playing;
    }

    internal bool Tick(double seconds, int speed)
    {
        if (!Playing) return false;
        _elapsed += seconds * speed;
        if (_elapsed < 1) return false;
        int step = (int)_elapsed;
        _elapsed -= step;
        Index = Math.Min(Frames.Length - 1, Index + step);
        if (Index == Frames.Length - 1) Playing = false;
        return true;
    }
}
