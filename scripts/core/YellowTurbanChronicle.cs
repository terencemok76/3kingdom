using System;
using System.Linq;
using ThreeKingdom.Data;
using Chapter = ThreeKingdom.Core.StoryRules.Chapter;

namespace ThreeKingdom.Core;

// These are reports about the live campaign. A historical date never transfers a city,
// imprisons an officer or overrides the campaign's succession rules.
internal static class YellowTurbanChronicle
{
    internal const string Illness = "zhang_illness";
    internal const string Reckoning = "turban_reckoning";
    internal static bool Supports(string scenario, string id) =>
        scenario == "yellow_turban_rebellion" && id is "volunteers" or "changshe" or "lu_zhi" or
            "dong_zhuo" or Illness or "guangzong" or "remnants" or "honors" or
            "liangzhou" or "zhang_chun" or "governors" or "western_garden" or Reckoning;

    internal static Chapter? Resolve(WorldState w, Chapter c)
    {
        const int han = 2, yellow = 4, luoyang = 9, ye = 5;
        bool Holds(int side) => w.Cities.Any(city => city.OwnerFactionId == side);
        bool Available(int side, int actor) => StoryRules.Available(w, side, actor);
        bool Accepted(string id) => StoryEventRules.Decision(w, id)?.Status == StoryEventStatus.Accepted;
        int Ruler(int side) => w.GetFaction(side)?.RulerOfficerId ?? 0;
        bool rebels = Holds(yellow);
        bool court = Holds(han);
        int capital = w.GetCity(luoyang)?.OwnerFactionId ?? 0;
        bool breach = capital == yellow;
        bool present = Available(c.Faction, c.Speaker);
        var edit = ChapterWorkshop.Find(c.Id);
        Chapter? Report(int side, int actor, string variant = "", bool neutralArt = false)
        {
            if (!Available(side, actor)) return null;
            // A custom script may explicitly name its original actor.
            if (edit != null || StoryDialogue.ChapterPerformance(c.Id) != null)
                return present && !neutralArt ? c : null;
            return c with { Faction = side, Speaker = actor, Variant = variant,
                Illustration = neutralArt ? 0 : c.Illustration };
        }

        if (c.Id == Reckoning && w.Factions.FirstOrDefault(f => f.IsPlayer) is { } viewer)
        {
            string ending = breach ? "capital" : !court || capital != han ? "divided" : !rebels ? "peace" : "";
            return Report(viewer.Id, viewer.RulerOfficerId, ending);
        }
        // Frontier dispatches continue after the rebellion. A displaced court cannot issue capital orders.
        if (c.Id is "liangzhou" or "zhang_chun" or "governors" or "western_garden")
        {
            bool atCourt = court && capital == han && Available(han, Ruler(han));
            int side = atCourt ? han : w.Factions.FirstOrDefault(f => f.IsPlayer)?.Id ?? 0;
            if (side == 0) return null;
            bool alternate = !atCourt && c.Id is "governors" or "western_garden";
            return Report(side, Ruler(side), alternate ? "local" : "", alternate);
        }
        if (!rebels && c.Id is not ("remnants" or "honors")) return null;
        switch (c.Id)
        {
            case "volunteers":
                return present ? c : Report(c.Faction, Ruler(c.Faction), "watch", true);
            case "changshe":
                if (!court || breach) return null;
                if (!present) return Report(han, Available(han, 130) ? 130 : Ruler(han), "relief", true);
                return Report(han, c.Speaker, Accepted("luoyang_guard") ? "guarded" : "");
            case "lu_zhi":
                if (!court || capital != han) return null;
                return present ? c : Report(han, Ruler(han), "inquiry", true);
            case "dong_zhuo":
                if (!court || capital != han) return null;
                return present && Ruler(c.Faction) == c.Speaker ? c : Report(han, Ruler(han), "local", true);
            case Illness:
                return present && Ruler(yellow) == c.Speaker ? c :
                    Report(yellow, Ruler(yellow), "successor", true);
            case "guangzong":
                if (breach) return Report(yellow, Ruler(yellow), "capital", true);
                if (!court) return Report(yellow, Ruler(yellow), "withdrawal", true);
                int order = StoryRules.Find(w, yellow, Illness)?.Replies?.FirstOrDefault()?.Option ?? 0;
                if (order is >= 1 and <= 3)
                    return Report(yellow, Ruler(yellow), order switch { 1 => "medicine", 2 => "seal", _ => "march" });
                return Report(han, present ? c.Speaker : Ruler(han), present ? "" : "reserve", !present);
            case "remnants":
                if (!rebels) return Report(han, Ruler(han), "disarmed", true);
                if (breach) return Report(yellow, Ruler(yellow), "gates", true);
                bool granary = w.GetCity(ye)?.OwnerFactionId == yellow && Accepted("ye_relief");
                return Report(yellow, Ruler(yellow), granary ? "grain" : "");
            case "honors":
                if (breach || !court) return Report(yellow, Ruler(yellow), breach ? "new_court" : "vacuum", true);
                if (capital != han) return Report(han, Ruler(han), "exile", true);
                return Report(han, Ruler(han), rebels ? "unfinished" : "", !present || Ruler(han) != c.Speaker);
            default: return null;
        }
    }

    internal static readonly string[] Orders = { "physician", "seal", "march" };

    internal static StoryDialogue.Scene OfferOrders(WorldState world, Chapter chapter,
        LocalizationService text, StoryDialogue.Scene scene)
    {
        if (chapter.Id != Illness || chapter.Variant != "" || chapter.Speaker != 66 || scene.Lines.Length != 2 ||
            world.GetFaction(4)?.IsPlayer != true || ChapterWorkshop.Find(chapter.Id) != null ||
            !StoryContent.Current.Chapters.Any(c => c.Id == chapter.Id && c.Chronicle)) return scene;

        // StoryRules.Finish persists the selected reply. The October report reads it once,
        // so rewinding the presentation cannot grant a second reward or mutate the map.
        var jumps = Orders.Select(id => new StoryJump(text.T("chronicle.order." + id), 0)).ToArray();
        var script = new StoryPerformance([new(scene.Lines[0].Text), new(scene.Lines[1].Text, Choices: jumps)]);
        var last = scene.Lines[1] with { Direction = new(false, false, false, null, null, null, null,
            jumps.Select(j => new StoryPath(j.Label, 0)).ToArray()) };
        return scene with { Lines = [scene.Lines[0], last], OrderAtEnd = true,
            Start = () => new StoryConversation(script, world, null, null, text.IsTraditionalChinese) };
    }
}
