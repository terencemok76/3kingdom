#if DEBUG
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using ThreeKingdom.Data;
using ThreeKingdom.Core;

internal static class NaturalCampaign
{
    internal static IEnumerable<(int Step,string Outcome)> Run(TurnManager turn, CommandResolver resolver,
        AiController ai, string folder, int limit, bool campaign, bool supply)
    {
        var w = turn.World!;
        if (w.History != null) w.History.Automated = true;
        int player = turn.GetPlayerFactionId();
        var side = w.GetFaction(player)!;
        using var log = new StreamWriter(Path.Combine(folder,"months.csv")) { AutoFlush = true };
        log.WriteLine("step,year,month,ruler,cities,peak,alive,neutral,leader,largest,orders,attacks,battles,conquests,exile,ending,owners,playerWins,playerLosses");
        for (int step = 0; ; step++)
        {
            int orders = 0, attacks = 0, battles = 0, conquests = 0;
            if (step > 0)
            {
                if (FreeOfficerMovement.GetPlayerExiledRuler(w) is { } exile)
                {
                    if (!FreeOfficerMovement.TryClaimPlayerExiledCity(w, exile.CityId))
                    {
                        var dest = w.GetCity(exile.CityId)!.ConnectedCityIds.Select(w.GetCity)
                            .OfType<CityData>().OrderBy(c => c.OwnerFactionId != 0).FirstOrDefault();
                        if (dest != null) FreeOfficerMovement.TryMovePlayerExiledRuler(w, dest.Id);
                    }
                }
                StoryExperience.Automate(w, player);
                foreach (var f in w.Factions.ToArray())
                {
                    if (!w.Cities.Any(c => c.OwnerFactionId == f.Id)) continue;
                    ai.RunFactionAppointmentDecisions(f.Id);
                    if (f.IsPlayer && campaign) FrontOrders(w, side, resolver, supply);
                    foreach (int city in AiFronts.CityOrder(w, f.Id))
                        ai.RunSingleCityDecision(f.Id, city);
                }
                orders = w.PendingCommands.Count(c => c.ActorFactionId == player);
                attacks = w.PendingCommands.Count(c => c.ActorFactionId == player && c.Type == CommandType.Attack);
                foreach (var result in turn.ResolvePendingCommands(resolver))
                {
                    if (result.AutoCapturedCity is not bool taken) continue;
                    battles++;
                    if (taken) conquests++;
                }
                turn.AdvanceMonth();
                turn.ApplyMonthlyEconomy();
                if (w.GetPendingSuccession(player) is { } pending)
                    foreach (int heir in pending.CandidateOfficerIds.ToArray())
                        if (resolver.ResolvePlayerSuccession(player, heir).Success) break;
                foreach (var captive in w.PendingCapturedOfficerRecords.Where(r => r.WinnerFactionId == player).ToArray())
                {
                    if (campaign) resolver.ResolveCapturedOfficerDisposition(player, captive.OfficerId, CapturedOfficerDisposition.Recruit);
                    if (w.PendingCapturedOfficerRecords.Contains(captive))
                        resolver.ResolveCapturedOfficerDisposition(player, captive.OfficerId, CapturedOfficerDisposition.Free);
                }
            }
            var counts = w.Cities.Where(c => c.OwnerFactionId > 0).GroupBy(c => c.OwnerFactionId)
                .OrderByDescending(g => g.Count()).ToArray();
            int held = w.Cities.Count(c => c.OwnerFactionId == player);
            bool displaced = FreeOfficerMovement.GetPlayerExiledRuler(w) != null;
            bool staff = w.Officers.Any(o => (side.OfficerIds.Contains(o.Id) || o.Id == side.RulerOfficerId ||
                o.Belongs == player.ToString()) && o.IsAliveIn(w.Year));
            string outcome = held == 0 ? displaced || BattleCampaignService.HasFactionRulerInActiveCampaign(w,player)
                ? "" : "loss" : !staff ? "loss" : w.SoleCityOwnerId() == player ? "win" : "";
            if (step >= limit && outcome == "") outcome = "limit";
            var line = string.Join(",", step,w.Year,w.Month,side.RulerOfficerId,held,side.PeakCities,counts.Length,
                w.Cities.Count(c=>c.OwnerFactionId==0),counts.FirstOrDefault()?.Key ?? 0, counts.FirstOrDefault()?.Count() ?? 0,
                orders,attacks,battles,conquests,displaced,outcome,string.Join(" ",w.Cities.OrderBy(c=>c.Id).Select(c=>c.OwnerFactionId)),side.QuickWins,side.QuickLosses);
            log.WriteLine(line);
            if (outcome != "") log.Close();
            yield return (step,outcome);
            if (outcome != "") yield break;
        }
    }

