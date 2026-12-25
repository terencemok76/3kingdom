using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal sealed record CustomRulerStart(string Name, bool Female, int Age, bool FoundFaction, int TargetId,
    int Leadership, int Strength, int Intelligence, int Politics, int Charm, int Combat)
{
    internal const int Budget = 420;
    internal const int MinStat = 20, MaxStat = 95;
    internal const int MinAge = 16, MaxAge = 60;
    internal int Total => Leadership + Strength + Intelligence + Politics + Charm + Combat;
    private CityData? Capital(WorldState world) => FoundFaction
        ? world.GetCity(TargetId) : MainCityRules.FindMainCity(world, TargetId);

    internal string? Validate(WorldState world)
    {
        var name = Name.Trim();
        if (name.Length is < 1 or > 16 || name.Any(c => char.IsControl(c) || c is '[' or ']' or '{' or '}'))
            return "custom.name_hint";
        if (world.Officers.Any(o => name.Equals(o.Name, StringComparison.OrdinalIgnoreCase) ||
            name.Equals(o.NameZhHant, StringComparison.OrdinalIgnoreCase))) return "custom.duplicate";
        if (Age < MinAge || Age > MaxAge || Age >= world.Year) return "custom.age_error";
        if (Total > Budget || new[] { Leadership, Strength, Intelligence, Politics, Charm, Combat }
            .Any(s => s is < MinStat or > MaxStat)) return "custom.limit";
        var city = Capital(world);
        if (TargetId <= 0 || city == null) return "custom.invalid_target";
        if (FoundFaction)
            return city.OwnerFactionId == 0 && city.OfficerIds.Count == 0 ? null : "custom.invalid_target";
        var faction = world.GetFaction(TargetId);
        return faction != null && city.OwnerFactionId == TargetId &&
            world.GetOfficer(faction.RulerOfficerId) is { } ruler && ruler.IsAliveIn(world.Year) &&
            faction.OfficerIds.Contains(ruler.Id) ? null : "custom.invalid_target";
    }

    // Only apply to the fresh scenario instance, never to the menu's shared preview.
    internal string? Apply(WorldState world)
    {
        if (Validate(world) is { } error) return error;
        var city = Capital(world)!;
        var name = Name.Trim();
        var id = Math.Max(10001, world.Officers.Select(o => o.Id).DefaultIfEmpty().Max() + 1);
        FactionData faction;
        if (FoundFaction)
        {
            faction = new FactionData { Id = world.Factions.Select(f => f.Id).DefaultIfEmpty().Max() + 1 };
            world.Factions.Add(faction);
            city.OwnerFactionId = faction.Id;
        }
        else
        {
            faction = world.GetFaction(TargetId)!;
            var previous = world.GetOfficer(faction.RulerOfficerId)!;
            OfficerAppointmentRules.RemoveAppointment(previous, OfficerAppointmentRules.Lord);
            previous.Role = "General";
        }

        var ruler = new OfficerData
        {
            Id = id, Name = name, NameZhHant = name, IsCustomRuler = true,
            BirthYear = world.Year - Age, Sex = Female ? "Female" : "Male",
            Leadership = Leadership, Strength = Strength, Intelligence = Intelligence,
            Politics = Politics, Charm = Charm, Combat = Combat, Loyalty = 100, Ambition = 70,
            CityId = city.Id, Belongs = faction.Id.ToString(), Role = OfficerAppointmentRules.Lord
        };
        OfficerAppointmentRules.AddAppointment(ruler, OfficerAppointmentRules.Lord);
        world.Officers.Add(ruler);
        city.OfficerIds.Add(id);
        faction.OfficerIds.Add(id);
        faction.RulerOfficerId = id;
        OfficerSuccessionAndPrefectRules.UpdateFactionName(faction, ruler);
        foreach (var entry in world.Factions) entry.IsPlayer = entry.Id == faction.Id;
        return null;
    }
}
