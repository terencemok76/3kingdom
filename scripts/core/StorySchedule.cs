using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// All lengths are in campaign months. Zero window means no closing date.
internal sealed record StorySchedule(bool Dynamic = false, int Delay = 0, int Interval = 0, int Limit = 0, int Window = 0)
{
    internal static int Date(StoryEventRecord e) => e.Year * 12 + e.Month - 1;
    internal static string Stamp(int date) => $"{date / 12}.{date % 12 + 1:00}";
    internal bool Valid() => Delay is >= 0 and <= 1200 && Interval is >= 0 and <= 1200 &&
        Limit is >= 0 and <= 1000 && Window is >= 0 and <= 1200 &&
        (Window == 0 || Delay < Window) && (Interval > 0 || Limit <= 1);

    internal bool Active(WorldState world, StoryEventRecord key)
    {
        int age = QuestRules.Date(world) - Date(key);
        return age >= 0 && (Window == 0 || age < Window);
    }

    internal StoryEventRecord? Last(WorldState world, StoryEventRecord key) =>
        world.StoryEvents.LastOrDefault(e => e.StoryId == key.StoryId && e.EventId == key.EventId);

    internal bool More(StoryEventRecord last) => Interval > 0 && (Limit == 0 || last.Occurrence < Limit);

    internal void Discover(WorldState world, StoryEventRecord key, Func<bool> matches, Action<StoryEventRecord> ready)
    {
        string id = key.EventId;
        int now = QuestRules.Date(world);
        if (!Active(world, key))
        {
            world.StoryTimers.Remove(id);
            return;
        }
        var last = Last(world, key);
        if (last != null)
        {
            world.StoryTimers.Remove(id);
            int elapsed = now - Date(last);
            if (!More(last) || elapsed < Interval || (!Dynamic && elapsed % Interval != 0) || !matches()) return;
        }
        else
        {
            if (world.StoryTimers.TryGetValue(id, out var timer) &&
                (timer.Source != key || timer.Due != timer.Started + Delay || timer.Started > now ||
                 timer.Started < Date(key) || !Dynamic && timer.Started != Date(key)))
            {
                world.StoryTimers.Remove(id);
                timer = null;
            }
            if (timer == null && !Dynamic && now != Date(key)) return;
            if (!matches())
            {
                world.StoryTimers.Remove(id);
                return;
            }
            if (timer == null && Delay > 0)
            {
                if (Window == 0 || now + Delay < Date(key) + Window)
                    world.StoryTimers[id] = new(key, now, now + Delay);
                return;
            }
            if (timer != null)
            {
                if (now < timer.Due) return;
                if (!Dynamic) world.StoryTimers.Remove(id);
                if (now > timer.Due && !Dynamic) return;
            }
        }
        ready(key with { Year = world.Year, Month = world.Month,
            OriginMonth = Date(key), Occurrence = (last?.Occurrence ?? 0) + 1 });
    }

    internal string Describe(bool zh)
    {
        string text = Dynamic ? zh ? "動態觸發" : "Dynamic" : zh ? "固定年月" : "Fixed";
        if (Delay > 0) text += zh ? $"　首次延遲 {Delay} 個月" : $"    Delay {Delay} mo";
        if (Interval > 0)
        {
            text += zh ? $"　間隔 {Interval} 個月" : $"    Interval {Interval} mo";
            text += Limit == 0 ? zh ? "　不限次數" : "    Unlimited" : zh ? $"　最多 {Limit} 次" : $"    Max {Limit}";
        }
        if (Window > 0) text += zh ? $"　有效期 {Window} 個月" : $"    Window {Window} mo";
        return text;
    }
}
