using ThreeKingdom.Core;
using ThreeKingdom.Data;
using Kind = ThreeKingdom.Data.OfficerRequestKind;

namespace AiHarness;

internal static partial class Program
{
    private static void TestFieldRequests()
    {
        var ruler = new OfficerData { Id = 1, CityId = 1, Name = "Lord" };
        var o = new OfficerData { Id = 2, CityId = 1, Name = "Volunteer", Loyalty = 90,
            Leadership = 80, ActionPersonality = OfficerActionPersonality.Bold };
        var kin = new OfficerData { Id = 3, Name = "Kin", Loyalty = 90 };
        var f = new FactionData { Id = 1, IsPlayer = true, RulerOfficerId = 1, OfficerIds = [1, 2] };
        var foe = new FactionData { Id = 2, RulerOfficerId = 4, OfficerIds = [4] };
        var home = new CityData { Id = 1, Name = "Base", OwnerFactionId = 1, InfantryTroops = 3000,
            Food = 4000, OfficerIds = [1, 2], ConnectedCityIds = [2, 3], PrefectAuthorizationType = PrefectAuthorizationType.Full };
        var front = new CityData { Id = 2, Name = "Front", OwnerFactionId = 1, ConnectedCityIds = [1, 3] };
        var enemy = new CityData { Id = 3, Name = "Enemy", OwnerFactionId = 2, ConnectedCityIds = [1, 2], OfficerIds = [4] };
        var w = new WorldState { Year = 190, Month = 5, Cities = [home, front, enemy], Factions = [f, foe],
            Officers = [ruler, o, kin, new() { Id = 4, Name = "Enemy ruler", CityId = 3 }] };
        var (_, resolver, _) = CreateServices(w);
        OfficerRequest? Generate()
        {
            w.OfficerRequests = new();
            OfficerRequests.Advance(w, f.Id);
            return w.OfficerRequests.Entries.SingleOrDefault();
        }
        bool Approve(OfficerRequest r) => OfficerRequests.Respond(w, f.Id, r, RequestStatus.Approved, resolver, out _);
        var request = Generate()!;
        Assert(request is { Kind: Kind.Sortie, DestinationId: 3 } && OfficerRequests.CanPrepare(w, request) &&
            !Approve(request) && !OfficerRequests.RecordSortie(w, request) && w.PendingCommands.Count == 0 &&
            home.Troops == 3000 && OfficerRequests.Open(request), "AZ3 volunteer must deploy through normal attack", "");
        var pact = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 1, 2);
        pact.Status = DiplomacyStatusType.Truce;
        pact.RemainingMonths = 4;
        Assert(!OfficerRequests.CanPrepare(w, request) && request.Status == RequestStatus.Withdrawn &&
            pact.RemainingMonths == 4, "AZ3 truce withdraws unissued proposal", "");
        pact.RemainingMonths = 0;
        o.ActionPersonality = OfficerActionPersonality.Calm;
        o.RelationshipType[kin.Name] = "family,blood";
        kin.IsDead = true;
        Assert(Generate()?.Kind != Kind.Revenge, "AZ3 no inferred killer for old or natural deaths", "");
        kin.IsDead = false;
        kin.CityId = front.Id;
        f.OfficerIds.Add(3);
        front.OfficerIds.Add(3);
        var reunion = Generate()!;
        Assert(reunion is { Kind: Kind.Reunion, RelativeId: 3 } && Approve(reunion) &&
            w.PendingCommands.Single() is { Type: CommandType.Move, TargetCityId: 2, TroopsToSend: 0 } move &&
            move.OfficerIds.SequenceEqual([2]), "AZ3 family transfer moves applicant only", "");
        w.PendingCommands.Clear();
        w.Month++;
        f.OfficerIds.Remove(3);
        front.OfficerIds.Clear();
        kin.CityId = 0;
        kin.CaptiveFactionId = 2;
        kin.JailedCityId = 3;
        Assert(Generate()?.Kind != Kind.Rescue, "AZ3 prisoner location requires intel", "");
        w.UpsertCityIntel(1, 3, 3);
        var rescue = Generate()!;
        Assert(rescue is { Kind: Kind.Rescue, RelativeId: 3, DestinationId: 3 } &&
            OfficerRequests.CanPrepare(w, rescue) && kin.CaptiveFactionId == 2, "AZ3 rescue cannot release prisoner by approval", "");
        Assert(resolver.ResolveCapturedOfficerDisposition(2, kin.Id, CapturedOfficerDisposition.Kill).Success &&
            kin.DeathOpponentFactionId == 2 && !OfficerRequests.CanPrepare(w, rescue), "AZ3 execution ends rescue and records faction", "");
        var revenge = Generate()!;
        Assert(revenge is { Kind: Kind.Revenge, EnemyId: 2, RelativeId: 3 } &&
            resolver.Execute(new CommandRequest { Type = CommandType.Attack, SourceCityId = 1, TargetCityId = 3,
                ActorFactionId = 1, OfficerIds = [2], AttackOfficerDeployments = [new() { OfficerId = 2, TroopCount = 600 }] }).Success &&
            revenge.Status == RequestStatus.Approved && revenge.AffectionChange == 2 &&
            !OfficerRequests.RecordSortie(w, revenge), "AZ3 revenge answered once by matching attack", "");
        w.PendingCommands.Clear();
        w.Month++;
        var battle = new ActiveBattleCampaignData { Id = 41, SourceCityId = 3, TargetCityId = 2,
            AttackerFactionId = 2, DefenderFactionId = 1, Stage = CampaignStage.CityBattle };
        w.ActiveBattleCampaigns.Add(battle);
        int now = QuestRules.Date(w);
        w.OfficerRequests = new();
        for (int age = 1; age <= 2; age++)
            w.OfficerRequests.Entries.Add(new(f.Id, ruler.Id, kin.Id, front.Id, Kind.Audience, now - age, now - age + 1)
                { Status = RequestStatus.Approved, Answered = now - age });
        OfficerRequests.Advance(w, f.Id);
        var relief = w.OfficerRequests.Entries.Single(OfficerRequests.Open);
        Assert(relief.Kind == Kind.Reinforce, "AZ5 urgent relief bypasses rolling limit", "");
        int troops = home.Troops, grain = home.Food;
        w.PendingCommands.Add(new() { Type = CommandType.Move, SourceCityId = 1, ActorFactionId = 1, FoodToSend = 3000 });
        Assert(relief is { Kind: Kind.Reinforce, CampaignId: 41 } && !Approve(relief) && OfficerRequests.Open(relief) &&
            home.Troops == troops && home.Food == grain && battle.Reinforcements.Count == 0, "AZ3 relief reserves outstanding cargo", "");
        w.PendingCommands.Clear();
        Assert(Approve(relief) && !Approve(relief) && home.Troops == troops - 500 && home.Food == grain - 100 &&
            battle.Reinforcements.Single().Teams.Single().OfficerId == o.Id && BattleCampaignService.IsOfficerCommitted(w, o.Id),
            "AZ3 real defense reinforcement and single debit", "");
    }
}
