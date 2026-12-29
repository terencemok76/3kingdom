using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class OfficerSuccessionAndPrefectRules
{
    internal static void UpdateFactionName(FactionData faction, OfficerData successor)
    {
        var zh = string.IsNullOrWhiteSpace(successor.NameZhHant) ? successor.Name : successor.NameZhHant;
        var en = string.IsNullOrWhiteSpace(successor.Name) ? successor.NameZhHant : successor.Name;
        if (!string.IsNullOrWhiteSpace(zh)) faction.NameZhHant = zh;
        if (!string.IsNullOrWhiteSpace(en)) faction.NameEn = en;
    }

    public static List<int> GetSuccessionCandidates(WorldState world, FactionData faction, OfficerData? previousRuler)
    {
        return faction.OfficerIds.Distinct().Select(world.GetOfficer)
            .Where(officer => officer != null && officer.Id != previousRuler?.Id && CanInherit(world, faction, officer))
            .OrderByDescending(officer => OfficerRelationshipRules.GetSuccessionRelationshipPriority(previousRuler, officer))
            .ThenByDescending(officer => officer!.Leadership + officer.Intelligence + officer.Politics + officer.Charm)
            .ThenByDescending(officer => officer!.Loyalty)
            .ThenBy(officer => officer!.Id)
            .Select(officer => officer!.Id).ToList();
    }

    internal static bool CanInherit(WorldState w, FactionData faction, OfficerData o) =>
        faction.OfficerIds.Contains(o.Id) && o.CaptiveFactionId <= 0 && FreeOfficerMovement.IsOldEnough(w, o) &&
        !BattleCampaignService.IsOfficerCommitted(w, o.Id) && !OfficerAvailabilityRules.IsTravelingWithLogistics(w, o.Id);

    internal static List<int> ReplacementCandidates(WorldState w, FactionData f, OfficerData? previous)
    {
        var list = GetSuccessionCandidates(w, f, previous);
        if (list.Count == 0 && LocalOfficerIntake.Emergency(w, f) is { } deputy) list.Add(deputy.Id);
        return list;
    }

    // A siege or recent emergency can prevent a local appointment. Keep the lineage
    // while an otherwise eligible officer is away, without releasing a unit early.
    internal static bool TryDeferSuccession(WorldState w, FactionData f, OfficerData? previous)
    {
        if (previous == null || !LocalOfficerIntake.Enabled(w) || f.RulerOfficerId > 0 ||
            !w.Cities.Any(c => c.OwnerFactionId == f.Id) ||
            !f.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>().Any(o => o.Id != previous.Id &&
                o.CaptiveFactionId <= 0 && FreeOfficerMovement.IsOldEnough(w, o))) return false;
        f.VacatedByOfficerId = previous.Id;
        return true;
    }

    internal static void ResumeVacancies(WorldState w)
    {
        foreach (var f in w.Factions.Where(f => f.VacatedByOfficerId > 0))
        {
            int previous = f.VacatedByOfficerId;
            f.VacatedByOfficerId = 0;
            if (f.RulerOfficerId > 0 || w.GetPendingSuccession(f.Id) != null || f.SurrenderedToFactionId > 0 ||
                !w.Cities.Any(c => c.OwnerFactionId == f.Id)) continue;
            var predecessor = w.GetOfficer(previous);
            var choices = ReplacementCandidates(w, f, predecessor);
            if (choices.Count == 0) { f.VacatedByOfficerId = previous; continue; }
            if (f.IsPlayer)
            {
                w.PendingSuccessionRecords.Add(new WorldState.PendingSuccessionData
                {
                    FactionId = f.Id, PreviousRulerOfficerId = previous, CandidateOfficerIds = choices,
                    TriggeredByCapture = predecessor?.CaptiveFactionId > 0
                });
            }
            else TurnManager.ApplyFactionSuccessor(w, f, w.GetOfficer(choices[0])!);
        }
    }

    public static bool IsOfficerAlive(WorldState world, OfficerData? officer) =>
        officer != null && officer.IsAliveIn(world.Year);

    public static bool IsEligibleAutoPrefectCandidate(WorldState world, CityData city, FactionData faction, OfficerData officer) =>
        officer.CityId == city.Id && city.OfficerIds.Contains(officer.Id) && faction.OfficerIds.Contains(officer.Id) &&
        !world.Factions.Any(item => item.RulerOfficerId == officer.Id) && IsOfficerAlive(world, officer);

    public static OfficerData? GetBestAutoPrefectCandidate(WorldState world, CityData city, FactionData faction) =>
        city.OfficerIds.Select(world.GetOfficer)
            .Where(officer => officer != null && IsEligibleAutoPrefectCandidate(world, city, faction, officer))
            .OrderByDescending(officer => ScoreAutoPrefectCandidate(officer!))
            .ThenByDescending(officer => officer!.Loyalty)
            .ThenBy(officer => officer!.Id).FirstOrDefault();

    private static int ScoreAutoPrefectCandidate(OfficerData officer) =>
        officer.Politics * 3 + officer.Intelligence * 2 + officer.Charm + officer.Leadership +
        officer.FarmRank * 15 + officer.CommercialRank * 15 + officer.DefendRank * 10 +
        officer.DisasterPreventionRank * 10 + officer.ConstructionRank * 10;
}
