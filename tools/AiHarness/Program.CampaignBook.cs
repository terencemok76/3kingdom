using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunBookTests()
    {
        var w = CreateBattleCampaignWorld();
        var t = new LocalizationService();
        t.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var p = w.GetFaction(1)!;
        w.Month = 12;
        CampaignHistory.Begin(w);
        var h = w.History!;
        int stamp = w.Year * 12 + w.Month;
        h.QuickBattles.Add(new(stamp, 2, 1, 2, 1, 201, 101, false, 300, 50));
        p.QuickWins++;
        var (_, resolver, _) = CreateServices(w);
        var first = resolver.ResolvePlayerRulerChange(1, 102);
        w.GetCity(2)!.OwnerFactionId = 1;
        h.Falls.Add(new(stamp, 2, 201, 0));
        w.Quests.Add(new() { FactionId = 1, Status = QuestStatus.Completed, RewardedRulerId = 102, PrestigeEarned = 7 });
        h.Missions.Add(new(stamp, "test", 102));
        var second = resolver.ResolvePlayerRulerChange(1, 101);
        Assert(first.Success && second.Success && h.Changes.Count == 2 && h.Changes[0].Totals.Wins == 1 &&
            h.Changes[1].Totals.Prestige == 7, "book same month handovers", h.Changes.Count.ToString());
        CampaignHistory.Record(w);
        w.Month = 1;
        w.Year++;
        w.BattleReports.Add(new() { Year = w.Year, Month = w.Month, AttackerFactionId = 1, DefenderFactionId = 2,
            WinnerFactionId = 2, AttackerLostTroops = 400, DefenderLostTroops = 120 });
        w.BattleReports.Add(new() { AttackerFactionId = 1, IncompleteSettlement = true });
        w.BattleReports.Add(new() { AttackerFactionId = 2, DefenderFactionId = 3 });
        CampaignHistory.Record(w);
        var entry = HallOfFame.Create(w, UnificationEnding.Build(w, p, t), false);
        var book = CampaignBook.Build(entry, h, t, w);
        var playback = new AtlasPlayback(book.Timeline);
        Assert(playback.Frames.Length == 3 && playback.Frames[0].Opening && playback.Frames[0].Realms == 2 &&
            playback.Frames[1].Count(1) == 3 && playback.Frames[1].Realms == 1 && book.Atlas?.Cities.Length == 3,
            "atlas opening, same month and final counts", "");
        foreach (int speed in new[] { 1, 2, 5, 10 })
        {
            playback.Seek(-2);
            playback.Toggle();
            bool timing = !playback.Tick(.5 / speed, speed) && playback.Tick(.51 / speed, speed) && playback.Index == 1;
            playback.Toggle();
            bool paused = !playback.Tick(10, speed) && playback.Index == 1;
            playback.Toggle();
            playback.Tick(10, speed);
            Assert(timing && paused && !playback.Playing && playback.Index == 2, "atlas speed " + speed, "");
        }
        playback.Toggle();
        Assert(playback.Index == 0 && playback.Playing, "atlas replay", "");
        var one = new AtlasPlayback(new CampaignHistory { Months = { h.Months[1], h.Months[1] } });
        one.Toggle();
        Assert(one.Frames.Length == 1 && !one.Playing && new AtlasPlayback(null).Frames.Length == 0,
            "atlas duplicate and missing history", "");
        BookRow[] Rows(string k) => book.Rows.Where(r => r.Kind == k).ToArray();
        Assert(Rows("war").Length == 2 && Rows("war")[0].En.Contains("ours 50 / enemy 300") &&
            Rows("war")[1].En.Contains("ours 400 / enemy 120") && Rows("war")[0].Year + 1 == Rows("war")[1].Year,
            "book wars and player perspective", string.Join(" / ", Rows("war").Select(r => r.En)));
        Assert(Rows("ruler").Length == 3 && Rows("ruler")[1].En.Contains("prestige 7") &&
            Rows("ruler")[2].En.Contains("0/1/0") && Rows("crown").Length == 2 && Rows("fall").Length == 1 &&
            Rows("land").Length == 1 && Rows("event").Length == 1, "book reign attribution and falls",
            string.Join(" / ", Rows("ruler").Select(r => r.En)));
        Assert(!book.Partial && book.Rows.All(r => !r.En.Contains("book.") && !r.Zh.Contains("book.")),
            "book bilingual lines", "");
        Assert(Array.IndexOf(book.Rows, Rows("war")[0]) < Array.IndexOf(book.Rows, Rows("crown")[0]),
            "book predecessor battle before transfer", "");
        var legacy = CampaignBook.Build(entry, new CampaignHistory { Opening = h.Opening, Months = h.Months }, t);
        Assert(legacy.Partial && legacy.Rows.Any(r => r.Kind == "war" && r.Date == 0) &&
            legacy.Rows.All(r => r.Kind != "crown"), "book legacy avoids invented dates", "");
        Assert(CampaignHonors.Capture(w, 1, h).Top.Length == 0, "honors no invented credit", "");
        w.BattleReports[0].OfficerRecords.AddRange([
            new(101, 1, CampaignBattleSide.Attacker, 500, 2, 3, 1, 40),
            new(101, 2, CampaignBattleSide.Defender, 100000),
            new(201, 2, CampaignBattleSide.Defender, 80000)]);
        w.BattleReports[1].OfficerRecords.Add(new(102, 1, CampaignBattleSide.Attacker, 999999));
        CampaignHistory.Credit(w, 2, 201, s => s with { Affairs = 900 });
        CampaignHistory.Credit(w, 1, 102, s => new(4, 8, 10, 11, 2, 1));
        w.GetOfficer(102)!.IsDead = true;
        var top = CampaignHonors.Capture(w, 1, h).Top;
        Assert(top.Length == 2 && top[0] is { Officer: 102, BattleScore: 25, CivilScore: 40, StrategyScore: 29 } &&
            top[1] is { Officer: 101, BattleScore: 68 } && top[1].Field.Losses == 500,
            "honors exclude enemy and unsettled, retain deceased", string.Join(",", top.Select(r => r.Total)));
        foreach (int i in Enumerable.Range(300, 12).Reverse()) h.Service[i] = new(10);
        var ten = CampaignHonors.Capture(w, 1, h).Top;
        Assert(ten.Select(o => o.Officer).SequenceEqual(Enumerable.Range(300, 10)), "honors stable top ten", "");
        foreach (bool defeat in new[] { true, false })
        {
            var live = UnificationEnding.Build(w, p, t, defeat);
            var film = EndingReplay.Capture(w, p, defeat, t, live.Scene);
            var en = UnificationEnding.Build(w, p, t, defeat, GameLanguage.English);
            Assert(film.Valid && film.Scene(defeat, true).Lines.SequenceEqual(live.Scene.Lines) &&
                film.Scene(defeat, false).Lines.SequenceEqual(en.Scene.Lines) && t.IsTraditionalChinese,
                "honors ending languages and CG " + defeat, "");
        }
    }
}
