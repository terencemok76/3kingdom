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
        Assert(Next()?.IsOrder != true, "Respect civil stability", "");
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

    private static void TestAnnualCouncilRules(LocalizationService locale)
    {
        var data = Directory.GetParent(GetLocalizationDirectoryPath())!.FullName;
        TestAnnualPrefects(BalanceWorld(data, locale, "2", 16101));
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
