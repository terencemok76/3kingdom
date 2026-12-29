using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal enum StrategicStance { Unknown, Recover, Hold, Build, Watch, Expand }

// A read-only assessment. Project the evidence before scoring, never redact a real AI plan.
internal sealed record RulerStrategy(int Seen, int Cities, OfficerActionPersonality? Personality,
    int? Military, int? Economy, int? Talent, int? Stability, int Geography, int? Diplomacy,
    int? WarLoad, int? Power, StrategicStance Stance, int InitiativeBias)
{
    internal int Coverage => Cities == 0 ? 0 : Seen * 100 / Cities;
    internal int Caution => Stance switch
    {
        StrategicStance.Recover => 120,
        StrategicStance.Hold => 90,
        StrategicStance.Build => 40,
        StrategicStance.Expand => -60,
        _ => 0
    };

    internal static RulerStrategy Assess(WorldState w, FactionData f, int viewer, bool reveal = false)
    {
        bool own = viewer == f.Id || reveal;
        var territory = w.Cities.Where(c => c.OwnerFactionId == f.Id).ToArray();
        var seen = territory.Where(c => own || w.CanFactionViewCity(viewer, c.Id)).ToArray();
        int n = seen.Length;
        int Score(double value) => (int)Math.Round(Math.Clamp(value, 0, 100));
        var borders = territory.SelectMany(c => c.ConnectedCityIds).Distinct()
            .Select(id => w.GetCity(id)?.OwnerFactionId ?? 0).Where(id => id > 0 && id != f.Id).Distinct().ToArray();
        int geography = Score(55 + Math.Min(35, territory.Length * 7) - borders.Length * 9);
        if (n == 0) return new(0, territory.Length, null, null, null, null, null, geography,
            null, null, null, StrategicStance.Unknown, 0);

        var officers = seen.SelectMany(c => c.OfficerIds).Distinct().Select(w.GetOfficer).OfType<OfficerData>()
            .Where(o => f.OfficerIds.Contains(o.Id) && o.IsAliveIn(w.Year) && o.CaptiveFactionId == 0 &&
                seen.Any(c => c.Id == o.CityId)).ToArray();
        var ruler = own ? w.GetOfficer(f.RulerOfficerId) : officers.FirstOrDefault(o => o.Id == f.RulerOfficerId);
        int military = Score(seen.Sum(c => (double)c.Troops) / 160 + seen.Average(c =>
            Math.Min(32, c.Troops / 100.0) + c.Defense * .15 + (c.CavalryTroops + c.ArcherTroops + c.CrossbowTroops + c.SpearmanTroops > 0 ? 5 : 0))
            + officers.Select(o => o.Leadership).DefaultIfEmpty().Max() * .18);
        int economy = Score(seen.Average(c => Math.Min(30, c.Gold / 80.0) + Math.Min(30, c.Food / 100.0)
            + (c.Farm + c.Commercial) * .2));
        int talent = Score(Math.Min(30, officers.Length * 4) + officers.Select(o =>
            Math.Max(o.Leadership, Math.Max(o.Intelligence, o.Politics)) * .5 + o.Loyalty * .2).DefaultIfEmpty().Average());
        int stability = Score(seen.Average(c => c.Loyalty - (c.Food < Math.Max(500, TurnManager.MonthlyTroopUpkeep(c.Troops)) ? 30 : 0)));
        // Other factions' agreements and campaigns are private even with complete city coverage.
        int? diplomacy = null, load = null;
        if (own)
        {
            int exposed = borders.Count(id => !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, f.Id, id));
            int allies = w.DiplomacyRelations.Count(d => (d.FactionAId == f.Id || d.FactionBId == f.Id) &&
                d.RemainingMonths > 0 && d.Status == DiplomacyStatusType.Alliance);
            diplomacy = Score(65 + allies * 15 - exposed * 12);
            int fights = w.ActiveBattleCampaigns.Count(b => b.Stage != CampaignStage.Resolved &&
                (b.AttackerFactionId == f.Id || b.DefenderFactionId == f.Id));
            int attacks = w.PendingCommands.Count(p => p.ActorFactionId == f.Id && p.Type == CommandType.Attack);
            load = Score((fights * 45 + attacks * 25) / Math.Sqrt(n));
        }
        int subtotal = military * 3 + economy * 2 + talent + stability + geography;
        int power = Score(own ? (subtotal + diplomacy!.Value + 100 - load!.Value) / 10.0 : subtotal / 8.0);
        int bias = ruler?.ActionPersonality switch
        {
            OfficerActionPersonality.Reckless => 20, OfficerActionPersonality.Bold => 14,
            OfficerActionPersonality.Cunning => 6, OfficerActionPersonality.Calm => -3,
            OfficerActionPersonality.Cautious => -12, OfficerActionPersonality.Conservative => -18, _ => 0
        };
        bool hungry = seen.Count(c => c.Food < 500) * 2 > n;
        bool fragile = seen.Count(c => c.Defense < 25 && AiConstructionRules.IsFrontlineCity(w, c)) * 2 > n;
        int initiative = (ruler?.Ambition ?? 50) + bias;
        var stance = hungry || stability < 35 ? StrategicStance.Recover :
            fragile || load >= 60 || initiative < 35 || diplomacy < 30 && military < 50 ? StrategicStance.Hold :
            economy < 35 || initiative < 48 ? StrategicStance.Build :
            initiative >= 65 && power >= 50 && military >= 45 ? StrategicStance.Expand : StrategicStance.Watch;
        return new(n, territory.Length, ruler?.ActionPersonality, military, economy, talent, stability,
            geography, diplomacy, load, power, stance, bias);
    }
}
