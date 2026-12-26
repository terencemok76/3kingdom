using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryDialogue
{
    internal sealed record Line(int OfficerId, string Speaker, string Text, StoryDirection? Direction = null);
    internal enum Background
    {
        Palace, Council, CommandTent, Street, Gate, Farmland, MountainRoad, Battlefield,
        NightCamp, Altar, Prison, Bedchamber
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
        "res://assets/story/cg/cg10_honors.png"
    };
    internal sealed record Scene(Background Picture, int Ruler, int Adviser, Line[] Lines, int Illustration = 0, string Bgm = "",
        System.Func<StoryConversation>? Start = null);
    internal static string ChapterBgm(string id) => ChapterWorkshop.Find(id)?.Bgm ??
        StoryContent.Current.Chapters.FirstOrDefault(c => c.Id == id)?.Bgm ?? "";
    internal static string EventBgm(StoryWorkshop.Edit edit) => edit.Bgm ?? Scenes[edit.Template].Bgm;
    internal static StoryPerformance? EventPerformance(StoryWorkshop.Edit edit) => edit.Performance ??
        (edit.Id == edit.Template ? Scenes[edit.Template].Performance : null);
    internal static StoryPerformance? ChapterPerformance(string id) => ChapterWorkshop.Find(id)?.Performance ??
        StoryContent.Current.Chapters.FirstOrDefault(c => c.Id == id)?.Performance;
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
    private static readonly System.Lazy<Dictionary<string, StoryContent.Event>> Catalog =
        new(() => StoryContent.Current.Events.ToDictionary(e => e.Id));
    private static Dictionary<string, StoryContent.Event> Scenes => Catalog.Value;

    internal static Scene BuildChapter(WorldState world, StoryRules.Chapter chapter, LocalizationService text)
    {
        string key = "chapter." + chapter.Id;
        var scene = ChapterScene(world, chapter, text, text.T(key + ".intro"), text.T(key + ".speech"));
        return ChapterPerformance(chapter.Id)?.Render(scene, world, text) ?? scene;
    }

    internal static Scene ChapterScene(WorldState world, StoryRules.Chapter chapter, LocalizationService text,
        string intro, string speech)
    {
        var speaker = world.GetOfficer(chapter.Speaker)!;
        var lines = intro.Split('\n').Select(s => new Line(0, text.T("dialogue.narrator"), s.Trim()))
            .Concat(speech.Split('\n').Select(s => new Line(speaker.Id, text.GetOfficerName(speaker), s.Trim())));
        return new(chapter.Background, speaker.Id, 0, lines.ToArray(), chapter.Illustration, ChapterBgm(chapter.Id));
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
        string LineText(string suffix) => Expand(text.T(key + suffix), text, id, text.GetOfficerName(ruler), city, world, entry);
        var result = new Scene(edit?.Background ?? scene.Background, ruler.Id, adviser?.Id ?? 0, new Line[]
        {
            new(0, text.T("dialogue.narrator"), LineText(".intro")),
            new(adviser?.Id ?? 0, adviser == null ? text.T("dialogue.dispatch") : text.GetOfficerName(adviser),
                LineText(".report")),
            new(ruler.Id, text.GetOfficerName(ruler), LineText(".reply"))
        }, edit?.Illustration ?? DefaultIllustration(id), edit?.Bgm ?? scene.Bgm);
        if (!scripted) return result;
        var performance = edit == null ? scene.Performance : EventPerformance(edit);
        return performance?.Render(result, world, text, entry) ?? result;
    }
}
