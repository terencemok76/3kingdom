using ThreeKingdom.Core;

namespace AiHarness;

internal static partial class Program
{
    private static void RunFameStatisticsTests()
    {
        var t = new LocalizationService();
        t.LoadFromFileSystem(GetLocalizationDirectoryPath());
        FameEntry Entry(int days, bool loss, int? elapsed, int? points, string ruler, string story)
        {
            var r = new CampaignResult("200", ruler, ruler, 1, 0, 2, 3, 1, 0, 2, "199", elapsed, ruler, 1, 2);
            return new(1, Guid.NewGuid(), DateTimeOffset.UnixEpoch.AddDays(days), story, story, story,
                loss, FameGroup.Test, r, r, points.HasValue ?
                    new CampaignMerit(1, points.Value, 0, 0, 0, 0, 0, 0, 0, false, false) : null,
                points.HasValue ? StyleReport.Analyze(new(false, Talent: 7)) : null);
        }
        var win = Entry(1, false, 0, 100, "甲", "A");
        var old = Entry(2, true, null, null, "—", "B");
        var loss = Entry(3, true, 38, 100, "乙", "A");
        var again = Entry(4, false, 8, 70, "甲", "C");
        var all = FameStatistics.Calculate([win, loss, again, old, win], t);
        Assert(all.Total == 4 && all.Victories == 2 && all.Defeats == 2 && all.Rate == 50 &&
            all.Highest == loss && all.Fastest == win && all.Longest?.Zh.MonthsInPower == 39,
            "career distinct campaigns, inclusive duration, zero month, tie", "");
        Assert(all.Ruler.Names.SequenceEqual(["甲"]) && all.Scenario.Count == 2 &&
            all.Style.Count == 3 && FameStatistics.Calculate([win, loss], t).Ruler.Names.Length == 2,
            "career preferences and ties", "");
        var unknown = FameStatistics.Calculate([old], t);
        Assert(unknown.Highest == null && unknown.Longest == null && unknown.Fastest == null &&
            unknown.Ruler.Count == 0 && unknown.Rate == 0 && FameStatistics.Calculate([], t).Rate == null,
            "career legacy and empty filters", "");
        var unsafeName = Entry(5, false, 0, 0, "=1+1", "a,\"b\"");
        var csv = FameExport.Csv([unsafeName, win], t);
        Assert(csv.Contains("\"'=1+1\"") && csv.Contains("\"a,\"\"b\"\"\"") && csv.Contains("甲") &&
            csv.IndexOf(unsafeName.Id.ToString()) < csv.IndexOf(win.Id.ToString()), "career CSV values and order", "");
        foreach (var language in Enum.GetValues<GameLanguage>())
        {
            t.SetLanguage(language);
            var md = FameExport.Markdown(old, CampaignBook.Build(old, null, t), t);
            Assert(md.Contains(t.T("honor.legacy")) && md.Contains(t.T("book.noReplay")) &&
                !md.Contains("fame.") && !md.Contains("victory."), "career legacy export " + language, "");
        }
    }
}
