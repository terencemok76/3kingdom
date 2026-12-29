using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryDialogue
{
    internal sealed record Line(int OfficerId, string Speaker, string Text, StoryDirection? Direction = null,
        int AudioLine = 0, string? Alternate = null, string? Artwork = null);

    private static string? Alternate(LocalizationService text, string key, string original)
    {
        // Don't pair an unsaved editor draft or a substituted value with stale narration.
        if (text.T(key) != original) return null;
        string other = text.TForLanguage(text.IsTraditionalChinese ? GameLanguage.English : GameLanguage.TraditionalChinese, key);
        return other == key || other.Contains('{') ? null : other;
    }
    internal enum Background
    {
        Palace, Council, CommandTent, Street, Gate, Farmland, MountainRoad, Battlefield,
        NightCamp, Altar, Prison, Bedchamber,
        Warships, Yangtze, Harbor, ThatchedCottage, SnowPass, ForestAmbush,
        SiegeWall, Granary, BurningCamp, SouthernStockade, ThroneHall, Mausoleum
    }

    internal static string BackgroundPath(Background background) => "res://assets/story/backgrounds/" + (background switch
    {
        Background.Palace => "bg01_palace",
        Background.Council => "bg02_council",
        Background.CommandTent => "bg03_command_tent",
        Background.Street => "bg04_street",
        Background.Gate => "bg05_gate",
        Background.Farmland => "bg06_farmland",
        Background.MountainRoad => "bg07_mountain_road",
        Background.Battlefield => "bg08_battlefield",
        Background.NightCamp => "bg09_night_camp",
        Background.Altar => "bg10_altar",
        Background.Prison => "bg11_prison",
        Background.Bedchamber => "bg12_bedchamber",
        Background.Warships => "bg13_warships",
        Background.Yangtze => "bg14_yangtze",
        Background.Harbor => "bg15_harbor",
        Background.ThatchedCottage => "bg16_thatched_cottage",
        Background.SnowPass => "bg17_snow_pass",
        Background.ForestAmbush => "bg18_forest_ambush",
        Background.SiegeWall => "bg19_siege_wall",
        Background.Granary => "bg20_granary",
        Background.BurningCamp => "bg21_burning_camp",
        Background.SouthernStockade => "bg22_southern_stockade",
        Background.ThroneHall => "bg23_throne_hall",
        Background.Mausoleum => "bg24_mausoleum",
        _ => throw new System.ArgumentOutOfRangeException(nameof(background))
    }) + ".png";

    internal static readonly string[] Illustrations =
    {
        "res://assets/story/cg/cg01_proclamation.png",
        "res://assets/story/cg/cg02_uprising.png",
        "res://assets/story/cg/cg03_three_armies.png",
        "res://assets/story/cg/cg04_volunteers.png",
        "res://assets/story/cg/cg05_changshe.png",
        "res://assets/story/cg/cg06_lu_zhi.png",
        "res://assets/story/cg/cg07_dong_zhuo.png",
        "res://assets/story/cg/cg08_illness.png",
        "res://assets/story/cg/cg09_guangzong.png",
        "res://assets/story/cg/cg10_honors.png",
        "res://assets/story/cg/cg11_dz_mourning.png",
        "res://assets/story/cg/cg12_dz_palace.png",
        "res://assets/story/cg/cg13_dz_entry.png",
        "res://assets/story/cg/cg14_dz_coalition.png",
        "res://assets/story/cg/cg15_dz_pass.png",
        "res://assets/story/cg/cg16_dz_fire.png",
        "res://assets/story/cg/cg17_dz_seal.png",
        "res://assets/story/cg/cg18_dz_split.png",
        "res://assets/story/cg/cg19_dz_plot.png",
        "res://assets/story/cg/cg20_dz_changan.png",
        "res://assets/story/cg/cg21_rw_xu.png",
        "res://assets/story/cg/cg22_rw_yan.png",
        "res://assets/story/cg/cg23_rw_seal.png",
        "res://assets/story/cg/cg24_rw_river.png",
        "res://assets/story/cg/cg25_rw_east.png",
        "res://assets/story/cg/cg26_rw_xuclan.png",
        "res://assets/story/cg/cg27_rw_crown.png",
        "res://assets/story/cg/cg28_rw_gate.png",
        "res://assets/story/cg/cg29_rw_north.png",
        "res://assets/story/cg/cg30_rw_rivals.png",
        "res://assets/story/cg/cg31_gd_call.png",
        "res://assets/story/cg/cg32_gd_ford.png",
        "res://assets/story/cg/cg33_gd_yan.png",
        "res://assets/story/cg/cg34_gd_wu.png",
        "res://assets/story/cg/cg35_gd_line.png",
        "res://assets/story/cg/cg36_gd_fire.png",
        "res://assets/story/cg/cg37_gd_cang.png",
        "res://assets/story/cg/cg38_gd_heirs.png",
        "res://assets/story/cg/cg39_gd_ye.png",
        "res://assets/story/cg/cg40_gd_realm.png",
        "res://assets/story/cg/cg41_lz_wolf.png",
        "res://assets/story/cg/cg42_lz_mirror.png",
        "res://assets/story/cg/cg43_lz_second.png",
        "res://assets/story/cg/cg44_lz_visits.png",
        "res://assets/story/cg/cg45_lz_wu.png",
        "res://assets/story/cg/cg46_lz_plan.png",
        "res://assets/story/cg/cg47_cb_south.png",
        "res://assets/story/cg/cg48_cb_slope.png",
        "res://assets/story/cg/cg49_cb_rescue.png",
        "res://assets/story/cg/cg50_cb_pact.png",
        "res://assets/story/cg/cg51_cb_arrows.png",
        "res://assets/story/cg/cg52_cb_fire.png",
        "res://assets/story/cg/cg53_cb_cut.png",
        "res://assets/story/cg/cg54_cb_jing.png",
        "res://assets/story/cg/cg55_cb_pass.png",
        "res://assets/story/cg/cg56_cb_shu.png",
        "res://assets/story/cg/cg57_cb_ford.png",
        "res://assets/story/cg/cg58_cb_han.png",
        "res://assets/story/cg/cg59_cb_flood.png",
        "res://assets/story/cg/cg60_cb_white.png",
        "res://assets/story/cg/cg61_tk_throne.png",
        "res://assets/story/cg/cg62_tk_claim.png",
        "res://assets/story/cg/cg63_tk_camps.png",
        "res://assets/story/cg/cg64_tk_trust.png",
        "res://assets/story/cg/cg65_tk_south.png",
        "res://assets/story/cg/cg66_tk_north.png",
        "res://assets/story/cg/cg67_tk_wu.png",
        "res://assets/story/cg/cg68_tk_star.png",
        "res://assets/story/cg/cg69_tk_coup.png",
        "res://assets/story/cg/cg70_tk_shu.png",
        "res://assets/story/cg/cg71_tk_jin.png",
        "res://assets/story/cg/cg72_tk_end.png",
        "res://assets/story/cg/cg73_tk_one.png",
        "res://assets/story/cg/cg74_tk_new.png"
    };
    internal sealed record Scene(Background Picture, int Ruler, int Adviser, Line[] Lines, int Illustration = 0, string Bgm = "",
        System.Func<StoryConversation>? Start = null, string AudioKey = "", bool OrderAtEnd = false);
    internal static string ChapterBgm(string id) => ChapterWorkshop.Find(id)?.Bgm ??
        StoryContent.Current.Calendar.FirstOrDefault(c => c.Id == id)?.Bgm ?? "";
    internal static string EventBgm(StoryWorkshop.Edit edit) => edit.Bgm ?? Scenes[edit.Template].Bgm;
    internal static StoryPerformance? EventPerformance(StoryWorkshop.Edit edit) => edit.Performance ??
        (edit.Id == edit.Template ? Scenes[edit.Template].Performance : null);
    internal static StoryPerformance? ChapterPerformance(string id) => ChapterWorkshop.Find(id)?.Performance ??
        StoryContent.Current.Calendar.FirstOrDefault(c => c.Id == id)?.Performance;
    internal static string DecisionText(LocalizationService text, string id, string ruler, CityData city,
        WorldState? world = null, StoryEventRecord? entry = null)
        => Expand(text.T("story." + id + ".body"), text, id, ruler, city, world, entry);

    internal const string FieldPattern = @"\{(?:[1-4]\.)?[0-8]\}";
    internal static string Expand(string line, LocalizationService text, string id, string ruler, CityData city,
        WorldState? world, StoryEventRecord? entry)
    {
        if (!line.Contains('{')) return line;
        // Old dialogue uses the template's stock type, even after editing the payment.
        var template = Scenes[StoryWorkshop.Find(id)?.Template ?? id];
        return System.Text.RegularExpressions.Regex.Replace(line, FieldPattern, m =>
        {
            int slot = m.Length == 3 ? 1 : m.Value[1] - '0';
            var pick = StoryTargets.Binding(entry, slot);
            var town = slot == 1 ? city : pick == null ? null : world?.GetCity(pick.CityId);
            if (town == null) return "—";
            return m.Value[^2] switch
            {
                '0' => ruler, '1' => text.GetCityName(town),
                '2' => (template.Effect.Food != 0 ? town.Food : town.Gold).ToString(),
                '3' => town.Food.ToString(), '4' => town.Gold.ToString(),
                '5' when pick?.OfficerId is int oid && world?.GetOfficer(oid) is { } o => text.GetOfficerName(o),
                '6' when pick?.FactionId is int fid && world != null => text.GetFactionName(world, fid),
                '7' => pick?.Loyalty?.ToString() ?? "—", '8' => pick?.Relation?.ToString() ?? "—", _ => "—"
            };
        });
    }
    internal static Background DefaultBackground(string id) => Scenes[id].Background;
    internal static int DefaultIllustration(string id) => Scenes[id].Illustration;
    // Art validation runs while the active MOD is still being parsed.
    private static Dictionary<string, StoryContent.Event> Scenes => StoryContent.Current.Dialogue;

    internal static Scene BuildChapter(WorldState world, StoryRules.Chapter chapter, LocalizationService text)
    {
        string key = chapter.ScriptKey;
        var scene = ChapterScene(world, chapter, text, text.T(key + ".intro"), text.T(key + ".speech"));
        return ChapterPerformance(chapter.Id)?.Render(scene, world, text) ??
            YellowTurbanChronicle.OfferOrders(world, chapter, text, scene);
    }

    internal static Scene ChapterScene(WorldState world, StoryRules.Chapter chapter, LocalizationService text,
        string intro, string speech)
    {
        var speaker = world.GetOfficer(chapter.Speaker)!;
        IEnumerable<Line> Section(string suffix, string value, int actor, string name)
        {
            var source = value.Split('\n');
            var other = Alternate(text, chapter.ScriptKey + suffix, value)?.Split('\n');
            return source.Select((s, i) => new Line(actor, name, s.Trim(),
                Alternate: other?.Length == source.Length ? other[i].Trim() : null));
        }
        var lines = Section(".intro", intro, 0, text.T("dialogue.narrator"))
            .Concat(Section(".speech", speech, speaker.Id, text.GetOfficerName(speaker)));
        return new(chapter.Background, speaker.Id, 0, lines.ToArray(), chapter.Illustration, ChapterBgm(chapter.Id),
            AudioKey: chapter.ScriptKey);
    }

    internal static Scene? Build(WorldState world, StoryEventRecord entry, LocalizationService text, bool scripted = true)
    {
        if (StoryLinks.Dialogue(entry.EventId) is not { } id) return null;
        var edit = StoryWorkshop.Find(id);
        if (!Scenes.TryGetValue(edit?.Template ?? id, out var scene) ||
            world.GetFaction(entry.FactionId) is not { } faction ||
            world.GetOfficer(entry.RulerId) is not { } ruler || !ruler.IsAliveIn(world.Year) ||
            world.GetCity(entry.CityId) is not { } city) return null;

        var adviser = entry.TargetOfficerId is int speaker ? world.GetOfficer(speaker) :
            city.OfficerIds.Select(world.GetOfficer).OfType<OfficerData>()
            .Where(o => o.Id != ruler.Id && faction.OfficerIds.Contains(o.Id) && o.CityId == city.Id &&
                o.CaptiveFactionId <= 0 && o.IsAliveIn(world.Year) &&
                !OfficerAvailabilityRules.IsTravelingWithLogistics(world, o.Id) &&
                !BattleCampaignService.IsOfficerCommitted(world, o.Id))
            .OrderByDescending(o => o.Id == scene.Adviser).ThenByDescending(o => o.Intelligence).FirstOrDefault();
        string key = "dialogue." + id;
        Line Spoken(int actor, string name, string suffix)
        {
            var words = Expand(text.T(key + suffix), text, id, text.GetOfficerName(ruler), city, world, entry);
            return new(actor, name, words, Alternate: Alternate(text, key + suffix, words));
        }
        var result = new Scene(edit?.Background ?? scene.Background, ruler.Id, adviser?.Id ?? 0, new Line[]
        {
            Spoken(0, text.T("dialogue.narrator"), ".intro"),
            Spoken(adviser?.Id ?? 0, adviser == null ? text.T("dialogue.dispatch") : text.GetOfficerName(adviser), ".report"),
            Spoken(ruler.Id, text.GetOfficerName(ruler), ".reply")
        }, edit?.Illustration ?? DefaultIllustration(id), edit?.Bgm ?? scene.Bgm, AudioKey: "event." + entry.EventId);
        if (!scripted) return result;
        var performance = edit == null ? scene.Performance : EventPerformance(edit);
        return performance?.Render(result, world, text, entry) ?? result;
    }
}
