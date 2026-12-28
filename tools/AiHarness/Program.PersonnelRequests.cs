using ThreeKingdom.Core;
using ThreeKingdom.Data;
using Posts = ThreeKingdom.Core.OfficerAppointmentRules;

namespace AiHarness;

internal static partial class Program
{
    private static void TestPersonnelRequests()
    {
        var f = new FactionData { Id = 1, RulerOfficerId = 1, OfficerIds = [1, 2], IsPlayer = true };
        var ruler = new OfficerData { Id = 1, CityId = 1, Charm = 90, Name = "Lord" };
        var o = new OfficerData { Id = 2, CityId = 1, Loyalty = 95, Name = "Applicant" };
        var city = new CityData { Id = 1, OwnerFactionId = 1, Name = "Seat", OfficerIds = [1, 2],
            Loyalty = 95, Gold = 1000, Food = 5000, PrefectAuthorizationType = PrefectAuthorizationType.Full };
        var dst = new CityData { Id = 2, OwnerFactionId = 1, Name = "Outpost" };
        var w = new WorldState { Year = 190, Month = 2, Factions = [f], Officers = [ruler, o], Cities = [city, dst] };
        var (_, resolver, _) = CreateServices(w);
        OfficerRequest? Generate()
        {
            w.OfficerRequests = new();
            OfficerRequests.Advance(w, f.Id);
            return w.OfficerRequests.Entries.SingleOrDefault();
        }
        bool Approve(OfficerRequest r) => OfficerRequests.Respond(w, f.Id, r, RequestStatus.Approved, resolver, out _);
        o.Politics = 95;
        o.Intelligence = o.Charm = 60;
        var post = Generate()!;
        Assert(post is { Kind: OfficerRequestKind.Appointment, Post: Posts.Governor } && Approve(post) &&
            Posts.HasAppointment(o, Posts.Governor) && city.PrefectAuthorizationType == PrefectAuthorizationType.Full,
            "AZ2 vacant governor appointment keeps delegation", "");
        o.Appointments.Clear();
        post = Generate()!;
        Posts.AddAppointment(ruler, Posts.Governor);
        Assert(!Approve(post) && post.Status == RequestStatus.Withdrawn && Posts.HasAppointment(ruler, Posts.Governor),
            "AZ2 incumbent cannot be displaced", "");
        o.Politics = 50;
        o.Intelligence = 95;
        var strategist = Generate()!;
        Assert(strategist is { Post: Posts.Strategist } && Approve(strategist) && Posts.CountStrategists(w, f) == 1,
            "AZ2 strategist uses normal quota", "");
        o.Appointments.Clear();
        o.Intelligence = 50;
        o.Strength = o.Leadership = o.Combat = 90;
        var general = Generate()!;
        Assert(general is { Post: Posts.GrandGeneral } && Approve(general) && Posts.HasAppointment(o, Posts.GrandGeneral),
            "AZ2 military office uses appointment command", "");
        o.Loyalty = 75;
        var reward = Generate()!;
        w.PendingCommands.Add(new() { Type = CommandType.Move, SourceCityId = 1, ActorFactionId = 1, GoldToSend = 900 });
        Assert(reward is { Kind: OfficerRequestKind.Reward } && !Approve(reward) && OfficerRequests.Open(reward) &&
            city.Gold == 1000 && o.Loyalty == 75, "AZ2 reward respects reserved funds", "");
        w.PendingCommands.Clear();
        Assert(Approve(reward) && !Approve(reward) && city.Gold == 800 && o.Loyalty == 77,
            "AZ2 reward paid once", "");
        o.Loyalty = 95;
        var free = new OfficerData { Id = 3, Name = "Candidate", Charm = 95, Ambition = 10 };
        w.Officers.Add(free);
        Assert(Generate() == null, "AZ2 hidden officer never recommended", "");
        free.CityId = city.Id;
        var hire = Generate()!;
        free.CityId = dst.Id;
        Assert(hire is { Kind: OfficerRequestKind.Recommend, NomineeId: 3 } && !Approve(hire) &&
            hire.Status == RequestStatus.Withdrawn, "AZ2 relocated nominee invalidates request", "");
        free.CityId = city.Id;
        hire = Generate()!;
        Assert(Approve(hire) && !Approve(hire) && w.PendingCommands.Single() is
            { Type: CommandType.HireOfficer, TargetOfficerId: 3 } offer && offer.OfficerIds.SequenceEqual([2]) &&
            !f.OfficerIds.Contains(3) && city.Gold == 800, "AZ2 nomination schedules applicant as envoy", "");
        Assert(resolver.ResolvePendingCommand(w.PendingCommands.Single()).Success && f.OfficerIds.Contains(3) &&
            city.Gold == 800 - CommandResolver.HireOfficerGoldCost, "AZ2 hire resolves and charges at settlement", "");
        w.PendingCommands.Clear();
        w.Month++;
        free.Loyalty = 90;
        Posts.AddAppointment(free, Posts.Strategist);
        o.Appointments.Clear();
        o.Strength = o.Leadership = o.Combat = 50;
        city.ConnectedCityIds.Add(2);
        dst.ConnectedCityIds.Add(1);
        var transfer = Generate()!;
        dst.OwnerFactionId = 0;
        Assert(transfer is { Kind: OfficerRequestKind.Transfer, DestinationId: 2 } && !Approve(transfer) &&
            transfer.Status == RequestStatus.Withdrawn, "AZ2 lost destination blocks transfer", "");
        dst.OwnerFactionId = 1;
        transfer = Generate()!;
        Assert(Approve(transfer) && !Approve(transfer) && o.CityId == 1 && w.PendingCommands.Single() is
            { Type: CommandType.Move, TroopsToSend: 0, GoldToSend: 0, FoodToSend: 0 } move &&
            move.OfficerIds.SequenceEqual([o.Id]), "AZ2 only applicant scheduled", "");
        Assert(resolver.ResolvePendingCommand(w.PendingCommands.Single()).Success && o.CityId == 2 &&
            dst.OfficerIds.Contains(o.Id) && !city.OfficerIds.Contains(o.Id), "AZ2 real transfer settlement", "");
    }
}
