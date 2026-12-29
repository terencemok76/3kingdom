using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunHistorianTests()
    {
        var text = new LocalizationService();
        text.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var world = CreateBattleCampaignWorld();
        CampaignHistory.Begin(world);
        var ending = UnificationEnding.Build(world, world.GetFaction(1)!, text);
        var r = ending.Zh with { Battles = 1, Wins = 1, Losses = 0, Quests = 0, PeakCities = 1,
            Cities = 0, RulerCount = 1, ElapsedMonths = 12 };
        var m = new CampaignMerit(1, 0, 0, 0, 0, 0, 0, 0, 0, false, false);
        var e = HallOfFame.Create(world, ending, true) with
            { Merit = m, Style = null, Zh = r, En = r, Verdict = null };
        var start = world.History!.Opening! with { Cities = 1, CityOwners = new() { [1] = 1 } };
        var h = new CampaignHistory { Opening = start };
        for (int i = 0; i < 12; i++) h.Months.Add(start with { Month = start.Month + i });
        void Test(string expected, FameEntry entry, CampaignHistory? history = null)
        {
            string actual = Historian.Assess(entry, history).Title;
            Assert(actual == expected, "historian " + expected, actual);
        }
        Test("fortress", e, h);
        h.Months.RemoveAt(4);
        Test("none", e, h);
        var victory = e with { Defeat = false };
        var peaceful = victory with { Zh = r with { Cities = 3, Battles = 0, Wins = 0 } };
        Test("peace", peaceful, h);
        Assert(Historian.Assess(peaceful, h, true).Title != "peace", "historian unresolved battle", "");
        Test("none", peaceful);
        Test("none", peaceful with { Defeat = true }, h);
        Test("general", e with { Zh = r with { Battles = 25, Wins = 20, Losses = 5 } });
        Test("none", e with { Zh = r with { Battles = 26, Wins = 20, Losses = 6 } });
        var popular = victory with { Merit = m with { Welfare = 850, Diplomacy = 800 } };
        Test("hearts", popular);
        Test("none", popular with { Defeat = true });
        var kind = e with { Merit = m with { Welfare = 800 }, Style = StyleReport.Analyze(new(false, Benevolence: 5)) };
        Test("people", kind);
        Test("none", kind with { Style = StyleReport.Analyze(new(false, Conquest: 94, Benevolence: 6)) });
        Test("none", kind with { Merit = kind.Merit! with { Partial = true } });
        Test("talent", e with { Merit = m with { Talent = 800 }, Style = StyleReport.Analyze(new(false, Talent: 5)) });
        Test("prosperity", e with { Merit = m with { Economy = 850, Domestic = 1050 } });
        Test("pledge", e with { Zh = r with { Quests = 10 } });
        Test("legacy", victory with { Zh = r with { RulerCount = 2 } });
        foreach (var language in Enum.GetValues<GameLanguage>())
        {
            text.SetLanguage(language);
            var old = Historian.Commentary(e with { Merit = null }, text);
            Assert(!old.Contains("historian.") && Enum.GetValues<RulingStyle>().All(style =>
            {
                var comment = Historian.Commentary(e with { Style = new(new(false), style, null) }, text);
                return comment != old && !comment.Contains("historian.");
            }), "historian styles and legacy " + language, old);
        }
    }
}
