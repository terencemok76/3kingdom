using System;
using System.Linq;
using ThreeKingdom.Data;
using Chapter = ThreeKingdom.Core.StoryRules.Chapter;

namespace ThreeKingdom.Core;

internal static class ThreeKingdomsChronicle
{
    private const int Shu = 1, Wu = 3, South = 4, Wei = 10;
    internal static bool Supports(string scenario, string id) => scenario == StoryContent.Seventh &&
        id is "tk_throne" or "tk_camps" or "tk_trust" or "tk_south" or "tk_north" or
            "tk_star" or "tk_coup" or "tk_shu" or "tk_jin" or "tk_end" or
            "tk_funeral" or "tk_heirs" or "tk_claim" or "tk_ashes" or "tk_gates" or
            "tk_street" or "tk_jiang" or "tk_empty" or "tk_wu" or "tk_retreat" or
            "tk_east" or "tk_princes" or "tk_expeditions" or "tk_shouchun" or "tk_carriage" or
            "tk_revolt" or "tk_sheep" or "tk_dam" or "tk_fleet" or "tk_surrender";

    private static bool Ordered(WorldState w, string id, string? choice = null) =>
        StoryEventRules.Decision(w, id) is { Status: StoryEventStatus.Accepted } order && order.ChoiceId == choice;

    private static bool Present(WorldState w, int side) => w.GetFaction(side) is { } f &&
        StoryRules.Available(w, side, f.RulerOfficerId);

    private static bool Ready(WorldState w, int side, int actor) => StoryRules.Available(w, side, actor) &&
        !BattleCampaignService.IsOfficerCommitted(w, actor) && !OfficerAvailabilityRules.IsTravelingWithLogistics(w, actor);

