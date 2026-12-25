using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class OfficerRelationshipRules
{
    // Relationship keys in the source roster are names. Rebind after a rename
    // and again after the repository refreshes the source data on load.
    internal static void RebindName(WorldState world, OfficerData original, string name)
    {
        foreach (var officer in world.Officers)
        {
            var links = officer.RelationshipType;
            foreach (var key in links.Keys.Where(key =>
                key.Equals(original.NameZhHant, StringComparison.OrdinalIgnoreCase) ||
                key.Equals(original.Name, StringComparison.OrdinalIgnoreCase)).ToArray())
            {
                if (links.Remove(key, out var kind)) links[name] = kind;
            }
        }
    }

    public static int GetSuccessionRelationshipPriority(OfficerData? first, OfficerData? second)
    {
        return GetRelationshipType(first, second) switch
        {
            "family,blood" => 2,
            "family,non-blood" or "family" => 1,
            _ => 0
        };
    }

    public static bool HasFamilyRelationship(OfficerData? first, OfficerData? second)
    {
        return GetSuccessionRelationshipPriority(first, second) > 0;
    }

    internal static string? GetRelationshipType(OfficerData? first, OfficerData? second)
    {
        return FindRelationshipType(first, second) ?? FindRelationshipType(second, first);
    }

    private static string? FindRelationshipType(OfficerData? source, OfficerData? target)
    {
        if (source?.RelationshipType == null || target == null)
        {
            return null;
        }

        return source.RelationshipType
            .FirstOrDefault(relationship =>
            (relationship.Key.Equals(target.Name, StringComparison.OrdinalIgnoreCase) ||
             relationship.Key.Equals(target.NameZhHant, StringComparison.OrdinalIgnoreCase)))
            .Value?
            .Trim()
            .ToLowerInvariant();
    }
}
