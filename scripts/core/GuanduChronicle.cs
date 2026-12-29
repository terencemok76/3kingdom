using System;
using System.Linq;
using ThreeKingdom.Data;
using Chapter = ThreeKingdom.Core.StoryRules.Chapter;

namespace ThreeKingdom.Core;

internal static class GuanduChronicle
{
    internal static bool Supports(string scenario, string id) => scenario == StoryContent.Fourth &&
        id is "gd_call" or "gd_ford" or "gd_wu" or "gd_line" or "gd_fire" or
            "gd_heirs" or "gd_ye" or "gd_realm" or "gd_yan" or "gd_ride" or
            "gd_map" or "gd_drum" or "gd_cang" or "gd_guest" or "gd_letters" or
            "gd_guo" or "gd_canal" or "gd_nanpi" or "gd_mount" or "gd_end";

    private static bool Ordered(WorldState world, string id) =>
        StoryEventRules.Decision(world, id) is { Status: StoryEventStatus.Accepted, ChoiceId: null };

    private static bool Rules(WorldState world, int side, int officer) =>
        world.GetFaction(side)?.RulerOfficerId == officer && StoryRules.Available(world, side, officer);

    // Commit consequences only on the first unlock. Preview, pending scenes and replay are read-only.
    internal static void Settle(WorldState w, Chapter c)
    {
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null ||
            !StoryContent.Current.Calendar.Any(s => s.Id == c.Id && s.Chronicle)) return;
        if (c.Id == "gd_fire" && c.Variant == "" && w.GetCity(5) is { OwnerFactionId: 11 } depot)
            depot.Food = Math.Max(0, depot.Food - 300);
        if (c.Id == "gd_wu" && Ordered(w, "gd_seal")) Handover(3, 42, 41);
        if (c.Id == "gd_heirs" && Ordered(w, "gd_transfer")) Handover(11, 63, 213);

        void Handover(int side, int previous, int heir)
        {
            if (!Rules(w, side, previous) || w.GetPendingSuccession(side) != null ||
                BattleCampaignService.IsOfficerCommitted(w, previous) ||
                w.GetFaction(side) is not { } owner || w.GetOfficer(heir) is not { } next ||
                w.GetCity(next.CityId)?.OwnerFactionId != side ||
                !OfficerSuccessionAndPrefectRules.GetSuccessionCandidates(w, owner, w.GetOfficer(previous)).Contains(heir))
                return;
            OfficerAppointmentRules.RemoveAppointment(next, OfficerAppointmentRules.Chancellor);
            TurnManager.ApplyFactionSuccessor(w, owner, next);
            FactionMissions.OnSuccession(w, owner, previous, "story");
            StoryEventRules.ResumeSuccession(w, side);
        }
    }

    internal static Chapter? Resolve(WorldState w, Chapter c)
    {
        bool original = Rules(w, c.Faction, c.Speaker);
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null)
            return original ? c : null;
        int Owner(int city) => w.GetCity(city)?.OwnerFactionId ?? 0;
        bool front = Owner(11) == 10 && Owner(5) == 11;
        string variant = c.Id switch
        {
            "gd_call" when !original || !Rules(w, 10, 21) => "other",
            "gd_ford" when front && Ordered(w, "gd_decoy") => "feint",
            "gd_wu" when Rules(w, 3, 42) => "ce",
            "gd_wu" when !Rules(w, 3, 41) => "other",
            "gd_line" when !front => "broken",
            "gd_line" when w.GetCity(11)!.Food < 500 => "empty",
            "gd_fire" when !front || !Ordered(w, "gd_raid") => "hold",
            "gd_fire" when Ordered(w, "gd_watch") => "guard",
            "gd_heirs" when Rules(w, 11, 213) && Ordered(w, "gd_transfer") => "peace",
            "gd_heirs" when !original || !StoryRules.Available(w, 11, 213) ||
                !StoryRules.Available(w, 11, 215) || Owner(5) != 11 || Owner(6) != 11 => "other",
            "gd_ye" when Owner(5) == 10 => "cao",
            "gd_ye" when Owner(5) != 11 => "other",
            "gd_ye" when Ordered(w, "gd_dyke") => "dry",
            "gd_realm" when Owner(5) == 10 && Owner(6) == 10 && Owner(11) == 10 => "cao",
            "gd_realm" when Owner(5) == 11 && Owner(6) == 11 => "yuan",
            "gd_end" when Owner(5) > 0 && Owner(5) == Owner(11) => "united",
            _ => ""
        };
        var side = c.Id == "gd_end" ? null : w.GetFaction(c.Faction);
        if (side == null || !StoryRules.Available(w, side.Id, side.RulerOfficerId))
            side = w.Factions.FirstOrDefault(f => f.IsPlayer);
        if (side == null || !StoryRules.Available(w, side.Id, side.RulerOfficerId)) return null;
        // A successful handover changes the speaker, so use the resolved route for Sun Quan.
        bool showArt = variant.Length == 0 && (c.Id switch
        {
            "gd_call" => StoryRules.Available(w, 11, 271),
            "gd_line" => original,
            _ => true
        });
        return c with { Faction = side.Id, Speaker = side.RulerOfficerId, Variant = variant,
            Illustration = showArt ? c.Illustration : 0 };
    }
}
