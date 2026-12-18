using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

public partial class AiController
{
    // Reassess the actual roster after transfers, appointments and succession. No saved training points.
    private readonly record struct TalentNeeds(bool Civil, bool Command, bool Strategy, bool Governor, bool ShortStaff)
    {
        private static int CommandSkill(OfficerData o) => (2 * o.Leadership + o.Combat + o.Strength) / 4;
        private static int Governance(OfficerData o) => (2 * o.Politics + o.Intelligence + o.Charm) / 4;

        internal static TalentNeeds Assess(WorldState world, FactionData faction)
        {
            var cities = world.Cities.Where(c => c.OwnerFactionId == faction.Id).ToList();
            var roster = faction.OfficerIds.Select(world.GetOfficer).OfType<OfficerData>()
                .Where(o => o.CityId > 0 && o.CaptiveFactionId <= 0 && (o.DeathYear <= 0 || o.DeathYear >= world.Year))
                .ToList();
            var fronts = cities.Count(c => AiConstructionRules.IsFrontlineCity(world, c));
            return new(roster.Count(o => o.Politics >= 70) < cities.Count,
                roster.Count(o => CommandSkill(o) >= 70) < Math.Max(1, fronts),
                roster.Count(o => o.Intelligence >= 75) < OfficerAppointmentRules.GetStrategistQuota(world, faction),
                roster.Count(o => o.Id != faction.RulerOfficerId && Governance(o) >= 65) < cities.Count,
                roster.Count < 2 * cities.Count);
        }

        internal int HireScore(OfficerData o)
        {
            var general = (o.Leadership + o.Combat + o.Strength + o.Intelligence + o.Politics + o.Charm) / 6;
            var specialist = Math.Max(Math.Max(Civil ? o.Politics : 0, Command ? CommandSkill(o) : 0),
                Math.Max(Strategy ? o.Intelligence : 0, Governor ? Governance(o) : 0));
            return general + Math.Max(0, specialist - 65);
        }
    }

    private static int SearchCandidate(WorldState world, CityData city, List<int> available) =>
        GetBestOfficerId(world, city, available, o =>
            6 * o.Intelligence + 5 * o.Charm + (o.StrategistRank < 2 ? 55 : 0));

    private static int DevelopmentCandidate(WorldState world, CityData city, List<int> available,
        InternalAffairsJobType job, bool urgent) =>
        GetBestOfficerId(world, city, available, o =>
        {
            var score = InternalAffairsPlanningRules.ScoreInternalAffairsOfficer(o, job);
            if (urgent) return score;
            var rank = OfficerProgressionRules.GetJobRank(o, job);
            // On routine work favor a promising understudy over a similarly skilled veteran.
            return score - rank * 25 + (rank < 2 ? 20 : 0);
        });
}
