using System;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

// Locally trained officials belong to the campaign, never to the historical roster.
internal static class LocalOfficerIntake
{
    internal static bool Enabled(WorldState w) => w.Mode == CampaignMode.Historical &&
        w.StoryId is "yellow_turban_rebellion" or StoryContent.Second or StoryContent.Third or
            StoryContent.Fourth or StoryContent.Fifth or StoryContent.Sixth or StoryContent.Seventh;

    internal static bool NeedsGarrison(WorldState w, CityData city)
    {
        if (!Enabled(w) || w.GetFaction(city.OwnerFactionId) is not { } f) return false;
        // Keep at least one resident behind and avoid opening a new front with towns already understaffed.
        int posts = w.Cities.Count(c => c.OwnerFactionId == f.Id);
        return f.OfficerIds.Count < posts * 2 || city.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()
            .Count(o => o.CityId == city.Id && OfficerSuccessionAndPrefectRules.CanInherit(w, f, o)) < 2;
    }

    internal static void Annual(WorldState w)
    {
        if (!Enabled(w) || w.Month != 1) return;
        var seats = w.Cities.Where(c => c.OwnerFactionId > 0).GroupBy(c => c.OwnerFactionId).ToList();
        // Keep the ordinary search and hire loop while there is a pool to recruit from.
        if (seats.Count == 0 || w.Officers.Count(o => o.DisplacedRulerFactionId <= 0 &&
            o.DebutFactionId == 0 && FreeOfficerMovement.IsFreeOfficer(w, o)) >= seats.Count * 2) return;
        foreach (var group in seats)
        {
            if (w.GetFaction(group.Key) is not { RulerOfficerId: > 0 } f || f.LastLocalIntakeYear >= w.Year ||
                w.GetPendingSuccession(f.Id) != null) continue;
            var staff = f.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()
                .Where(o => o.CaptiveFactionId <= 0 && o.IsAliveIn(w.Year)).ToArray();
            int cities = group.Count();
            int shortage = Math.Max(5, cities * 4) - staff.Length;
            // A small ageing court can train a junior before the last elder dies.
            if (staff.Length <= cities * 6 && staff.All(o => o.BirthYear > 0 && w.Year - o.BirthYear >= 50))
                shortage = Math.Max(shortage, 1);
            int quota = Math.Min(shortage, Math.Min(4, 1 + cities / 8));
            if (quota <= 0) continue;
            foreach (var c in group.OrderBy(c => staff.Count(o => o.CityId == c.Id)).ThenBy(c => c.Id).Take(quota))
                Commission(w, f, c);
            f.LastLocalIntakeYear = w.Year;
        }
    }

    internal static OfficerData? Emergency(WorldState w, FactionData f)
    {
        if (!Enabled(w) || f.SurrenderedToFactionId > 0 || f.RulerOfficerId > 0 ||
            f.LastEmergencyAppointmentMonth > 0 && QuestRules.Date(w) - f.LastEmergencyAppointmentMonth < 36)
            return null;
        // Never reclaim a conquered city or supply troops to an ongoing defence.
        var city = w.Cities.Where(c => c.OwnerFactionId == f.Id && !w.ActiveBattleCampaigns.Any(b =>
                b.Stage != CampaignStage.Resolved && b.TargetCityId == c.Id))
            .OrderByDescending(c => c.Population).ThenBy(c => c.Id).FirstOrDefault();
        if (city == null) return null;
        f.LastEmergencyAppointmentMonth = QuestRules.Date(w);
        f.LastLocalIntakeYear = w.Year;
        return Commission(w, f, city);
    }

    private static readonly string[] Family = "Lin Gu Hu Xu Gao Shen Tang Du Feng Wen He Xue Han Shi Zhong Lu Sun Yan Qiao Liang".Split();
    private static readonly string[] Given = "An Jing Ming Yuan Ning Heng Cheng Rui Yi Ping Xiu Yun Hong Zhi De Liang Wei Bo Jian Qing".Split();
    private const string Surnames = "林顧胡徐高沈唐杜馮溫何薛韓石鍾盧孫嚴喬梁";
    private const string Characters = "安景明遠寧衡承睿毅平修允弘志德良維博建清";

    private static OfficerData Commission(WorldState w, FactionData f, CityData c)
    {
        int id = Math.Max(20001, w.Officers.Select(o => o.Id).DefaultIfEmpty().Max() + 1);
        var rng = new Random(unchecked(w.RandomSeed * 397 ^ id * 7919 ^ c.Id * 97 ^ w.Year));
        int name = rng.Next(8000);
        string zh, en;
        do
        {
            int a = name / 400 % 20, b = name / 20 % 20, d = name % 20;
            zh = $"{Surnames[a]}{Characters[b]}{Characters[d]}";
            en = $"{Family[a]} {Given[b]}{Given[d].ToLowerInvariant()}";
            if (name >= 8000) { zh += id; en += " " + id; }
            name++;
        } while (w.Officers.Any(o => o.NameZhHant == zh || o.Name == en));
        int specialty = rng.Next(3);
        int Stat(int track) => rng.Next(40, 65) + (track == specialty ? 12 : 0);
        var recruit = new OfficerData
        {
            Id = id, Name = en, NameZhHant = zh, IsLocalGraduate = true, HomeCityId = c.Id,
            Sex = id % 5 == 0 ? "Female" : "Male",
            PortraitId = id % 5 == 0 ? 476 + (id / 5) % 25 : 451 + (id - id / 5) % 25,
            BirthYear = w.Year - rng.Next(18, 25), Loyalty = rng.Next(72, 86), Ambition = rng.Next(30, 71),
            Leadership = Stat(0), Strength = Stat(0), Intelligence = Stat(1), Combat = Stat(1),
            Politics = Stat(2), Charm = Stat(2), Temperament = (OfficerTemperament)rng.Next(1, 5),
            ActionPersonality = (OfficerActionPersonality)rng.Next(7)
        };
        w.Officers.Add(recruit);
        CustomRulerStart.JoinFaction(recruit, f, c);
        return recruit;
    }
}
