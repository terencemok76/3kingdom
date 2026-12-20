using System;
using System.Collections.Generic;
using Godot;

namespace ThreeKingdom.Battle;

internal static class BattleAiStrategicPathfinder
{
    internal static int FindLength(Vector2I source, Vector2I objective,
        Func<Vector2I, bool> passable, Func<Vector2I, IEnumerable<Vector2I>> neighbors)
    {
        if (!passable(source) || !passable(objective))
            return int.MaxValue;

        return Walk(new[] { source }, objective, passable, neighbors).GetValueOrDefault(objective, int.MaxValue);
    }

    // A single reverse search gives the distance from every allied unit to its nearest approach.
    internal static Dictionary<Vector2I, int> Walk(IEnumerable<Vector2I> starts, Vector2I? stop,
        Func<Vector2I, bool> passable, Func<Vector2I, IEnumerable<Vector2I>> neighbors)
    {
        var distances = new Dictionary<Vector2I, int>();
        var frontier = new Queue<Vector2I>();
        foreach (var start in starts)
            if (passable(start) && distances.TryAdd(start, 0)) frontier.Enqueue(start);
        while (frontier.Count > 0)
        {
            var current = frontier.Dequeue();
            if (current == stop) break;
            foreach (var neighbor in neighbors(current))
            {
                if (!distances.ContainsKey(neighbor) && passable(neighbor))
                {
                    distances[neighbor] = distances[current] + 1;
                    frontier.Enqueue(neighbor);
                }
            }
        }
        return distances;
    }
}
