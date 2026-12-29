using System;
using System.Linq;
using ThreeKingdom.Data;
using Chapter = ThreeKingdom.Core.StoryRules.Chapter;

namespace ThreeKingdom.Core;

internal static class RedCliffsChronicle
{
    private const int Liu = 1, Sun = 3, Cao = 10;
    internal static bool Supports(string scenario, string id) => scenario == StoryContent.Sixth &&
        id is "cb_south" or "cb_slope" or "cb_pact" or "cb_fire" or "cb_jing" or
            "cb_pass" or "cb_shu" or "cb_ford" or "cb_han" or "cb_river" or
            "cb_sick" or "cb_seal" or "cb_child" or "cb_bridge" or "cb_debate" or
            "cb_arrows" or "cb_hualong" or "cb_zhou" or "cb_sand" or "cb_banquet" or
            "cb_ruxu" or "cb_pang" or "cb_wei" or "cb_lu" or "cb_grainroad" or
            "cb_ding" or "cb_flood" or "cb_end";

    private static bool Ordered(WorldState w, string id, string? choice = null) =>
        StoryEventRules.Decision(w, id) is { Status: StoryEventStatus.Accepted } entry && entry.ChoiceId == choice;

    private static bool Present(WorldState w, int side) => w.GetFaction(side) is { } f &&
        StoryRules.Available(w, side, f.RulerOfficerId);

    private static bool Ready(WorldState w, int side, int id) => StoryRules.Available(w, side, id) &&
        !BattleCampaignService.IsOfficerCommitted(w, id) && !OfficerAvailabilityRules.IsTravelingWithLogistics(w, id);

    private static bool Allied(WorldState w) =>
        w.GetDiplomacyRelation(Liu, Sun) is { Status: DiplomacyStatusType.Alliance, RemainingMonths: > 0 };

    private static bool CanAgree(WorldState w, int other) => Present(w, Sun) && Present(w, other) &&
        !w.ActiveBattleCampaigns.Any(b =>
            b.AttackerFactionId == Sun && b.DefenderFactionId == other ||
            b.AttackerFactionId == other && b.DefenderFactionId == Sun);

    private static string Council(WorldState w)
    {
        if (CanAgree(w, Liu) && (Allied(w) || Ordered(w, "cb_envoy") && Ordered(w, "cb_council"))) return "";
        if (!Allied(w) && CanAgree(w, Cao) && Ordered(w, "cb_council", "local") && Ordered(w, "cb_terms")) return "peace";
        return "split";
    }

    private static string Fire(WorldState w)
    {
        if (!Present(w, Sun) || !Present(w, Cao) || CommandDiplomacyRules.HasActiveDiplomacyBlock(w, Sun, Cao))
            return "quiet";
        if (!Allied(w) || !Present(w, Liu) || !Ordered(w, "cb_flame") ||
            !Ready(w, Sun, 44) || !Ready(w, Sun, 50)) return "cao";
        return Ordered(w, "cb_cable") ? "cut" : "";
    }

