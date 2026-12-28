using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestOfficerRequests(WorldState w)
    {
        var (turn, resolver, _) = CreateServices(w);
        var f = w.GetFaction(2)!;
        var c = w.GetCity(9)!;
        var o = c.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>().First(x =>
            x.Id != f.RulerOfficerId && AnnualCouncil.Available(w, f, x));
        foreach (var city in w.Cities.Where(x => x.OwnerFactionId == f.Id))
            city.PrefectAuthorizationType = PrefectAuthorizationType.Full;
        // Isolate AZ1 work selection from new applications for vacant posts and transfers.
        foreach (var member in f.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>())
        {
            member.Loyalty = 90;
            member.ActionPersonality = OfficerActionPersonality.Balanced;
            if (member.Id != f.RulerOfficerId && member.Appointments.Count == 0)
                OfficerAppointmentRules.AddAppointment(member, OfficerAppointmentRules.Strategist);
        }
        o.Loyalty = 55;
        w.Month = 12;
        var board = w.OfficerRequests;
        void Tick() => OfficerRequests.Advance(w, f.Id);
        bool Answer(OfficerRequest entry, RequestStatus state) =>
            OfficerRequests.Respond(w, f.Id, entry, state, resolver, out _);
        Tick();
        Tick();
        var first = board.Entries.Single();
        Assert(first.OfficerId == o.Id && first.Kind == OfficerRequestKind.Audience &&
            first.Deadline == (w.Year + 1) * 12, "AZ1 one audience across December despite full delegation", "");
        Assert(Answer(first, RequestStatus.Deferred) && !Answer(first, RequestStatus.Deferred),
            "AZ1 one deferral only", "");
        board.Frequency = RequestFrequency.Off;
        turn.AdvanceMonth();
        board.Frequency = RequestFrequency.Normal;
        foreach (var free in w.Officers.Where(x => FreeOfficerMovement.IsVisibleFreeOfficer(w, x)))
            free.CityId = 0;
        Assert(first.Status == RequestStatus.Pending && !Answer(first, RequestStatus.Deferred) &&
            !Answer(first with { }, RequestStatus.Approved), "AZ1 next month reminder rejects stale copies", "");
        Assert(Answer(first, RequestStatus.Approved) && first.AffectionChange == 2 &&
            !Answer(first, RequestStatus.Declined), "AZ1 approval affects bond once", "");
        w.Month++;
        Tick();
        Assert(board.Entries.Count == 1, "AZ1 cooldown and no routine full delegation requests", "");
        o.Loyalty = 90;
        c.PrefectAuthorizationType = PrefectAuthorizationType.None;
        c.Farm = 25;
        c.Commercial = 95;
        c.Gold = 5000;
        w.Month += 5;
        Tick();
        var farm = board.Entries.Last();
        int plans = w.InternalAffairsSchedules.Count;
        c.Gold = 0;
        Assert(farm.Kind == OfficerRequestKind.Farming && !Answer(farm, RequestStatus.Approved) &&
            OfficerRequests.Open(farm) && w.InternalAffairsSchedules.Count == plans, "AZ1 failed approval stays pending", "");
        c.Gold = 5000;
        Assert(Answer(farm, RequestStatus.Approved) && !Answer(farm, RequestStatus.Approved) &&
            w.InternalAffairsSchedules.Count == plans + 1 && w.InternalAffairsSchedules.Last() is
                { JobType: InternalAffairsJobType.Farm, TotalMonths: 1, InvestedGold: 60 } s && s.OfficerId == farm.OfficerId,
            "AZ1 one real farm order for applicant", "");
        w.Month++;
        c.Commercial = 20;
        Tick();
        var market = board.Entries.Last();
        c.PrefectAuthorizationType = PrefectAuthorizationType.Full;
        Assert(market.Kind == OfficerRequestKind.Trade && !Answer(market, RequestStatus.Approved) &&
            market.Status == RequestStatus.Withdrawn, "AZ1 full delegation withdraws routine petition", "");
        w.Month++;
        board.Frequency = RequestFrequency.Off;
        foreach (var member in f.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()) member.Loyalty = 50;
        Tick();
        Assert(!board.Entries.Any(OfficerRequests.Open), "AZ1 disabled generation", "");
        board.Frequency = RequestFrequency.Frequent;
        w.Month++;
        Tick();
        var open = board.Entries.Where(OfficerRequests.Open).ToArray();
        Assert(open.Length is > 0 and <= 3 && open.Select(r => r.CityId).Distinct().Count() == open.Length,
            "AZ1 high frequency groups by city", "");
        board.Frequency = RequestFrequency.Off;
        w.Month += 2;
        Tick();
        Assert(open.All(r => r.Status == RequestStatus.Expired && r.AffectionChange == 0),
            "AZ1 expiry is neutral even with generation off", "");
        w.Year++;
        w.Month = 6;
        board.Frequency = RequestFrequency.Normal;
        Tick();
        var transferred = board.Entries.Last();
        var applicant = w.GetOfficer(transferred.OfficerId)!;
        applicant.CityId = w.Cities.First(x => x.Id != transferred.CityId && x.OwnerFactionId == f.Id).Id;
        Assert(!Answer(transferred, RequestStatus.Approved) && transferred.Status == RequestStatus.Withdrawn &&
            transferred.AffectionChange == 0, "AZ1 transfer invalidates old request", "");
        applicant.CityId = transferred.CityId;
        w.Month++;
        Tick();
        var declined = board.Entries.Last();
        Assert(Answer(declined, RequestStatus.Declined) && declined.AffectionChange == -1 &&
            !Answer(declined, RequestStatus.Approved), "AZ1 decline is final and applies once", "");
    }
}
