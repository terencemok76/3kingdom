using System;
using System.Linq;
using System.Text.Json.Serialization;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

[JsonConverter(typeof(JsonStringEnumConverter<StoryCity>))]
internal enum StoryCity { Fixed, LeastFood, LeastLoyalty, MostTroops, OfficerHome, Remembered }
[JsonConverter(typeof(JsonStringEnumConverter<StoryOfficer>))]
internal enum StoryOfficer { None, LeastLoyal, Strongest, Smartest, Remembered, Wavering, Closest, MostHostile, Named }
[JsonConverter(typeof(JsonStringEnumConverter<StoryFaction>))]
internal enum StoryFaction { None, StrongestRival, WeakestRival, WorstRelations, StrongestAlly, Remembered }

internal sealed partial record StoryTargets(StoryCity City = StoryCity.Fixed, StoryOfficer Officer = StoryOfficer.None,
    StoryFaction Faction = StoryFaction.None, int MaxLoyalty = 100, int MaxRelation = 100,
    int LoyaltyDelta = 0, int RelationDelta = 0, string? FromEvent = null, int FromSlot = 1,
    StoryTargets[]? Extra = null, StoryImpact[]? Effects = null, OfficerTemperament Temperament = OfficerTemperament.Auto,
    OfficerActionPersonality? ActionPersonality = null, int NamedOfficerId = 0)
{
    internal bool HasEffect => HasEffectFor(null);
    private bool ValidSlot() => Enum.IsDefined(City) && Enum.IsDefined(Officer) && Enum.IsDefined(Faction) &&
        (Officer == StoryOfficer.Named ? NamedOfficerId > 0 : NamedOfficerId == 0) &&
        (UsesMemory ? !string.IsNullOrWhiteSpace(FromEvent) && FromSlot is >= 1 and <= 4 : FromEvent == null && FromSlot == 1) &&
        MaxLoyalty is >= 0 and <= 100 && MaxRelation is >= -100 and <= 100 &&
        LoyaltyDelta is >= -100 and <= 100 && RelationDelta is >= -100 and <= 100 &&
        (ActionPersonality == null || Officer != StoryOfficer.None && Enum.IsDefined(ActionPersonality.Value)) &&
        Enum.IsDefined(Temperament) && (Officer != StoryOfficer.None || City != StoryCity.OfficerHome &&
            LoyaltyDelta == 0 && MaxLoyalty == 100 && Temperament == OfficerTemperament.Auto) &&
        (Faction != StoryFaction.None || RelationDelta == 0 && MaxRelation == 100);

    private bool Available(WorldState w, StoryEventRecord e, CityData c, OfficerData o) =>
        (Officer != StoryOfficer.Named || o.Id == NamedOfficerId) &&
        o.Id != e.RulerId && o.CityId == c.Id && c.OfficerIds.Contains(o.Id) && o.Loyalty <= MaxLoyalty &&
        (ActionPersonality == null || o.ActionPersonality == ActionPersonality) &&
        (Temperament == OfficerTemperament.Auto || StoryContent.Current.Rules.OfficerDecisions?.Resolve(o).Type == Temperament) &&
        (Officer != StoryOfficer.Wavering || o.DiscontentMonths > 0 && o.DiscontentFactionId == e.FactionId) &&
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
            StoryFaction.WorstRelations or StoryFaction.Remembered => true,
            _ => !CommandDiplomacyRules.HasActiveDiplomacyBlock(w, actor, other)
        };
    }

    private StoryTargetBinding? Pick(WorldState w, StoryEventRecord key, StoryEventPolicy.Conditions? conditions,
        System.Collections.Generic.List<StoryTargetBinding> used)
    {
        var memory = FromEvent == null ? null : Binding(StoryEventRules.Decision(w, FromEvent), FromSlot);
        if (UsesMemory && memory == null) return null;
        var cities = w.Cities.Where(c => c.OwnerFactionId == key.FactionId &&
            (City switch {
                StoryCity.Fixed => c.Id == key.CityId, StoryCity.Remembered => c.Id == memory?.CityId,
                StoryCity.OfficerHome => true, _ => !used.Any(b => b.CityId == c.Id)
            }) && conditions?.Matches(c) != false);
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
                .Where(o => (Officer == StoryOfficer.Remembered ? o.Id == memory?.OfficerId : !used.Any(b => b.OfficerId == o.Id)) &&
                    Available(w, key, c, o)).Select(o => (City: c, Officer: o)))
                .OrderBy(x => Rank(x.City)).ThenBy(x => City == StoryCity.OfficerHome ? 0 : x.City.Id)
                .ThenBy(x => Officer switch
                {
                    StoryOfficer.Strongest => -x.Officer.Strength, StoryOfficer.Smartest => -x.Officer.Intelligence,
                    StoryOfficer.Wavering => -x.Officer.DiscontentMonths,
                    StoryOfficer.Closest => -OfficerDecisions.Score(w, x.Officer, key.FactionId),
                    StoryOfficer.MostHostile => OfficerDecisions.Score(w, x.Officer, key.FactionId),
                    _ => x.Officer.Loyalty
                }).ThenBy(x => x.Officer.Id).FirstOrDefault();
            (city, officer) = pick;
        }
        if (city == null) return null;
        int? foreign = null;
        if (Faction != StoryFaction.None)
        {
            foreign = w.Factions.Where(f => (Faction == StoryFaction.Remembered ? f.Id == memory?.FactionId :
                !used.Any(b => b.FactionId == f.Id)) && Foreign(w, key.FactionId, f.Id)).OrderBy(f =>
            {
                if (Faction == StoryFaction.WorstRelations) return w.GetDiplomacyRelation(key.FactionId, f.Id)?.RelationScore ?? 0L;
                long troops = w.Cities.Where(c => c.OwnerFactionId == f.Id).Sum(c => (long)c.Troops);
                return Faction == StoryFaction.WeakestRival ? troops : -troops;
            }).ThenBy(f => f.Id).FirstOrDefault()?.Id;
            if (foreign == null) return null;
        }
        return new(city.Id, officer?.Id, foreign, officer?.Loyalty,
            foreign is int target ? w.GetDiplomacyRelation(key.FactionId, target)?.RelationScore ?? 0 : null);
    }

    internal static string Label(Enum value, bool zh) => !zh ? value.ToString() : value switch
    {
        StoryCity.Remembered or StoryOfficer.Remembered or StoryFaction.Remembered => "沿用先前事件",
        StoryCity.Fixed => "指定城市", StoryCity.LeastFood => "糧食最少", StoryCity.LeastLoyalty => "民忠最低",
        StoryCity.MostTroops => "駐兵最多", StoryCity.OfficerHome => "全勢力選將，使用其駐城",
        StoryOfficer.Named => "指定武將",
        StoryOfficer.Wavering => "離心最久", StoryOfficer.Closest => "對君主關係分最高", StoryOfficer.MostHostile => "對君主關係分最低",
        StoryOfficer.LeastLoyal => "忠誠最低", StoryOfficer.Strongest => "武力最高", StoryOfficer.Smartest => "智力最高",
        StoryFaction.StrongestRival => "最強敵對勢力", StoryFaction.WeakestRival => "最弱敵對勢力",
        StoryFaction.WorstRelations => "關係最差", StoryFaction.StrongestAlly => "最強盟友", _ => "不選取"
    };
    internal string DescribeSlot(bool zh) => string.Join("    ", new[] { Label(City, zh),
        Officer == StoryOfficer.Named ? "#" + NamedOfficerId : "",
        Temperament == OfficerTemperament.Auto ? "" : OfficerDecisions.Label(Temperament, zh),
        ActionPersonality is { } action ? OfficerDecisions.Label(action, zh) : "",
        Officer == StoryOfficer.None ? "" : Label(Officer, zh) + (zh ? " 忠誠" : " loyalty") + $" ≤{MaxLoyalty}",
        Faction == StoryFaction.None ? "" : Label(Faction, zh) + (zh ? " 關係" : " relation") + $" ≤{MaxRelation}" }.Where(s => s != ""));

    private static string SlotSummary(WorldState w, StoryTargetBinding e, LocalizationService t, StoryTargets? rule, StoryTargetDelta? actual)
    {
        bool zh = t.IsTraditionalChinese;
        string s = w.GetCity(e.CityId) is { } c ? t.GetCityName(c) : "—";
        if (e.OfficerId is int id && w.GetOfficer(id) is { } o)
        {
            s += "    " + t.GetOfficerName(o) + (zh ? " 忠誠 " : " loyalty ") + e.Loyalty +
                Delta(rule?.LoyaltyDelta ?? actual?.Loyalty ?? 0);
            if (StoryContent.Current.Rules.OfficerDecisions is { } policy)
                s += "  " + OfficerDecisions.Label(policy.Resolve(o).Type, zh);
            s += "  " + OfficerDecisions.Label(o.ActionPersonality, zh);
        }
        if (e.FactionId is int f)
            s += "    " + t.GetFactionName(w, f) + (zh ? " 關係 " : " relation ") + e.Relation +
                Delta(rule?.RelationDelta ?? actual?.Relation ?? 0);
        if (actual is { Popularity: not 0 }) s += (zh ? " 民忠" : " Popularity") + Delta(actual.Popularity);
        if (actual is { Defense: not 0 }) s += (zh ? " 城防" : " Defense") + Delta(actual.Defense);
        return s;
        static string Delta(int value) => value == 0 ? "" : $" ({value:+0;-0})";
    }
}
