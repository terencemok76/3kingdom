using System;
using System.Linq;
using ThreeKingdom.Data;
using Kind = ThreeKingdom.Data.OfficerRequestKind;

namespace ThreeKingdom.Core;

internal static partial class OfficerRequests
{
    private const string KeptWord = "ruler_kept_word";
    private const string BrokenWord = "ruler_broke_word";
    internal static int MemoryWeight(string key) => key switch { KeptWord => 4, BrokenWord => -8, _ => 0 };
    internal static string MemoryName(string key, bool zh) => key switch
    {
        KeptWord => zh ? "君主守信" : "Ruler kept word",
        BrokenWord => zh ? "君主失信" : "Ruler broke word",
        _ => key
    };

    internal static int DueIfPromised(WorldState w, OfficerRequest r) =>
        QuestRules.Date(w) + (r.Kind == Kind.Reinforce ? 1 : 5);

    internal static void ClosePromiseMonth(WorldState w, int player)
    {
        foreach (var r in w.OfficerRequests.Entries.Where(x => x.FactionId == player && x.Status == RequestStatus.Promised))
            CheckPromise(w, r, true);
    }

    // A pledge keeps its original subject. Temporary shortages, a new policy, or a
    // competing appointment cannot silently cancel the ruler's obligation.
    private static PromiseRelease ReleaseReason(WorldState w, OfficerRequest r)
    {
        var f = w.GetFaction(r.FactionId);
        if (f == null || f.RulerOfficerId != r.RulerId || w.GetOfficer(r.RulerId)?.IsAliveIn(w.Year) != true)
            return PromiseRelease.Succession;
        if (w.GetOfficer(r.OfficerId) is not { } o || !o.IsAliveIn(w.Year) || !f.OfficerIds.Contains(o.Id) ||
            o.CaptiveFactionId > 0 || o.JailedCityId > 0) return PromiseRelease.OfficerUnavailable;
        if (w.GetCity(r.CityId)?.OwnerFactionId != f.Id) return PromiseRelease.CityLost;
        if (IsSortie(r))
        {
            if (w.GetCity(r.DestinationId)?.OwnerFactionId != r.EnemyId) return PromiseRelease.TargetChanged;
            if (CommandDiplomacyRules.HasActiveDiplomacyBlock(w, f.Id, r.EnemyId)) return PromiseRelease.Treaty;
            if (r.Kind == Kind.Rescue && (w.GetOfficer(r.RelativeId) is not { } kin || !kin.IsAliveIn(w.Year) ||
                kin.CaptiveFactionId != r.EnemyId || kin.JailedCityId != r.DestinationId))
                return PromiseRelease.TargetChanged;
        }
        if (r.Kind is Kind.Transfer or Kind.Reunion && w.GetCity(r.DestinationId)?.OwnerFactionId != f.Id)
            return PromiseRelease.CityLost;
        if (r.Kind == Kind.Reunion && (w.GetOfficer(r.RelativeId) is not { } other ||
            !other.IsAliveIn(w.Year) || !f.OfficerIds.Contains(other.Id) || other.CaptiveFactionId > 0 ||
            other.CityId != r.DestinationId)) return PromiseRelease.TargetChanged;
        if (r.Kind == Kind.Recommend && (w.GetOfficer(r.NomineeId) is not { } nominee ||
            !FreeOfficerMovement.IsVisibleFreeOfficer(w, nominee) || nominee.CityId != r.CityId))
            return PromiseRelease.TargetChanged;
        if (r.Kind == Kind.Reinforce && (w.GetCity(r.DestinationId)?.OwnerFactionId != f.Id ||
            !w.ActiveBattleCampaigns.Any(b => b.Id == r.CampaignId &&
            b.Stage != CampaignStage.Resolved && b.DefenderFactionId == f.Id && b.TargetCityId == r.DestinationId &&
            b.AttackerFactionId == r.EnemyId))) return PromiseRelease.CampaignEnded;
        return PromiseRelease.None;
    }

