using System;
using System.Collections.Generic;

namespace ThreeKingdom.Battle;

internal static class BattleOfficerPortraitCatalog
{
    // Standalone battle scenes have no campaign roster. Use the same IDs
    // as the campaign so changing atlas regions never changes the speaker.
    private static readonly Dictionary<string, int> StandaloneIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Xiahou Yuan"] = 25,
        ["Zhang He"] = 28,
        ["Dong Zhuo"] = 62,
        ["Li Jue"] = 72,
        ["Guo Si"] = 73,
        ["Cao Hong"] = 108,
        ["Cao Chun"] = 172,
    };

    internal static bool TryGetId(string officerName, out int id) =>
        StandaloneIds.TryGetValue(officerName, out id);
}
