using System;
using System.Linq;
using ThreeKingdom.Data;
using Chapter = ThreeKingdom.Core.StoryRules.Chapter;

namespace ThreeKingdom.Core;

internal static class LongzhongChronicle
{
    private const int Liang = 4;
    internal static bool Supports(string scenario, string id) => scenario == StoryContent.Fifth &&
        id is "lz_wolf" or "lz_mirror" or "lz_visits" or "lz_plan" or "lz_sand" or "lz_stream"
            or "lz_letter" or "lz_sons" or "lz_fleet" or "lz_ill" or "lz_maps";

    private static bool Ordered(WorldState w, string id) =>
        StoryEventRules.Decision(w, id) is { Status: StoryEventStatus.Accepted, ChoiceId: null };

    private static bool Rules(WorldState w, int side, int officer) =>
        w.GetFaction(side)?.RulerOfficerId == officer && StoryRules.Available(w, side, officer);

    private static bool CanJoin(WorldState w) =>
        w.GetOfficer(Liang) is { DisplacedRulerFactionId: 0 } scholar &&
        FreeOfficerMovement.IsFreeOfficer(w, scholar) &&
        !BattleCampaignService.IsOfficerCommitted(w, Liang) &&
        !w.PendingCommands.Any(cmd => cmd.Type == CommandType.HireOfficer && cmd.TargetOfficerId == Liang);

    private static string Visit(WorldState w)
    {
        if (StoryRules.Available(w, 1, Liang)) return "already";
        if (w.Factions.Any(f => StoryRules.Available(w, f.Id, Liang))) return "elsewhere";
        if (!CanJoin(w)) return "absent";
        if (Rules(w, 1, 1) && Ordered(w, "lz_first") && Ordered(w, "lz_second")) return "";
        if (Rules(w, 3, 41) && StoryRules.Available(w, 3, 57) && Ordered(w, "lz_boat")) return "wu";
        return "refused";
    }

    // Save the outcome before recruitment changes the answer from a third visit to "already serving".
    internal static void Settle(WorldState w, Chapter c, StoryProgress progress)
    {
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null ||
            !StoryContent.Current.Calendar.Any(s => s.Id == c.Id && s.Chronicle)) return;
        progress.ResolvedVariant = c.Variant;
        if (c.Id == "lz_visits" && c.Variant is "" or "wu" && CanJoin(w))
        {
            int side = c.Variant == "wu" ? 3 : 1;
            if (MainCityRules.FindMainCity(w, side) is not { } city) return;
            var scholar = w.GetOfficer(Liang)!;
            CommandResolver.RecruitFreeOfficerToCity(w, city, scholar, 75);
            scholar.Belongs = side.ToString();
            OfficerItemRules.TransferEquippedItemsToFaction(w, Liang, side);
            OfficerDecisions.Record(w, scholar, side, OfficerDecisions.Interaction.Hire);
        }
        if (c.Id == "lz_plan" && c.Variant is "" or "jing" && Ordered(w, "lz_store") &&
            MainCityRules.FindMainCity(w, 1) is { } home)
            home.Food += Math.Clamp(MarketRules.GetCapacity(home, MarketProductType.Food) - home.Food, 0, 200);
    }

    internal static Chapter? Resolve(WorldState w, Chapter c)
    {
        bool original = Rules(w, c.Faction, c.Speaker);
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null)
            return original ? c : null;
        var viewer = w.Factions.FirstOrDefault(f => f.IsPlayer);
        if (viewer == null) return null;
        string variant = StoryRules.Find(w, viewer.Id, c.Id)?.ResolvedVariant ?? (c.Id switch
        {
            "lz_wolf" when !original || w.GetCity(5)?.OwnerFactionId != 10 => "other",
            "lz_mirror" when w.Factions.Any(f => StoryRules.Available(w, f.Id, Liang)) => "away",
            "lz_mirror" when !CanJoin(w) => "quiet",
            "lz_visits" => Visit(w),
            "lz_sons" when !original || !StoryRules.Available(w, 6, 410) || !StoryRules.Available(w, 6, 216) => "local",
            "lz_sons" when Ordered(w, "lz_brothers") => "joint",
            "lz_ill" when w.GetOfficer(40)?.IsDead == true => "loss",
            "lz_ill" when !StoryRules.Available(w, 10, 40) => "away",
            "lz_ill" when Ordered(w, "lz_doctor") => "care",
            "lz_plan" when Rules(w, 3, 41) && StoryRules.Available(w, 3, Liang) => "wu",
            "lz_plan" when original && StoryRules.Available(w, 1, Liang) => w.GetCity(30)?.OwnerFactionId == 1 ? "jing" : "",
            "lz_plan" when w.Factions.Any(f => StoryRules.Available(w, f.Id, Liang)) => "other",
            "lz_plan" => "wait",
            _ => ""
        });
        int speakerSide = variant == "wu" ? 3 : c.Faction;
        var side = w.GetFaction(speakerSide);
        if (side == null || !StoryRules.Available(w, side.Id, side.RulerOfficerId)) side = viewer;
        if (!StoryRules.Available(w, side.Id, side.RulerOfficerId)) return null;
        var background = (c.Id, variant, c.Background) switch
        {
            ("lz_visits", "wu", StoryDialogue.Background.ThatchedCottage) => StoryDialogue.Background.Harbor,
            ("lz_plan", "wu", StoryDialogue.Background.ThatchedCottage) => StoryDialogue.Background.Council,
            _ => c.Background
        };
        return c with { Faction = side.Id, Speaker = side.RulerOfficerId, Variant = variant,
            Background = background, Illustration = variant.Length == 0 && original ? c.Illustration : 0 };
    }
}
