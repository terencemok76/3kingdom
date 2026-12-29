using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void TestAnnualPrefects(WorldState w)
    {
        var (turn, resolver, _) = CreateServices(w);
        var f = w.GetFaction(2)!;
        var c = w.GetCity(9)!;
        var governor = c.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>().First(o =>
            o.Id != f.RulerOfficerId && o.IsAliveIn(w.Year));
        OfficerAppointmentRules.AddAppointment(governor, OfficerAppointmentRules.Governor);
        c.Farm = c.Commercial = c.Defense = 65;
        c.Stone = 100;
        c.Gold = c.Food = 10000;
        c.Population = 60000;
        c.Loyalty = 90;
        void Set(DomesticPolicy d, int delta)
        {
            f.DomesticPolicy = d;
            int start = AnnualCouncil.Value(c, d);
            f.LastAnnualPlan = new(w.Year, w.Month, f.RulerOfficerId, c.Id, d, f.ForeignPolicy, start, start + delta, [], 0);
        }
        AnnualPrefectRules.Decision? Next() => AnnualPrefectRules.Decide(w, c, governor, AnnualPrefectRules.Current(w, c));
        int total = w.Cities.Where(x => x.OwnerFactionId == f.Id).Sum(x => x.Troops);
        f.DomesticPolicy = DomesticPolicy.Expansion;
        f.LastAnnualPlan = new(w.Year, w.Month, f.RulerOfficerId, AnnualCouncil.Nationwide,
            f.DomesticPolicy, f.ForeignPolicy, total, total + 50, [], 0);
        Assert(Next() is { Infantry: 50 }, "National recruitment capped by remaining total", "");
        var reserved = new PendingCommandData { Type = CommandType.Recruit, ActorFactionId = f.Id,
            SourceCityId = w.Cities.First(x => x.OwnerFactionId == f.Id && x.Id != c.Id).Id, TroopsToSend = 35 };
        w.PendingCommands.Add(reserved);
        Assert(Next() is { Infantry: 15 }, "AY deducts pending recruitment in other cities", "");
        w.PendingCommands.Remove(reserved);
        c.Food = 300;
        Assert(Next()?.Job == InternalAffairsJobType.Farm, "National goal yields to local shortage", "");
        c.Food = 10000;
        f.LastAnnualPlan = f.LastAnnualPlan with { Target = total };
        Assert(Next() == null, "National priority released after completion", "");
        Set(DomesticPolicy.Prosperity, 5);
        Assert(Next()?.Job == InternalAffairsJobType.Commercial, "Annual commerce above normal market threshold", "");
        c.Food = 300;
        Assert(Next()?.Job == InternalAffairsJobType.Farm, "Emergency before annual plan", "");
        c.Food = 10000;
        c.Commercial += 5;
        Assert(Next() == null, "Annual priority released on completion", "");
        Set(DomesticPolicy.Defense, 5);
        Assert(Next()?.Job == InternalAffairsJobType.Defend, "Annual fortification", "");
        w.Year++;
        Assert(Next() == null, "No expired annual priority", "");
        w.Year--;
        Set(DomesticPolicy.Recovery, 5);
        f.LastAnnualPlan = f.LastAnnualPlan! with { Objectives = [new(c.Id, c.Farm, c.Farm + 5)] };
        AnnualMissions.Task Mission() => AnnualMissions.Tasks(w, f, Governance.Goal(w, f)!).Single();
        var direct = Mission();
        Assert(direct.Owner == AnnualMissions.Responsibility.Ruler, "AY direct city stays on ruler list", "");
        c.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        var partialWork = new InternalAffairsScheduleData { CityId = c.Id, OfficerId = governor.Id,
            JobType = InternalAffairsJobType.Farm, IsAuthorizedPlan = true, RemainingMonths = 2 };
        w.InternalAffairsSchedules.Add(partialWork);
        Assert(Mission().Owner == AnnualMissions.Responsibility.Governor, "AY half covers active farm work", "");
        partialWork.JobType = InternalAffairsJobType.Defend;
        Assert(Mission().Owner == AnnualMissions.Responsibility.Ruler, "AY unrelated half work remains visible", "");
        w.InternalAffairsSchedules.Remove(partialWork);
        c.PrefectAuthorizationType = PrefectAuthorizationType.None;
        resolver.ExecuteAuthorizePrefect(f.Id, c.Id, PrefectAuthorizationType.Full);
        Assert(Mission().Owner == AnnualMissions.Responsibility.Governor, "AY full delegation takes responsibility", "");
        c.Food = 100;
        Assert(Mission().Owner == AnnualMissions.Responsibility.Intervention, "AY grain alert overrides delegation", "");
        c.Food = 10000;
        c.Farm++;
        resolver.ExecuteAuthorizePrefect(f.Id, c.Id, PrefectAuthorizationType.None);
        Assert(Mission().Owner == AnnualMissions.Responsibility.Ruler && Mission().Result.Objective == direct.Result.Objective &&
            Mission().Result.Value == direct.Result.Value + 1, "AY handback retains progress and quota", "");
        resolver.ExecuteAuthorizePrefect(f.Id, c.Id, PrefectAuthorizationType.Full);
        Assert(c.PrefectPlanJobType == InternalAffairsJobType.Farm && c.PrefectPlanRemainingMonths > 0,
            "Full authorization follows ratification", "");
        Set(DomesticPolicy.Expansion, 450);
        Assert(c.PrefectPlanJobType == InternalAffairsJobType.Farm, "Preserve committed prefect work", "");
        resolver.ExecuteAuthorizePrefect(f.Id, c.Id, PrefectAuthorizationType.None);
        governor.ActionPersonality = OfficerActionPersonality.Cautious;
        Assert(Next()?.Infantry == 200, "Cautious mobilization", "");
        governor.ActionPersonality = OfficerActionPersonality.Bold;
        Assert(Next()?.Infantry == 450, "Bold mobilization limited by annual gap", "");
        var shipment = new PendingCommandData { Type = CommandType.Move, ActorFactionId = f.Id,
            SourceCityId = c.Id, GoldToSend = c.Gold - 500 };
        w.PendingCommands.Add(shipment);
        Assert(Next()?.IsOrder != true, "Mobilization protects outgoing shipment", "");
        w.PendingCommands.Remove(shipment);
        c.Loyalty = 70;
        c.DisasterPrevention = 55;
        c.Wood = 100;
        Assert(Next()?.IsOrder != true, "Respect civil stability", "");
        Assert(Next()?.Job == InternalAffairsJobType.WaterControl, "Expansion rebuilds loyalty through water control", "");
        c.Stone = 0;
        Assert(Next()?.Job != InternalAffairsJobType.WaterControl, "Expansion respects water project materials", "");
        c.Stone = 100;
        c.Loyalty = 90;
        int troops = c.Troops, gold = c.Gold;
        turn.ResolvePendingCommandsExceptAttack(resolver);
        Assert(c.Troops == troops && c.Gold == gold, "Direct city retains control", "");
        resolver.ExecuteAuthorizePrefect(f.Id, c.Id, PrefectAuthorizationType.Full);
        turn.ResolvePendingCommandsExceptAttack(resolver);
        Assert(c.Troops - troops is > 0 and <= 450 && c.Gold == gold - RecruitRules.GetRecruitGoldCost(TroopType.Infantry, 450)
            && c.Loyalty == 90 - RecruitRules.GetRecruitLoyaltyPenalty(c.Troops - troops),
            "Annual recruitment settles once at real cost", $"{c.Troops - troops}/{gold - c.Gold}/{c.Loyalty}");
        w.Month++;
        Set(DomesticPolicy.Balanced, 5);
        c.Gold = 750;
        Assert(Next()?.ReliefFood == 1000, "Annual relief can use surplus grain", "");
        c.Gold = 10000;
        int loyalty = c.Loyalty;
        gold = c.Gold;
        turn.ResolvePendingCommandsExceptAttack(resolver);
        Assert(c.Loyalty == loyalty + 10 && gold - c.Gold == CommandResolver.CivilReliefGoldPerTenLoyalty,
            "Revised annual relief settles at real cost", $"{c.Loyalty}/{gold - c.Gold}");
        var record = f.Governance!.Records.Single(r => r.CityId == c.Id);
        Assert(record.Recruits == c.Troops - troops && record.Loyalty == 10 && record.Productive.Count == 2,
            "Governance credits actual recruits and relief across revisions", "");
        w.Month++;
        Set(DomesticPolicy.Prosperity, 5);
        f.LastAnnualPlan = f.LastAnnualPlan! with { CityId = -1 };
        c.Defense = 48;
        // Use a commercial center regardless of scenario-generated resource deposits or merchants.
        c.MarketLevel = 1;
        c.Commercial = 85;
        c.HasMerchant = true;
        c.ResourceDeposits.Clear();
        c.SiegeWorkshopLevel = 0;
        c.Horses = c.HorsePastureLevel = 0;
        c.Food = 2500;
        c.FoodStorageCapacity = 10000;
        governor.ActionPersonality = OfficerActionPersonality.Cautious;
        Assert(Next()?.Job == InternalAffairsJobType.Defend, "Cautious supporting city secures defense", "");
        governor.ActionPersonality = OfficerActionPersonality.Bold;
        Assert(Next()?.Job == InternalAffairsJobType.Commercial, "Supporting city follows prosperity", "");
        resolver.ExecuteAuthorizePrefect(f.Id, c.Id, PrefectAuthorizationType.Half);
        resolver.ExecuteSetCityDevelopmentDirection(f.Id, c.Id, CityDevelopmentDirection.Agriculture);
        // Keep granary expansion out of this direction test.
        c.Food = 2000;
        c.GranaryProgress = 0;
        var farm = c.Farm;
        turn.ResolvePendingCommandsExceptAttack(resolver);
        Assert(c.DevelopmentDirection == CityDevelopmentDirection.Agriculture &&
            (c.Farm > farm || c.PrefectPlanRemainingMonths > 0 && c.PrefectPlanJobType == InternalAffairsJobType.Farm),
            "Partial delegation retains chosen direction", $"{c.DevelopmentDirection}/{c.PrefectPlanJobType}/{c.Farm}");
    }

    private static void TestNationalCouncil(WorldState w)
    {
        var (_, resolver, _) = CreateServices(w);
        var f = w.GetFaction(2)!;
        int home = w.GetOfficer(f.RulerOfficerId)!.CityId;
        var cities = w.Cities.Where(c => c.OwnerFactionId == f.Id).OrderByDescending(c => c.Id == home).ToArray();
        var session = AnnualCouncil.Prepare(w, f.Id)!;
        var guests = session.Proposals.Where(p => p.Invited).ToArray();
        Assert(guests.Length == 3 && guests.Select(g => g.OfficerId).Distinct().Count() == 3 &&
            guests.All(g => g.OfficerId != f.RulerOfficerId && !OfficerAppointmentRules.HasAppointment(w.GetOfficer(g.OfficerId)!, g.Role)),
            "National council invites without appointment", string.Join(",", guests.Select(g => g.OfficerId)));
        var speaker = guests.First(g => g.Scope == AnnualCouncil.Nationwide);
        Assert(speaker.Strategy is { View: CouncilStrategy.Horizon.National, Considered: 2, Division: not null },
            "Strategy national lead and partner", string.Join(" / ", guests.Select(g => $"{g.OfficerId}:{g.CityId}:{g.Strategy?.View}:{g.Strategy?.Division}")));
        Assert(AnnualCouncil.Adopt(w, session, AnnualCouncil.Nationwide, speaker.Domestic, speaker.Foreign,
            speaker.OfficerId, resolver) && f.LastAnnualPlan!.Opinions.Single(o => o.OfficerId == speaker.OfficerId).Position == CouncilPosition.Proposer,
            "National council sponsored plan", "");
        Assert(f.LastAnnualPlan!.Division == speaker.Strategy!.Division, "Strategy adoption retains coordination", "");
        bool Set(DomesticPolicy d, int scope = AnnualCouncil.Nationwide) =>
            AnnualCouncil.Adopt(w, AnnualCouncil.Prepare(w, f.Id, true)!, scope, d, ForeignPolicy.Auto, 0, resolver);
        int total = cities.Sum(c => c.Troops);
        Assert(Set(DomesticPolicy.Expansion) && f.LastAnnualPlan!.Baseline == total &&
            f.LastAnnualPlan.Target == total + 500 * cities.Length, "National council total troops", "");
        Assert(f.LastAnnualPlan!.Objectives.Sum(x => x.Target) == total + 500 * cities.Length &&
            f.LastAnnualPlan.Objectives.All(x => x.Target == x.Start + 500), "AY city shares match national target", "");
        foreach (var c in cities) c.AddTroops(TroopType.Infantry, 250);
        Assert(Governance.Percent(Governance.Goal(w, f)!) == 50 && !Set(DomesticPolicy.Expansion),
            "National progress counts all cities without resetting", "");
        cities[0].Farm = 30;
        cities[1].Farm = 70;
        Assert(Set(DomesticPolicy.Recovery) && f.LastAnnualPlan!.Baseline == 50 && f.LastAnnualPlan.Target == 55,
            "National council average development", "");
        cities[0].Farm += 10;
        Assert(Governance.Percent(Governance.Goal(w, f)!) == 100, "National council pooled contributions", "");
        Assert(AnnualMissions.Tasks(w, f, Governance.Goal(w, f)!).Any(x =>
            x.Owner == AnnualMissions.Responsibility.Superseded), "AY pooled goal releases other city", "");
        Governance.CloseYear(w, f);
        Assert(f.LastYearReview!.CityResults.Count == cities.Length, "AY frozen city results", "");
        var stale = AnnualCouncil.Prepare(w, f.Id, true)!;
        cities[1].OwnerFactionId = 4;
        Assert(!AnnualCouncil.Adopt(w, stale, AnnualCouncil.Nationwide, DomesticPolicy.Defense, ForeignPolicy.Auto, 0, resolver),
            "National draft detects changed territory", "");
        Assert(Governance.Goal(w, f) is { Lost: false, Value: 40 } && f.LastYearReview!.ClosingGoal!.Value == 55,
            "National live territory and frozen review", "");
        Assert(!Set(DomesticPolicy.Defense, cities[1].Id) && Set(DomesticPolicy.Defense, cities[0].Id),
            "National council returns to owned focus city", "");
    }

    private static void TestCouncilStrategy(WorldState w)
    {
        var f = w.GetFaction(2)!;
        var policy = FactionPolicyRules.Resolve(w, f.Id);
        var home = w.GetCity(w.GetOfficer(f.RulerOfficerId)!.CityId)!;
        var second = w.Cities.First(c => c.OwnerFactionId == f.Id && c.Id != home.Id);
        var third = w.Cities.First(c => c.OwnerFactionId == 4);
        var enemy = w.Cities.Last(c => c.OwnerFactionId == 4);
        third.OwnerFactionId = f.Id;
        home.ConnectedCityIds = [second.Id];
        second.ConnectedCityIds = [home.Id, third.Id, enemy.Id];
        third.ConnectedCityIds = [second.Id];
        var cities = new[] { home, second, third };
        foreach (var c in cities) { c.Food = c.Gold = 3000; c.Defense = 65; c.Loyalty = 80; }
        third.Food = 0;
        w.DiplomacyRelations.Clear();
        var member = w.GetOfficer(f.OfficerIds.First(i => i != f.RulerOfficerId))!;
        member.CityId = home.Id;
        member.Intelligence = member.Leadership = member.Ambition = 90;
        AnnualCouncil.Proposal Advice(string role) => CouncilStrategy.Recommend(w, f, member, role,
            CouncilStrategy.Survey(w, cities, policy), policy);
        var local = Advice(OfficerAppointmentRules.Governor);
        var civil = Advice(OfficerAppointmentRules.Chancellor);
        Assert(local.CityId == home.Id && local.Strategy is { Considered: 1, Division: null } &&
            civil.CityId == third.Id && civil.Strategy?.Division?.PartnerId == second.Id,
            "Strategy local governor and distant grain shortage", "");
        member.Intelligence = member.Leadership = member.Ambition = 55;
        var regional = Advice(OfficerAppointmentRules.VanguardGeneral);
        Assert(regional.Strategy is { View: CouncilStrategy.Horizon.Regional, Considered: 2, Unscouted: 1, KnownTroops: 0 }
            && regional.CityId == second.Id, "Strategy regional frontier without hidden troop counts", "");
        enemy.AddTroops(TroopType.Infantry, 8000);
        Assert(regional == Advice(OfficerAppointmentRules.VanguardGeneral), "Strategy hidden enemy changes stay hidden", "");
        w.UpsertCityIntel(f.Id, enemy.Id, 3);
        var known = Advice(OfficerAppointmentRules.VanguardGeneral);
        Assert(known.Strategy!.KnownTroops == enemy.Troops && known.Strategy.GarrisonGap > 0,
            "Strategy scouted threat and garrison gap", "");
        w.DiplomacyRelations.Add(new() { FactionAId = 2, FactionBId = 4, Status = DiplomacyStatusType.Alliance });
        Assert(CouncilStrategy.Survey(w, cities, policy).All(x => x.Borders == 0 && x.KnownTroops == 0),
            "Strategy allied frontier excluded", "");
        member.Intelligence = member.Leadership = member.Ambition = 20;
        Assert(Advice(OfficerAppointmentRules.VanguardGeneral).Strategy?.View == CouncilStrategy.Horizon.Local,
            "Strategy limited field perspective", "");
        second.Gold = second.Food = 20000;
        second.Defense = 95;
        second.PrefectAuthorizationType = PrefectAuthorizationType.Full;
        member.CityId = second.Id;
        var plan = new AnnualPlan(w.Year, w.Month, f.RulerOfficerId, home.Id, DomesticPolicy.Balanced,
            ForeignPolicy.Neutral, 80, 90, [], 0);
        AnnualPrefectRules.Decision? Support(CityDevelopmentDirection direction) =>
            AnnualPrefectRules.Decide(w, second, member, plan with { Division = new(home.Id, second.Id, direction) });
        bool split = false;
        for (int farm = 40; farm < 100 && !split; farm += 5)
        {
            second.Farm = farm;
            second.Commercial = 80;
            split = Support(CityDevelopmentDirection.Agriculture)?.Direction == CityDevelopmentDirection.Agriculture &&
                Support(CityDevelopmentDirection.Commerce)?.Direction == CityDevelopmentDirection.Commerce;
        }
        Assert(split, "Strategy partner can change local job preference", "");
        second.Food = 100;
        Assert(Support(CityDevelopmentDirection.Commerce)?.Job == InternalAffairsJobType.Farm,
            "Strategy partner feeds its own people first", "");
        second.Food = 20000;
        home.OwnerFactionId = 4;
        Assert(Support(CityDevelopmentDirection.Commerce) == Support(CityDevelopmentDirection.Agriculture),
            "Strategy loss of lead ends support bonus", "");
    }

    private static void TestCouncilAttendance(WorldState w)
    {
        var (_, resolver, _) = CreateServices(w);
        var f = w.GetFaction(2)!;
        var court = w.GetCity(w.GetOfficer(f.RulerOfficerId)!.CityId)!;
        var remote = w.Cities.First(c => c.OwnerFactionId == f.Id && c.Id != court.Id);
        court.ConnectedCityIds = [remote.Id];
        remote.ConnectedCityIds = [court.Id];
        remote.RoadTerrains.Clear();
        court.Defense = remote.Defense = court.Loyalty = remote.Loyalty = 90;
        var opening = AnnualCouncil.Prepare(w, f.Id)!;
        Assert(opening.Seats.Any(s => s.Attendance == CouncilAttendance.Present) &&
            opening.Seats.Any(s => s.OriginCityId == remote.Id && s.Attendance == CouncilAttendance.Travel),
            "Attendance in person and from other cities", "");
        var guests = f.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>().Where(o => o.Id != f.RulerOfficerId &&
            AnnualCouncil.Available(w, f, o) && !opening.Seats.Any(s => s.OfficerId == o.Id)).ToArray();
        var guest = guests.First(o => o.CityId == remote.Id);
        AnnualCouncil.Session? Invite(params int[] ids) => AnnualCouncil.Prepare(w, f.Id, summoned: ids);
        Assert(Invite(f.RulerOfficerId) == null && Invite(guest.Id, guest.Id) == null &&
            Invite(opening.Proposals[0].OfficerId) == null && Invite(w.GetFaction(4)!.RulerOfficerId) == null,
            "Attendance rejects duplicate, ruler and foreign invitations", "");
        var full = Invite(guests.Select(o => o.Id).ToArray())!;
        Assert(full.Seats.Count(s => s.Attendance != CouncilAttendance.Memorial) == 5 &&
            full.Seats.Any(s => s.Reason == CouncilAbsence.FloorLimit) &&
            full.Seats.Select(s => s.OfficerId).Distinct().Count() == full.Proposals.Length &&
            new[] { 2, 3, 6, 11 }.Select(CouncilDelegation.FloorLimit).SequenceEqual(new[] { 5, 7, 9, 12 }),
            "Attendance floor limits preserve written voices", "");
        remote.RoadTerrains[court.Id] = RoadTerrain.Sea;
        var risky = Invite(guest.Id)!;
        Assert(risky.Seats.Any(s => s.OfficerId == guest.Id && s.Reason == CouncilAbsence.RoadRisk),
            "Attendance hazardous road switches to memorial", "");
        guest.JailedCityId = remote.Id;
        bool Adopt(AnnualCouncil.Session s) => AnnualCouncil.Adopt(w, s, court.Id,
            DomesticPolicy.Defense, ForeignPolicy.Auto, 0, resolver);
        Assert(Invite(guest.Id) == null && !Adopt(risky) && f.LastAnnualPlan == null,
            "Attendance unavailable invite invalidates stale ratification", "");
        guest.JailedCityId = 0;
        remote.RoadTerrains.Clear();
        OfficerAppointmentRules.AddAppointment(guest, OfficerAppointmentRules.Governor);
        remote.Food = 0;
        var guard = Invite()!;
        Assert(guard.Seats.Any(s => s.OfficerId == guest.Id && s.Reason == CouncilAbsence.GuardDuty),
            "Attendance governor stays at troubled post", "");
        var outside = w.Cities.First(c => c.OwnerFactionId == 4);
        outside.OwnerFactionId = f.Id;
        outside.ConnectedCityIds = [];
        var delegateOfficer = guests.Last(o => o != guest);
        w.GetCity(delegateOfficer.CityId)!.OfficerIds.Remove(delegateOfficer.Id);
        outside.OfficerIds.Add(delegateOfficer.Id);
        delegateOfficer.CityId = outside.Id;
        var regional = Invite()!;
        Assert(regional.Seats.Any(s => s.OfficerId == delegateOfficer.Id && s.Kind == CouncilSeatKind.Representative &&
            s.Attendance == CouncilAttendance.Memorial && s.Reason == CouncilAbsence.NoRoute) &&
            regional.Proposals.Single(p => p.OfficerId == delegateOfficer.Id).Scope == outside.Id,
            "Attendance isolated local representative", "");
        var extra = guests.First(o => !regional.Seats.Any(s => s.OfficerId == o.Id));
        var final = Invite(extra.Id)!;
        var posts = final.Seats.Select(s => w.GetOfficer(s.OfficerId)!.CityId).ToArray();
        Assert(Adopt(final) && f.LastAnnualPlan is { } plan && plan.Seats.SequenceEqual(final.Seats) &&
            plan.Opinions.Length == plan.Seats.Length && plan.Participants.Distinct().Count() == plan.Seats.Length + 1 &&
            plan.Opinions.Any(v => v.OfficerId == delegateOfficer.Id) &&
            posts.SequenceEqual(plan.Seats.Select(s => w.GetOfficer(s.OfficerId)!.CityId)) &&
            AnnualCouncil.Prepare(w, f.Id, true)!.Summoned.Length == 0,
            "Attendance saved votes, no transfers or permanent invitation", "");
    }

    private static void TestMilitaryCouncil(WorldState w)
    {
        var (_, resolver, _) = CreateServices(w);
        var f = w.GetFaction(2)!;
        var city = w.GetCity(w.GetOfficer(f.RulerOfficerId)!.CityId)!;
        var targets = w.Cities.Where(c => c.OwnerFactionId == 4).Take(2).ToArray();
        var enemy = targets[0];
        var other = targets[1];
        foreach (var c in w.Cities.Where(c => c.OwnerFactionId == f.Id)) c.ConnectedCityIds = [];
        city.ConnectedCityIds = [enemy.Id, other.Id];
        city.Food = 3000;
        w.DiplomacyRelations.Clear();
        var before = (city.Troops, city.Gold, city.Food, w.PendingCommands.Count);
        var session = AnnualCouncil.Prepare(w, f.Id)!;
        var military = session.Proposals.First(p => p.Role == OfficerAppointmentRules.GrandGeneral);
        var general = w.GetOfficer(military.OfficerId)!;
        general.ActionPersonality = OfficerActionPersonality.Bold;
        session = AnnualCouncil.Prepare(w, f.Id)!;
        military = session.Proposals.First(p => p.OfficerId == general.Id);
        var routes = CouncilMilitary.Routes(w, f.Id);
        var suggestion = CouncilMilitary.Suggest(w, military, routes);
        var policy = FactionPolicyRules.Resolve(w, f.Id, DomesticPolicy.Expansion, ForeignPolicy.Neutral);
        var blind = CouncilSiege.Assess(w, f.Id, suggestion, policy);
        var masked = CouncilTargets.Rank(w, f.Id, policy);
        int originalGold = enemy.Gold;
        enemy.Gold = 50000;
        Assert(masked.Length == 2 && masked.All(x => x.Economy == null) &&
            masked.SequenceEqual(CouncilTargets.Rank(w, f.Id, policy)), "Target comparison hides economic data", "");
        enemy.Gold = originalGold;
        Assert(CouncilIntel.Military(w, f.Id, enemy, policy, 0) == null &&
            Enum.GetValues<CouncilIntel.Stock>().All(x => CouncilIntel.Inventory(w, f.Id, enemy, x) == null),
            "Intel layers hide all unscouted inventories", "");
        Assert(CouncilIntel.Inventory(w, f.Id, city, CouncilIntel.Stock.Grain) == city.Food &&
            CouncilIntel.Inventory(w, f.Id, city, CouncilIntel.Stock.Siege) == city.RamCount + city.LadderCount + city.CatapultCount,
            "Intel layers show known grain and siege stocks", "");
        enemy.AddTroops(TroopType.Infantry, 20000);
        Assert(masked.SequenceEqual(CouncilTargets.Rank(w, f.Id, policy)),
            "Target comparison hides garrisons", "");
        Assert(blind is { Required: null, Defenders: null, Walls: null, Odds: CouncilSiege.Outlook.Unknown } &&
            blind == CouncilSiege.Assess(w, f.Id, suggestion, policy), "Siege masks target and flank strength", "");
        Assert(routes.Length == 2 && routes.All(r => !r.Scouted) &&
            suggestion == CouncilMilitary.Suggest(w, military, routes) &&
            suggestion.Posture == MilitaryPosture.Limited && suggestion.Month == 0,
            "Military council uses no hidden strength", "");
        var custom = suggestion with { AuthorId = 0 };
        Assert(CouncilMilitary.Position(w, f.Id, suggestion, suggestion) == CouncilPosition.Proposer &&
            CouncilMilitary.Position(w, f.Id, suggestion, custom) == CouncilPosition.Support &&
            CouncilMilitary.Position(w, f.Id, suggestion, custom with { Posture = MilitaryPosture.Offensive }) == CouncilPosition.Oppose,
            "Military council separates authors, support and opposition", "");
        w.UpsertCityIntel(f.Id, enemy.Id, 2);
        var ranked = CouncilTargets.Rank(w, f.Id, policy);
        Assert(ranked.Single(x => x.Route.Target == enemy) is { Economy: not null, Siege.Odds: CouncilSiege.Outlook.Poor }
            && ranked.All(x => x.Score is >= 0 and <= 100) && ranked[0].Score >= ranked[1].Score,
            "Target comparison ranks visible cities", "");
        Assert(CouncilMilitary.Suggest(w, military, CouncilMilitary.Routes(w, f.Id)).TargetId == other.Id,
            "Military council reconsiders scouted stronghold", "");
        var plan = new AnnualMilitaryPlan(MilitaryPosture.Offensive, 4, city.Id, enemy.Id, other.Id, 7);
        var fromMap = CouncilMilitary.MapOrder(w, f.Id, null, city.Id, enemy.Id, false);
        Assert(fromMap == new AnnualMilitaryPlan(MilitaryPosture.Limited, 4, city.Id, enemy.Id) &&
            CouncilMilitary.MapOrder(w, f.Id, fromMap, city.Id, other.Id, true) == (fromMap! with { SecondaryId = other.Id }),
            "Atlas selects linked primary and secondary routes", "");
        Assert(CouncilMilitary.MapOrder(w, f.Id, null, city.Id, other.Id, true) == null &&
            CouncilMilitary.MapOrder(w, f.Id, fromMap, city.Id, enemy.Id, true) == null &&
            CouncilMilitary.MapOrder(w, f.Id, fromMap, enemy.Id, city.Id, false) == null,
            "Atlas rejects duplicate orders and invalid bases", "");
        var sponsored = plan with { AuthorId = general.Id };
        Assert(CouncilMilitary.MapOrder(w, f.Id, sponsored, city.Id, enemy.Id, false) == sponsored &&
            CouncilMilitary.MapOrder(w, f.Id, sponsored, city.Id, other.Id, false) ==
                (plan with { TargetId = other.Id, SecondaryId = 0 }),
            "Atlas retains posture and month, clears changed authorship", "");
        bool Adopt(AnnualCouncil.Session s, AnnualMilitaryPlan? p) => AnnualCouncil.Adopt(w, s, 0,
            DomesticPolicy.Recovery, ForeignPolicy.Neutral, 0, resolver, military: p);
        Assert(!Adopt(session, plan with { EnemyId = f.Id }) && !Adopt(session, plan with { SourceId = enemy.Id }) &&
            !Adopt(session, plan with { SecondaryId = enemy.Id }) && !Adopt(session, plan with { Month = 13 }) &&
            !Adopt(session, plan with { AuthorId = f.RulerOfficerId }) &&
            !Adopt(session, plan with { Posture = MilitaryPosture.Defend }) && f.LastAnnualPlan == null,
            "Military council rejects invalid orders", "");
        var pact = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, f.Id, 4);
        pact.RemainingMonths = 2;
        foreach (var status in new[] { DiplomacyStatusType.Alliance, DiplomacyStatusType.Truce })
        {
            pact.Status = status;
            Assert(CouncilTargets.Rank(w, f.Id, policy).Length == 0, "Target comparison excludes treaties", status.ToString());
            Assert(CouncilIntel.Threat(w, f.Id, city, policy, 0) is { Level: CouncilIntel.Risk.Interior },
                "Intel layers exclude treaty neighbors", status.ToString());
            Assert(CouncilMilitary.Routes(w, f.Id).Length == 0 && !Adopt(session, plan) &&
                CouncilMilitary.MapOrder(w, f.Id, null, city.Id, enemy.Id, false) == null &&
                CouncilSiege.Assess(w, f.Id, plan, policy) == null &&
                CouncilMilitary.Check(w, f.Id, plan) == CouncilMilitary.Status.Treaty,
                "Military council respects treaties", status.ToString());
        }
        pact.RemainingMonths = 0;
        session = AnnualCouncil.Prepare(w, f.Id)!;
        Assert(Adopt(session, plan) && f.LastAnnualPlan!.Military == plan &&
            before == (city.Troops, city.Gold, city.Food, w.PendingCommands.Count),
            "Military council records orders without deployment", "");
        var special = AnnualCouncil.Prepare(w, f.Id, true)!;
        Assert(!Adopt(special, plan) && Adopt(special, plan with { Month = 8 }) && f.PreviousAnnualPlans.Single().Military == plan,
            "Military council revises month only", "");
        city.ConnectedCityIds.Remove(other.Id);
        Assert(CouncilMilitary.Check(w, f.Id, plan) == CouncilMilitary.Status.NoRoad, "Military council lost secondary route", "");
        other.OwnerFactionId = 3;
        Assert(CouncilMilitary.Check(w, f.Id, plan) == CouncilMilitary.Status.ChangedOwner, "Military council target changed hands", "");
        enemy.OwnerFactionId = f.Id;
        Assert(CouncilMilitary.Check(w, f.Id, plan) == CouncilMilitary.Status.Captured &&
            Adopt(AnnualCouncil.Prepare(w, f.Id, true)!, new(MilitaryPosture.Rest)),
            "Military council captured objective and stand down", "");
        Assert(CouncilSiege.Assess(w, f.Id, plan, policy) == null, "Siege suppresses captured objective", "");
        enemy.OwnerFactionId = other.OwnerFactionId = plan.EnemyId;
        city.ConnectedCityIds = [enemy.Id, other.Id];
        enemy.ConnectedCityIds = [city.Id, other.Id];
        city.RamCount = city.LadderCount = city.CatapultCount = 0;
        enemy.Defense = 100;
        CouncilSiege.Estimate Forecast() => CouncilSiege.Assess(w, f.Id, plan, policy)!;
        var fortified = Forecast();
        Assert(CouncilSiege.Reinforcements(w, f.Id, enemy).Single().Troops == null &&
            CouncilIntel.Threat(w, f.Id, city, policy, enemy.Id) is { Unseen: 1, Strongest: 0 },
            "Intel layers distinguish unknown reinforcements from zero", "");
        other.AddTroops(TroopType.Infantry, 6000);
        Assert(fortified == Forecast() && fortified.UnseenSupport == 1 && fortified.UnseenFlanks == 1 &&
            fortified.Odds == CouncilSiege.Outlook.Poor, "Siege ignores hidden reinforcements", "");
        city.RamCount = 1;
        var equipped = Forecast();
        Assert(equipped.Required < fortified.Required && equipped.FoodNeeded < fortified.FoodNeeded,
            "Siege gear reduces wall penalty and grain requirement", "");
        w.UpsertCityIntel(f.Id, other.Id, 2);
        var exposed = Forecast();
        var rating = CouncilTargets.Rank(w, f.Id, policy).Single(x => x.Route.Target == enemy);
        Assert(rating.Siege == exposed && rating.Fronts > 0 && rating.Garrison >= other.Troops / 2,
            "Target comparison estimates post-capture garrison", "");
        Assert(CouncilSiege.Reinforcements(w, f.Id, enemy).Single().Troops == exposed.KnownSupport &&
            CouncilIntel.Military(w, f.Id, city, policy, enemy.Id)?.Mobile == exposed.Mobile &&
            CouncilIntel.Threat(w, f.Id, city, policy, enemy.Id) is { Level: CouncilIntel.Risk.High, Unseen: 0 } flank &&
            flank.Strongest == exposed.StrongestFlank && flank.Remaining == city.Troops - exposed.Mobile,
            "Intel layers align with siege estimate after reconnaissance", "");
        Assert(exposed.KnownSupport == other.Troops / 4 && exposed.FlankCity == other.Id &&
            exposed.Reserve == other.Troops / 2 && exposed.Required > equipped.Required &&
            exposed.UnseenSupport == 0, "Siege visible support and flank reserve", "");
        city.AddTroops(TroopType.Infantry, exposed.Required!.Value * 2 + exposed.Reserve);
        city.Food = policy.FoodReserve;
        var hungry = Forecast();
        Assert(hungry.State == CouncilSiege.Readiness.Hold && hungry.FoodGap == hungry.FoodNeeded &&
            CouncilMilitary.Position(w, f.Id, custom with { AuthorId = general.Id }, plan, hungry) == CouncilPosition.Oppose,
            "Siege shortage changes military vote", "");
        city.Food += hungry.FoodGap - 1;
        Assert(Forecast() is { FoodGap: 1, State: CouncilSiege.Readiness.Prepare }, "Siege grain boundary", "");
        city.Food++;
        Assert(Forecast() is { FoodGap: 0, TroopGap: 0, State: CouncilSiege.Readiness.Ready, Odds: CouncilSiege.Outlook.Strong },
            "Siege sufficient mobile troops and grain", "");
        var aligned = policy with { Domestic = DomesticPolicy.Expansion, Foreign = ForeignPolicy.Assertive };
        var recovery = aligned with { Domestic = DomesticPolicy.Recovery };
        var conflicting = recovery with { Foreign = ForeignPolicy.Peaceful };
        var support = plan with { AuthorId = general.Id };
        var original = new CouncilOpinion(general.Id, CouncilPosition.Support, 0, 0, 0, 0, 0,
            city.Id, DomesticPolicy.Recovery, ForeignPolicy.Peaceful);
        CouncilOpinion VoteFor(FactionPolicy p, AnnualMilitaryPlan? order) =>
            CouncilMilitary.Poll(w, p, order, [original], [support], f.Id).Single();
        Assert(VoteFor(aligned, plan).MilitaryPosition == CouncilPosition.Support &&
            VoteFor(recovery, plan).MilitaryPosition == CouncilPosition.Undecided &&
            VoteFor(conflicting, plan) == (original with { MilitaryPosition = CouncilPosition.Oppose }),
            "Unified council opposing policies change only military stance", "");
        Assert(VoteFor(conflicting, support).MilitaryPosition == CouncilPosition.Proposer &&
            VoteFor(conflicting, null) == original &&
            CouncilMilitary.Conflicts(conflicting, support) == (CouncilMilitary.Conflict.Recovery | CouncilMilitary.Conflict.Peace),
            "Unified council author and conflict warning coexist", "");
        Assert(CouncilMilitary.Conflicts(aligned with { Domestic = DomesticPolicy.Defense }, plan) == CouncilMilitary.Conflict.Defense &&
            CouncilMilitary.Conflicts(recovery, plan with { Posture = MilitaryPosture.Limited }) == CouncilMilitary.Conflict.None &&
            CouncilMilitary.Conflicts(conflicting, new(MilitaryPosture.Rest)) == CouncilMilitary.Conflict.None,
            "Unified council deescalation and defense", "");
        general.ActionPersonality = OfficerActionPersonality.Cautious;
        Assert(VoteFor(recovery, plan).MilitaryPosition == CouncilPosition.Oppose,
            "Unified council cautious response to conflict", "");
    }

    private static void TestAnnualCouncilRules(LocalizationService locale)
    {
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        TestAnnualPrefects(BalanceWorld(data, locale, "2", 16101));
        TestOfficerRequests(BalanceWorld(data, locale, "2", 16101));
        TestPersonnelRequests();
        TestFieldRequests();
        TestRulerPromises();
        TestRulerStrategy();
        TestAiNationalPlans();
        TestNationalCouncil(BalanceWorld(data, locale, "2", 16101));
        TestCouncilStrategy(BalanceWorld(data, locale, "2", 16101));
        TestCouncilAttendance(BalanceWorld(data, locale, "2", 16101));
        TestMilitaryCouncil(BalanceWorld(data, locale, "2", 16101));
        TestCouncilForecast(BalanceWorld(data, locale, "2", 16101));
        TestCityIndustries(locale);
        TestPrefectSupply(locale);
        TestGovernance();
        TestCouncilOpinions(BalanceWorld(data, locale, "2", 16101));
        var w = BalanceWorld(data, locale, "2", 16101);
        var (turn, resolver, _) = CreateServices(w);
        var f = w.GetFaction(2)!;
        var city = w.GetCity(9)!;
        var officials = f.OfficerIds.Distinct().Select(w.GetOfficer).OfType<OfficerData>().Where(o =>
            o.Id != f.RulerOfficerId && o.IsAliveIn(w.Year) && w.GetCity(o.CityId)?.OwnerFactionId == f.Id).Take(4).ToArray();
        f.ChancellorOfficerId = officials[0].Id;
        f.ChiefStrategistOfficerId = officials[1].Id;
        foreach (var officer in officials) OfficerAppointmentRules.AddAppointment(officer, OfficerAppointmentRules.Strategist);
        officials[2].CaptiveFactionId = 4;
        officials[3].JailedCityId = 5;
        var session = AnnualCouncil.Prepare(w, f.Id)!;
        Assert(session.Proposals.Count(p => p.OfficerId == officials[0].Id) == 1 &&
            session.Proposals[0].Role == OfficerAppointmentRules.Chancellor &&
            session.Proposals[1].Role == OfficerAppointmentRules.ChiefStrategist &&
            !session.Proposals.Any(p => p.OfficerId == officials[2].Id || p.OfficerId == officials[3].Id),
            "Council excludes prisoners and deduplicates roles", "");
        Assert(AnnualCouncil.Prepare(w, 4) == null, "Council only for player factions", "");
        bool Adopt(AnnualCouncil.Session s, int target) =>
            AnnualCouncil.Adopt(w, s, target, DomesticPolicy.Recovery, ForeignPolicy.Peaceful, 0, resolver);
        w.IsBattleResolutionPhase = true;
        Assert(AnnualCouncil.Prepare(w, f.Id) == null && !Adopt(session, city.Id), "Council waits for battle", "");
        w.IsBattleResolutionPhase = false;
        w.PendingSuccessionRecords.Add(new() { FactionId = f.Id, PreviousRulerOfficerId = f.RulerOfficerId,
            CandidateOfficerIds = [officials[0].Id] });
        Assert(AnnualCouncil.Prepare(w, f.Id) == null && !Adopt(session, city.Id), "Council waits for succession", "");
        w.PendingSuccessionRecords.Clear();
        f.RulerOfficerId = officials[0].Id;
        f.ChancellorOfficerId = 0;
        Assert(!Adopt(session, city.Id) && !AnnualCouncil.Postpone(w, session, true) &&
            f.LastAnnualPlan == null, "Successor rejects predecessor draft", "");
        var next = AnnualCouncil.Prepare(w, f.Id)!;
        Assert(!Adopt(next, w.Cities.First(c => c.OwnerFactionId != f.Id).Id) &&
            !AnnualCouncil.Adopt(w, next, city.Id, DomesticPolicy.Recovery, ForeignPolicy.Peaceful, -1, resolver),
            "Council rejects foreign targets and forged proposals", "");
        city.PrefectPlanIsPlayerDirected = true;
        city.PrefectPlanRemainingMonths = 3;
        city.Farm = 99;
        // Changing the partner's farming potential can change a minister's proposed division of work.
        var refreshed = AnnualCouncil.Prepare(w, f.Id)!;
        Assert(next.Proposals.SequenceEqual(refreshed.Proposals) || !Adopt(next, city.Id),
            "Strategy changed division invalidates the earlier meeting", "");
        next = refreshed;
        int gold = city.Gold, food = city.Food;
        Assert(Adopt(next, city.Id) && f.LastAnnualPlan is { Baseline: 99, Target: 100, SponsorId: 0 } &&
            FactionPolicyRules.Resolve(w, f.Id) is { Domestic: DomesticPolicy.Recovery, Foreign: ForeignPolicy.Peaceful } &&
            city.PrefectPlanIsPlayerDirected && city.PrefectPlanRemainingMonths == 3 &&
            city.Gold == gold && city.Food == food, "Council applies policy without overriding jobs or spending", "");
        Assert(!Adopt(next, city.Id) && AnnualCouncil.Prepare(w, f.Id) == null, "Annual policy once per year", "");
        var special = AnnualCouncil.Prepare(w, f.Id, extraordinary: true)!;
        var original = f.LastAnnualPlan!;
        Assert(!AnnualCouncil.Postpone(w, special, true) && !Adopt(special, city.Id) &&
            !AnnualCouncil.Adopt(w, special, city.Id, DomesticPolicy.Recovery, ForeignPolicy.Peaceful, 0, resolver, 101) &&
            f.PreviousAnnualPlans.Count == 0, "Special council rejects duplicate or invalid changes", "");
        city.Farm = 100;
        Assert(!AnnualCouncil.Adopt(w, special, city.Id, DomesticPolicy.Recovery, ForeignPolicy.Neutral, 0, resolver) &&
            f.LastAnnualPlan == original, "Strategy completed farm invalidates obsolete support recommendation", "");
        special = AnnualCouncil.Prepare(w, f.Id, true)!;
        Assert(AnnualCouncil.Adopt(w, special, city.Id, DomesticPolicy.Recovery, ForeignPolicy.Neutral, 0, resolver) &&
            f.LastAnnualPlan is { Baseline: 99, Target: 100, Version: 2, Extraordinary: true } &&
            f.PreviousAnnualPlans.Single() == original && city.PrefectPlanRemainingMonths == 3 &&
            !Adopt(special, city.Id), "Diplomacy revision preserves progress and rejects stale drafts", "");
        var stale = AnnualCouncil.Prepare(w, f.Id, true)!;
        f.ForeignPolicy = ForeignPolicy.Assertive;
        Assert(!Adopt(stale, city.Id) && f.ForeignPolicy == ForeignPolicy.Assertive,
            "External policy change invalidates council draft", "");
        var move = AnnualCouncil.Prepare(w, f.Id, true)!;
        var other = w.Cities.First(c => c.OwnerFactionId == f.Id && c.Id != city.Id);
        Assert(Adopt(move, other.Id) && f.LastAnnualPlan!.Baseline == other.Farm &&
            f.LastAnnualPlan.Version == 3 && f.PreviousAnnualPlans.Count == 2 &&
            city.Gold == gold && city.Food == food, "Changing focus city uses its baseline without spending", "");
        w.Month = 12;
        turn.AdvanceMonth();
        var newYear = AnnualCouncil.Prepare(w, f.Id)!;
        Assert(f.CouncilDueYear == w.Year && newYear.Year == w.Year && !Adopt(next, city.Id) &&
            AnnualCouncil.Postpone(w, newYear, false), "Annual renewal and old draft invalidation", "");
        turn.AdvanceMonth();
        Assert(AnnualCouncil.Prepare(w, f.Id) != null && AnnualCouncil.Postpone(w, newYear, true) &&
            f.DomesticPolicy == DomesticPolicy.Recovery && f.LastAnnualPlan!.Year == w.Year - 1,
            "Deferred council can be skipped while preserving policy", "");
        var late = AnnualCouncil.Prepare(w, f.Id, true)!;
        Assert(late.Prior == null && Adopt(late, other.Id) && f.LastAnnualPlan!.Version == 1 &&
            f.PreviousAnnualPlans.Count == 0 && !AnnualCouncil.Due(w, f),
            "Special council after skipped year starts a new plan", "");
    }

    private static void TestCouncilForecast(WorldState w)
    {
        var f = w.GetFaction(2)!;
        var city = w.GetCity(w.GetOfficer(f.RulerOfficerId)!.CityId)!;
        city.Gold = city.Food = 20000;
        city.Farm = 40;
        city.Defense = 40;
        city.Loyalty = 70;
        city.Stone = 0;
        CouncilDeliberation.Forecast Estimate(DomesticPolicy d, int goal) =>
            CouncilDeliberation.Assess(w, f, city, d, ForeignPolicy.Neutral, goal);
        var january = Estimate(DomesticPolicy.Recovery, 65);
        Assert(january.Months == 12 && january.Reach >= 65 && Estimate(DomesticPolicy.Recovery, 40).Difficulty == 0,
            "Forecast January and maintenance", "");
        Assert(Estimate(DomesticPolicy.Defense, 50) is { Reach: 40, Limit: CouncilDeliberation.Constraint.Stone },
            "Forecast stone shortage", "");
        city.Stone = 100;
        Assert(Estimate(DomesticPolicy.Defense, 50).Reach >= 50, "Forecast available stone", "");
        w.Month = 12;
        var late = Estimate(DomesticPolicy.Recovery, 65);
        Assert(late.Months == 1 && late.Reach < 65 && late.Difficulty == 4 &&
            Estimate(DomesticPolicy.Balanced, 95).Reach == 80, "Forecast remaining time and relief", "");
        var adviser = w.GetOfficer(f.RulerOfficerId)!;
        adviser.ActionPersonality = OfficerActionPersonality.Cautious;
        int cautious = late.Adjustment(adviser);
        adviser.ActionPersonality = OfficerActionPersonality.Bold;
        Assert(cautious < late.Adjustment(adviser) && late.Adjustment(adviser) < 0, "Forecast risk tolerance", "");
        city.Food = city.Gold = 0;
        Assert(Estimate(DomesticPolicy.Recovery, 60).Reach == 40 &&
            Estimate(DomesticPolicy.Balanced, 80).Reach == 70 &&
            Estimate(DomesticPolicy.Expansion, int.MaxValue).Reach == city.Troops &&
            f.LastAnnualPlan == null && city.Farm == 40, "Forecast budget constraints without side effects", "");
    }

    private static void TestCouncilOpinions(WorldState w)
    {
        var f = w.GetFaction(2)!;
        var ruler = w.GetOfficer(f.RulerOfficerId)!;
        var city = w.GetCity(9)!;
        city.Gold = city.Food = 5000;
        city.InfantryTroops = 3000;
        city.Defense = city.Loyalty = 75;
        f.DomesticPolicy = DomesticPolicy.Defense;
        var policy = FactionPolicyRules.Resolve(w, f.Id);
        var officers = f.OfficerIds.Where(n => n != ruler.Id).Distinct().Select(w.GetOfficer).OfType<OfficerData>().Take(2).ToArray();
        var member = officers[0];
        var sponsor = officers[1];
        foreach (var person in new[] { member, ruler, sponsor }) person.RelationshipType.Clear();
        w.OfficerBonds.Clear();
        member.Temperament = OfficerTemperament.Balanced;
        member.Intelligence = member.Leadership = member.Strength = member.Politics = member.Ambition = member.Charm = 50;
        AnnualCouncil.Proposal Suggest(DomesticPolicy duty = DomesticPolicy.Prosperity) =>
            CouncilDeliberation.Propose(w, f, member, OfficerAppointmentRules.Governor, city, duty, policy);
        CouncilOpinion Vote(AnnualCouncil.Proposal p, DomesticPolicy domestic, ForeignPolicy foreign, int author = 0) =>
            CouncilDeliberation.Poll(w, new(f.Id, w.Year, ruler.Id, [p]), city, domestic, foreign, author).Single();
        member.ActionPersonality = OfficerActionPersonality.Reckless;
        var aggressive = Suggest();
        member.ActionPersonality = OfficerActionPersonality.Cautious;
        var cautious = Suggest();
        Assert(aggressive.Domestic == DomesticPolicy.Expansion && aggressive.Foreign == ForeignPolicy.Assertive &&
            cautious.Domestic == DomesticPolicy.Defense && cautious.Foreign == ForeignPolicy.Peaceful &&
            Vote(cautious, DomesticPolicy.Expansion, ForeignPolicy.Assertive).Position == CouncilPosition.Oppose,
            "Council action personality changes advice and dissent", "");
        member.ActionPersonality = OfficerActionPersonality.Balanced;
        member.Politics = member.Intelligence = 100;
        member.Leadership = member.Strength = member.Ambition = 10;
        var civil = Suggest(DomesticPolicy.Expansion);
        member.Politics = member.Intelligence = 10;
        member.Leadership = member.Strength = member.Ambition = 100;
        Assert(civil.Domestic == DomesticPolicy.Prosperity && Suggest(DomesticPolicy.Expansion).Domestic == DomesticPolicy.Expansion,
            "Council expertise changes preferred policy", "");
        member.Leadership = 70;
        member.Intelligence = 60;
        member.Politics = member.Ambition = member.Strength = 50;
        member.Temperament = OfficerTemperament.Grateful;
        var own = Suggest();
        w.OfficerBonds.Add(new(member.Id, ruler.Id, 0, 100, 0, []));
        Assert(own.Domestic == DomesticPolicy.Prosperity && Suggest().Domestic == DomesticPolicy.Defense,
            "Council gratitude shifts advice toward incumbent policy", "");
        w.OfficerBonds.Clear();
        w.OfficerBonds.Add(new(sponsor.Id, member.Id, 0, 0, 100, []));
        var reverse = Vote(own, own.Domestic, ForeignPolicy.Peaceful, sponsor.Id);
        Assert(reverse.SponsorTrust == 0 && reverse.Position == CouncilPosition.Support,
            "Council does not reverse personal grievances", "");
        w.OfficerBonds.Add(new(member.Id, sponsor.Id, 0, 0, 100, []));
        var grateful = Vote(own, own.Domestic, ForeignPolicy.Peaceful, sponsor.Id);
        member.Temperament = OfficerTemperament.Vindictive;
        var hostile = Vote(Suggest(), own.Domestic, ForeignPolicy.Peaceful, sponsor.Id);
        Assert(grateful.Position == CouncilPosition.Undecided && hostile.Position == CouncilPosition.Oppose &&
            hostile.SponsorTrust < grateful.SponsorTrust, "Council temperament weights grudges differently", "");
        w.OfficerBonds.Clear();
        sponsor.RelationshipType[member.Name] = "family,blood";
        var kin = Vote(Suggest(), own.Domestic, ForeignPolicy.Peaceful, sponsor.Id);
        Assert(kin.SponsorTrust == 6 && kin.Position == CouncilPosition.Support, "Council kinship promotes support", "");
        w.OfficerBonds.Add(new(member.Id, sponsor.Id, 100, 100, 0, ["救援"]));
        var friendly = Vote(Suggest(), own.Domestic, ForeignPolicy.Peaceful, sponsor.Id);
        Assert(friendly.SponsorTrust == 20 && friendly == Vote(Suggest(), own.Domestic, ForeignPolicy.Peaceful, sponsor.Id) &&
            w.OfficerBonds.Count == 1 && f.LastAnnualPlan == null, "Council bounded deterministic preview", "");
        Assert(Vote(Suggest(), own.Domestic, own.Foreign, member.Id).Position == CouncilPosition.Proposer &&
            Vote(Suggest(), own.Domestic, own.Foreign).SponsorTrust == 0, "Council separates sponsor and ruler drafts", "");
    }
}