    private static void Pact(WorldState w, int other, DiplomacyStatusType status, int months)
    {
        var relation = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, Sun, other);
        if (relation.Status == DiplomacyStatusType.Alliance && relation.RemainingMonths > 0 &&
            status == DiplomacyStatusType.Truce) return;
        relation.Status = status;
        relation.RemainingMonths = Math.Max(months, relation.RemainingMonths);
        relation.LastUpdatedYear = w.Year;
        relation.LastUpdatedMonth = w.Month;
    }

    // Only a new calendar entry can change the campaign. Replays read its recorded branch.
    internal static void Settle(WorldState w, Chapter c, StoryProgress progress)
    {
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null ||
            !StoryContent.Current.Calendar.Any(s => s.Id == c.Id && s.Chronicle)) return;
        progress.ResolvedVariant = c.Variant;
        switch (c.Id, c.Variant)
        {
            case ("cb_pact", "") when Ordered(w, "cb_envoy") && Ordered(w, "cb_council"):
                Pact(w, Liu, DiplomacyStatusType.Alliance, 24);
                break;
            case ("cb_pact", "peace"):
                Pact(w, Cao, DiplomacyStatusType.Truce, 6);
                break;
            case ("cb_fire", ""):
                LoseFood(MainCityRules.FindMainCity(w, Cao), 400);
                break;
            case ("cb_fire", "cao"):
                LoseFood(MainCityRules.FindMainCity(w, Sun), 200);
                break;
            case ("cb_jing", "share"):
                Pact(w, Liu, DiplomacyStatusType.Alliance, 18);
                break;
            case ("cb_han", "liu") when Ordered(w, "cb_supply"):
                var city = w.GetCity(29)!;
                city.Food += Math.Clamp(MarketRules.GetCapacity(city, MarketProductType.Food) - city.Food, 0, 300);
                break;
            case ("cb_river", "wu"):
                LoseFood(w.GetCity(31), 300);
                break;
        }
        static void LoseFood(CityData? city, int amount)
        {
            if (city != null) city.Food = Math.Max(0, city.Food - amount);
        }
    }

    internal static Chapter? Resolve(WorldState w, Chapter c)
    {
        if (ChapterWorkshop.Find(c.Id) != null || StoryDialogue.ChapterPerformance(c.Id) != null)
            return Present(w, c.Faction) && w.GetFaction(c.Faction)?.RulerOfficerId == c.Speaker ? c : null;
        var viewer = w.Factions.FirstOrDefault(f => f.IsPlayer);
        if (viewer == null) return null;
        bool Holds(int city, int side) => w.GetCity(city)?.OwnerFactionId == side;
        bool Dead(int id) => w.GetOfficer(id)?.IsDead == true;
        string variant = StoryRules.Find(w, viewer.Id, c.Id)?.ResolvedVariant ?? (c.Id switch
        {
            "cb_south" when !Holds(30, 6) || w.GetFaction(6)?.RulerOfficerId != 141 || Dead(141) => "change",
            "cb_seal" when Dead(141) => "loss",
            "cb_slope" when Ordered(w, "cb_rescue") && Ready(w, Liu, 5) => "safe",
            "cb_pact" => Council(w),
            "cb_fire" => Fire(w),
            "cb_jing" when Allied(w) && Ordered(w, "cb_renew") && CanAgree(w, Liu) => "share",
            "cb_zhou" when Dead(44) => "loss",
            "cb_pass" when Ordered(w, "cb_horse") && Ready(w, 8, 6) && Ready(w, 12, 75) => "united",
            "cb_pang" when Dead(9) => "loss",
            "cb_shu" when Holds(36, Liu) => "liu",
            "cb_shu" when Holds(36, Sun) => "wu",
            "cb_ford" when !Ordered(w, "cb_plank") && Ready(w, Cao, 26) &&
                !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, Cao, Sun) => "liao",
            "cb_han" when Holds(29, Liu) => "liu",
            "cb_han" when Holds(29, Cao) => "cao",
            "cb_river" when Allied(w) && CanAgree(w, Liu) => "allies",
            "cb_river" when Holds(31, Liu) && Ordered(w, "cb_patrol") && Ready(w, Liu, 2) => "guan",
            "cb_river" when Holds(31, Liu) && Ordered(w, "cb_white") && Ready(w, Sun, 46) &&
                !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, Liu, Sun) => "wu",
            "cb_end" when Dead(2) => "loss",
            "cb_end" when Holds(31, Liu) && Ready(w, Liu, 2) => "safe",
            _ => ""
        });
        // StoryRules applies dedicated branch illustrations after resolving the speaker.
        // Never carry the default outcome into another route, including deputy narration.
        if (variant.Length != 0 || (c.Id is "cb_south" or "cb_shu" &&
            (w.GetFaction(c.Faction)?.RulerOfficerId != c.Speaker || !StoryRules.Available(w, c.Faction, c.Speaker))))
            c = c with { Illustration = 0 };
        int side = variant switch { "wu" => Sun, "cao" => Cao, _ => c.Faction };
        if (!Present(w, side)) side = viewer.Id;
        // A succession or capture can leave both courts without a speaker this month.
        if (!Present(w, side))
        {
            int deputy = viewer.OfficerIds.FirstOrDefault(id => Ready(w, viewer.Id, id));
            if (deputy > 0) return c with { Faction = viewer.Id, Speaker = deputy, Variant = variant };
            if (!w.Cities.Any(city => city.OwnerFactionId == viewer.Id)) return null;
            var witness = w.Factions.FirstOrDefault(f => Present(w, f.Id));
            if (witness == null) return null;
            side = witness.Id;
        }
        return c with { Faction = side, Speaker = w.GetFaction(side)!.RulerOfficerId, Variant = variant };
    }
}
