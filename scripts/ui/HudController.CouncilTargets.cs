using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static void ShowCouncilTargets(Control parent, WorldState w, LocalizationService t, int faction,
        FactionPolicy policy, AnnualMilitaryPlan? current, AnnualMilitaryPlan[] advice, bool reviewing,
        Action<CouncilMilitary.Route> select)
    {
        string L(string zh, string en) => t.IsTraditionalChinese ? zh : en;
        var rows = CouncilTargets.Rank(w, faction, policy);
        QuestLabel(parent, L("依草案評分，滿分 100。經濟未明暫計 12 分。", "Draft score out of 100. Unknown economy counts as 12.") +
            (reviewing ? L("　預覽中，返回君主草案可改選。", " Return to ruler draft to select.") : ""), 14, "e8ca93");
        int rank = 0;
        foreach (var row in rows)
        {
            var route = row.Route;
            int from = route.Source.Id, to = route.Target.Id;
            bool active = current?.SourceId == from && current.TargetId == to;
            var card = new VBoxContainer();
            CouncilFrame(parent, active ? "403320" : "211d1a", 6).AddChild(card);
            var heading = new HBoxContainer();
            card.AddChild(heading);
            var e = row.Siege;
            string readiness = e.State switch
            {
                CouncilSiege.Readiness.Ready => L("兵糧足備", "Supplied"),
                CouncilSiege.Readiness.Scout => L("先偵察", "Scout"),
                CouncilSiege.Readiness.Prepare => L("需整備", "Prepare"),
                _ => L("暫緩", "Hold")
            };
            QuestLabel(heading, $"#{++rank}　{t.GetCityName(route.Source)} → {t.GetCityName(route.Target)}" +
                $" · {t.GetFactionName(w, route.Target.OwnerFactionId)}　{row.Score} / 100　{readiness}", 16, "ffda86");
            if (active) QuestLabel(heading, L("主攻", "Primary"), 16, "abdac4").SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
            else if (!reviewing) QuestButton(heading, $"Target_{from}_{to}", L("列入草案", "Use route"), () => select(route));
            string economy = row.Economy?.ToString() ?? "？";
            QuestLabel(card, L($"軍力 {row.Forces}/35　經濟 {economy}/25　交通 {row.Access}/20　守備 {row.Security}/20",
                $"Force {row.Forces}/35 · Economy {economy}/25 · Access {row.Access}/20 · Security {row.Security}/20"), 15);
            string required = e.Required?.ToString("N0") ?? "？";
            string support = e.KnownSupport.ToString("N0") + (e.UnseenSupport > 0 ? " + ?" : "");
            QuestLabel(card, L($"可調 {e.Mobile:N0}／攻城基準 {required}（含估援 {support}）　攻陷後 {row.Fronts} 面受敵，建議駐軍 {row.Garrison:N0}",
                $"Mobile {e.Mobile:N0} / benchmark {required} (incl. support {support}) · New fronts {row.Fronts} · Reserve {row.Garrison:N0}"), 14);
            var authors = advice.Where(a => a.SourceId == from && a.TargetId == to)
                .Select(a => t.GetOfficerName(w.GetOfficer(a.AuthorId)!)).ToArray();
            if (authors.Length > 0)
                QuestLabel(card, L("重臣推薦　", "Recommended by ") + string.Join(" · ", authors), 15, "abdac4").Name = $"Advice_{from}_{to}";
        }
    }
}
