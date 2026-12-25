using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryDialogue
{
    internal sealed record Line(int OfficerId, string Speaker, string Text);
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
    internal sealed record Scene(Background Picture, int Ruler, int Adviser, Line[] Lines, int Illustration = 0);
    internal static Background DefaultBackground(string id) => Scenes[id].Picture;
    internal static int DefaultIllustration(string id) => id == "ye_relief" ? 2 : 0;
    private static readonly Dictionary<string, (Background Picture, int Adviser)> Scenes = new()
    {
        ["ye_relief"] = (Background.Gate, 67),
        ["ye_reserve"] = (Background.CommandTent, 68),
        ["ye_settlement"] = (Background.Farmland, 67),
        ["ye_shortage"] = (Background.Street, 68),
        ["luoyang_guard"] = (Background.Council, 21),
        ["luoyang_patrol"] = (Background.NightCamp, 63),
        ["luoyang_watch"] = (Background.Gate, 21),
        ["luoyang_repairs"] = (Background.Gate, 64)
    };

    internal static Scene BuildChapter(WorldState world, StoryRules.Chapter chapter, LocalizationService text)
    {
        string key = "chapter." + chapter.Id;
        var speaker = world.GetOfficer(chapter.Speaker)!;
        return new(chapter.Background, speaker.Id, 0, new Line[]
        {
            new(0, text.T("dialogue.narrator"), text.T(key + ".intro")),
            new(speaker.Id, text.GetOfficerName(speaker), text.T(key + ".speech"))
        }, chapter.Illustration);
    }

    internal static Scene? Build(WorldState world, StoryEventRecord entry, LocalizationService text)
    {
        if (StoryLinks.Dialogue(entry.EventId) is not { } id) return null;
        var edit = StoryWorkshop.Find(id);
        if (!Scenes.TryGetValue(edit?.Template ?? id, out var scene) ||
            world.GetFaction(entry.FactionId) is not { } faction ||
            world.GetOfficer(entry.RulerId) is not { } ruler || !ruler.IsAliveIn(world.Year) ||
            world.GetCity(entry.CityId) is not { } city) return null;

        var adviser = city.OfficerIds.Select(world.GetOfficer).OfType<OfficerData>()
            .Where(o => o.Id != ruler.Id && faction.OfficerIds.Contains(o.Id) && o.CityId == city.Id &&
                o.CaptiveFactionId <= 0 && o.IsAliveIn(world.Year) &&
                !OfficerAvailabilityRules.IsTravelingWithLogistics(world, o.Id) &&
                !BattleCampaignService.IsOfficerCommitted(world, o.Id))
            .OrderByDescending(o => o.Id == scene.Adviser).ThenByDescending(o => o.Intelligence).FirstOrDefault();
        string key = "dialogue." + id;
        return new(edit?.Background ?? scene.Picture, ruler.Id, adviser?.Id ?? 0, new Line[]
        {
            new(0, text.T("dialogue.narrator"), text.T(key + ".intro")),
            new(adviser?.Id ?? 0, adviser == null ? text.T("dialogue.dispatch") : text.GetOfficerName(adviser),
                text.T(key + ".report")),
            new(ruler.Id, text.GetOfficerName(ruler), text.T(key + ".reply"))
        }, edit?.Illustration ?? DefaultIllustration(id));
    }
}
