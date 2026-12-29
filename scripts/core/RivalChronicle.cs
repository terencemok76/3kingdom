using System.Linq;
using ThreeKingdom.Data;
using Chapter = ThreeKingdom.Core.StoryRules.Chapter;

namespace ThreeKingdom.Core;

internal static class RivalChronicle
{
    internal static bool Supports(string scenario, string id) => scenario == StoryContent.Third &&
        id is "rw_xu" or "rw_yan" or "rw_river" or "rw_east" or "rw_xuclan" or
            "rw_crown" or "rw_gate" or "rw_north" or "rw_rivals" or "rw_seal" or
            "rw_friends" or "rw_rapids" or "rw_fields" or "rw_arrow" or "rw_wan" or
            "rw_hunger" or "rw_oars" or "rw_flood" or "rw_honey" or "rw_belt" or
            "rw_end";

    private static bool Ordered(WorldState world, string id) =>
        StoryEventRules.Decision(world, id) is { Status: StoryEventStatus.Accepted, ChoiceId: null };

    private static bool Rules(WorldState world, int side, int officer) =>
        world.GetFaction(side)?.RulerOfficerId == officer && StoryRules.Available(world, side, officer);

    internal static void AdvanceCourt(WorldState world)
    {
        if (StoryContent.Current.Scenario != world.StoryId ||
            world.ImperialCourt is not { Emperor.Id: "liu_xie" } court) return;
        bool Safe(int city, int side) => world.GetCity(city)?.OwnerFactionId == side &&
            !world.ActiveBattleCampaigns.Any(b => b.TargetCityId == city);
        foreach (var c in StoryRules.Chapters.Where(c => c.Year == world.Year && c.Month == world.Month))
        {
            if (c.Id == "rw_east" && court.SeatCityId == 10 && Ordered(world, "rw_road") &&
                Safe(10, 2) && Safe(9, 2)) court.SeatCityId = 9;
            else if (c.Id == "rw_xuclan" && court.SeatCityId == 9 && Ordered(world, "rw_escort") &&
                (Safe(9, 2) || Safe(9, 10)) && Safe(11, 10)) court.SeatCityId = 11;
        }
    }

    internal static Chapter? Resolve(WorldState w, Chapter c)
    {
        bool original = Rules(w, c.Faction, c.Speaker);
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null)
            return original ? c : null;
        bool Holds(int city, int side) => w.GetCity(city)?.OwnerFactionId == side;
        bool lu = Rules(w, 5, 61);
        bool north = Rules(w, 7, 65) && Holds(3, 7);
        int seat = w.ImperialCourt?.SeatCityId ?? 0;
        string variant = c.Id switch
        {
            "rw_yan" when !lu || !Holds(13, 5) || !StoryRules.Available(w, 5, 131) => "hold",
            "rw_river" when !original || !Ordered(w, "rw_sail") || !StoryRules.Available(w, 3, 44) => "delay",
            "rw_east" when seat != 9 => "stay",
            "rw_xuclan" when seat != 11 => "local",
            "rw_crown" when !original || !Holds(20, 12) || !Ordered(w, "rw_claim") => "wait",
            "rw_crown" when Ordered(w, "rw_recognise") && Holds(30, 6) => "backed",
            "rw_gate" when lu && Holds(17, 5) => "lu",
            "rw_north" when north && (Ordered(w, "rw_signals") || !Rules(w, 11, 63)) => "stand",
            "rw_rivals" when !original || !Rules(w, 11, 63) => "open",
            "rw_end" when lu && Holds(13, 5) && Holds(17, 5) => "lu",
            "rw_end" when north && Holds(5, 7) => "north",
            "rw_end" when seat == 11 && Holds(11, 10) => "han",
            _ => ""
        };
        var side = original && c.Id != "rw_end" ? w.GetFaction(c.Faction) : w.Factions.FirstOrDefault(f => f.IsPlayer);
        if (side == null || !StoryRules.Available(w, side.Id, side.RulerOfficerId)) return null;
        // The historical opening must agree with both the route and the people pictured.
        bool showArt = variant.Length == 0 && (c.Id switch
        {
            "rw_xu" or "rw_seal" => original,
            "rw_east" => w.ImperialCourt?.Emperor?.Id == "liu_xie",
            "rw_xuclan" => original && w.ImperialCourt?.Emperor?.Id == "liu_xie",
            _ => true
        });
        return c with { Faction = side.Id, Speaker = side.RulerOfficerId, Variant = variant,
            Illustration = showArt ? c.Illustration : 0 };
    }
}
