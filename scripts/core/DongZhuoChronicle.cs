using System.Linq;
using ThreeKingdom.Data;
using Chapter = ThreeKingdom.Core.StoryRules.Chapter;

namespace ThreeKingdom.Core;

internal static class DongZhuoChronicle
{
    internal static bool Supports(string scenario, string id) => scenario == StoryContent.Second &&
        id is "dz_mourning" or "dz_palace" or "dz_entry" or "dz_coalition" or "dz_fire" or "dz_split" or
            "dz_plot" or "dz_changan" or "dz_epilogue";

    private static bool Command(WorldState w, string id) =>
        StoryEventRules.Decision(w, id) is { Status: StoryEventStatus.Accepted, ChoiceId: null };

    private static bool Warlord(WorldState w, int faction, int actor) =>
        w.GetFaction(faction)?.RulerOfficerId == actor && StoryRules.Available(w, faction, actor);

    private static bool GatesSecure(WorldState w) =>
        w.GetCity(9)?.OwnerFactionId == 2 && Command(w, "dz_gate");

    // The imperial household moves only between friendly seats. City ownership, military
    // personnel and stores are never reassigned by the calendar.
    internal static void AdvanceCourt(WorldState w)
    {
        if (w.ImperialCourt is not { } court || StoryContent.Current.Scenario != w.StoryId) return;
        bool Scheduled(string id) => StoryRules.Chapters.Any(c => c.Id == id && c.Year == w.Year &&
            c.Month == w.Month && c.Scenario == w.StoryId);
        if (Scheduled("dz_mourning") && court.Emperor?.Id == "liu_hong")
            court.Emperor = new("liu_bian", "漢少帝 劉辯", "Emperor Shao · Liu Bian");
        if (Scheduled("dz_entry") && court.Emperor?.Id == "liu_bian" && court.SeatCityId == 9 &&
            w.GetCity(9)?.OwnerFactionId is 2 or 6 && !GatesSecure(w) && Warlord(w, 6, 62))
            court.Emperor = new("liu_xie", "漢獻帝 劉協", "Emperor Xian · Liu Xie");
        if (Scheduled("dz_fire") && court.SeatCityId == 9 && court.Emperor?.Id == "liu_xie" &&
            Command(w, "dz_chariot") && w.GetCity(9)?.OwnerFactionId == 2 && w.GetCity(10)?.OwnerFactionId == 2 &&
            !w.ActiveBattleCampaigns.Any(b => b.TargetCityId is 9 or 10))
            court.SeatCityId = 10;
    }

    internal static Chapter? Resolve(WorldState w, Chapter c)
    {
        bool original = Warlord(w, c.Faction, c.Speaker);
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null)
            return original ? c : null;
        bool west = w.ImperialCourt?.SeatCityId == 10;
        bool dong = Warlord(w, 6, 62);
        string variant = c.Id switch
        {
            "dz_palace" when GatesSecure(w) => "guarded",
            "dz_entry" when w.ImperialCourt?.Emperor?.Id != "liu_xie" => "retained",
            "dz_coalition" when !dong || !Warlord(w, 11, 63) => "council",
            "dz_fire" when !west => "stay",
            "dz_split" when Command(w, "dz_grain") => "stores",
            "dz_plot" when !dong || !StoryRules.Available(w, 2, 79) ||
                !w.Factions.Any(f => StoryRules.Available(w, f.Id, 61)) => "rumour",
            "dz_plot" when Command(w, "dz_watch") => "warned",
            "dz_changan" when !west => "east",
            "dz_epilogue" when w.GetCity(9)?.OwnerFactionId == 6 && dong => "dominant",
            "dz_epilogue" when w.ImperialCourt?.Emperor?.Id == "liu_bian" => "retained",
            "dz_epilogue" when !dong => "aftermath",
            _ => ""
        };
        var side = original && c.Id != "dz_epilogue" ? w.GetFaction(c.Faction) : w.Factions.FirstOrDefault(f => f.IsPlayer);
        if (side == null || !StoryRules.Available(w, side.Id, side.RulerOfficerId)) return null;
        // Alternate outcomes keep their neutral backdrop and cannot unlock the historical CG.
        return c with { Faction = side.Id, Speaker = side.RulerOfficerId, Variant = variant,
            Illustration = variant.Length == 0 ? c.Illustration : 0 };
    }
}
