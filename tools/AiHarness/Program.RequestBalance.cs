using ThreeKingdom.Core;
using ThreeKingdom.Data;
using static ThreeKingdom.Core.OfficerRequests;

namespace AiHarness;

internal static partial class Program
{
    private static void RunRequestBalance(int samples)
    {
        if (samples < 1) throw new ArgumentOutOfRangeException(nameof(samples));
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        var locale = new LocalizationService();
        locale.LoadFromFileSystem(GetLocalizationDirectoryPath());
        Console.WriteLine("seed,side,full,policy,issued,repeated,work,peak,kept,broken,released,loyaltyDelta,meanLoyalty");
        for (int sample = 0; sample < samples; sample++)
        foreach (var side in new[] { "2", "4", "custom" })
        foreach (bool full in new[] { false, true })
        {
            string? control = null;
            foreach (var policy in new[] { "Off", "Occasional", "Normal", "Frequent", "Keep", "Later", "Break" })
            {
                int seed = 72500 + sample;
                var w = BalanceWorld(data, locale, side, seed);
                var f = w.Factions.Single(x => x.IsPlayer);
                var ai = w.Factions.First(x => !x.IsPlayer);
                foreach (var c in w.Cities.Where(c => c.OwnerFactionId == f.Id))
                {
                    var governor = Governance.Governor(w, c) ?? c.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()
                        .FirstOrDefault(o => o.Id != f.RulerOfficerId && AnnualCouncil.Available(w, f, o));
                    if (governor != null) OfficerAppointmentRules.AddAppointment(governor, OfficerAppointmentRules.Governor);
                    c.PrefectAuthorizationType = full && governor != null ? PrefectAuthorizationType.Full : PrefectAuthorizationType.None;
                }
                var (turn, resolver, _) = CreateServices(w);
                var b = w.OfficerRequests;
                b.Frequency = Enum.TryParse<RequestFrequency>(policy, out var frequency) ? frequency : RequestFrequency.Normal;
                var all = new List<OfficerRequest>();
                int peak = 0, repeated = 0;
                void Check(bool ok, string reason)
                {
                    if (!ok) throw new InvalidOperationException($"{seed}/{side}/{full}/{policy}/{w.Year}/{w.Month} {reason}");
                }
                for (int step = 0; step < 66; step++)
                {
                    if (step == 60) b.Frequency = RequestFrequency.Off;
                    int last = b.LastProcessed;
                    Advance(w, ai.Id);
                    Check(b.LastProcessed == last, "AI consumed player tick");
                    turn.ResolvePendingCommands(resolver);
                    turn.AdvanceMonth();
                    turn.ApplyMonthlyEconomy();
                    int now = QuestRules.Date(w);
                    int count = b.Entries.Count;
                    Advance(w, f.Id);
                    Check(b.LastProcessed == now && b.Entries.Count == count, "month replay");
                    var active = b.Entries.Where(Open).ToArray();
                    peak = Math.Max(peak, active.Length);
                    Check(active.Length <= 3 && active.DistinctBy(x => x.CityId).Count() == active.Length, "open limit");
                    Check(b.Entries.All(x => x.FactionId == f.Id && (Open(x) || now - x.Answered < 24)), "history");
                    var fresh = b.Entries.Where(x => x.Issued == now).ToArray();
                    int cap = b.Frequency switch
                    {
                        RequestFrequency.Normal => 1, RequestFrequency.Frequent => 3,
                        RequestFrequency.Occasional when w.Month % 3 == 1 => 1, _ => 0
                    };
                    Check(fresh.Length <= cap, "frequency");
                    foreach (var r in fresh)
                    {
                        Check(!all.Any(x => x.OfficerId == r.OfficerId && now - x.Issued < 6), "cooldown");
                        Check(Job(r.Kind) == null || w.GetCity(r.CityId)!.PrefectAuthorizationType != PrefectAuthorizationType.Full, "delegation");
                        if (all.Any(x => x.OfficerId == r.OfficerId && x.Kind == r.Kind && x.CityId == r.CityId &&
                            x.Post == r.Post && x.DestinationId == r.DestinationId && x.NomineeId == r.NomineeId &&
                            x.RelativeId == r.RelativeId && x.CampaignId == r.CampaignId && x.EnemyId == r.EnemyId &&
                            now - x.Issued < 12)) repeated++;
                        if (b.Frequency == RequestFrequency.Normal && r.Kind is not (OfficerRequestKind.Rescue or OfficerRequestKind.Reinforce))
                            Check(all.Count(x => now - x.Issued < 3) < 2, "rolling limit");
                        all.Add(r);
                        if (policy is "Keep" or "Later" or "Break" && (policy == "Break" || !IsSortie(r)))
                            Respond(w, f.Id, r, RequestStatus.Promised, resolver, out _);
                    }
                    if (policy is "Keep" or "Later")
                        foreach (var r in active.Where(x => x.Status == RequestStatus.Promised && (policy == "Keep" || x.PromisedAt < now)))
                            Respond(w, f.Id, r, RequestStatus.Approved, resolver, out _);
                }
                Check(!all.Any(Open), "unfinished after drain");
                Check(repeated == 0, "same petition within a year");
                if (policy is not ("Keep" or "Later" or "Break"))
                {
                    var snapshot = string.Join(",", w.Officers.Select(o => o.Loyalty)) + "/" +
                        string.Join(",", w.Cities.Select(c => $"{c.Gold}:{c.Food}:{c.InfantryTroops}"));
                    control ??= snapshot;
                    Check(snapshot == control, "unanswered requests changed economy or loyalty");
                }
                int Total(RequestStatus s) => all.Count(r => r.Status == s);
                double mean = f.OfficerIds.Where(id => id != f.RulerOfficerId).Select(id => w.GetOfficer(id)!.Loyalty).DefaultIfEmpty().Average();
                Console.WriteLine(FormattableString.Invariant($"{seed},{side},{full},{policy},{all.Count},{repeated},{all.Count(x => Job(x.Kind) != null)},{peak},{Total(RequestStatus.Kept)},{Total(RequestStatus.Broken)},{Total(RequestStatus.Released)},{all.Sum(x => x.LoyaltyChange)},{mean:F2}"));
            }
        }
    }
}
