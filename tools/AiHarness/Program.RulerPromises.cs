using ThreeKingdom.Core;
using ThreeKingdom.Data;
using Kind = ThreeKingdom.Data.OfficerRequestKind;
using Status = ThreeKingdom.Data.RequestStatus;

namespace AiHarness;

internal static partial class Program
{
    private static void TestRulerPromises()
    {
        var lord = new OfficerData { Id = 1, Name = "Lord", CityId = 1 };
        var o = new OfficerData { Id = 2, Name = "Volunteer", CityId = 1, Loyalty = 75, Politics = 90,
            Intelligence = 65, Charm = 65, Leadership = 80, ActionPersonality = OfficerActionPersonality.Bold };
        var f = new FactionData { Id = 1, IsPlayer = true, RulerOfficerId = 1, OfficerIds = [1, 2] };
        var c = new CityData { Id = 1, Name = "Seat", OwnerFactionId = 1, Gold = 5000, Food = 5000,
            Farm = 30, InfantryTroops = 4000, OfficerIds = [1, 2], ConnectedCityIds = [2] };
        var dst = new CityData { Id = 2, Name = "Front", OwnerFactionId = 2, ConnectedCityIds = [1] };
        var w = new WorldState { Year = 190, Month = 12, Officers = [lord, o], Cities = [c, dst],
            Factions = [f, new() { Id = 2 }] };
        var (turn, resolver, _) = CreateServices(w);
        w.OfficerRequests.Frequency = RequestFrequency.Off;
        bool Answer(OfficerRequest r, RequestStatus status) => OfficerRequests.Respond(w, 1, r, status, resolver, out _);
        OfficerRequest Pledge(Kind kind, string post = "", int destination = 0, int campaign = 0, int nominee = 0)
        {
            int now = QuestRules.Date(w);
            var r = new OfficerRequest(1, 1, 2, 1, kind, now, now + 1)
                { Post = post, DestinationId = destination, EnemyId = kind is Kind.Sortie or Kind.Reinforce ? 2 : 0,
                    CampaignId = campaign, NomineeId = nominee };
            w.OfficerRequests.Entries.Add(r);
            if (!Answer(r, Status.Promised)) throw new InvalidOperationException($"AZ4 failed to pledge {kind}");
            return r;
        }
        var reward = Pledge(Kind.Reward);
        Assert(reward.PromiseDue == 191 * 12 + 4 && c.Gold == 5000 && o.Loyalty == 75 && w.OfficerBonds.Count == 0 &&
            !Answer(reward, Status.Promised) && !Answer(reward, Status.Declined), "AZ4 pledge is binding and free across December", "");
        w.Year = 191;
        w.Month = 5;
        OfficerRequests.Reconcile(w, 1);
        Assert(reward.Status == Status.Promised && resolver.ExecutePersonnelBonus(1, 1, 2, 100, 0).Success &&
            reward.Status == Status.Promised, "AZ4 smaller gift cannot fulfill promise", "");
        Assert(resolver.ExecutePersonnelBonus(1, 1, 2, 200, 0).Success && reward.Status == Status.Kept &&
            reward.LoyaltyChange == 5 && o.Loyalty == 83 && reward.AffectionChange == 10 &&
            w.OfficerBonds.Single().Memories.Contains("ruler_kept_word") && !Answer(reward, Status.Approved),
            "AZ4 manual reward counts once on final month", "");
        w.Month++;
        var post = Pledge(Kind.Appointment, OfficerAppointmentRules.Governor);
        w.Month = 11;
        turn.AdvanceMonth();
        OfficerRequests.Reconcile(w, 1);
        OfficerRequests.ClosePromiseMonth(w, 1);
        var bond = w.OfficerBonds.Single();
        Assert(post.Status == Status.Broken && post.LoyaltyChange == -5 && post.AffectionChange == -15 &&
            bond.Affection == -5 && bond.Memories.Contains("ruler_broke_word") && !bond.Memories.Contains("ruler_kept_word"),
            "AZ4 one penalty and persistent broken word", "");
        var another = Pledge(Kind.Appointment, OfficerAppointmentRules.Governor);
        Assert(resolver.ExecuteAssignOfficerAppointment(1, 1, 2, OfficerAppointmentRules.Governor).Success &&
            another.Status == Status.Kept && w.OfficerBonds.Single().Memories.Contains("ruler_kept_word") &&
            !w.OfficerBonds.Single().Memories.Contains("ruler_broke_word"), "AZ4 appointment restores trust memory", "");
        w.Year++;
        w.Month = 1;
        var farm = Pledge(Kind.Farming);
        Assert(Answer(farm, Status.Approved) && OfficerRequests.WaitingForOrder(w, farm) &&
            !Answer(farm, Status.Approved) && farm.Status == Status.Promised, "AZ4 schedule alone gives no credit", "");
        resolver.ResolveInternalAffairsSchedules();
        Assert(farm.Status == Status.Kept, "AZ4 farming settles after work", "");
        w.Month++;
        var truce = Pledge(Kind.Sortie, destination: 2);
        var relation = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 2);
        relation.Status = DiplomacyStatusType.Truce;
        relation.RemainingMonths = 2;
        OfficerRequests.Reconcile(w, 1);
        Assert(truce.Status == Status.Released && truce.ReleaseReason == PromiseRelease.Treaty &&
            truce.LoyaltyChange == 0 && truce.AffectionChange == 0, "AZ4 treaty releases without penalty", "");
        relation.RemainingMonths = 0;
        w.Month++;
        var attack = Pledge(Kind.Sortie, destination: 2);
        Assert(resolver.Execute(new() { Type = CommandType.Attack, ActorFactionId = 1, SourceCityId = 1,
            TargetCityId = 2, OfficerIds = [2], AttackOfficerDeployments = [new() { OfficerId = 2, TroopCount = 600 }] }).Success &&
            attack.Status == Status.Kept && attack.AffectionChange == 2 && attack.LoyaltyChange == 0, "AZ5 same-month sortie has no extra payout", "");
        w.PendingCommands.Clear();
        w.Month++;
        o.Appointments.Clear();
        dst.OwnerFactionId = 1;
        var siege = new ActiveBattleCampaignData { Id = 44, SourceCityId = 3, TargetCityId = 2,
            AttackerFactionId = 2, DefenderFactionId = 1, Stage = CampaignStage.CityBattle };
        w.ActiveBattleCampaigns.Add(siege);
        var relief = Pledge(Kind.Reinforce, destination: 2, campaign: siege.Id);
        int loyalty = o.Loyalty;
        siege.Stage = CampaignStage.Resolved;
        OfficerRequests.Reconcile(w, 1);
        Assert(relief.PromiseDue == QuestRules.Date(w) + 1 && relief.Status == Status.Released &&
            relief.ReleaseReason == PromiseRelease.CampaignEnded && o.Loyalty == loyalty &&
            !Answer(relief, Status.Approved), "AZ4 ended siege releases relief pledge without penalty", "");
        w.Month++;
        siege.Id++;
        siege.Stage = CampaignStage.CityBattle;
        var help = Pledge(Kind.Reinforce, destination: 2, campaign: siege.Id);
        Assert(Answer(help, Status.Approved) && help.Status == Status.Kept && help.AffectionChange == 2 &&
            siege.Reinforcements.Count == 1, "AZ4 actual reinforcement dispatch fulfills promise", "");
        siege.Stage = CampaignStage.Resolved;
        w.Month++;
        var candidate = new OfficerData { Id = 3, CityId = 1, Name = "Candidate" };
        w.Officers.Add(candidate);
        var hire = Pledge(Kind.Recommend, nominee: candidate.Id);
        Assert(Answer(hire, Status.Approved) && hire.Status == Status.Kept &&
            w.PendingCommands.Single().TargetOfficerId == candidate.Id, "AZ4 nomination counts when envoy is ordered", "");
        w.PendingCommands.Clear();
        w.Month++;
        var transfer = Pledge(Kind.Transfer, destination: 2);
        Assert(Answer(transfer, Status.Approved) && OfficerRequests.WaitingForOrder(w, transfer) &&
            resolver.ResolvePendingCommand(w.PendingCommands.Single()).Success && transfer.Status == Status.Kept &&
            o.CityId == 2, "AZ4 transfer counts on arrival", "");
    }
}
