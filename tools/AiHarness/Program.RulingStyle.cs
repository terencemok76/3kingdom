using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunRulingStyleTests()
    {
        var w = CreateBattleCampaignWorld();
        CampaignHistory.Begin(w);
        var (turn, resolver, _) = CreateServices(w);
        var h = w.History!;
        var command = new CommandRequest { ActorFactionId = 1, Type = CommandType.Search, SourceCityId = 1, OfficerIds = [101] };
        var delegated = resolver.Execute(command);
        PlayerChoices.Record(w, 2, RulingStyle.Force);
        Assert(delegated.Success && StyleReport.Analyze(h.Decisions).Total == 0, "style excludes delegated and rival orders", "");
        var rejected = resolver.ExecutePlayerOrder(command);
        command.SourceCityId = 3;
        command.OfficerIds = [102];
        var manual = resolver.ExecutePlayerOrder(command);
        turn.ResolvePendingCommands(resolver);
        Assert(h.Service.TryGetValue(102, out var service) && service.Searches > 0,
            "honors resolved search credited", "");
        Assert(!rejected.Success && manual.Success && h.Decisions == new RulingDecisions(false, Talent: 1),
            "style counts accepted player order once", h.Decisions.ToString());
        foreach (var style in Enum.GetValues<RulingStyle>().Where(s => s != RulingStyle.Balanced))
        {
            h.Decisions = new(false);
            for (int i = 0; i < 4; i++) PlayerChoices.Record(w, 1, style);
            bool few = StyleReport.Analyze(h.Decisions).Primary == null;
            PlayerChoices.Record(w, 1, style);
            var report = StyleReport.Analyze(h.Decisions);
            Assert(few && report.Primary == style && report.Secondary == null && report.Axes.Length == 7 &&
                report.Total == 5, "style dominant " + style, report.Total.ToString());
        }
        var balanced = StyleReport.Analyze(new(false, 1, 2, 1, 2, 2, 2, 2, 2));
        var mixed = StyleReport.Analyze(new(false, Conquest: 17, Talent: 3));
        var minor = StyleReport.Analyze(new(false, Conquest: 18, Talent: 2));
        Assert(balanced.Primary == RulingStyle.Balanced && mixed.Primary == RulingStyle.Conquest &&
            mixed.Secondary == RulingStyle.Talent && minor.Secondary == null, "style breadth and secondary threshold", "");
        Assert(PlayerChoices.Captive(CapturedOfficerDisposition.Free) == RulingStyle.Benevolence &&
            PlayerChoices.Captive(CapturedOfficerDisposition.Kill) == RulingStyle.Force &&
            PlayerChoices.Order(new() { Type = CommandType.Spy }) == RulingStyle.Strategy &&
            PlayerChoices.Order(new() { Type = CommandType.Pass }) == null &&
            PlayerChoices.Affairs(InternalAffairsJobType.Defend, ConstructionProjectType.None) == RulingStyle.Defense,
            "style decision mapping", "");
        var text = new LocalizationService();
        text.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var ending = UnificationEnding.Build(w, w.GetFaction(1)!, text);
        var first = HallOfFame.Create(w, ending, false);
        h.Decisions = mixed.Decisions;
        var second = HallOfFame.Create(w, ending, false);
        Assert(first.Merit == second.Merit && first.Style!.Primary == RulingStyle.Force && second.Style == mixed,
            "style independent of merit and immutable after capture", "");
    }
}
