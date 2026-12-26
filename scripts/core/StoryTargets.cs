using System;
using System.Linq;
using System.Text.Json.Serialization;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

[JsonConverter(typeof(JsonStringEnumConverter<StoryCity>))]
internal enum StoryCity { Fixed, LeastFood, LeastLoyalty, MostTroops, OfficerHome }
[JsonConverter(typeof(JsonStringEnumConverter<StoryOfficer>))]
internal enum StoryOfficer { None, LeastLoyal, Strongest, Smartest }
[JsonConverter(typeof(JsonStringEnumConverter<StoryFaction>))]
internal enum StoryFaction { None, StrongestRival, WeakestRival, WorstRelations, StrongestAlly }

internal sealed record StoryTargets(StoryCity City = StoryCity.Fixed, StoryOfficer Officer = StoryOfficer.None,
    StoryFaction Faction = StoryFaction.None, int MaxLoyalty = 100, int MaxRelation = 100,
    int LoyaltyDelta = 0, int RelationDelta = 0)
{
    internal bool HasEffect => LoyaltyDelta != 0 || RelationDelta != 0;
    internal bool Valid() => Enum.IsDefined(City) && Enum.IsDefined(Officer) && Enum.IsDefined(Faction) &&
        MaxLoyalty is >= 0 and <= 100 && MaxRelation is >= -100 and <= 100 &&
        LoyaltyDelta is >= -100 and <= 100 && RelationDelta is >= -100 and <= 100 &&
        (Officer != StoryOfficer.None || City != StoryCity.OfficerHome && LoyaltyDelta == 0 && MaxLoyalty == 100) &&
        (Faction != StoryFaction.None || RelationDelta == 0 && MaxRelation == 100);

    private bool Available(WorldState w, StoryEventRecord e, CityData c, OfficerData o) =>
        o.Id != e.RulerId && o.CityId == c.Id && c.OfficerIds.Contains(o.Id) && o.Loyalty <= MaxLoyalty &&
        w.GetFaction(e.FactionId)?.OfficerIds.Contains(o.Id) == true && o.IsAliveIn(w.Year) && o.CaptiveFactionId <= 0 &&
        !OfficerAvailabilityRules.IsTravelingWithLogistics(w, o.Id) && !BattleCampaignService.IsOfficerCommitted(w, o.Id);

    private bool Foreign(WorldState w, int actor, int other)
    {
        if (other == actor || other <= 0 || w.GetFaction(other) is not { SurrenderedToFactionId: <= 0 } ||
            !w.Cities.Any(c => c.OwnerFactionId == other)) return false;
        var relation = w.GetDiplomacyRelation(actor, other);
        if ((relation?.RelationScore ?? 0) > MaxRelation) return false;
        return Faction switch
        {
            StoryFaction.StrongestAlly => relation is { Status: DiplomacyStatusType.Alliance, RemainingMonths: > 0 },
            StoryFaction.WorstRelations => true,
            _ => !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, actor, other)
        };
    }

    internal StoryEventRecord? Bind(WorldState w, StoryEventRecord key, StoryEventPolicy.Conditions? conditions)
    {
        var cities = w.Cities.Where(c => c.OwnerFactionId == key.FactionId &&
            (City != StoryCity.Fixed || c.Id == key.CityId) && conditions?.Matches(c) != false);
        int Rank(CityData c) => City switch
        {
            StoryCity.LeastFood => c.Food, StoryCity.LeastLoyalty => c.Loyalty,
            StoryCity.MostTroops => -c.Troops, _ => 0
        };
        var ordered = cities.OrderBy(Rank).ThenBy(c => c.Id);
        OfficerData? officer = null;
        CityData? city;
        if (Officer == StoryOfficer.None) city = ordered.FirstOrDefault();
        else
        {
            var pick = ordered.SelectMany(c => c.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()
                .Where(o => Available(w, key, c, o)).Select(o => (City: c, Officer: o)))
                .OrderBy(x => Rank(x.City)).ThenBy(x => City == StoryCity.OfficerHome ? 0 : x.City.Id)
                .ThenBy(x => Officer switch
                {
                    StoryOfficer.Strongest => -x.Officer.Strength, StoryOfficer.Smartest => -x.Officer.Intelligence,
                    _ => x.Officer.Loyalty
                }).ThenBy(x => x.Officer.Id).FirstOrDefault();
            (city, officer) = pick;
        }
        if (city == null) return null;
        int? foreign = null;
        if (Faction != StoryFaction.None)
        {
            foreign = w.Factions.Where(f => Foreign(w, key.FactionId, f.Id)).OrderBy(f =>
            {
                if (Faction == StoryFaction.WorstRelations) return w.GetDiplomacyRelation(key.FactionId, f.Id)?.RelationScore ?? 0L;
                long troops = w.Cities.Where(c => c.OwnerFactionId == f.Id).Sum(c => (long)c.Troops);
                return Faction == StoryFaction.WeakestRival ? troops : -troops;
            }).ThenBy(f => f.Id).FirstOrDefault()?.Id;
            if (foreign == null) return null;
        }
        return key with { SourceCityId = key.CityId, CityId = city.Id, TargetOfficerId = officer?.Id,
            TargetFactionId = foreign, TargetLoyalty = officer?.Loyalty,
            TargetRelation = foreign is int target ? w.GetDiplomacyRelation(key.FactionId, target)?.RelationScore ?? 0 : null };
    }

    internal bool ValidBinding(WorldState w, StoryEventRecord e) =>
        (Officer == StoryOfficer.None || e.TargetOfficerId is int id && w.GetOfficer(id) is { } o &&
            w.GetCity(e.CityId) is { } c && Available(w, e, c, o)) &&
        (Faction == StoryFaction.None || e.TargetFactionId is int target && Foreign(w, e.FactionId, target));

    internal void Apply(WorldState w, StoryEventRecord e)
    {
        if (e.TargetOfficerId is int id && LoyaltyDelta != 0 && w.GetOfficer(id) is { } o)
        {
            e.OfficerLoyaltyChange = Math.Clamp(o.Loyalty + LoyaltyDelta, 0, 100) - o.Loyalty;
            o.Loyalty += e.OfficerLoyaltyChange;
        }
        if (e.TargetFactionId is int target && RelationDelta != 0)
        {
            var relation = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, e.FactionId, target);
            e.RelationChange = Math.Clamp(relation.RelationScore + RelationDelta, -100, 100) - relation.RelationScore;
            relation.RelationScore += e.RelationChange;
        }
    }

    internal static string Label(Enum value, bool zh) => !zh ? value.ToString() : value switch
    {
        StoryCity.Fixed => "指定城市", StoryCity.LeastFood => "糧食最少", StoryCity.LeastLoyalty => "民忠最低",
        StoryCity.MostTroops => "駐兵最多", StoryCity.OfficerHome => "全勢力選將，使用其駐城",
        StoryOfficer.LeastLoyal => "忠誠最低", StoryOfficer.Strongest => "武力最高", StoryOfficer.Smartest => "智力最高",
        StoryFaction.StrongestRival => "最強敵對勢力", StoryFaction.WeakestRival => "最弱敵對勢力",
        StoryFaction.WorstRelations => "關係最差", StoryFaction.StrongestAlly => "最強盟友", _ => "不選取"
    };
    internal string Describe(bool zh) => string.Join("    ", new[] { Label(City, zh),
        Officer == StoryOfficer.None ? "" : Label(Officer, zh) + (zh ? " 忠誠" : " loyalty") + $" ≤{MaxLoyalty}",
        Faction == StoryFaction.None ? "" : Label(Faction, zh) + (zh ? " 關係" : " relation") + $" ≤{MaxRelation}" }.Where(s => s != ""));

    internal static string Summary(WorldState w, StoryEventRecord e, LocalizationService t, StoryTargets? rule = null)
    {
        bool zh = t.IsTraditionalChinese;
        string s = w.GetCity(e.CityId) is { } c ? t.GetCityName(c) : "—";
        if (e.TargetOfficerId is int id && w.GetOfficer(id) is { } o)
            s += "    " + t.GetOfficerName(o) + (zh ? " 忠誠 " : " loyalty ") + e.TargetLoyalty +
                Delta(rule?.LoyaltyDelta ?? e.OfficerLoyaltyChange);
        if (e.TargetFactionId is int f)
            s += "    " + t.GetFactionName(w, f) + (zh ? " 關係 " : " relation ") + e.TargetRelation +
                Delta(rule?.RelationDelta ?? e.RelationChange);
        return s;
        static string Delta(int value) => value == 0 ? "" : $" ({value:+0;-0})";
    }
}
