using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace AiHarness;

internal static partial class Program
{
    private static void RunFactionPolicyTests()
    {
        static WorldState Setup(bool player)
        {
            var world = TestHelpers.World();
            var city = TestHelpers.City(1, "Capital", 1, 3000, 3000, 2600, [101, 102, 103], []);
            city.Stone = city.Wood = city.Metal = 200;
            world.Cities.Add(city);
            world.Factions.Add(TestHelpers.Faction(1, "Faction", player, 101, city.OfficerIds));
            foreach (var id in city.OfficerIds) world.Officers.Add(TestHelpers.Officer(id, $"Officer{id}", 1));
            OfficerAppointmentRules.AddAppointment(world.GetOfficer(102)!, OfficerAppointmentRules.Governor);
            return world;
        }

        foreach (var player in new[] { true, false })
        foreach (var (style, job) in new[]
        {
            (DomesticPolicy.Prosperity, InternalAffairsJobType.Commercial),
            (DomesticPolicy.Recovery, InternalAffairsJobType.Farm),
            (DomesticPolicy.Defense, InternalAffairsJobType.Defend),
            (DomesticPolicy.Expansion, InternalAffairsJobType.Construction)
        })
        {
            var world = Setup(player);
            var city = world.Cities[0];
            var services = CreateServices(world);
            var applied = services.Resolver.ExecuteSetFactionPolicy(1, 1, style, ForeignPolicy.Peaceful);
            var authorized = services.Resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Full);
            Assert(applied.Success && authorized.Success && city.PrefectPlanRemainingMonths > 0 && city.PrefectPlanJobType == job,
                $"Full delegation {style} player={player}", $"{city.DevelopmentDirection}/{city.PrefectPlanJobType}");
            services.Resolver.ExecuteSetFactionPolicy(1, 1, DomesticPolicy.Balanced, ForeignPolicy.Neutral);
            Assert(city.PrefectPlanJobType == job && city.PrefectPlanRemainingMonths > 0,
                $"Existing {style} plan preserved player={player}", city.PrefectPlanJobType.ToString());
        }

        var state = Setup(true);
        var faction = state.Factions[0];
        var resolver = CreateServices(state).Resolver;
        FactionPolicy Current() => FactionPolicyRules.Resolve(state, 1);
        var legacy = System.Text.Json.JsonSerializer.Deserialize<FactionData>("{}");
        Assert(legacy is { DomesticPolicy: DomesticPolicy.Auto, ForeignPolicy: ForeignPolicy.Auto } &&
            Current().Domestic == DomesticPolicy.Balanced, "Legacy faction defaults", Current().ToString());
        state.GetOfficer(101)!.Ambition = 78;
        state.GetOfficer(103)!.Ambition = 90;
        faction.ChiefStrategistOfficerId = 103;
        Assert(Current() is { Domestic: DomesticPolicy.Expansion, Foreign: ForeignPolicy.Assertive },
            "Strategist changes automatic policy", Current().ToString());
        faction.ChiefStrategistOfficerId = 0;
        faction.ChancellorOfficerId = 103;
        state.GetOfficer(103)!.Politics = 95;
        state.GetOfficer(101)!.Politics = 65;
        Assert(Current().Domestic == DomesticPolicy.Prosperity, "Chancellor changes policy", Current().ToString());
        state.GetOfficer(102)!.Ambition = 20;
        faction.RulerOfficerId = 102;
        Assert(Current() is { Domestic: DomesticPolicy.Defense, Foreign: ForeignPolicy.Peaceful },
            "New ruler changes automatic policy", Current().ToString());
        Assert(Current().RecruitmentTarget(state.Cities[0]) >= Current().Garrison * 2,
            "Funded defensive city can reach reserve and deployment", Current().ToString());
        faction.RulerOfficerId = 101;
        state.Cities[0].Food = 200;
        Assert(Current().RecruitmentTarget(state.Cities[0]) == 2200,
            "No extra recruitment in food crisis", Current().ToString());
        Assert(Current() is { Domestic: DomesticPolicy.Recovery, Foreign: ForeignPolicy.Peaceful },
            "Food crisis overrides automatic policy", Current().ToString());
        resolver.ExecuteSetFactionPolicy(1, 1, DomesticPolicy.Defense, ForeignPolicy.Auto);
        Assert(Current() is { Domestic: DomesticPolicy.Defense, Foreign: ForeignPolicy.Peaceful } &&
            CityDevelopmentDirectionRules.Choose(state, state.Cities[0]) == CityDevelopmentDirection.Agriculture,
            "Manual policy retains local emergency response", Current().ToString());
        state.Cities[0].Food = 3000;
        resolver.ExecuteAuthorizePrefect(1, 1, PrefectAuthorizationType.Half);
        var directed = resolver.ExecuteSetPrefectPlan(1, 1, InternalAffairsJobType.Farm, 2);
        resolver.ExecuteSetFactionPolicy(1, 1, DomesticPolicy.Prosperity, ForeignPolicy.Assertive);
        Assert(directed.Success && state.Cities[0] is { PrefectPlanIsPlayerDirected: true, PrefectPlanJobType: InternalAffairsJobType.Farm },
            "Player assigned job retained", directed.MessageEn);
        Assert(!resolver.ExecuteSetFactionPolicy(2, 1, DomesticPolicy.Recovery, ForeignPolicy.Neutral).Success &&
            !resolver.ExecuteSetFactionPolicy(1, 1, (DomesticPolicy)99, ForeignPolicy.Neutral).Success &&
            Current().Domestic == DomesticPolicy.Prosperity, "Invalid policy changes rejected", Current().ToString());

        foreach (var stance in new[] { ForeignPolicy.Peaceful, ForeignPolicy.Assertive })
        {
            var world = Setup(false);
            world.Factions[0].ForeignPolicy = stance;
            world.Factions.Add(TestHelpers.Faction(2, "Other", false, 201, [201]));
            world.Cities.Add(TestHelpers.City(2, "Other", 2, 3000, 3000, 2600, [201], []));
            world.Officers.Add(TestHelpers.Officer(201, "Other", 2));
            world.DiplomacyRelations.Add(new DiplomacyRelationData { FactionAId = 1, FactionBId = 2,
                RelationScore = 25, TrustFromAToB = 60, Status = DiplomacyStatusType.Neutral });
            CreateServices(world).Ai.RunSingleCityDecision(1, 1);
            var allied = world.PendingCommands.Any(c => c.Type == CommandType.Diplomacy && c.DiplomacyActionType == DiplomacyActionType.Alliance);
            Assert(allied == (stance == ForeignPolicy.Peaceful), $"Alliance proposal {stance}", $"proposed={allied}");
        }
    }
}
