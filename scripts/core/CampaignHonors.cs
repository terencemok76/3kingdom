using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record Honoree(int Officer, int Portrait, string Zh, string En, OfficerService Service,
    BattleReportPlayerRules.Career Field, int BattleScore, int CivilScore, int StrategyScore)
{
    internal int Total => BattleScore + CivilScore + StrategyScore;
}

internal sealed record CampaignHonors(Honoree[] Top, bool Partial)
{
    internal static CampaignHonors Capture(WorldState world, int player, CampaignHistory h)
    {
        var field = BattleReportPlayerRules.Careers(world.BattleReports.Where(b => !b.IncompleteSettlement), player)
            .ToDictionary(c => c.OfficerId);
        var top = h.Service.Keys.Union(field.Keys).Select(id =>
        {
            var s = h.Service.GetValueOrDefault(id) ?? new();
            var f = field.GetValueOrDefault(id) ?? new(id, 0, 0, 0, 0, 0, 0);
            var o = world.GetOfficer(id);
            int military = 10 * (f.Battles + s.Quick + f.Routs) + 5 * s.QuickWon + f.Losses / 50 +
                3 * f.Joint + 15 * f.Duels + f.Gate / 10;
            string en = string.IsNullOrWhiteSpace(o?.Name) ? o?.NameZhHant ?? $"#{id}" : o.Name;
            return new Honoree(id, o?.EffectivePortraitId ?? 0, string.IsNullOrWhiteSpace(o?.NameZhHant) ? en : o.NameZhHant,
                en, s, f, military, s.Affairs * 10, s.Searches + s.Diplomacy + s.Spy);
        }).Where(o => o.Total > 0).OrderByDescending(o => o.Total).ThenBy(o => o.Officer).Take(10).ToArray();
        return new(top, !h.ServiceFromStart);
    }
}

// Keep only the played route. Never deserialize executable story choices or arbitrary resource paths.
internal sealed record EndingCue(int Actor, int Portrait, bool Right, int Art,
    string SpeakerZh, string SpeakerEn, string TextZh, string TextEn);

internal sealed record EndingReplay(EndingCue[] Cues)
{
    internal bool Valid => Cues is { Length: > 0 } && Cues.All(c => c is { Art: >= 1 and <= 4,
        SpeakerZh: not null, SpeakerEn: not null, TextZh: not null, TextEn: not null });

    internal static EndingReplay Capture(WorldState world, FactionData player, bool defeat,
        LocalizationService text, StoryDialogue.Scene played)
    {
        var other = UnificationEnding.Build(world, player, text, defeat, text.IsTraditionalChinese ?
            GameLanguage.English : GameLanguage.TraditionalChinese).Scene;
        var zh = text.IsTraditionalChinese ? played : other;
        var en = text.IsTraditionalChinese ? other : played;
        return new(zh.Lines.Zip(en.Lines, (a, b) => new EndingCue(a.OfficerId,
            world.GetOfficer(a.OfficerId)?.EffectivePortraitId ?? 0, a.Direction?.Right == true,
            Enumerable.Range(1, 4).Single(n => Artwork(defeat, n) == a.Artwork),
            a.Speaker, b.Speaker, a.Text, b.Text)).ToArray());
    }

    internal static string Artwork(bool defeat, int art) => defeat ?
        $"res://assets/story/ending/defeat{art}.png" : UnificationEnding.Art(art);

    internal StoryDialogue.Scene Scene(bool defeat, bool zh) =>
        new(defeat ? StoryDialogue.Background.Mausoleum : StoryDialogue.Background.ThroneHall, 0, 0,
            Cues.Select(c => new StoryDialogue.Line(c.Actor, zh ? c.SpeakerZh : c.SpeakerEn,
                zh ? c.TextZh : c.TextEn, new StoryDirection(c.Right, true, true, null, null, null, null, null),
                Artwork: Artwork(defeat, c.Art))).ToArray());
}