    // Bot controls only its own orders, through the same validation and costs as the HUD.
    private static void FrontOrders(WorldState w, FactionData side, CommandResolver resolver, bool supply)
    {
        int id = side.Id;
        var owned = w.Cities.Where(c => c.OwnerFactionId == id).ToArray();
        var borders = owned.Where(c => c.ConnectedCityIds.Any(k => w.GetCity(k)?.OwnerFactionId != id)).ToArray();
        List<int> Staff(CityData c) => c.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()
            .Where(o => o.IsAliveIn(w.Year) && o.CaptiveFactionId == 0 &&
                (o.LastAssignedMonth != w.Month || o.LastAssignedYear != w.Year) &&
                !OfficerAvailabilityRules.IsTravelingWithLogistics(w,o.Id) &&
                !w.InternalAffairsSchedules.Any(s => s.OfficerId == o.Id && s.State == InternalAffairsScheduleState.Active))
            .OrderBy(o => o.Id == side.RulerOfficerId).ThenByDescending(o => o.Leadership + o.Strength)
            .Select(o => o.Id).ToList();
        if (supply)
        {
            // Move reserves along friendly roads one link at a time. Never assume a transfer arrived.
            var distance = borders.ToDictionary(c=>c.Id,_=>0);
            var q = new Queue<CityData>(borders);
            while (q.TryDequeue(out var node))
                foreach (int next in node.ConnectedCityIds)
                    if (w.GetCity(next) is { } c && c.OwnerFactionId == id && distance.TryAdd(next,distance[node.Id]+1))
                        q.Enqueue(c);
            foreach (var c in owned)
            {
                var available = Staff(c);
                if (available.Count > 1 && c.Loyalty < 65 && c.Gold >= 600)
                    resolver.ExecuteCivilRelief(id,c.Id,available.Last(),Math.Min(5,(95-c.Loyalty)/10)*100,0);
                if (!distance.TryGetValue(c.Id,out int d) || d == 0) continue;
                var dest = c.ConnectedCityIds.Where(k => distance.GetValueOrDefault(k,-1)==d-1)
                    .Select(w.GetCity).OfType<CityData>().OrderBy(t => t.Troops).FirstOrDefault();
                if (dest == null) continue;
                var staff = Staff(c);
                int send = c.Troops > 1200 ? c.Troops-650 : 0;
                int officer = staff.Count > 2 && dest.OfficerIds.Count < 5 ? staff.First() : 0;
                if (send == 0 && officer == 0) continue;
                resolver.Execute(new CommandRequest { Type=CommandType.Move,ActorFactionId=id,SourceCityId=c.Id,
                    TargetCityId=dest.Id,OfficerIds=officer > 0 ? [officer] : [],TroopsToSend=send,
                    GoldToSend=c.Gold/5,FoodToSend=c.Food/4 });
            }
        }
        var ready = borders.Where(c => c.Troops >= 950 && Staff(c).Count > 1).ToHashSet();
        var targets = w.Cities.Where(c => c.OwnerFactionId != id && ready.Any(b => b.ConnectedCityIds.Contains(c.Id)))
            .OrderByDescending(c => ready.Where(b => b.ConnectedCityIds.Contains(c.Id)).Sum(b => b.Troops)
                - (w.CanFactionViewCity(id,c.Id) ? c.Troops : c.OwnerFactionId == 0 ? 1400 : 2300)).ToArray();
        foreach (var target in targets)
        {
            var bases = ready.Where(b => b.ConnectedCityIds.Contains(target.Id)).OrderByDescending(b => b.Troops).Take(3).ToArray();
            if (bases.Length == 0) continue;
            int threshold = w.CanFactionViewCity(id,target.Id) ? target.Troops * 3 / 2 + 300 :
                target.OwnerFactionId == 0 ? 2200 : 3600;
            if (bases.Sum(b => b.Troops * 4 / 5) < threshold) continue;
            foreach (var b in bases)
            {
                var officers = Staff(b);
                var leaders = officers.Take(System.Math.Min(4, officers.Count/2)).ToList();
                var troops = b.Troops * 4 / 5;
                var pools = new[] { (TroopType.Infantry,b.InfantryTroops), (TroopType.Archer,b.ArcherTroops),
                    (TroopType.Cavalry,b.CavalryTroops), (TroopType.Spearman,b.SpearmanTroops),
                    (TroopType.Crossbow,b.CrossbowTroops) }.OrderByDescending(p => p.Item2).ToArray();
                var units = new List<AttackOfficerDeploymentData>();
                foreach (var (type,total) in pools)
                {
                    if (total <= 0 || troops <= 0 || units.Count == leaders.Count) break;
                    int send = System.Math.Min(total,troops);
                    units.Add(new() { OfficerId=leaders[units.Count], TroopType=type, TroopCount=send });
                    troops -= send;
                }
                if (units.Count == 0) continue;
                var result = resolver.Execute(new CommandRequest { Type=CommandType.Attack, ActorFactionId=id,
                    SourceCityId=b.Id, TargetCityId=target.Id, TroopsToSend=units.Sum(u=>u.TroopCount),
                    GoldToSend=b.Gold/4, FoodToSend=b.Food/4, AttackOfficerDeployments=units,
                    OfficerIds=units.Select(u=>u.OfficerId).ToList() });
                if (result.Success) ready.Remove(b);
            }
        }
        foreach (var b in borders)
        {
            int officer = Staff(b).LastOrDefault();
            if (officer == 0 || b.Troops >= 6000 || b.Loyalty < 60) continue;
            int recruit = Math.Min(1600,Math.Min(RecruitRules.GetMaxRecruitableCount(b,TroopType.Infantry),
                RecruitRules.AffordableInfantry(b.Gold-100,b.Food-350)));
            if (recruit >= 100)
                resolver.Execute(new CommandRequest { Type=CommandType.Recruit, ActorFactionId=id, SourceCityId=b.Id,
                    TroopsToSend=recruit, RecruitTroopType=TroopType.Infantry, OfficerIds=[officer] });
        }
    }
}
#endif
