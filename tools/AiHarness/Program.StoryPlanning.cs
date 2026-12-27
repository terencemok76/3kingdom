using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestStoryPlanning(LocalizationService locale)
    {
        string data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var w = BalanceWorld(data, locale, "2", 16101);
        var (turn, resolver, ai) = CreateServices(w);
        var city = w.GetCity(9)!;
        foreach (var c in w.Cities.Where(c => c.OwnerFactionId == 2)) c.Food = 0;
        city.Food = 9000;
        city.InfantryTroops = 2500;
        city.Defense = 60;
        var enabled = StoryPreferences.Full with { DelegateObjectives = true };
        w.StoryOptions = enabled;
        EdictRules.IssueOrder(w, 2, EdictRules.Grain, 0);
        var grain = EdictRules.Find(w, 2)!;
        Assert(ai.RunStoryPlanning(2).Count == 0 && grain.Status == EdictStatus.Pending &&
            EdictRules.Reply(w, grain, true), "AI waits for court consent", "");
        w.StoryOptions = StoryPreferences.Full;
        Assert(ai.RunStoryPlanning(2).Count == 0 && !w.PendingCommands.Any(), "AI respects manual play", "");
        w.StoryOptions = enabled;
        city.Food = 500;
        Assert(ai.RunStoryPlanning(2).Count == 0, "AI preserves food reserve", "");
        city.Food = 9000;
        city.Raided = true;
        Assert(ai.RunStoryPlanning(2).Count == 0, "AI protects disrupted donor", "");
        city.Raided = false;
        city.InfantryTroops = 1;
        city.Defense = 10;
        Assert(ai.RunStoryPlanning(2).Count == 0, "AI retains grain on an exposed front", "");
        city.InfantryTroops = 2500;
        city.Defense = 60;
        var quest = w.Quests.Single(q => q.Id == EdictRules.Grain);
        int before = CityBudget.AfterPendingOrders(w, city).Food;
        Assert(ai.RunStoryPlanning(2).Count == 1 && ai.RunStoryPlanning(2).Count == 0 &&
            w.PendingCommands.Single().FoodToSend == 600 && quest.Current == 0 && city.Food == before &&
            CityBudget.AfterPendingOrders(w, city).Food == before - 600, "AI queues grain once and reserves it", "");
        turn.ResolvePendingCommands(resolver);
        Assert(city.Food == before - 600 && quest.Current == 600 && ai.RunStoryPlanning(2).Count == 0,
            "AI gains only actual settled grain", "");
        turn.AdvanceMonth();
        Assert(quest.Status == QuestStatus.Completed && grain.Status == EdictStatus.Completed,
            "AI completes grain edict through normal settlement", "");

        var story = BalanceWorld(data, locale, "4", 16101);
        story.Month = 2;
        story.StoryOptions = StoryPreferences.Free with { DelegateObjectives = true };
        var ye = story.GetCity(5)!;
        ye.Gold = 2000;
        ye.Food = 3000;
        ye.Farm = 50;
        ye.InfantryTroops = 2500;
        ye.Defense = 60;
        var services = CreateServices(story);
        StoryEventRules.Collect(story);
        var parent = StoryEventRules.Pending(story, 4)!;
        Assert(StoryEventRules.Resolve(story, parent, true) && story.StoryDevelopments.Count == 1,
            "AI sees independent development", "");
        ye.PrefectPlanIsPlayerDirected = true;
        ye.PrefectPlanRemainingMonths = 2;
        Assert(services.Ai.RunStoryPlanning(4).Count == 0 && ye.PrefectPlanRemainingMonths == 2,
            "AI respects directed prefect plan", "");
        ye.PrefectPlanIsPlayerDirected = false;
        ye.PrefectPlanRemainingMonths = 0;
        ye.Gold = 0;
        Assert(services.Ai.RunStoryPlanning(4).Count == 0, "AI respects cash reserve", "");
        var ruler = story.GetOfficer(story.GetFaction(4)!.RulerOfficerId)!;
        ruler.ActionPersonality = OfficerActionPersonality.Conservative;
        ye.Gold = FactionPolicyRules.Resolve(story, 4).GoldReserve + 60;
        Assert(services.Ai.RunStoryPlanning(4).Count == 0, "Conservative ruler keeps extra reserves", "");
        ruler.ActionPersonality = OfficerActionPersonality.Bold;
        int cash = ye.Gold;
        Assert(services.Ai.RunStoryPlanning(4).Count == 1 && services.Ai.RunStoryPlanning(4).Count == 0 &&
            story.InternalAffairsSchedules.Count(s => s.CityId == 5 && s.JobType == InternalAffairsJobType.Farm) == 1 &&
            !story.Quests.Any(q => q.FactionId == 4), "AI schedules farm once without creating a quest", "");
        services.Turn.ResolvePendingCommands(services.Resolver);
        Assert(ye.Farm > 50 && ye.Gold < cash, "Bold ruler pays for farming", "");

        var npc = BalanceWorld(data, locale, "1", 16101);
        npc.Month = 2;
        var town = npc.GetCity(5)!;
        town.Food = town.Gold = 4000;
        town.InfantryTroops = 3000;
        town.Defense = 60;
        town.Loyalty = 40;
        town.Farm = 50;
        var npcServices = CreateServices(npc);
        StoryEventRules.Collect(npc);
        npcServices.Ai.RunFactionAppointmentDecisions(4);
        Assert(npc.Quests.Any(q => q.FactionId == 4 && q.Id == "ye_fields") &&
            npc.InternalAffairsSchedules.Any(s => s.CityId == 5 && s.JobType == InternalAffairsJobType.Farm),
            "NPC plans for linked event without player delegation", "");
    }
}
