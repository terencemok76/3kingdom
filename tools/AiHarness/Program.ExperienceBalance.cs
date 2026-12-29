using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunExperienceBalance(int samples, bool focus, bool planning, int story, int planningMonths, string? onlySide, bool continuity)
    {
        int monthsToRun = focus ? 5 : planning ? planningMonths : story switch { 7 => 732, 6 => 144, 5 => 12, 4 => 84, 3 => 72, _ => 60 };
        if (samples < 1) throw new ArgumentOutOfRangeException(nameof(samples));
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var dir = Directory.CreateDirectory(Path.Combine(data, "..", "tmpbuild",
            (story switch { 7 => "tk-", 6 => "cb-", 5 => "lz-", 4 => "gd-", 3 => "rw-", 2 => "dz-", _ => "" }) +
            (planning ? (planningMonths > 12 ? $"planning-{monthsToRun}-" : "planning-ai-") : focus ? "focus-ah-" : "experience-ah-") +
            DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N")[..8]));
        Console.WriteLine(dir.FullName);
        using var months = new StreamWriter(Path.Combine(dir.FullName, "months.csv"));
        using var census = continuity ? new StreamWriter(Path.Combine(dir.FullName, "continuity.csv")) : null;
        census?.WriteLine("seed,side,mode,step,faction,cities,ruler,staff,heirs,under40,free,loss,transition");
        using var events = new StreamWriter(Path.Combine(dir.FullName, "events.csv"));
        using var tasks = new StreamWriter(Path.Combine(dir.FullName, "tasks.csv"));
        months.WriteLine("seed,side,mode,step,ruler,cities,gold,food,troops,lowFood,lowLoyalty,reports,chapters,history,events,active,edicts,score,favor,merit");
        events.WriteLine("seed,side,mode,year,month,event,occurrence,parent,status,choice,gold,food,development");
        tasks.WriteLine("seed,side,mode,id,kind,status,reward,score,prestige");
        using var trials = focus ? new StreamWriter(Path.Combine(dir.FullName, "focus.csv")) : null;
        using var orders = planning ? new StreamWriter(Path.Combine(dir.FullName, "planning.csv")) : null;
        orders?.WriteLine("seed,side,mode,step,actions,offering");
        trials?.WriteLine("seed,side,mode,baseline,target,orders,peakCheck,lastCheck,atEvent,branch");
        string[] sides = focus ? ["2", "4"] : Enumerable.Range(1, story == 1 ? 10 : 13).Select(i => i.ToString()).Append("Neutral").ToArray();
        if (onlySide != null) sides = [sides.Single(s => s == onlySide)];
        var modes = new[] { ("full", StoryPreferences.Full), ("free", StoryPreferences.Free), ("strategy", StoryPreferences.Strategy) };
        if (continuity) modes = modes.Take(1).ToArray();
        int runs = 0;
        for (int seed = 16101; seed < 16101 + samples; seed++)
        foreach (var side in sides)
        {
            string? opening = null;
            foreach (var (mode, options) in modes)
            foreach (var invest in focus || planning ? new[] { false, true } : new[] { false })
            {
                if (planning && mode != "full" && side is not ("2" or "4")) continue;
                var w = BalanceWorld(data, locale, side, seed, story);
                string start = string.Join("|", w.Cities.Select(c =>
                    $"{c.Id}/{c.OwnerFactionId}/{c.Gold}/{c.Food}/{c.GetTotalTroops()}/{string.Join('.', c.OfficerIds)}"));
                opening ??= start;
                if (opening != start) throw new InvalidOperationException($"Unmatched start {seed} {side}");
                Run(w, options with { DelegateObjectives = planning && invest },
                    $"{seed},{side},{mode}" + (invest ? planning ? "-ai" : "-invest" : ""), focus && invest);
                runs++;
            }
            months.Flush();
            census?.Flush();
            events.Flush();
            tasks.Flush();
            Console.WriteLine($"AH {seed} {side} OK");
        }
        Console.WriteLine($"EXPERIENCE BALANCE PASS {runs} runs");

        void Run(WorldState w, StoryPreferences options, string key, bool invest)
        {
            w.StoryOptions = options;
            var player = w.Factions.Single(f => f.IsPlayer);
            int id = player.Id;
            var (turn, resolver, ai) = CreateServices(w);
            var prior = new Dictionary<int,(int ruler,int[] land)>();
            QuestRules.Prepare(w);
            IEnumerable<QuestProgress> Jobs() => w.Quests.Where(q => q.FactionId == id);
            IEnumerable<StoryEventRecord> Events() => w.StoryEvents.Where(e => e.FactionId == id);
            IEnumerable<ImperialEdict> Orders() => w.ImperialCourt?.Edicts.Where(e => e.FactionId == id) ?? [];
            void Succession()
            {
                if (w.GetPendingSuccession(id) is not { } pending) return;
                int heir = pending.CandidateOfficerIds.FirstOrDefault(n => player.OfficerIds.Contains(n) &&
                    w.GetOfficer(n) is { CaptiveFactionId: <= 0 } o && o.IsAliveIn(w.Year));
                if (heir > 0 && !resolver.ResolvePlayerSuccession(id, heir).Success)
                    throw new InvalidOperationException(key + " succession");
            }
            int baseline = -1, target = -1, scheduled = 0;
            int peakCheck = -1, lastCheck = -1, atEvent = -1;
            var job = id == 4 ? InternalAffairsJobType.Farm : InternalAffairsJobType.Defend;
            var city = w.GetCity(id == 4 ? 5 : 9)!;
            int Metric() => job == InternalAffairsJobType.Farm ? city.Farm : city.Defense;
            for (int step = 0; step <= monthsToRun; step++)
            {
                void Require(bool ok, string reason)
                {
                    if (!ok) throw new InvalidOperationException($"{key},{step} {reason}");
                }
                if (step > 0)
                {
                    if (invest && Metric() < target && city.OwnerFactionId == id &&
                        !Events().Any(e => StoryEventRules.ParentOf(e.EventId) != null))
                    {
                        int officer = resolver.GetRecommendedInternalAffairsOfficerId(id, city.Id, job);
                        if (officer > 0 && resolver.ScheduleInternalAffairs(id, city.Id, officer, job, 1).Success)
                            scheduled++;
                    }
                    foreach (var f in w.Factions.ToArray())
                    {
                        ai.RunFactionAppointmentDecisions(f.Id);
                        if (planning && f.IsPlayer)
                        {
                            int actions = ai.RunStoryPlanning(id).Count;
                            var offerings = w.PendingCommands.Where(c => c.ActorFactionId == id &&
                                c.Type == CommandType.Diplomacy && CourtOfferingRules.IsOffering(c.DiplomacyActionType)).ToArray();
                            Require(offerings.Length <= 1 && (options.DelegateObjectives || actions == 0), "delegation");
                            orders!.WriteLine($"{key},{step},{actions},{offerings.Sum(c => c.FoodToSend)}");
                        }
                        foreach (var c in w.Cities.Where(c => c.OwnerFactionId == f.Id).ToArray())
                            ai.RunSingleCityDecision(f.Id, c.Id);
                    }
                    turn.ResolvePendingCommands(resolver);
                    Succession();
                    turn.AdvanceMonth();
                    Succession();
                    if (baseline >= 0 && atEvent < 0)
                    {
                        lastCheck = Metric();
                        peakCheck = Math.Max(peakCheck, lastCheck);
                    }
                    turn.ApplyMonthlyEconomy();
                    if (focus && atEvent < 0 && Events().Any(e => StoryEventRules.ParentOf(e.EventId) != null))
                        atEvent = Metric();
                }
                // Strategy must resolve through the campaign path, without help from the simulated player.
                if (options.Decisions)
                {
                    while (StoryRules.Pending(w, id) is { } chapter) StoryRules.Finish(w, id, chapter);
                    if (RulerStanceRules.Pending(w, id)) Require(RulerStanceRules.Choose(w, id, RulerStance.Neutral), "stance");
                    while (StoryEventRules.Pending(w, id) is { } e)
                    {
                        var plan = StoryEventRules.Plan(w, e, out var route);
                        Require(StoryEventRules.Resolve(w, e, plan.Accept, plan.Choice, conversation: route), "decision " + e.EventId);
                    }
                }
                Require(StoryRules.Pending(w, id) == null && !RulerStanceRules.Pending(w, id) &&
                    !Events().Any(e => e.Status == StoryEventStatus.Pending), "unresolved story");
                if (focus && baseline < 0 && (Jobs().FirstOrDefault(q => StoryLinks.Source(q.Id) != null)?.Goal ??
                    w.StoryDevelopments.FirstOrDefault(d => d.Faction == id)?.Goal) is { } goal)
                {
                    baseline = Metric();
                    target = goal;
                }
                if (options.Requests)
                {
                    foreach (var q in Jobs().Where(q => q.Status == QuestStatus.Available).ToArray())
                        Require(QuestRules.Accept(w, q), "accept " + q.Id);
                    foreach (var order in Orders().Where(e => EdictRules.CanReply(w, e)).ToArray())
                        Require(EdictRules.Reply(w, order, true), "edict " + order.Id);
                }
                else Require(!Jobs().Any() && !Orders().Any() && !w.PausedQuests.Any() &&
                    !w.PausedEdicts.Any() && QuestAchievements.Score(w, id) == 0, "disabled request");
                Require(Jobs().DistinctBy(q => q.Id).Count() == Jobs().Count() &&
                    Events().DistinctBy(e => (e.EventId, e.Occurrence)).Count() == Events().Count(), "duplicate");
                var cities = w.Cities.Where(c => c.OwnerFactionId == id).ToArray();
                if (census != null)
                {
                    var free = w.Officers.Count(o => FreeOfficerMovement.IsFreeOfficer(w, o));
                    foreach (var f in w.Factions)
                    {
                        var land = w.Cities.Where(c => c.OwnerFactionId == f.Id).Select(c => c.Id).ToArray();
                        prior.TryGetValue(f.Id, out var prev);
                        var ruler = w.GetOfficer(prev.ruler);
                        string change = prev.ruler <= 0 || f.RulerOfficerId == prev.ruler ? "" :
                            ruler?.IsDead == true ? "dead" : ruler?.CaptiveFactionId > 0 ? "captive" : "other";
                        string loss = prev.land is not { Length: > 0 } || land.Length > 0 ? "" :
                            prev.land.All(i => w.GetCity(i)?.OwnerFactionId == 0) ? "neutral" : "transferred";
                        var staff = f.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>().Where(o =>
                            o.IsAliveIn(w.Year) && o.CaptiveFactionId <= 0).ToArray();
                        var heirs = staff.Count(o => o.Id != f.RulerOfficerId &&
                            !BattleCampaignService.IsOfficerCommitted(w,o.Id) && !OfficerAvailabilityRules.IsTravelingWithLogistics(w,o.Id));
                        census.WriteLine(string.Join(",",key,step,f.Id,land.Length,f.RulerOfficerId,staff.Length,heirs,
                            staff.Count(o => o.BirthYear > w.Year-40),free,loss,change));
                        prior[f.Id] = (f.RulerOfficerId,land);
                    }
                }
                var court = ImperialCourtRules.Standing(w, id);
                months.WriteLine(string.Join(",", key, step, player.RulerOfficerId, cities.Length,
                    cities.Sum(c => (long)c.Gold), cities.Sum(c => (long)c.Food), cities.Sum(c => c.GetTotalTroops()),
                    cities.Count(c => c.Food < StabilityForecast.FoodGoal), cities.Count(c => c.Loyalty < StabilityForecast.LoyaltyGoal),
                    w.BattleReports.Count,
                    w.Stories.Count(s => s.ViewerFactionId == id && s.Seen && StoryContent.Current.Chapters.Any(c => c.Id == s.SceneId)),
                    w.Stories.Count(s => s.ViewerFactionId == id && s.Seen && StoryRules.IsHistoricalEvent(s.SceneId)), Events().Count(),
                    Jobs().Count(q => q.Status == QuestStatus.Active), Orders().Count(), QuestAchievements.Score(w, id),
                    court?.Favor ?? 0, court?.Merit ?? 0));
            }
            if (focus)
            {
                var branch = Events().SingleOrDefault(e => StoryEventRules.ParentOf(e.EventId) != null);
                trials!.WriteLine(string.Join(",", key, baseline, target, scheduled, peakCheck, lastCheck, atEvent, branch?.EventId));
            }
            foreach (var e in Events())
            {
                var dev = w.StoryDevelopments.FirstOrDefault(d => d.Faction == id && d.Source == e.EventId && d.Occurrence == e.Occurrence);
                events.WriteLine(string.Join(",", key, e.Year, e.Month, e.EventId, e.Occurrence,
                    StoryEventRules.ParentOf(e.EventId), e.Status, e.ChoiceId, e.GoldSpent, e.FoodSpent,
                    dev == null ? "" : dev.Outcome?.ToString() ?? "unissued"));
            }
            foreach (var q in Jobs())
            {
                var kind = EdictRules.IsOrder(q.Id) ? "court" : FactionMissions.For(q.Id) != null ? "mission" :
                    StoryLinks.Source(q.Id) != null ? "story" : "general";
                tasks.WriteLine(string.Join(",", key, q.Id, kind, q.Status,
                    q.Status == QuestStatus.Completed ? q.Reward : 0, q.ScoreEarned, q.PrestigeEarned));
            }
        }
    }
}