    private static void CheckPromise(WorldState w, OfficerRequest r, bool closing)
    {
        int now = QuestRules.Date(w);
        var reason = ReleaseReason(w, r);
        if (reason != PromiseRelease.None)
        {
            r.ReleaseReason = reason;
            Close(r, RequestStatus.Released, now);
            return;
        }
        if (now > r.PromiseDue || closing && now == r.PromiseDue) SettlePromise(w, r, false);
    }

    internal static bool WaitingForOrder(WorldState w, OfficerRequest r) =>
        r.Status == RequestStatus.Promised && (Job(r.Kind) is { } job &&
            w.InternalAffairsSchedules.Any(s => s.CityId == r.CityId && s.OfficerId == r.OfficerId &&
                s.JobType == job && s.State == InternalAffairsScheduleState.Active) ||
            r.Kind is Kind.Transfer or Kind.Reunion && w.PendingCommands.Any(p => p.Type == CommandType.Move &&
                p.ActorFactionId == r.FactionId && p.TargetCityId == r.DestinationId && p.OfficerIds.Contains(r.OfficerId)));

    private static bool CanExecutePromise(WorldState w, FactionData f, OfficerData o, OfficerRequest r)
    {
        if (o.CityId != r.CityId || w.GetCity(r.CityId) is not { } c || !c.OfficerIds.Contains(o.Id)) return false;
        return r.Kind switch
        {
            Kind.Appointment => Vacancy(w, f, o, c, r.Post),
            Kind.Transfer => CanTransfer(w, f, o, c, r.DestinationId),
            Kind.Reunion or Kind.Reinforce => StillRelevant(w, f, o, c, r),
            Kind.Recommend => CanRecommend(w, f, c, r.NomineeId),
            Kind.Farming or Kind.Trade => CityBudget.AfterPendingOrders(w, c).Gold >= Cost(r.Kind),
            _ => true
        };
    }

    // Called only after the owning command has committed its effect. This also
    // recognizes actions taken outside the request journal.
    internal static void ObservePromise(WorldState w, int faction, int officer, int source,
        Func<OfficerRequest, bool> matches)
    {
        foreach (var r in w.OfficerRequests.Entries)
        {
            if (r.Status != RequestStatus.Promised || r.FactionId != faction || r.OfficerId != officer ||
                r.CityId != source || !matches(r)) continue;
            CheckPromise(w, r, false);
            if (r.Status == RequestStatus.Promised) SettlePromise(w, r, true);
        }
    }

    private static void SettlePromise(WorldState w, OfficerRequest r, bool kept)
    {
        if (r.Status != RequestStatus.Promised || w.GetOfficer(r.OfficerId) is not { } o) return;
        int priorTrust = CouncilDeliberation.Trust(w, o, r.RulerId);
        int affection = w.OfficerBonds.FirstOrDefault(b => b.From == o.Id && b.To == r.RulerId)?.Affection ?? 0;
        bool immediate = kept && QuestRules.Date(w) == r.PromisedAt;
        int delta = immediate ? 2 : kept ? 10 : -15;
        var pair = new StoryPair(o.Id, r.RulerId);
        pair.Apply(w, new(StoryWrite.AddAffection, Value: delta));
        pair.Apply(w, new(StoryWrite.Forget, kept ? BrokenWord : KeptWord));
        pair.Apply(w, new(StoryWrite.Remember, kept ? KeptWord : BrokenWord));
        r.AffectionChange = Math.Clamp(affection + delta, -100, 100) - affection;
        r.LoyaltyChange = immediate ? 0 : Math.Clamp(o.Loyalty + (kept ? 5 : -5), 0, 100) - o.Loyalty;
        o.Loyalty += r.LoyaltyChange;
        r.TrustChange = CouncilDeliberation.Trust(w, o, r.RulerId) - priorTrust;
        Close(r, kept ? RequestStatus.Kept : RequestStatus.Broken, QuestRules.Date(w));
    }
}