    private static bool Opposed(WorldState w, int a, int b) => Present(w, a) && Present(w, b) &&
        !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, a, b);

    private static string Branch(WorldState w, int viewer, string id)
    {
        var court = w.ImperialCourt;
        bool Holds(int city, int side) => w.GetCity(city)?.OwnerFactionId == side;
        bool palace = court != null && Holds(court.SeatCityId, Wei) && Present(w, Wei);
        bool wei = court?.Emperor?.Id == "wei_court";
        bool sima = StoryRules.Find(w, viewer, "tk_coup")?.ResolvedVariant == "sima";
        switch (id)
        {
            case "tk_throne":
                if (court?.Emperor?.Id != "liu_xie") return "shift";
                return palace && w.GetFaction(Wei)?.RulerOfficerId == 22 && Ordered(w, "tk_seal") ? "" : "han";
            case "tk_claim":
                if (court?.Emperor?.Id == "liu_xie") return "han";
                return wei && Holds(36, Shu) && Present(w, Shu) && w.GetFaction(Shu)?.RulerOfficerId == 1 ? "shu" : "";
            case "tk_wu":
                return Holds(22, Wu) && Present(w, Wu) && w.GetFaction(Wu)?.RulerOfficerId == 41 ? "king" : "";
            case "tk_camps":
                if (!Opposed(w, Shu, Wu)) return "peace";
                if (Ordered(w, "tk_split")) return "liu";
                return Ordered(w, "tk_torch") && Ready(w, Wu, 47) ? "fire" : "";
            case "tk_trust":
                if (w.GetFaction(Shu)?.RulerOfficerId == 19 && Present(w, Shu)) return "shan";
                return w.GetOfficer(1)?.IsAliveIn(w.Year) == true ? "alive" : "";
            case "tk_south":
                return Ordered(w, "tk_salt") && Ordered(w, "tk_market") && Present(w, Shu) && Present(w, South) &&
                    Holds(36, Shu) && Holds(38, South) && !w.ActiveBattleCampaigns.Any(b =>
                        b.AttackerFactionId == Shu && b.DefenderFactionId == South ||
                        b.AttackerFactionId == South && b.DefenderFactionId == Shu) ? "trade" : "";
            case "tk_north": return Holds(26, Shu) && Ordered(w, "tk_gallery") ? "west" : "";
            case "tk_jiang": return StoryRules.Available(w, Shu, 8) ? "join" : "";
            case "tk_star":
                if (w.GetOfficer(4)?.IsDead == true) return "loss";
                return Ready(w, Shu, 4) ? "live" : "";
            case "tk_retreat": return Ordered(w, "tk_rolls") && Present(w, Shu) ? "plan" : "";
            case "tk_expeditions": return Ordered(w, "tk_tao") && Present(w, Shu) ? "harvest" : "";
            case "tk_dam": return Ordered(w, "tk_dike") && Ready(w, Wu, 116) ? "guard" : "";
            case "tk_fleet":
                if (!Opposed(w, Wu, Wei)) return "peace";
                return Ordered(w, "tk_ship") ? "cut" : "";
            case "tk_coup":
                if (!wei || !palace || !Holds(9, Wei)) return "";
                if (Ordered(w, "tk_keys")) return "cao";
                return Ordered(w, "tk_keys", "local") && (Ready(w, Wei, 33) ||
                    Ready(w, Wei, 34) || Ready(w, Wei, 35)) ? "sima" : "";
            case "tk_shu":
                if (Holds(36, Wei)) return "wei";
                if (!Holds(36, Shu)) return "";
                return Opposed(w, Shu, Wei) && Ordered(w, "tk_cliff") && Ready(w, Wei, 101) &&
                    !Ordered(w, "tk_beacon") ? "raid" : "hold";
            case "tk_jin":
                if (!wei) return "other";
                return palace && Holds(9, Wei) && sima && Ordered(w, "tk_mandate") ? "" : "wei";
            case "tk_end":
                int owner = w.Cities.First().OwnerFactionId;
                if (owner <= 0 || !w.Cities.All(c => c.OwnerFactionId == owner) || !Present(w, owner)) return "";
                return owner > 13 || w.GetOfficer(w.GetFaction(owner)!.RulerOfficerId)?.IsCustomRuler == true ? "new" : "one";
            default: return "";
        }
    }

    internal static Chapter? Resolve(WorldState w, Chapter c)
    {
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null)
            return Present(w, c.Faction) && w.GetFaction(c.Faction)?.RulerOfficerId == c.Speaker ? c : null;
        var viewer = w.Factions.FirstOrDefault(f => f.IsPlayer);
        if (viewer == null) return null;
        var saved = StoryRules.Find(w, viewer.Id, c.Id);
        var variant = saved?.ResolvedVariant ?? Branch(w, viewer.Id, c.Id);
        // Only the original route uses the default CG. StoryRules supplies variant art after binding.
        if (variant.Length != 0) c = c with { Illustration = 0 };
        if (c.Id == "tk_camps" && variant == "fire" && c.Background == StoryDialogue.Background.Battlefield)
            c = c with { Background = StoryDialogue.Background.BurningCamp };
        if (c.Id == "tk_trust" && variant == "shan" && c.Background == StoryDialogue.Background.Gate)
            c = c with { Background = StoryDialogue.Background.ThroneHall };
        if (c.Id == "tk_shu" && variant == "raid" && c.Background == StoryDialogue.Background.SiegeWall)
            c = c with { Background = StoryDialogue.Background.MountainRoad };
        int side = (c.Id, variant) switch
        {
            ("tk_end", "one" or "new") => saved?.UnifierFactionId ?? w.Cities.First().OwnerFactionId,
            ("tk_camps", "liu") => Shu,
            ("tk_shu", "wei") => Wei,
            ("tk_jiang", "join") => Shu,
            _ => c.Faction
        };
        if (!Present(w, side)) side = viewer.Id;
        if (!Present(w, side))
        {
            int deputy = viewer.OfficerIds.FirstOrDefault(id => Ready(w, viewer.Id, id));
            if (deputy > 0) return c with { Faction = viewer.Id, Speaker = deputy, Variant = variant };
            var witness = w.Factions.FirstOrDefault(f => Present(w, f.Id));
            if (witness == null) return null;
            side = witness.Id;
        }
        return c with { Faction = side, Speaker = w.GetFaction(side)!.RulerOfficerId, Variant = variant };
    }

    internal static void Settle(WorldState w, Chapter c, StoryProgress progress)
    {
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null ||
            !StoryContent.Current.Calendar.Any(s => s.Id == c.Id && s.Chronicle)) return;
        progress.ResolvedVariant = c.Variant;
        if (c.Id == "tk_end" && c.Variant is "one" or "new") progress.UnifierFactionId = c.Faction;
        void Grain(CityData? city, int amount)
        {
            if (city == null) return;
            int room = Math.Max(0, MarketRules.GetCapacity(city, MarketProductType.Food) - city.Food);
            city.Food += Math.Clamp(amount, -city.Food, room);
        }
        void Dynasty(string id, string zh, string en)
        {
            var court = w.ImperialCourt!;
            court.DynastyZhHant = zh + "朝廷";
            court.DynastyEn = en + " Imperial Court";
            court.Emperor = new(id, zh + "天子", "Emperor of " + en);
        }
        switch (c.Id, c.Variant)
        {
            case ("tk_throne", ""): Dynasty("wei_court", "魏", "Wei"); break;
            case ("tk_jin", ""): Dynasty("jin_court", "晉", "Jin"); break;
            case ("tk_camps", "fire"): Grain(MainCityRules.FindMainCity(w, Shu), -400); break;
            case ("tk_camps", "liu"): Grain(MainCityRules.FindMainCity(w, Shu), 200); break;
            case ("tk_south", "trade"):
                var pact = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, Shu, South);
                if (pact.Status != DiplomacyStatusType.Alliance || pact.RemainingMonths <= 0)
                {
                    pact.Status = DiplomacyStatusType.Truce;
                    pact.RemainingMonths = Math.Max(12, pact.RemainingMonths);
                    pact.LastUpdatedYear = w.Year;
                    pact.LastUpdatedMonth = w.Month;
                }
                Grain(w.GetCity(36), 150);
                Grain(w.GetCity(38), 150);
                break;
            case ("tk_north", "west"): Grain(w.GetCity(26), 350); break;
            case ("tk_retreat", "plan"): Grain(MainCityRules.FindMainCity(w, Shu), 200); break;
            case ("tk_expeditions", "harvest"): Grain(MainCityRules.FindMainCity(w, Shu), 250); break;
            case ("tk_shu", "raid"): Grain(w.GetCity(36), -350); break;
            case ("tk_dam", "guard"):
                Grain(MainCityRules.FindMainCity(w, Wu), 250); break;
            case ("tk_fleet", "cut"):
                Grain(MainCityRules.FindMainCity(w, Wu), -200); break;
        }
    }
}
