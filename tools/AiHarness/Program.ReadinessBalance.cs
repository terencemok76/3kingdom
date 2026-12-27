using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunReadinessBalance(int samples, bool originalGarrisons)
    {
        if (samples <= 0) throw new ArgumentOutOfRangeException(nameof(samples));
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        var path = Directory.CreateDirectory(Path.Combine(data, "..", "tmpbuild",
            "readiness-ax8-" + (originalGarrisons ? "original-" : "") + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"))).FullName;
        Console.WriteLine(path);
        using var months = File.CreateText(Path.Combine(path, "months.csv"));
        using var runs = File.CreateText(Path.Combine(path, "runs.csv"));
        const string columns = "seed,side,shock,mode";
        months.WriteLine(columns + ",year,month,source,target,active,scouted,enemy,mobile,required,ready,food,loyalty,requested,sent,arrived,inTransit,shortages");
        runs.WriteLine(columns + ",active,known,ready,shortages,lowGold,lowLoyalty,requested,sent,arrived,grain,rams,finalTroops,finalFood,reliefGold,finalGold,frontDefense");
        int count = 0, totalSent = 0, totalKnown = 0;
        for (int i = 0; i < samples; i++)
        foreach (int side in originalGarrisons ? new[] { 2, 4 } : new[] { 1, 2, 4 })
        foreach (bool shock in new[] { false, true })
        foreach (string mode in new[] { "Control", "Limited", "Offensive", "Rest", "Defend" })
        {
            int seed = 71800 + i;
            string key = $"{seed},{side},{shock},{mode}";
            var w = side == 1 ? PrefectWorld(seed, false) : BalanceWorld(data, locale, side.ToString(), seed);
            var f = w.GetFaction(side)!;
            var towns = w.Cities.Where(c => c.OwnerFactionId == side).ToArray();
            foreach (var c in towns)
            {
                var governor = Governance.Governor(w, c) ?? c.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()
                    .FirstOrDefault(o => o.Id != f.RulerOfficerId && AnnualCouncil.Available(w, f, o));
                if (governor == null) continue;
                OfficerAppointmentRules.AddAppointment(governor, OfficerAppointmentRules.Governor);
                c.PrefectAuthorizationType = PrefectAuthorizationType.Full;
            }
            var (turn, resolver, _) = CreateServices(w);
            void Check(bool ok, string rule)
            {
                if (!ok) throw new InvalidOperationException($"{key},{w.Year},{w.Month}: {rule}");
            }
            var routes = CouncilMilitary.Routes(w, side).Where(r => PrefectSupply.Participates(w, f, r.Source)).ToArray();
            Check(routes.Length > 0, "no delegated route");
            int active = 0, known = 0, ready = 0, shortages = 0, poor = 0, low = 0, recruits = 0;
            int sent = 0, arrived = 0, grain = 0, rams = 0, relief = 0, defense = 0;
            int InTransit() => w.PendingCommands.Where(p => p.IsTraveling && p.ActorFactionId == side)
                .Sum(p => p.TroopAllocation.Total);
            for (int y = 0; y < 5; y++)
            {
                var route = routes[(i + y) % routes.Length];
                var home = route.Source;
                var enemy = route.Target;
                var treaty = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, side, enemy.OwnerFactionId);
                var order = new AnnualMilitaryPlan(mode == "Offensive" ? MilitaryPosture.Offensive : MilitaryPosture.Limited,
                    enemy.OwnerFactionId, home.Id, enemy.Id);
                AnnualMilitaryPlan? selected = mode switch
                {
                    "Control" => null, "Rest" => new(MilitaryPosture.Rest),
                    "Defend" => new(MilitaryPosture.Defend), _ => order
                };
                var domestic = new[] { DomesticPolicy.Balanced, DomesticPolicy.Prosperity, DomesticPolicy.Recovery,
                    DomesticPolicy.Defense, DomesticPolicy.Expansion }[y];
                var session = AnnualCouncil.Prepare(w, side);
                Check(session != null && AnnualCouncil.Adopt(w, session, AnnualCouncil.Nationwide, domestic,
                    ForeignPolicy.Neutral, 0, resolver, military: selected), "annual adoption");
                var plan = f.LastAnnualPlan!;
                var policy = FactionPolicyRules.Resolve(w, side, domestic, ForeignPolicy.Neutral);
                for (int m = 1; m <= 12; m++)
                {
                    // Matched external shocks. Keep actual city economies, governor schedules and convoys.
                    Check(w.Month == m, "calendar");
                    bool cease = m == 9;
                    treaty.Status = cease ? DiplomacyStatusType.Truce : DiplomacyStatusType.Neutral;
                    treaty.RemainingMonths = cease ? 1 : 0;
                    w.CityIntelRecords.RemoveAll(x => x.ViewerFactionId == side && x.TargetCityId == enemy.Id);
                    if (m is not (1 or 7)) w.UpsertCityIntel(side, enemy.Id, 1);
                    if (!originalGarrisons)
                        enemy.InfantryTroops = (m switch { <= 3 => 1600, <= 7 => 4200, <= 10 => 750, _ => 2900 }) + 100 * (i % 5);
                    if (shock && m == 2) home.Food = 180;
                    var stage = AnnualReadiness.Project(w, f, plan);
                    var e = CouncilSiege.Assess(w, side, order, policy);
                    Check(!cease || stage == null && e == null, "truce ignored");
                    Check(stage == null || mode is "Limited" or "Offensive", "non-attack mobilized");
                    Check(e?.Required != null || stage is not { Infantry: > 0 }, "blind mobilization");
                    if (stage != null) active++;
                    if (e?.Required != null) known++;
                    bool supplied = e?.State == CouncilSiege.Readiness.Ready;
                    if (supplied) ready++;
                    int previous = InTransit(), dispatched = 0, delivered = 0, requested = 0;
                    resolver.ResolveInternalAffairsSchedules();
                    Check(!w.PendingCommands.Any(p => p.Type == CommandType.Attack), "automatic attack");
                    foreach (var p in turn.GetPendingCommandsExceptAttackInResolutionOrder())
                    {
                        var from = w.GetCity(p.SourceCityId)!;
                        var to = w.GetCity(p.TargetCityId);
                        if (p.Type == CommandType.CivilRelief && p.ActorFactionId == side) relief += p.GoldToSend;
                        if (p.Type == CommandType.Recruit && from.Id == home.Id)
                        {
                            requested += p.TroopsToSend;
                            if (stage != null) Check(from.Loyalty - RecruitRules.GetRecruitLoyaltyPenalty(requested) >=
                                AnnualReadiness.RecruitmentFloor, "loyalty buffer");
                        }
                        bool move = p.Type == CommandType.Move && p.ActorFactionId == side;
                        int troops = move ? p.TroopAllocation.Total : 0;
                        bool outbound = !p.IsTraveling;
                        if (move && outbound)
                        {
                            grain += p.FoodToSend;
                            rams += p.SiegeEngineAllocation.Ram;
                            if (troops > 0)
                            {
                                Check(stage is { Scouted: true } && to == home && troops + requested <= stage.Infantry &&
                                    dispatched == 0 && !AiConstructionRules.IsFrontlineCity(w, from) &&
                                    from.Troops - troops >= Math.Max(policy.Garrison, BattleCampaignService.MinimumCityGarrison),
                                    "unauthorized or unsafe transfer");
                                dispatched += troops;
                            }
                        }
                        int before = troops > 0 ? from.Troops + to!.Troops : 0;
                        var result = resolver.ResolvePendingCommand(p);
                        if (troops == 0) continue;
                        Check(result.Success && from.Troops + to!.Troops + (p.IsTraveling ? p.TroopAllocation.Total : 0)
                            == before + (outbound ? 0 : troops), "infantry accounting");
                        if (!p.IsTraveling) delivered += p.TroopAllocation.Total;
                    }
                    w.PendingCommands.RemoveAll(p => !p.IsTraveling);
                    Check(previous + dispatched == delivered + InTransit(), "transit accounting");
                    Check(towns.All(c => c.Gold >= 0 && c.Food >= 0 && c.Troops >= 0), "negative balance");
                    sent += dispatched;
                    arrived += delivered;
                    recruits += requested;
                    defense += home.Defense;
                    poor += towns.Count(c => c.Gold < 100);
                    low += towns.Count(c => c.Loyalty < StabilityForecast.LoyaltyGoal);
                    string row = $"{key},{w.Year},{m},{home.Id},{enemy.Id},{stage != null},{e?.Required != null},{enemy.Troops},{e?.Mobile},{e?.Required},{supplied},{home.Food},{home.Loyalty},{requested},{dispatched},{delivered},{InTransit()}";
                    turn.AdvanceMonth();
                    var economy = turn.ApplyMonthlyEconomy();
                    int shortage = economy.PlayerCityEconomyReports.Count(r => r.FoodShortage > 0);
                    shortages += shortage;
                    months.WriteLine($"{row},{shortage}");
                }
                Check(f.LastYearReview?.ClosingGoal?.Plan == plan &&
                    AnnualReadiness.Project(w, f, plan) == null, "annual closure");
            }
            runs.WriteLine($"{key},{active},{known},{ready},{shortages},{poor},{low},{recruits},{sent},{arrived},{grain},{rams},{towns.Sum(c=>c.Troops)},{towns.Sum(c=>c.Food)},{relief},{towns.Sum(c=>c.Gold)},{defense}");
            count++;
            totalSent += sent;
            totalKnown += known;
        }
        if ((!originalGarrisons && totalSent == 0) || totalKnown == 0) throw new InvalidOperationException("Missing coverage");
        Console.WriteLine($"READINESS PASS runs={count} months={count * 60} known={totalKnown} sent={totalSent}");
    }
}
