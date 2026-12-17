using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// A decision-time snapshot of public borders and conquest dates. Never use enemy orders or hidden armies.
internal sealed class BalanceOfPower
{
    private readonly WorldState _world;
    private readonly Dictionary<int, int> _sizes = new();
    private readonly Dictionary<int, int> _gains = new();
    private readonly Dictionary<int, HashSet<int>> _neighbors = new();

    internal BalanceOfPower(WorldState world)
    {
        _world = world;
        var owners = world.Cities.ToDictionary(c => c.Id, c => c.OwnerFactionId);
        foreach (var city in world.Cities)
        {
            var owner = city.OwnerFactionId;
            if (owner <= 0) continue;
            _sizes[owner] = Size(owner) + 1;
            var age = world.Year * 12 + world.Month - city.LastConquestMonth;
            if (city.LastConquerorFactionId == owner && age is >= 0 and < 6)
                _gains[owner] = Gains(owner) + 1;
            if (!_neighbors.TryGetValue(owner, out var adjacent)) _neighbors[owner] = adjacent = new();
            foreach (var id in city.ConnectedCityIds)
                if (owners.TryGetValue(id, out var other) && other > 0 && other != owner)
                    adjacent.Add(other);
        }
    }

    internal int Size(int id) => _sizes.GetValueOrDefault(id);
    internal int Gains(int id) => _gains.GetValueOrDefault(id);
    internal IEnumerable<int> Neighbors(int id) => _neighbors.TryGetValue(id, out var ids) ? ids : Array.Empty<int>();
    internal bool Borders(int a, int b) => _neighbors.TryGetValue(a, out var ids) && ids.Contains(b);
    private bool AtPeace(int a, int b) => CommandDiplomacyRules.HasActiveDiplomacyBlock(_world, a, b);
    private bool Allied(int a, int b) => _world.GetDiplomacyRelation(a, b) is
        { Status: DiplomacyStatusType.Alliance, RemainingMonths: > 0 };

    internal bool Threatens(int threat, int observer) =>
        Borders(observer, threat) && Size(threat) >= 3 && !AtPeace(observer, threat) &&
        (Size(threat) >= Size(observer) * 2 || Size(threat) > Size(observer) && Gains(threat) >= 2);

    internal IEnumerable<int> Threats(int observer) =>
        Neighbors(observer).Where(id => Threatens(id, observer))
            .OrderByDescending(id => Size(id) + Math.Min(3, Gains(id)) * 2).ThenBy(id => id);

    internal bool CanCooperate(int a, int b)
    {
        var relation = _world.GetDiplomacyRelation(a, b);
        return a != b && !Allied(a, b) && (relation?.RelationScore ?? 0) >= 0 &&
            DiplomacyScoreRules.GetTrustScore(relation, a, b) >= 45 &&
            DiplomacyScoreRules.GetTrustScore(relation, b, a) >= 45;
    }

    internal (int Threat, int Bonus) AllianceIncentive(int a, int b)
    {
        if (!CanCooperate(a, b)) return default;
        var threat = Threats(a).FirstOrDefault(id => Threatens(id, b));
        return threat == 0 ? default : (threat, Gains(threat) >= 2 ? 15 : 10);
    }

    internal bool HasPartner(int actor, int threat) => Threatens(threat, actor) &&
        Neighbors(threat).Any(id => id != actor && Allied(actor, id) && !AtPeace(id, threat));

    internal int ExtraReserve(int actor, CityData source, CityData target)
    {
        // Only the acting faction's own garrisons influence its willingness to open another front.
        if (Size(actor) >= 4 && Neighbors(actor).Count(id => !AtPeace(actor, id)) >= 2 &&
            (Gains(actor) >= 2 || _world.Cities.Any(c => c.OwnerFactionId == actor &&
                (c.OfficerIds.Count == 0 || c.Troops < BattleCampaignService.MinimumCityGarrison))))
            return 500;
        return HasPartner(target.OwnerFactionId, actor) || source.ConnectedCityIds.Any(id => id != target.Id &&
            Threatens(_world.GetCity(id)?.OwnerFactionId ?? 0, actor)) ? 300 : 0;
    }

    // Prefer the same exposed border when two allies can reach it.
    internal int TargetScore(int actor, CityData target)
    {
        var owner = target.OwnerFactionId;
        if (HasPartner(actor, owner))
            return target.ConnectedCityIds.Any(id => _world.GetCity(id) is { OwnerFactionId: > 0 } c &&
                c.OwnerFactionId != actor && Allied(actor, c.OwnerFactionId) && !AtPeace(c.OwnerFactionId, owner)) ? 200 : 100;
        return HasPartner(owner, actor) ? -150 : 0;
    }
}
