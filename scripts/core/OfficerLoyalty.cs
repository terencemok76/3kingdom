using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class OfficerLoyalty
{
    internal sealed record Policy(int Warning, int Defect, int Months, int PointsPerStep, int MaxChange,
        int MinimumPull, int NewLoyalty, int ReactionThreshold, int Chain, string Memory)
    {
        internal bool Valid() => Warning is >= 1 and < 100 && Defect >= 0 && Defect <= Warning &&
            Months is >= 2 and <= 120 && PointsPerStep is >= 1 and <= 50 && MaxChange is >= 0 and <= 10 &&
            MinimumPull is >= 1 and <= 50 && NewLoyalty > Warning && NewLoyalty <= 100 &&
            ReactionThreshold is >= 1 and <= 50 && Chain is >= 0 and <= 20 && StoryStateRules.KeyValid(Memory);

        internal Policy Settings(WorldState w)
        {
            int Get(string key, int initial, int min, int max) =>
                Math.Clamp(w.OfficerDecisionSettings.GetValueOrDefault("loyalty/" + key, initial), min, max);
            return this with {
                Months = Get("Months", Months, 2, 120), MaxChange = Get("MaxChange", MaxChange, 0, 10),
                MinimumPull = Get("MinimumPull", MinimumPull, 1, 50), Chain = Get("Chain", Chain, 0, 20),
                PointsPerStep = Get("PointsPerStep", PointsPerStep, 1, 50),
                ReactionThreshold = Get("ReactionThreshold", ReactionThreshold, 1, 50)
            };
        }
    }

    internal enum Kind { Warning, Recovered, Defection, Reaction }
    internal sealed record Notice(Kind Type, int Officer, int Faction, int Value, int Target = 0)
    {
        internal string Describe(WorldState w, LocalizationService t)
        {
            string Name(int id) => w.GetOfficer(id) is { } o ? t.GetOfficerName(o) : "#" + id;
            bool zh = t.IsTraditionalChinese;
            string who = Name(Officer);
            return Type switch
            {
                Kind.Warning => zh ? $"{who} 已離心，忠誠 {Value}。請留意叛變風險。" : $"{who} is wavering. Loyalty {Value}.",
                Kind.Recovered => zh ? $"{who} 離心解除，忠誠 {Value}。" : $"{who} has recovered. Loyalty {Value}.",
                Kind.Reaction => zh ? $"{who} 受 {Name(Target)} 叛變影響，忠誠 {Value:+0;-0;0}。" :
                    $"{Name(Target)} defected. {who} loyalty {Value:+0;-0;0}.",
                _ => zh ? $"{who} 叛離 {t.GetFactionName(w, Faction)}，轉投 {t.GetFactionName(w, Target)}。" :
                    $"{who} defected from {t.GetFactionName(w, Faction)} to {t.GetFactionName(w, Target)}."
            };
        }
    }

    private sealed record Candidate(OfficerData Officer, CityData City, FactionData Faction, int Score);

    internal static int MonthlyDelta(int score, Policy p) => Math.Clamp(score / p.PointsPerStep, -p.MaxChange, p.MaxChange);

    private static bool Available(WorldState w, OfficerData o) =>
        !BattleCampaignService.IsOfficerCommitted(w, o.Id) &&
        !w.CovertOfficerRecords.Any(a => a.OfficerId == o.Id) &&
        !w.PendingCapturedOfficerRecords.Any(c => c.OfficerId == o.Id) &&
        !w.InternalAffairsSchedules.Any(job => job.OfficerId == o.Id) &&
        !w.PendingCommands.Any(c => c.TargetOfficerId == o.Id || c.PlayerSupportRequest?.EnvoyOfficerId == o.Id ||
            c.PlayerSupportRequest?.OfficerId == o.Id || c.PlayerSupportRequest?.Deployments.Any(a => a.OfficerId == o.Id) == true ||
            c.DefenseReinforcementRequests.Any(r => r.EnvoyOfficerId == o.Id || r.Deployments.Any(a => a.OfficerId == o.Id)) ||
            c.OfficerIds.Contains(o.Id) || c.AttackOfficerDeployments.Any(a => a.OfficerId == o.Id) ||
            c.DefenderOfficerDeployments.Any(a => a.OfficerId == o.Id));

    internal static List<Notice> Settle(WorldState w)
    {
        var notices = new List<Notice>();
        int date = w.Year * 12 + w.Month;
        if (w.LastLoyaltyMonth == date || StoryContent.Current.Rules.Loyalty is not { } rules ||
            StoryContent.Current.Rules.OfficerDecisions is not { } policy) return notices;
        w.LastLoyaltyMonth = date;
        var p = rules.Settings(w);
        var roster = new List<Candidate>();
        foreach (var o in w.Officers.OrderBy(o => o.Id))
        {
            if (!o.IsAliveIn(w.Year) || o.CaptiveFactionId > 0 || o.JailedCityId > 0 ||
                w.GetCity(o.CityId) is not { OwnerFactionId: > 0 } city || !city.OfficerIds.Contains(o.Id) ||
                w.GetFaction(city.OwnerFactionId) is not { RulerOfficerId: > 0 } faction ||
                faction.RulerOfficerId == o.Id || !faction.OfficerIds.Contains(o.Id))
            {
                o.DiscontentMonths = o.DiscontentFactionId = 0;
                continue;
            }
            if (o.DiscontentFactionId != faction.Id) o.DiscontentMonths = o.DiscontentFactionId = 0;
            if (w.GetPendingSuccession(faction.Id) != null || !Available(w, o)) continue;
            int score = OfficerDecisions.Score(w, o, faction.Id);
            o.Loyalty = Math.Clamp(o.Loyalty + MonthlyDelta(score, p), 0, 100);
            if (o.Loyalty <= p.Warning)
            {
                if (o.DiscontentMonths == 0) notices.Add(new(Kind.Warning, o.Id, faction.Id, o.Loyalty));
                o.DiscontentFactionId = faction.Id;
                o.DiscontentMonths = Math.Min(120, o.DiscontentMonths + 1);
            }
            else if (o.DiscontentMonths > 0)
            {
                o.DiscontentMonths = o.DiscontentFactionId = 0;
                notices.Add(new(Kind.Recovered, o.Id, faction.Id, o.Loyalty));
            }
            roster.Add(new(o, city, faction, score));
        }

        // Freeze all choices before applying transfers or reactions. One departure per faction per month.
        var plans = new Dictionary<int, (Candidate Member, CityData Destination)>();
        foreach (var c in roster.Where(c => c.Officer.DiscontentMonths >= p.Months && c.Officer.Loyalty <= p.Defect)
            .OrderBy(c => c.Officer.Loyalty).ThenBy(c => c.Officer.Id))
        {
            if (plans.ContainsKey(c.Faction.Id) || OfficerAppointmentRules.HasAppointment(c.Officer, OfficerAppointmentRules.Governor))
                continue;
            var destination = c.City.ConnectedCityIds.Select(w.GetCity).OfType<CityData>()
                .Where(city => city.OwnerFactionId > 0 && city.OwnerFactionId != c.Faction.Id &&
                    w.GetPendingSuccession(city.OwnerFactionId) == null &&
                    w.GetFaction(city.OwnerFactionId) is { RulerOfficerId: > 0 } f &&
                    w.GetOfficer(f.RulerOfficerId)?.IsAliveIn(w.Year) == true)
                .Select(city => (City: city, Pull: OfficerDecisions.Score(w, c.Officer, city.OwnerFactionId)))
                .Where(x => x.Pull >= p.MinimumPull && x.Pull > c.Score)
                .OrderByDescending(x => x.Pull).ThenBy(x => x.City.Id).FirstOrDefault();
            if (destination.City != null) plans.Add(c.Faction.Id, (c, destination.City));
        }
        foreach (var (member, destination) in plans.Values)
        {
            var o = member.Officer;
            var old = member.Faction;
            var next = w.GetFaction(destination.OwnerFactionId)!;
            member.City.OfficerIds.Remove(o.Id);
            old.OfficerIds.Remove(o.Id);
            if (old.ChancellorOfficerId == o.Id) old.ChancellorOfficerId = 0;
            if (old.ChiefStrategistOfficerId == o.Id) old.ChiefStrategistOfficerId = 0;
            o.Appointments.Clear();
            o.CityId = destination.Id;
            o.Belongs = next.Id.ToString();
            o.DiscontentFactionId = o.DiscontentMonths = 0;
            o.LastDefectionFrom = old.Id;
            o.LastDefectionMonth = date;
            o.Loyalty = p.NewLoyalty;
            if (!next.OfficerIds.Contains(o.Id)) next.OfficerIds.Add(o.Id);
            if (!destination.OfficerIds.Contains(o.Id)) destination.OfficerIds.Add(o.Id);
            OfficerItemRules.TransferEquippedItemsToFaction(w, o.Id, next.Id);
            new StoryPair(old.RulerOfficerId, o.Id).Apply(w, new(StoryWrite.Remember, p.Memory));
            notices.Add(new(Kind.Defection, o.Id, old.Id, o.Loyalty, next.Id));
            foreach (var witness in roster.Where(m => m.Faction == old && m.Officer != o))
            {
                var peer = witness.Officer;
                int attachment = OfficerDecisions.Towards(w, peer, o.Id, policy);
                if (Math.Abs(attachment) < p.ReactionThreshold) continue;
                int before = peer.Loyalty;
                peer.Loyalty = Math.Clamp(before - Math.Sign(attachment) * p.Chain, 0, 100);
                if (peer.Loyalty != before) notices.Add(new(Kind.Reaction, peer.Id, old.Id, peer.Loyalty - before, o.Id));
            }
        }
        return notices;
    }
}
