using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record CampaignResult(string Date, string Ruler, string Lineage,
    int Cities, int Neutral, int Officers, int Battles, int Wins, int Quests, int Losses,
    string StartDate, int? ElapsedMonths, string OpeningRuler, int RulerCount, int PeakCities)
{
    internal int? MonthsInPower => ElapsedMonths + 1;
    internal decimal? WinRate => Wins + Losses == 0 ? null : 100m * Wins / (Wins + Losses);
}

internal sealed record UnificationEnding(StoryDialogue.Scene Scene, CampaignResult Zh, CampaignResult En)
{
    internal CampaignResult For(LocalizationService text) => text.IsTraditionalChinese ? Zh : En;
    internal static string Art(int number) => $"res://assets/story/ending/ending{number}.png";

    internal static UnificationEnding Build(WorldState world, FactionData side, LocalizationService text,
        bool defeat = false, GameLanguage? language = null)
    {
        var lang = language ?? text.CurrentLanguage;
        string PersonName(OfficerData actor) => text.GetOfficerName(actor, lang);
        int id = side.Id;
        var ruler = world.GetOfficer(side.RulerOfficerId);
        if (defeat) ruler ??= world.GetOfficer(side.LastRulerId) ?? world.GetOfficer(side.MissionFounderId);
        var members = side.OfficerIds.Append(side.RulerOfficerId).ToHashSet();
        string allegiance = id.ToString();
        var officers = world.Officers.Where(o => (members.Contains(o.Id) || o.Belongs == allegiance) &&
            o.IsAliveIn(world.Year)).ToArray();
        var adviser = officers.FirstOrDefault(o => o.Id == side.ChiefStrategistOfficerId &&
            o.Id != side.RulerOfficerId && o.CaptiveFactionId == 0);
        var opening = world.History?.Opening;
        if (opening?.PlayerId != id) opening = null;
        var founder = world.GetOfficer(opening?.RulerId ?? 0) ??
            world.GetOfficer(side.MissionFounderId) ?? world.GetOfficer(side.FormerRulers.FirstOrDefault());
        var lineage = side.FormerRulers.Select(world.GetOfficer).OfType<OfficerData>().ToList();
        if (founder != null && founder.Id != lineage.FirstOrDefault()?.Id &&
            (lineage.Count > 0 || founder.Id != ruler?.Id)) lineage.Insert(0, founder);
        if (lineage.LastOrDefault()?.Id == ruler?.Id && lineage.Count > 0) lineage.RemoveAt(lineage.Count - 1);
        var names = lineage.Select(PersonName).ToList();
        int end = world.Year * 12 + world.Month;
        int? start = world.CampaignStartMonth ?? opening?.Month;
        if (start is <= 0 || start > end) start = null;
        var lastRuler = ruler;
        string name = ruler != null ? PersonName(ruler) : lang == text.CurrentLanguage ? text.GetFactionName(world, id) :
            lang == GameLanguage.English ? side.NameEn : side.NameZhHant;
        string date = text.FormatForLanguage(lang, "fmt.year_month", world.Year, world.Month);
        string speech = ruler?.IsCustomRuler == true ? "custom" : ruler?.Id switch
        {
            1 or 19 or 21 or 22 or 41 or 42 or 43 or 61 or 62 or 63 or 66 => ruler.Id.ToString(),
            _ => "other"
        };
        string prefix = defeat ? "defeat." : "victory.";
        StoryDialogue.Line Line(int art, OfficerData? actor, string key, params object[] args) =>
            new(actor?.Id ?? 0, actor == null ? text.TForLanguage(lang, "victory.narrator") : PersonName(actor),
                text.FormatForLanguage(lang, prefix + key, args),
                new StoryDirection(actor == adviser && actor != null, true, true, null, null, null, null, null),
                Artwork: EndingReplay.Artwork(defeat, art));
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
        if (lastRuler != null)
        {
            lineage.Add(lastRuler);
        }
        var scene = new StoryDialogue.Scene(defeat ? StoryDialogue.Background.Mausoleum :
            StoryDialogue.Background.ThroneHall, ruler?.Id ?? 0,
            adviser?.Id ?? 0, lines.ToArray());
        var reports = world.BattleReports.Where(b => !b.IncompleteSettlement &&
            (b.AttackerFactionId == id || b.DefenderFactionId == id)).ToArray();
        int cities = world.Cities.Count(c => c.OwnerFactionId == id);
        CampaignResult Summary(GameLanguage language)
        {
            string Person(OfficerData officer) => text.GetOfficerName(officer, language);
            string Date(int stamp) => string.Format(text.TForLanguage(language, "fmt.year_month"),
                (stamp - 1) / 12, (stamp - 1) % 12 + 1);
            return new(Date(end), lastRuler == null ? "—" : Person(lastRuler),
            lineage.Count == 0 ? "—" : string.Join("  →  ", lineage.Select(Person)),
            cities, world.Cities.Count(c => c.OwnerFactionId <= 0),
            officers.Length, reports.Length + side.QuickWins + side.QuickLosses,
            side.QuickWins + reports.Count(b => b.WinnerFactionId == id),
            world.Quests.Count(q => q.FactionId == id && q.Status == QuestStatus.Completed),
            side.QuickLosses + reports.Count(b => b.WinnerFactionId > 0 && b.WinnerFactionId != id),
            start is int stamp ? Date(stamp) : "—", end - start, founder == null ? "—" : Person(founder),
            lineage.Select(o => o.Id).Distinct().Count(), System.Math.Max(cities, side.PeakCities));
        }
        return new(scene, Summary(GameLanguage.TraditionalChinese), Summary(GameLanguage.English));
    }
}
