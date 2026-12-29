using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record UnificationEnding(StoryDialogue.Scene Scene, string Date, string Ruler, string Lineage,
    int Cities, int Neutral, int Officers, int Battles, int Wins, int Quests, int Losses)
{
    internal static string Art(int number) => $"res://assets/story/ending/ending{number}.png";

    internal static UnificationEnding Build(WorldState world, FactionData side, LocalizationService text,
        bool defeat = false)
    {
        int id = side.Id;
        var ruler = world.GetOfficer(side.RulerOfficerId);
        if (defeat) ruler ??= world.GetOfficer(side.LastRulerId) ?? world.GetOfficer(side.MissionFounderId);
        var members = side.OfficerIds.Append(side.RulerOfficerId).ToHashSet();
        string allegiance = id.ToString();
        var officers = world.Officers.Where(o => (members.Contains(o.Id) || o.Belongs == allegiance) &&
            o.IsAliveIn(world.Year)).ToArray();
        var adviser = officers.FirstOrDefault(o => o.Id == side.ChiefStrategistOfficerId &&
            o.Id != side.RulerOfficerId && o.CaptiveFactionId == 0);
        var names = side.FormerRulers.Select(world.GetOfficer).OfType<OfficerData>().Select(text.GetOfficerName).ToList();
        if (names.Count == 0 && side.MissionFounderId != ruler?.Id &&
            world.GetOfficer(side.MissionFounderId) is { } founder)
            names.Add(text.GetOfficerName(founder));
        string name = ruler == null ? text.GetFactionName(world, id) : text.GetOfficerName(ruler);
        string date = text.FormatYearMonth(world.Year, world.Month);
        string speech = ruler?.IsCustomRuler == true ? "custom" : ruler?.Id switch
        {
            1 or 19 or 21 or 22 or 41 or 42 or 43 or 61 or 62 or 63 or 66 => ruler.Id.ToString(),
            _ => "other"
        };
        string prefix = defeat ? "defeat." : "victory.";
        StoryDialogue.Line Line(int art, OfficerData? actor, string key, params object[] args) =>
            new(actor?.Id ?? 0, actor == null ? text.T("victory.narrator") : text.GetOfficerName(actor),
                text.Format(prefix + key, args),
                new StoryDirection(actor == adviser && actor != null, true, true, null, null, null, null, null),
                Artwork: defeat ? $"res://assets/story/ending/defeat{art}.png" : Art(art));
        var lines = new System.Collections.Generic.List<StoryDialogue.Line>();
        if (defeat)
        {
            bool noCities = !world.Cities.Any(c => c.OwnerFactionId == id);
            bool speak = ruler != null && ruler.Id == side.RulerOfficerId && ruler.IsAliveIn(world.Year) &&
                ruler.CaptiveFactionId == 0 && side.SurrenderedToFactionId == 0;
            if (side.SurrenderedToFactionId > 0) adviser = null;
            lines.Add(Line(1, null, noCities ? "fall" : "empty"));
            lines.Add(Line(2, adviser, adviser == null ? "retreat" : "farewell"));
            if (speak && names.Count > 0) lines.Add(Line(3, ruler, "heir", names.Last()));
            if (speak) lines.Add(Line(3, ruler, speech));
            else lines.Add(Line(3, null, ruler?.IsAliveIn(world.Year) == false ? "dead" :
                ruler?.CaptiveFactionId > 0 ? "captive" : "absent", name));
            if (!speak) ruler = null;
        }
        else
        {
            lines.Add(Line(1, adviser, adviser == null ? "silence" : "report"));
            lines.Add(Line(2, null, "home"));
            if (ruler != null && names.Count > 0) lines.Add(Line(3, ruler, "heir", names.Last()));
            if (ruler != null) lines.Add(Line(3, ruler, speech));
            else lines.Add(Line(3, null, "title"));
        }
        lines.Add(Line(4, null, "legacy", date, name));
        names.Add(name);
        var scene = new StoryDialogue.Scene(defeat ? StoryDialogue.Background.Mausoleum :
            StoryDialogue.Background.ThroneHall, ruler?.Id ?? 0,
            adviser?.Id ?? 0, lines.ToArray());
        var reports = world.BattleReports.Where(b => !b.IncompleteSettlement &&
            (b.AttackerFactionId == id || b.DefenderFactionId == id)).ToArray();
        return new(scene, date, name, string.Join("  →  ", names),
            world.Cities.Count(c => c.OwnerFactionId == id), world.Cities.Count(c => c.OwnerFactionId <= 0),
            officers.Length, reports.Length + side.QuickWins + side.QuickLosses,
            side.QuickWins + reports.Count(b => b.WinnerFactionId == id),
            world.Quests.Count(q => q.FactionId == id && q.Status == QuestStatus.Completed),
            side.QuickLosses + reports.Count(b => b.WinnerFactionId > 0 && b.WinnerFactionId != id));
    }
}
