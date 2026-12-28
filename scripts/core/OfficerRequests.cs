using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static partial class OfficerRequests
{
    internal const int Cooldown = 6;
    internal static bool Open(OfficerRequest r) => r.Status is RequestStatus.Pending or RequestStatus.Deferred or RequestStatus.Promised;
    internal static InternalAffairsJobType? Job(OfficerRequestKind kind) => kind switch
    {
        OfficerRequestKind.Farming => InternalAffairsJobType.Farm,
        OfficerRequestKind.Trade => InternalAffairsJobType.Commercial,
        _ => null
    };
    internal static int Cost(OfficerRequestKind kind) => kind switch
    {
        OfficerRequestKind.Reward => 2 * CommandResolver.PersonnelBonusGoldPerLoyalty,
        OfficerRequestKind.Recommend => CommandResolver.HireOfficerGoldCost,
        _ => Job(kind) is { } job ? InternalAffairsPlanningRules.GetRecommendedInternalAffairsGold(job, 1) : 0
    };

    private static bool Relevant(WorldState w, FactionData f, OfficerData o, CityData c, OfficerRequest request)
    {
        if (o.Id == f.RulerOfficerId || !o.IsAliveIn(w.Year) || o.CaptiveFactionId > 0 || o.JailedCityId > 0 ||
            !f.OfficerIds.Contains(o.Id) || o.CityId != c.Id || !c.OfficerIds.Contains(o.Id) || c.OwnerFactionId != f.Id)
            return false;
        var kind = request.Kind;
        if (IsSortie(request) || kind is OfficerRequestKind.Reunion or OfficerRequestKind.Reinforce)
            return StillRelevant(w, f, o, c, request);
        if (kind == OfficerRequestKind.Audience) return o.Loyalty < 70;
        if (kind == OfficerRequestKind.Appointment) return Vacancy(w, f, o, c, request.Post);
        if (kind == OfficerRequestKind.Reward) return o.Loyalty is >= 70 and < 85;
        if (kind == OfficerRequestKind.Transfer) return CanTransfer(w, f, o, c, request.DestinationId);
        if (kind == OfficerRequestKind.Recommend) return CanRecommend(w, f, c, request.NomineeId);
        if (Job(kind) is not { } job || c.PrefectAuthorizationType == PrefectAuthorizationType.Full ||
            (job == InternalAffairsJobType.Farm ? c.Farm : c.Commercial) >= 90) return false;
        return !(c.PrefectPlanRemainingMonths > 0 && c.PrefectPlanJobType == job) &&
            !w.InternalAffairsSchedules.Any(s => s.CityId == c.Id && s.JobType == job &&
                s.State is InternalAffairsScheduleState.Active or InternalAffairsScheduleState.Paused);
    }

    private static void Close(OfficerRequest r, RequestStatus status, int now)
    {
        r.Status = status;
        r.Answered = now;
    }

    internal static void Reconcile(WorldState w, int player)
    {
        int now = QuestRules.Date(w);
        var f = w.GetFaction(player);
        foreach (var r in w.OfficerRequests.Entries.Where(r => r.FactionId == player && Open(r)))
        {
            if (r.Status == RequestStatus.Promised) CheckPromise(w, r, false);
            else if (now > r.Deadline) Close(r, RequestStatus.Expired, now);
            else if (f == null || f.RulerOfficerId != r.RulerId || w.GetOfficer(r.OfficerId) is not { } o ||
                w.GetCity(r.CityId) is not { } c || !Relevant(w, f, o, c, r))
                Close(r, RequestStatus.Withdrawn, now);
            else if (r.Status == RequestStatus.Deferred && now > r.Issued) r.Status = RequestStatus.Pending;
        }
    }

    internal static void Advance(WorldState w, int player)
    {
        var board = w.OfficerRequests;
        int now = QuestRules.Date(w);
        Reconcile(w, player);
        if (board.LastProcessed >= now || w.GetFaction(player) is not { IsPlayer: true } f) return;
        board.LastProcessed = now;
        board.Entries.RemoveAll(r => !Open(r) && now - r.Answered >= 24);
        int limit = board.Frequency switch
        {
            RequestFrequency.Occasional when now % 3 == 0 => 1,
            RequestFrequency.Normal => 1, RequestFrequency.Frequent => 3, _ => 0
        };
        var recent = board.Entries.Where(r => r.FactionId == player).ToArray();
        limit = Math.Min(limit, 3 - recent.Count(Open));
        if (limit <= 0 || w.GetPendingSuccession(player) != null ||
            w.GetOfficer(f.RulerOfficerId) is not { } ruler || !ruler.IsAliveIn(w.Year)) return;
        var busy = recent.Where(Open).Select(r => r.CityId).ToHashSet();
        var cooling = recent.Where(r => Open(r) || now - r.Issued < Cooldown).Select(r => r.OfficerId).ToHashSet();
        var candidates = new List<(OfficerRequest Entry, int Score)>();
        var nominees = w.Officers.Where(x => x.CityId > 0 && w.GetCity(x.CityId)?.OwnerFactionId == player &&
            !f.OfficerIds.Contains(x.Id) && FreeOfficerMovement.IsVisibleFreeOfficer(w, x)).ToLookup(x => x.CityId);
        foreach (var id in f.OfficerIds.Distinct())
        {
            if (id == f.RulerOfficerId || cooling.Contains(id) || w.GetOfficer(id) is not { } o ||
                busy.Contains(o.CityId) || w.GetCity(o.CityId) is not { } c || !AnnualCouncil.Available(w, f, o)) continue;
            void Offer(OfficerRequestKind kind, int score, string post = "", int destination = 0, int nominee = 0)
            {
                var entry = new OfficerRequest(player, f.RulerOfficerId, id, c.Id, kind, now, now + 1)
                    { Post = post, DestinationId = destination, NomineeId = nominee };
                if (Relevant(w, f, o, c, entry)) candidates.Add((entry, score));
            }
            Offer(OfficerRequestKind.Audience, 300 - o.Loyalty);
            int funds = CityBudget.AfterPendingOrders(w, c).Gold;
            if (funds >= Cost(OfficerRequestKind.Reward))
                Offer(OfficerRequestKind.Reward, 100 + (85 - o.Loyalty) + Math.Min(12, o.BattleExperience / 10));
            foreach (string post in AvailablePosts(o))
                Offer(OfficerRequestKind.Appointment, 50 + Fit(o, post) + o.Ambition / 10, post);
            if (!CommandOfficerAssignmentRules.CanReceiveOrder(w, o)) continue;
            AddFieldRequests(w, f, o, c, now, candidates);
            if (funds >= Cost(OfficerRequestKind.Recommend))
                foreach (var person in nominees[c.Id])
                    Offer(OfficerRequestKind.Recommend, RecommendationScore(o, person), nominee: person.Id);
            if (Unposted(f, o))
                foreach (var dst in c.ConnectedCityIds.Distinct().OrderBy(x => x))
                    Offer(OfficerRequestKind.Transfer, o.HomeCityId == dst ? 145 : 102, destination: dst);
            foreach (var kind in new[] { OfficerRequestKind.Farming, OfficerRequestKind.Trade })
            {
                if (funds < Cost(kind)) continue;
                bool farm = kind == OfficerRequestKind.Farming;
                int fit = o.ActionPersonality switch
                {
                    OfficerActionPersonality.Cautious or OfficerActionPersonality.Conservative when farm => 12,
                    OfficerActionPersonality.Cunning when !farm => 12, _ => 0
                };
                Offer(kind, 100 - (farm ? c.Farm : c.Commercial) + fit + o.Politics / 5);
            }
        }
        // Keep a quiet month in each rolling quarter, except for urgent relief and rescue.
        bool quiet = board.Frequency == RequestFrequency.Normal && recent.Count(x => now - x.Issued < 3) >= 2;
        foreach (var item in candidates.OrderByDescending(x => x.Score).ThenBy(x => x.Entry.OfficerId))
        {
            var r = item.Entry;
            if (quiet && r.Kind is not (OfficerRequestKind.Reinforce or OfficerRequestKind.Rescue)) continue;
            if (recent.Any(x => now - x.Issued < 12 && x.OfficerId == r.OfficerId && x.Kind == r.Kind &&
                x.CityId == r.CityId && x.Post == r.Post && x.DestinationId == r.DestinationId &&
                x.NomineeId == r.NomineeId && x.RelativeId == r.RelativeId && x.EnemyId == r.EnemyId &&
                x.CampaignId == r.CampaignId)) continue;
            if (busy.Contains(item.Entry.CityId) || Conflicts(w, f, item.Entry)) continue;
            busy.Add(item.Entry.CityId);
            board.Entries.Add(item.Entry);
            if (--limit == 0) break;
        }
    }

    internal static bool Respond(WorldState w, int player, OfficerRequest r, RequestStatus response,
        CommandResolver resolver, out CommandResult? result)
    {
        result = null;
        Reconcile(w, player);
        int now = QuestRules.Date(w);
        if (!Open(r) || r.FactionId != player || !w.OfficerRequests.Entries.Any(x => ReferenceEquals(x, r)) ||
            w.GetFaction(player) is not { IsPlayer: true } f || w.GetPendingSuccession(player) != null ||
            w.GetOfficer(r.OfficerId) is not { } o || w.GetOfficer(r.RulerId) is not { } ruler ||
            !ruler.IsAliveIn(w.Year) || w.IsBattleResolutionPhase) return false;
        if (r.Status == RequestStatus.Promised)
        {
            if (response != RequestStatus.Approved || WaitingForOrder(w, r) || !CanExecutePromise(w, f, o, r))
                return false;
        }
        else if (response == RequestStatus.Promised)
        {
            r.PromisedAt = now;
            r.PromiseDue = DueIfPromised(w, r);
            r.Status = RequestStatus.Promised;
            return true;
        }
        if (response == RequestStatus.Deferred && r.Status == RequestStatus.Pending && now < r.Deadline)
        {
            r.Status = response;
            return true;
        }
        if (response is not (RequestStatus.Approved or RequestStatus.Declined)) return false;
        if (response == RequestStatus.Approved)
        {
            if (!AnnualCouncil.Available(w, f, o) || IsSortie(r)) return false;
            if (Job(r.Kind) is { } job)
            {
                if (!CommandOfficerAssignmentRules.CanReceiveOrder(w, o)) return false;
                result = resolver.ScheduleInternalAffairs(player, r.CityId, o.Id, job, 1, investedGold: Cost(r.Kind));
                if (!result.Success) return false;
            }
            else if (r.Kind == OfficerRequestKind.Audience)
            {
                if (!AnnualCouncil.Available(w, f, ruler)) return false;
            }
            else if (r.Kind == OfficerRequestKind.Reinforce)
            {
                if (!SendRelief(w, o, r)) return false;
            }
            else
            {
                result = ApprovePersonnel(w, f, o, r, resolver);
                if (result?.Success != true) return false;
            }
        }
        Finish(w, r, response);
        return true;
    }

    private static void Finish(WorldState w, OfficerRequest r, RequestStatus response)
    {
        if (!Open(r)) return;
        if (r.Status == RequestStatus.Promised)
        {
            if (IsSortie(r) || r.Kind == OfficerRequestKind.Audience)
                SettlePromise(w, r, true);
            return;
        }
        int delta = response == RequestStatus.Approved ? 2 : -1;
        int before = w.OfficerBonds.FirstOrDefault(b => b.From == r.OfficerId && b.To == r.RulerId)?.Affection ?? 0;
        new StoryPair(r.OfficerId, r.RulerId).Apply(w, new(StoryWrite.AddAffection, Value: delta));
        r.AffectionChange = Math.Clamp(before + delta, -100, 100) - before;
        Close(r, response, QuestRules.Date(w));
    }
}
