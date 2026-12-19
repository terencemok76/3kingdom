using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

internal static class DiplomacyUiHelpers
{
    public static string GetActionLocaleKey(DiplomacyActionType actionType)
    {
        return actionType switch
        {
            DiplomacyActionType.Alliance => "command.diplomacy.alliance",
            DiplomacyActionType.Truce => "command.diplomacy.truce",
            DiplomacyActionType.Gift => "command.diplomacy.gift",
            DiplomacyActionType.Demand => "command.diplomacy.demand",
            DiplomacyActionType.BreakPact => "command.diplomacy.break_pact",
            DiplomacyActionType.Surrender => "command.diplomacy.surrender",
            DiplomacyActionType.InviteJointAttack => "ui.campaign.invite_action",
            _ => "command.diplomacy.alliance"
        };
    }

    public static string BuildDemandResourceSummary(LocalizationService? localization, int gold, int food, int horses, GameLanguage? language = null)
    {
        if (localization == null)
        {
            return string.Empty;
        }

        var parts = new List<string>();
        if (gold > 0)
        {
            parts.Add($"{localization.TForLanguage(language ?? localization.CurrentLanguage, "ui.gold")} {gold}");
        }

        if (food > 0)
        {
            parts.Add($"{localization.TForLanguage(language ?? localization.CurrentLanguage, "ui.food")} {food}");
        }

        if (horses > 0)
        {
            parts.Add($"{localization.TForLanguage(language ?? localization.CurrentLanguage, "ui.horse")} {horses}");
        }

        return parts.Count == 0 ? "-" : string.Join(" / ", parts);
    }

    public static List<int> GetAvailableOfficerIds(TurnManager? turnManager, CityData? selectedCity)
    {
        if (selectedCity == null || turnManager?.World == null)
        {
            return new List<int>();
        }

        return selectedCity.OfficerIds
            .Select(id => turnManager.World.GetOfficer(id))
            .Where(officer =>
                officer != null &&
                officer.Id != turnManager.World.GetFaction(selectedCity.OwnerFactionId)?.RulerOfficerId &&
                officer.CaptiveFactionId <= 0 && (officer.DeathYear <= 0 || turnManager.World.Year <= officer.DeathYear) &&
                !BattleCampaignService.IsOfficerCommitted(turnManager.World, officer.Id) &&
                !OfficerAvailabilityRules.IsTravelingWithLogistics(turnManager.World, officer.Id) &&
                !turnManager.World.InternalAffairsSchedules.Any(schedule => schedule.State == InternalAffairsScheduleState.Active && schedule.OfficerId == officer.Id) &&
                !(officer.LastAssignedYear == turnManager.World.Year &&
                  officer.LastAssignedMonth == turnManager.World.Month))
            .Select(officer => officer!.Id)
            .ToList();
    }
}
