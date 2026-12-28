using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Bonds are directional. The viewer and the subject keep their IDs across faction changes.
internal sealed record StoryPair(int From, int To)
{
    internal bool Valid => From > 0 && To > 0 && From != To;
    internal bool Exists(WorldState world) => Valid && world.GetOfficer(From) != null && world.GetOfficer(To) != null;
    public override string ToString() => $"#{From} → #{To} ";

    private OfficerBond Read(WorldState world) => world.OfficerBonds.FirstOrDefault(b => b.From == From && b.To == To)
        ?? new(From, To, 0, 0, 0, []);

    internal bool Matches(WorldState world, StoryCheck test)
    {
        if (!Exists(world)) return false;
        var b = Read(world);
        return test.Kind switch
        {
            StoryCheckKind.Remembers => b.Memories.Contains(test.Key),
            StoryCheckKind.NoMemory => !b.Memories.Contains(test.Key),
            StoryCheckKind.Affection => StoryEventPolicy.Compare(b.Affection, test.Op, test.Value),
            StoryCheckKind.Gratitude => StoryEventPolicy.Compare(b.Gratitude, test.Op, test.Value),
            StoryCheckKind.Grudge => StoryEventPolicy.Compare(b.Grudge, test.Op, test.Value),
            _ => false
        };
    }

    internal bool Apply(WorldState world, StoryChange change)
    {
        if (!Exists(world)) return false;
        var b = Read(world);
        int Add(int value, int min = 0) => (int)Math.Clamp((long)value + change.Value, min, 100);
        var next = change.Action switch
        {
            StoryWrite.AddAffection => b with { Affection = Add(b.Affection, -100) },
            StoryWrite.AddGratitude => b with { Gratitude = Add(b.Gratitude) },
            StoryWrite.AddGrudge => b with { Grudge = Add(b.Grudge) },
            StoryWrite.Remember when !b.Memories.Contains(change.Key) => b with { Memories = [..b.Memories, change.Key] },
            StoryWrite.Forget when b.Memories.Contains(change.Key) =>
                b with { Memories = b.Memories.Where(k => k != change.Key).ToArray() },
            _ => b
        };
        if (b == next) return false;
        world.OfficerBonds.Remove(b);
        if (next.Affection != 0 || next.Gratitude != 0 || next.Grudge != 0 || next.Memories.Length != 0)
            world.OfficerBonds.Add(next);
        return true;
    }

    internal string Describe(WorldState world, LocalizationService t)
    {
        string Name(int id) => world.GetOfficer(id) is { } o ? t.GetOfficerName(o) : "#" + id;
        var b = Read(world);
        var text = Name(From) + " → " + Name(To) + (t.IsTraditionalChinese ?
            $"　好感 {b.Affection}　恩情 {b.Gratitude}　怨恨 {b.Grudge}" :
            $"    Affection {b.Affection}    Gratitude {b.Gratitude}    Grudge {b.Grudge}");
        return b.Memories.Length == 0 ? text : text + (t.IsTraditionalChinese ? "　記憶 " : "    Memories ") +
            string.Join(" / ", b.Memories.Select(key => OfficerRequests.MemoryName(key, t.IsTraditionalChinese)));
    }
}
