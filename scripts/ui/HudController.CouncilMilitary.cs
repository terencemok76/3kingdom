using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static string MilitaryTitle(MilitaryPosture posture, bool zh) => posture switch
    {
        MilitaryPosture.Rest => zh ? "休養生息" : "Consolidate",
        MilitaryPosture.Defend => zh ? "固守防線" : "Defend",
        MilitaryPosture.Limited => zh ? "有限進攻" : "Limited attack",
        _ => zh ? "全面進攻" : "Full offensive"
    };

    private static string MilitaryText(WorldState w, LocalizationService t, AnnualMilitaryPlan? plan)
    {
        bool zh = t.IsTraditionalChinese;
        if (plan == null) return zh ? "未指定軍事方針" : "No military plan";
        string City(int id) => w.GetCity(id) is { } city ? t.GetCityName(city) : "—";
        string text = MilitaryTitle(plan.Posture, zh);
        if (!CouncilMilitary.Attacking(plan.Posture)) return text;
        string month = plan.Month == 0 ? zh ? "待機" : "When ready" : zh ? $"{plan.Month} 月" : $"Month {plan.Month}";
        text += $" · {t.GetFactionName(w, plan.EnemyId)} · {City(plan.SourceId)} → {City(plan.TargetId)}";
        if (plan.SecondaryId > 0) text += (zh ? "　次要 " : "   Secondary ") + City(plan.SecondaryId);
        return text + " · " + month;
    }

    private static string MilitaryWarning(WorldState w, int faction, AnnualMilitaryPlan p, bool zh) =>
        CouncilMilitary.Check(w, faction, p) switch
        {
            CouncilMilitary.Status.Active => "",
            CouncilMilitary.Status.Captured => zh ? "主目標已納入版圖" : "Primary target secured",
            CouncilMilitary.Status.LostBase => zh ? "出兵城已失守" : "Staging city lost",
            CouncilMilitary.Status.ChangedOwner => zh ? "目標城已易主" : "Target ownership changed",
            CouncilMilitary.Status.Treaty => zh ? "受盟約或停戰限制" : "Blocked by treaty",
            CouncilMilitary.Status.NoRoad => zh ? "道路不通" : "No direct road",
            _ => zh ? "請重新選擇目標" : "Select a valid target"
        };

    private static string SiegeReport(WorldState w, LocalizationService t, int faction, AnnualMilitaryPlan plan, FactionPolicy policy)
    {
        var primary = CouncilSiege.Assess(w, faction, plan, policy);
        if (primary == null) return "";
        string L(string zh, string en) => t.IsTraditionalChinese ? zh : en;
        var source = w.GetCity(plan.SourceId)!;
        string Describe(CouncilSiege.Estimate e)
        {
            string state = e.State switch
            {
                CouncilSiege.Readiness.Hold => L("暫緩出兵", "Hold"),
                CouncilSiege.Readiness.Scout => L("先行偵察", "Scout first"),
                CouncilSiege.Readiness.Prepare => L("尚需整備", "Prepare"),
                _ => L("兵糧足備", "Supplied")
            };
            string odds = e.Odds switch
            {
                CouncilSiege.Outlook.Strong => L("優勢明顯", "Strong advantage"),
                CouncilSiege.Outlook.Favorable => L("佔優", "Favorable"),
                CouncilSiege.Outlook.Even => L("相持", "Even"),
                CouncilSiege.Outlook.Poor => L("不利", "Unfavorable"),
                _ => L("敵情未明，請先偵察", "Unknown · scout first")
            };
            string text = t.GetCityName(w.GetCity(e.Target)!) + "　·　" + state + L("　｜　兵力勝算　", " | Force outlook · ") + odds;
            text += L($"\n建議留守 {e.Reserve:N0}　可調兵 {e.Mobile:N0}　可用糧 {e.Grain:N0}",
                $"\nReserve {e.Reserve:N0} · Mobile {e.Mobile:N0} · Grain {e.Grain:N0}");
            if (e.Required is int required)
            {
                text += L($"\n守軍 {e.Defenders:N0}　城防 {e.Walls}　估計援軍 {e.KnownSupport:N0}　援軍未明 {e.UnseenSupport} 城",
                    $"\nDefenders {e.Defenders:N0} · Walls {e.Walls} · Possible support {e.KnownSupport:N0} · Unknown bases {e.UnseenSupport}");
                text += L($"\n攻城基準 {required:N0} 兵　我軍可調兵力為基準的 {e.Mobile / (double)required:F2} 倍",
                    $"\nSiege benchmark {required:N0} · Available / benchmark {e.Mobile / (double)required:F2}×");
                text += L($"\n{CouncilSiege.Days} 日需糧 {e.FoodNeeded:N0}　缺兵 {e.TroopGap:N0}　缺糧 {e.FoodGap:N0}",
                    $"\n{CouncilSiege.Days} days of grain {e.FoodNeeded:N0} · Short {e.TroopGap:N0} troops / {e.FoodGap:N0} grain");
                text += e.Equipment ? L("　有攻城器械", " · Siege gear") : L("　無攻城器械", " · No siege gear");
            }
            text += L($"\n側翼威脅 {e.Flanks} 城，未偵察 {e.UnseenFlanks} 城", $"\nExposed flanks {e.Flanks} · Unscouted {e.UnseenFlanks}");
            if (e.FlankCity > 0)
                text += L("　最強已知駐軍 ", " · Strongest known ") + t.GetCityName(w.GetCity(e.FlankCity)!) + $" {e.StrongestFlank:N0}";
            return text;
        }
        string result = L("主攻　", "Primary · ") + Describe(primary) + "\n" + t.GetCityName(source) +
            L($"　駐軍 {source.Troops:N0}　官糧 {source.Food:N0}　保留糧 {policy.FoodReserve:N0}",
                $" · Garrison {source.Troops:N0} · Grain {source.Food:N0} · Reserve {policy.FoodReserve:N0}");
        if (plan.SecondaryId > 0 && CouncilSiege.Assess(w, faction,
            plan with { TargetId = plan.SecondaryId, SecondaryId = 0 }, policy) is { } other)
            result += L("\n\n次攻（獨立試算）　", "\n\nSecondary (separate estimate) · ") + Describe(other);
        return result + L("\n依現況估算，未計未知援軍、將領與戰術。", "\nCurrent estimate excludes unknown support, commanders and tactics.");
    }

    private static string CoordinationText(CouncilMilitary.Conflict issues, bool zh)
    {
        var lines = new System.Collections.Generic.List<string>();
        if (issues.HasFlag(CouncilMilitary.Conflict.Recovery))
            lines.Add(zh ? "休養生息與全面進攻爭用糧草，宜先積糧或縮小攻勢。" : "Recovery competes with a full offensive for grain. Stock up or limit the attack.");
        if (issues.HasFlag(CouncilMilitary.Conflict.Defense))
            lines.Add(zh ? "固守與全面進攻爭用守軍，宜先鞏固防線。" : "A full offensive draws on defenders. Secure the frontier first.");
        if (issues.HasFlag(CouncilMilitary.Conflict.Peace))
            lines.Add(zh ? "對外求和卻計畫出兵，宜重議外交或改採守勢。" : "An attack conflicts with peaceful diplomacy. Reconsider diplomacy or defend.");
        return string.Join("\n", lines);
    }

    private void ShowSiegeDetails(PanelContainer panel, Control layout, string report, bool zh)
    {
        layout.Hide();
        var page = new VBoxContainer();
        panel.AddChild(page);
        QuestLabel(page, zh ? "軍情詳報　·　攻城推演" : "Intelligence · Siege outlook", 24, "ffda86");
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        page.AddChild(scroll);
        QuestLabel(scroll, report, 18, "abdac4").Name = "MilitarySiege";
        QuestButton(page, "CouncilBack", zh ? "返回草案" : "Back to draft", () =>
        {
            panel.RemoveChild(page);
            page.QueueFree();
            layout.Show();
        });
    }

    private static Action<AnnualMilitaryPlan?> MilitaryFields(Func<string, string, OptionButton> Field,
        WorldState w, LocalizationService t, CouncilMilitary.Route[] routes, Action<AnnualMilitaryPlan?> edit)
    {
        string L(string zh, string en) => t.IsTraditionalChinese ? zh : en;
        var posture = Field("MilitaryPosture", L("軍事方針", "Posture"));
        posture.AddItem(L("不指定", "No plan"), 0);
        foreach (var kind in Enum.GetValues<MilitaryPosture>()) posture.AddItem(MilitaryTitle(kind, t.IsTraditionalChinese), (int)kind + 1);
        var enemy = Field("MilitaryEnemy", L("主要敵國", "Enemy faction"));
        foreach (int id in routes.Select(r => r.Target.OwnerFactionId).Distinct().Order()) enemy.AddItem(t.GetFactionName(w, id), id);
        var source = Field("MilitarySource", L("出兵城市", "Staging city"));
        var primary = Field("MilitaryTarget", L("主要目標", "Primary target"));
        var secondary = Field("MilitarySecondary", L("次要目標", "Secondary"));
        var month = Field("MilitaryMonth", L("預定出兵月份", "Planned month"));
        month.AddItem(L("等待有利時機", "When ready"), 0);
        for (int i = w.Month; i <= 12; i++) month.AddItem(L($"{i} 月", $"Month {i}"), i);
        if (routes.Length == 0)
            foreach (var kind in new[] { MilitaryPosture.Limited, MilitaryPosture.Offensive })
                posture.SetItemDisabled(posture.GetItemIndex((int)kind + 1), true);
        void Pick(OptionButton field, int value)
        {
            if (field.ItemCount > 0) field.Select(Math.Max(0, field.GetItemIndex(value)));
        }
        void Fill(OptionButton field, CityData[] cities, int value, bool optional = false)
        {
            field.Clear();
            if (optional) field.AddItem(L("無", "None"), 0);
            foreach (var c in cities) field.AddItem(t.GetCityName(c), c.Id);
            Pick(field, value);
        }
        void Refresh(AnnualMilitaryPlan? preset = null, bool loading = false)
        {
            var kind = (MilitaryPosture)(posture.GetSelectedId() - 1);
            if (!loading && month.GetSelectedId() > 0 && month.GetSelectedId() < w.Month) Pick(month, 0);
            bool attack = CouncilMilitary.Attacking(kind) && routes.Length > 0;
            foreach (var field in new[] { enemy, source, primary, secondary, month })
                field.GetParent<Control>().Visible = attack;
            AnnualMilitaryPlan? pending = posture.GetSelectedId() == 0 ? null : new(kind);
            if (attack)
            {
                var available = routes.Where(r => r.Target.OwnerFactionId == enemy.GetSelectedId()).ToArray();
                Fill(source, available.Select(r => r.Source).DistinctBy(c => c.Id).ToArray(), preset?.SourceId ?? source.GetSelectedId());
                var targets = available.Where(r => r.Source.Id == source.GetSelectedId()).Select(r => r.Target).ToArray();
                Fill(primary, targets, preset?.TargetId ?? primary.GetSelectedId());
                Fill(secondary, targets.Where(c => c.Id != primary.GetSelectedId()).ToArray(), preset?.SecondaryId ?? secondary.GetSelectedId(), true);
                pending = new(kind, enemy.GetSelectedId(), source.GetSelectedId(), primary.GetSelectedId(),
                    secondary.GetSelectedId(), month.GetSelectedId());
            }
            if (!loading) edit(pending);
        }
        foreach (var field in new[] { posture, enemy, source, primary, secondary, month })
            field.ItemSelected += _ => Refresh();
        return p =>
        {
            if (p is { Month: > 0 } && p.Month < w.Month && month.GetItemIndex(p.Month) < 0)
            {
                month.AddItem(L($"{p.Month} 月（已過）", $"Month {p.Month} (past)"), p.Month);
                month.SetItemDisabled(month.GetItemIndex(p.Month), true);
            }
            Pick(posture, p == null ? 0 : (int)p.Posture + 1);
            Pick(enemy, p?.EnemyId ?? 0);
            Pick(month, p?.Month ?? 0);
            Refresh(p, true);
        };
    }
}
