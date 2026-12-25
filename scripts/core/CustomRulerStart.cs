using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record CustomRelative(string Name, bool Female, int Year, int PortraitId,
    int Age, int Leadership, int Strength, int Intelligence, int Politics, int Charm, int Combat)
{
    internal const int MinAge = 14, MaxAge = 60;
    internal const int MinStat = 20, MaxStat = 90, Budget = 360;
    internal int[] Stats => new[] { Leadership, Strength, Intelligence, Politics, Charm, Combat };
}

internal sealed record CustomRulerStart(string Name, bool Female, int Age, bool FoundFaction, int TargetId,
    int Leadership, int Strength, int Intelligence, int Politics, int Charm, int Combat, int[] StartingOfficers,
    int PortraitId, CustomRelative[] Relatives)
{
    internal const int Budget = 420;
    internal const int MinStat = 20, MaxStat = 95;
    internal const int MinAge = 16, MaxAge = 60;
    internal int Total => Leadership + Strength + Intelligence + Politics + Charm + Combat;
    internal int StatBudget(WorldState world)
    {
        if (FoundFaction) return Budget;
        if (world.GetFaction(TargetId) is not { } faction ||
            world.GetOfficer(faction.RulerOfficerId) is not { } ruler) return 0;
        return ruler.Leadership + ruler.Strength + ruler.Intelligence +
            ruler.Politics + ruler.Charm + ruler.Combat;
    }
    internal static int[] DrawStartingOfficers(WorldState world)
    {
        var pool = world.Officers.Where(o => o.DisplacedRulerFactionId == 0 &&
            FreeOfficerMovement.IsFreeOfficer(world, o)).Select(o => o.Id).ToArray();
        Random.Shared.Shuffle(pool);
        return pool.Take(Random.Shared.Next(3, 5)).ToArray();
    }

    private CityData? Capital(WorldState world) => FoundFaction
        ? world.GetCity(TargetId) : MainCityRules.FindMainCity(world, TargetId);

    internal static bool InvalidName(string name) =>
        name.Length is < 1 or > 16 || name.Any(c => char.IsControl(c) || c is '[' or ']' or '{' or '}');

    internal static string? ValidateRelatives(WorldState world, string rulerName, CustomRelative[] relatives)
    {
        if (relatives.Length > 4) return "custom.kin_hint";
        var names = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase) { rulerName.Trim() };
        foreach (var relative in relatives)
        {
            if (InvalidName(relative.Name.Trim())) return "custom.name_hint";
            if (!names.Add(relative.Name.Trim()) || world.Officers.Any(o =>
                o.Name.Equals(relative.Name.Trim(), StringComparison.OrdinalIgnoreCase) ||
                o.NameZhHant.Equals(relative.Name.Trim(), StringComparison.OrdinalIgnoreCase))) return "custom.duplicate";
            if (relative.PortraitId is < 1 or > 500 || relative.Year < world.Year ||
                relative.Age is < CustomRelative.MinAge or > CustomRelative.MaxAge ||
                relative.Year <= relative.Age)
                return "custom.kin_hint";
            var stats = relative.Stats;
            if (stats.Sum() > CustomRelative.Budget ||
                stats.Any(s => s is < CustomRelative.MinStat or > CustomRelative.MaxStat))
                return "custom.kin_limit";
        }
        return null;
    }

    internal string? Validate(WorldState world)
    {
        var name = Name.Trim();
        if (InvalidName(name)) return "custom.name_hint";
        if (PortraitId is < 1 or > 500) return "custom.portrait";
        var originalId = FoundFaction ? null : world.GetFaction(TargetId)?.RulerOfficerId;
        if (world.Officers.Any(o => o.Id != originalId && (name.Equals(o.Name, StringComparison.OrdinalIgnoreCase) ||
            name.Equals(o.NameZhHant, StringComparison.OrdinalIgnoreCase)))) return "custom.duplicate";
        if (FoundFaction && (Age < MinAge || Age > MaxAge || Age >= world.Year)) return "custom.age_error";
        var stats = new[] { Leadership, Strength, Intelligence, Politics, Charm, Combat };
        if (FoundFaction && (Total > Budget || stats.Any(s => s is < MinStat or > MaxStat))) return "custom.limit";
        var city = Capital(world);
        if (TargetId <= 0 || city == null) return "custom.invalid_target";
        if (FoundFaction)
        {
            if (ValidateRelatives(world, name, Relatives) is { } problem) return problem;
            if (StartingOfficers.Length is < 3 or > 4 || StartingOfficers.Distinct().Count() != StartingOfficers.Length ||
                StartingOfficers.Any(id => world.GetOfficer(id) is not { DisplacedRulerFactionId: 0 } officer ||
                    !FreeOfficerMovement.IsFreeOfficer(world, officer))) return "custom.no_officers";
            return city.OwnerFactionId == 0 && city.OfficerIds.Count == 0 ? null : "custom.invalid_target";
        }
        var faction = world.GetFaction(TargetId);
        if (faction == null || city.OwnerFactionId != TargetId ||
            world.GetOfficer(faction.RulerOfficerId) is not { } ruler || !ruler.IsAliveIn(world.Year) ||
            !faction.OfficerIds.Contains(ruler.Id)) return "custom.invalid_target";
        return Total > StatBudget(world) || stats.Any(s => s is < 1 or > 100) ? "custom.edit_limit" : null;
    }

    // Only apply to the fresh scenario instance, never to the menu's shared preview.
    internal string? Apply(WorldState world)
    {
        if (Validate(world) is { } error) return error;
        var city = Capital(world)!;
        var name = Name.Trim();
        var faction = FoundFaction
            ? new FactionData { Id = world.Factions.Select(f => f.Id).DefaultIfEmpty().Max() + 1 }
            : world.GetFaction(TargetId)!;
        var ruler = FoundFaction ? Found(world, faction, city) : world.GetOfficer(faction.RulerOfficerId)!;
        if (!FoundFaction && name != ruler.NameZhHant && name != ruler.Name)
        {
            OfficerRelationshipRules.RebindName(world, ruler, name);
            ruler.Name = ruler.NameZhHant = name;
            ruler.IsRenamedRuler = true;
        }
        ruler.Leadership = Leadership;
        ruler.PortraitId = PortraitId == ruler.Id ? 0 : PortraitId;
        ruler.Strength = Strength;
        ruler.Intelligence = Intelligence;
        ruler.Politics = Politics;
        ruler.Charm = Charm;
        ruler.Combat = Combat;
        if (FoundFaction || ruler.IsRenamedRuler) OfficerSuccessionAndPrefectRules.UpdateFactionName(faction, ruler);
        foreach (var entry in world.Factions) entry.IsPlayer = entry.Id == faction.Id;
        return null;
    }

    private OfficerData Found(WorldState world, FactionData faction, CityData city)
    {
        world.Factions.Add(faction);
        city.OwnerFactionId = faction.Id;
        var id = Math.Max(10001, world.Officers.Select(o => o.Id).DefaultIfEmpty().Max() + 1);
        var name = Name.Trim();
        var ruler = new OfficerData
        {
            Id = id, Name = name, NameZhHant = name, IsCustomRuler = true,
            BirthYear = world.Year - Age, Sex = Female ? "Female" : "Male",
            Loyalty = 100, Ambition = 70,
            CityId = city.Id, Belongs = faction.Id.ToString(), Role = OfficerAppointmentRules.Lord
        };
        OfficerAppointmentRules.AddAppointment(ruler, OfficerAppointmentRules.Lord);
        world.Officers.Add(ruler);
        city.OfficerIds.Add(id);
        faction.OfficerIds.Add(id);
        faction.RulerOfficerId = id;
        foreach (var officerId in StartingOfficers)
        {
            var officer = world.GetOfficer(officerId)!;
            JoinFaction(officer, faction, city);
        }
        foreach (var relative in Relatives)
        {
            var kin = new OfficerData
            {
                Id = ++id, Name = relative.Name.Trim(), NameZhHant = relative.Name.Trim(),
                Sex = relative.Female ? "Female" : "Male", PortraitId = relative.PortraitId,
                BirthYear = relative.Year - relative.Age, DebutFactionId = faction.Id, DebutYear = relative.Year,
                Leadership = relative.Leadership, Strength = relative.Strength, Intelligence = relative.Intelligence,
                Politics = relative.Politics, Charm = relative.Charm, Combat = relative.Combat,
                Loyalty = 100, Ambition = 50
            };
            ruler.RelationshipType[kin.Name] = kin.RelationshipType[name] = "family,blood";
            world.Officers.Add(kin);
            if (relative.Year == world.Year) JoinFaction(kin, faction, city);
        }
        return ruler;
    }

    internal static void JoinFaction(OfficerData officer, FactionData faction, CityData city)
    {
        officer.DebutFactionId = 0;
        officer.DebutYear = 0;
        officer.CityId = city.Id;
        officer.FreeOfficerStayMonths = 0;
        officer.Belongs = faction.Id.ToString();
        officer.Role = "General";
        city.OfficerIds.Add(officer.Id);
        faction.OfficerIds.Add(officer.Id);
    }
}
