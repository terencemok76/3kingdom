using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal enum RulingStyle { Conquest, Governance, Defense, Diplomacy, Benevolence, Wealth, Talent, Strategy, Force, Balanced }

internal sealed record StyleReport(RulingDecisions Decisions, RulingStyle? Primary, RulingStyle? Secondary)
{
    internal int[] Axes => [Decisions.Conquest + Decisions.Defense + Decisions.Force, Decisions.Governance,
        Decisions.Diplomacy, Decisions.Talent, Decisions.Wealth, Decisions.Benevolence, Decisions.Strategy];
    internal int Total => Axes.Sum();

    internal static StyleReport Analyze(RulingDecisions d)
    {
        var report = new StyleReport(d, null, null);
        int total = report.Total;
        if (total < 5) return report;
        var ranked = new (RulingStyle Style, int Count)[]
        {
            (RulingStyle.Conquest, d.Conquest), (RulingStyle.Governance, d.Governance),
            (RulingStyle.Defense, d.Defense), (RulingStyle.Diplomacy, d.Diplomacy),
            (RulingStyle.Benevolence, d.Benevolence), (RulingStyle.Wealth, d.Wealth),
            (RulingStyle.Talent, d.Talent), (RulingStyle.Strategy, d.Strategy), (RulingStyle.Force, d.Force)
        }.OrderByDescending(x => x.Count).ToArray();
        var axes = report.Axes;
        if (axes.Count(n => n * 10 >= total) >= 5 && axes.Max() * 10 <= total * 3)
            return report with { Primary = RulingStyle.Balanced };
        bool secondary = ranked[1].Count >= 2 && ranked[1].Count * 100 >= total * 15;
        return report with { Primary = ranked[0].Style, Secondary = secondary ? ranked[1].Style : null };
    }
}

// Called only at manual confirmation points. AI controllers also issue orders on behalf
// of the player's faction, so checking faction ownership alone is insufficient.
internal static class PlayerChoices
{
    internal static void Record(WorldState? world, int actor, RulingStyle? choice)
    {
        if (choice == null || world?.History is not { } history || world.GetFaction(actor)?.IsPlayer != true) return;
        var d = history.Decisions;
        history.Decisions = choice switch
        {
            RulingStyle.Conquest => d with { Conquest = d.Conquest + 1 },
            RulingStyle.Governance => d with { Governance = d.Governance + 1 },
            RulingStyle.Defense => d with { Defense = d.Defense + 1 },
            RulingStyle.Diplomacy => d with { Diplomacy = d.Diplomacy + 1 },
            RulingStyle.Benevolence => d with { Benevolence = d.Benevolence + 1 },
            RulingStyle.Wealth => d with { Wealth = d.Wealth + 1 },
            RulingStyle.Talent => d with { Talent = d.Talent + 1 },
            RulingStyle.Strategy => d with { Strategy = d.Strategy + 1 },
            RulingStyle.Force => d with { Force = d.Force + 1 },
            _ => d
        };
    }

    internal static RulingStyle? Order(CommandRequest r) => r.Type switch
    {
        CommandType.Attack => RulingStyle.Conquest,
        CommandType.Recruit => RulingStyle.Defense,
        CommandType.Move when r.TroopsToSend > 0 => RulingStyle.Defense,
        CommandType.Move when r.GoldToSend + r.FoodToSend + r.HorsesToSend + r.WoodToSend +
            r.MetalToSend + r.StoneToSend + r.PartsToSend > 0 => RulingStyle.Wealth,
        CommandType.Develop => RulingStyle.Governance,
        CommandType.Search or CommandType.ContactOfficer or CommandType.HireOfficer => RulingStyle.Talent,
        CommandType.CivilRelief => RulingStyle.Benevolence,
        CommandType.Merchant => RulingStyle.Wealth,
        CommandType.Spy => RulingStyle.Strategy,
        CommandType.Diplomacy when r.DiplomacyActionType is DiplomacyActionType.Demand or DiplomacyActionType.BreakPact
            => RulingStyle.Force,
        CommandType.Diplomacy => RulingStyle.Diplomacy,
        _ => null
    };

    internal static RulingStyle Affairs(InternalAffairsJobType job, ConstructionProjectType project) => job switch
    {
        InternalAffairsJobType.Defend => RulingStyle.Defense,
        InternalAffairsJobType.Commercial or InternalAffairsJobType.Extraction or InternalAffairsJobType.Survey
            => RulingStyle.Wealth,
        InternalAffairsJobType.Manufacturing when project is ConstructionProjectType.Ram or
            ConstructionProjectType.Catapult or ConstructionProjectType.Ladder => RulingStyle.Conquest,
        InternalAffairsJobType.Manufacturing => RulingStyle.Wealth,
        _ => RulingStyle.Governance
    };

    internal static RulingStyle? Captive(CapturedOfficerDisposition choice) => choice switch
    {
        CapturedOfficerDisposition.Kill => RulingStyle.Force,
        CapturedOfficerDisposition.Free => RulingStyle.Benevolence,
        CapturedOfficerDisposition.Recruit => RulingStyle.Talent,
        _ => null
    };

    internal static RulingStyle? Policy(DomesticPolicy domestic, ForeignPolicy foreign) => domestic switch
    {
        DomesticPolicy.Expansion => RulingStyle.Conquest,
        DomesticPolicy.Defense => RulingStyle.Defense,
        DomesticPolicy.Prosperity => RulingStyle.Wealth,
        DomesticPolicy.Recovery => RulingStyle.Benevolence,
        _ when foreign == ForeignPolicy.Peaceful => RulingStyle.Diplomacy,
        _ when foreign == ForeignPolicy.Assertive => RulingStyle.Conquest,
        _ => null
    };
}
