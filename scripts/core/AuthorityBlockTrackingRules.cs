using System;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class AuthorityBlockTrackingRules
{
    internal static bool Record(CityData city, int year, int month, string planKey)
    {
        var current = (long)year * 12 + month;
        var previous = (long)city.AuthorityBlockedLastYear * 12 + city.AuthorityBlockedLastMonth;
        var samePlan = city.AuthorityBlockedOwnerFactionId == city.OwnerFactionId && city.AuthorityBlockedPlanKey == planKey;
        if (samePlan && current == previous) return false;
        if (!samePlan || previous != current - 1)
        {
            city.AuthorityBlockedMonths = 0;
            city.AuthorityBlockedNotified = false;
        }
        city.AuthorityBlockedMonths = Math.Min(2, Math.Max(0, city.AuthorityBlockedMonths) + 1);
        city.AuthorityBlockedLastYear = year;
        city.AuthorityBlockedLastMonth = month;
        city.AuthorityBlockedOwnerFactionId = city.OwnerFactionId;
        city.AuthorityBlockedPlanKey = planKey;
        if (city.AuthorityBlockedMonths < 2 || city.AuthorityBlockedNotified) return false;
        city.AuthorityBlockedNotified = true;
        return true;
    }

    // Internal affairs resolve before AdvanceMonth. Read the existing two-month
    // warning without incrementing its counter or issuing another monthly notice.
    internal static bool WasBlockedLastSettlement(CityData city, int year, int month) =>
        city.AuthorityBlockedNotified && city.AuthorityBlockedOwnerFactionId == city.OwnerFactionId &&
        (long)city.AuthorityBlockedLastYear * 12 + city.AuthorityBlockedLastMonth == (long)year * 12 + month - 1;

    internal static void Reset(CityData city)
    {
        city.AuthorityBlockedMonths = 0;
        city.AuthorityBlockedLastYear = -1;
        city.AuthorityBlockedLastMonth = -1;
        city.AuthorityBlockedOwnerFactionId = 0;
        city.AuthorityBlockedPlanKey = string.Empty;
        city.AuthorityBlockedNotified = false;
    }
}
