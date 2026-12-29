#if DEBUG
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void NaturalEnding(string[] args)
    {
        int story = int.Parse(args[1]), player = int.Parse(args[2]), seed = int.Parse(args[3]);
        int limit = args.Length > 4 ? int.Parse(args[4]) : 900;
        bool campaign = args.Contains("--front");
        bool supply = args.Contains("--supply");
        string data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        string dir = Path.Combine(data, "scenarios");
        string folder = Directory.CreateDirectory(Path.Combine(data, "..", "tmpbuild", "natural",
            $"s{story}-p{player}-{seed}")).FullName;
        var text = new LocalizationService();
        text.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var w = WorldRepository.LoadScenarioFiles(Path.Combine(dir, $"story{story}_scenario.json"),
            Path.Combine(data,"person","officer_data.json"), Path.Combine(dir,"map_locations.json"),
            Path.Combine(dir,"map_roads.json"), text, CampaignMode.Historical);
        var side = w.Factions.Single(f => f.Id == player);
        foreach (var f in w.Factions) f.IsPlayer = f == side;
        w.StorySeed = seed;
        w.StoryOptions = StoryPreferences.Strategy;
        w.InteractiveBattlesEnabled = false;
        OpeningDeployment.ResolveAi(w);
        if (OpeningDeployment.Choices(w, player).FirstOrDefault() is { } opening)
            OpeningDeployment.TryApply(w, opening);
        CampaignHistory.Begin(w);
        w.History!.Automated = true;
        var (turn, resolver, ai) = CreateServices(w);
        var repo = new WorldRepository(false);
        void Save(string name)
        {
            if (!repo.SaveGame(Path.Combine(folder, name + ".json"), w)) throw new IOException(name);
        }
        Save("opening");
        foreach (var (step,outcome) in NaturalCampaign.Run(turn,resolver,ai,folder,limit,campaign,supply))
        {
            if (outcome != "") { Save(outcome); Console.WriteLine($"{outcome} {step}"); break; }
            if (step % 60 == 0) Save("checkpoint");
        }
    }
}
#endif
