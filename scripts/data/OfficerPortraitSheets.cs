using System.Collections.Generic;

namespace ThreeKingdom.Data;

internal static class OfficerPortraitSheets
{
    internal static IEnumerable<(string SheetPath, string MappingPath)> All()
    {
        for (int i = 1; i <= 22; i++)
        {
            yield return ($"res://assets/portrait/team{i}.png", $"res://data/person/person_image_{i}.json");
            // The original ninth atlas contains only twelve assigned characters.
            if (i == 9)
                yield return ("res://assets/portrait/team9b.png", "res://data/person/person_image_9b.json");
        }
    }
}
