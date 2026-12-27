using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunStoryBalance(int samples, bool branches)
    {
        if (samples < 1) throw new ArgumentOutOfRangeException(nameof(samples));
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var scenario = Path.Combine(data, "scenarios");
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var folder = Directory.CreateDirectory(Path.Combine(data, "..", "tmpbuild", "story-ab-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
        Console.WriteLine(folder.FullName);
        using var months = new StreamWriter(Path.Combine(folder.FullName, "months.csv"));
        using var events = new StreamWriter(Path.Combine(folder.FullName, "events.csv"));
        months.WriteLine("profile,seed,mode,step,city,owner,loyalty,defense,food,gold,troops,holdings,quest,ruler,listed,alive");
        events.WriteLine("profile,seed,mode,step,event,status,owner,loyaltyBefore,defenseBefore,foodBefore,goldBefore,foodSpent,goldSpent,loyaltyGain,defenseGain,shift,ruler,choice");
        var pack = StoryContent.Current;
        var original = pack.Events.ToArray();
        var neutral = original.Select(e => e with { MainAi = null }).ToArray();
        var rules = pack.Rules;
        string[] profiles = branches ? ["shortage", "watch"] : ["natural", "ye", "luoyang"];
        try
        {
            for (int i = 0; i < samples; i++)
            foreach (string profile in profiles)
            {
                int seed = 16001 + i;
                var control = Run(profile, seed, "base");
                if (i == 0 && !control.SequenceEqual(Run(profile, seed, "repeat")))
                    throw new InvalidOperationException("Control replay mismatch " + profile);
                var active = Run(profile, seed, "active");
                Console.WriteLine($"{profile} {seed} changed rows {control.Zip(active).Count(p => p.First != p.Second)}");
                months.Flush();
                events.Flush();
            }
        }
        finally { original.CopyTo(pack.Events, 0); }
        Console.WriteLine($"STORY BALANCE PASS {samples * profiles.Length} pairs");

        List<string> Run(string profile, int seed, string mode)
        {
            // Change only the embedded catalog in this single-threaded harness. Keep ruler traits and other AI intact.
            (mode == "active" ? original : neutral).CopyTo(pack.Events, 0);
            var w = WorldRepository.LoadScenarioFiles(Path.Combine(scenario, "story1_scenario.json"),
                Path.Combine(data, "person", "officer_data.json"), Path.Combine(scenario, "map_locations.json"),
                Path.Combine(scenario, "map_roads.json"), locale, CampaignMode.Historical);
            w.RandomSeed = seed;
            w.StorySeed = seed;
            foreach (var faction in w.Factions) faction.IsPlayer = false;
            w.InteractiveBattlesEnabled = false;
            if (profile == "ye") w.GetCity(5)!.Loyalty = 86;
            if (profile == "luoyang")
            {
                w.GetCity(9)!.Defense = 77;
                w.GetCity(9)!.Gold = 3000;
            }
            OpeningDeployment.ResolveAi(w);
            var (turn, resolver, ai) = CreateServices(w);
            var rows = new List<string>();
            var prefix = $"{profile},{seed},{mode},";
            for (int step = 0; step <= 60; step++)
            {
                if (step > 0)
                {
                    // Isolate the two rare quest branches from early ruler changes and AI construction.
                    bool setup = branches && step <= 5;
                    if (!setup)
                    {
                        foreach (var f in w.Factions.ToArray())
                        {
                            ai.RunFactionAppointmentDecisions(f.Id);
                            foreach (var c in w.Cities.Where(c => c.OwnerFactionId == f.Id).ToArray())
                                ai.RunSingleCityDecision(f.Id, c.Id);
                        }
                    }
                    turn.ResolvePendingCommands(resolver);
                    if (setup && step == 3)
                        w.GetCity(9)!.Defense = w.Quests.Single(q => q.Id == "luoyang_walls").Goal;
                    turn.AdvanceMonth();
                    if (setup && step == 4)
                    {
                        w.GetCity(5)!.Food = 1400;
                        w.GetCity(5)!.Loyalty = profile == "shortage" ? 84 : 70;
                    }
                    if (setup && step == 5)
                    {
                        w.GetCity(9)!.Gold = 1200;
                        w.GetCity(9)!.Defense = profile == "watch" ? 78 : 60;
                    }
                    turn.ApplyMonthlyEconomy();
                }
                foreach (var e in w.StoryEvents.Where(e => e.Year == w.Year && e.Month == w.Month))
                {
                    var c = w.GetCity(e.CityId)!;
                    var source = pack.Events.Single(x => x.Id == e.EventId);
                    int shift = source.MainAi?.Score(w, e) ?? 0;
                    var cost = source.Effect;
                    bool viable = (cost.Food == 0 || c.Food + e.FoodSpent >= cost.Food + rules.AiFoodReserve) &&
                        (cost.Gold == 0 || c.Gold + e.GoldSpent >= cost.Gold + rules.AiGoldReserve);
                    bool reduced = !viable && source.Limited != null;
                    if (reduced)
                    {
                        cost = new((cost.Food + 1) / 2, (cost.Gold + 1) / 2, cost.Loyalty / 2, cost.Defense / 2);
                        viable = (cost.Food == 0 || c.Food + e.FoodSpent >= cost.Food + rules.AiFoodReserve) &&
                            (cost.Gold == 0 || c.Gold + e.GoldSpent >= cost.Gold + rules.AiGoldReserve);
                    }
                    bool needed = cost.Loyalty > 0 ? c.Loyalty - e.LoyaltyGained < rules.AiLoyaltyBelow + shift :
                        c.Defense - e.DefenseGained < rules.AiDefenseBelow + shift;
                    if ((e.Status == StoryEventStatus.Accepted) != (viable && needed) ||
                        e.RulerId != w.GetFaction(e.FactionId)!.RulerOfficerId ||
                        e.ChoiceId != (reduced && viable && needed ? StoryEventRules.Limited : null) ||
                        e.FoodSpent != (viable && needed ? cost.Food : 0) || e.GoldSpent != (viable && needed ? cost.Gold : 0))
                        throw new InvalidOperationException(prefix + "unexpected decision or cost " + e.EventId);
                    if (e.Status is not (StoryEventStatus.Accepted or StoryEventStatus.Declined) ||
                        e.FoodSpent > 0 && c.Food < rules.AiFoodReserve || e.GoldSpent > 0 && c.Gold < rules.AiGoldReserve)
                        throw new InvalidOperationException(prefix + e.EventId);
                    if (mode != "repeat") events.WriteLine(prefix + $"{step},{e.EventId},{e.Status},{c.OwnerFactionId},{c.Loyalty-e.LoyaltyGained},{c.Defense-e.DefenseGained},{c.Food+e.FoodSpent},{c.Gold+e.GoldSpent},{e.FoodSpent},{e.GoldSpent},{e.LoyaltyGained},{e.DefenseGained},{shift},{e.RulerId},{e.ChoiceId}");
                }
                foreach (int id in new[] { 5, 9 })
                {
                    var c = w.GetCity(id)!;
                    int faction = id == 5 ? 4 : 2;
                    int holdings = w.Cities.Count(x => x.OwnerFactionId == faction);
                    var quest = w.Quests.FirstOrDefault(q => q.Id == (id == 5 ? "ye_fields" : "luoyang_walls"));
                    var side = w.GetFaction(faction);
                    int ruler = id == 5 ? 66 : 127;
                    string row = $"{step},{id},{c.OwnerFactionId},{c.Loyalty},{c.Defense},{c.Food},{c.Gold},{c.Troops},{holdings},{quest?.Status}," +
                        $"{side?.RulerOfficerId},{side?.OfficerIds.Contains(ruler)},{w.GetOfficer(ruler)?.IsAliveIn(w.Year)}";
                    rows.Add(row);
                    if (mode != "repeat") months.WriteLine(prefix + row);
                }
            }
            if (branches && (!w.StoryEvents.Any(e => e.EventId == "ye_shortage") ||
                !w.StoryEvents.Any(e => e.EventId == "luoyang_watch")))
                throw new InvalidOperationException(prefix + "missing quest branch");
            if (w.StoryEvents.GroupBy(e => e.EventId).Any(g => g.Count() > 1) || w.StoryEvents.Count == 0)
                throw new InvalidOperationException(prefix + "duplicate or missing events");
            return rows;
        }
    }
}
