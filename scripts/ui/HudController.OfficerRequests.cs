using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static string RequestLabel(RequestStatus state, bool zh) => state switch
    {
        RequestStatus.Approved => zh ? "已准許" : "Approved",
        RequestStatus.Declined => zh ? "已婉拒" : "Declined",
        RequestStatus.Deferred => zh ? "下月再議" : "Deferred",
        RequestStatus.Expired => zh ? "已逾期" : "Expired",
        RequestStatus.Withdrawn => zh ? "已撤回" : "Withdrawn",
        RequestStatus.Promised => zh ? "待履約" : "Promised",
        RequestStatus.Kept => zh ? "已履約" : "Kept",
        RequestStatus.Broken => zh ? "已失信" : "Broken",
        RequestStatus.Released => zh ? "承諾解除" : "Released",
        _ => zh ? "待答覆" : "Pending"
    };

    private static void AddOfficerRequests(List<QuestRow> rows, WorldState w, int player, LocalizationService t)
    {
        bool zh = t.IsTraditionalChinese;
        foreach (var r in w.OfficerRequests.Entries.Where(x => x.FactionId == player).Reverse())
        {
            string name = w.GetOfficer(r.OfficerId) is { } o ? t.GetOfficerName(o) : $"#{r.OfficerId}";
            string topic = r.Kind switch
            {
                OfficerRequestKind.Sortie => zh ? "請戰" : "Volunteer",
                OfficerRequestKind.Revenge => zh ? "為親復仇" : "Avenge kin",
                OfficerRequestKind.Rescue => zh ? "營救親人" : "Rescue kin",
                OfficerRequestKind.Reunion => zh ? "親族團聚" : "Reunite",
                OfficerRequestKind.Reinforce => zh ? "馳援守軍" : "Reinforce",
                OfficerRequestKind.Audience => zh ? "求見主公" : "Audience",
                OfficerRequestKind.Appointment => (zh ? "求任" : "Seek office · ") + t.GetAppointmentName(r.Post),
                OfficerRequestKind.Transfer => (zh ? "請調" : "Transfer · ") +
                    (w.GetCity(r.DestinationId) is { } dst ? t.GetCityName(dst) : $"#{r.DestinationId}"),
                OfficerRequestKind.Reward => zh ? "請賞" : "Reward",
                OfficerRequestKind.Recommend => (zh ? "舉薦" : "Recommend · ") +
                    (w.GetOfficer(r.NomineeId) is { } nominee ? t.GetOfficerName(nominee) : $"#{r.NomineeId}"),
                OfficerRequestKind.Farming => zh ? "請命勸農" : "Farm work",
                _ => zh ? "整頓商市" : "Market work"
            };
            var status = r.Status switch
            {
                RequestStatus.Approved or RequestStatus.Kept => QuestStatus.Completed,
                RequestStatus.Broken => QuestStatus.Failed,
                RequestStatus.Promised => r.PromiseDue <= QuestRules.Date(w) ? QuestStatus.Urgent : QuestStatus.Active,
                RequestStatus.Pending => QuestStatus.Pending,
                RequestStatus.Deferred => QuestStatus.Active,
                RequestStatus.Expired => QuestStatus.Expired,
                _ => QuestStatus.Abandoned
            };
            string due = r.Status == RequestStatus.Promised ? $" · {r.PromiseDue / 12}.{r.PromiseDue % 12 + 1:00}" : "";
            rows.Add(new($"request_{r.Issued}_{r.OfficerId}", "requests", $"{name} · {topic}{due}", status, r.CityId, Request: r));
        }
    }

    private void RequestSettings(Control box, WorldState w, LocalizationService t, string filter)
    {
        bool zh = t.IsTraditionalChinese;
        bool history = filter == "request_history";
        var bar = new HBoxContainer();
        box.AddChild(bar);
        QuestButton(bar, "RequestHistory", history ? zh ? "返回待辦" : "Open requests" : zh ? "答覆紀錄" : "History",
            () => OpenQuests(null, history ? "requests" : "request_history"), history);
        QuestLabel(bar, zh ? "新增頻率（不影響現有請求）" : "New requests only", 16);
        foreach (var (rate, label) in new[] { (RequestFrequency.Off, zh ? "關閉" : "Off"),
            (RequestFrequency.Occasional, zh ? "每季 1 件" : "1 / quarter"),
            (RequestFrequency.Normal, zh ? "一般（每季約 2 件）" : "Normal (~2 / quarter)"),
            (RequestFrequency.Frequent, zh ? "每月最多 3 件" : "Up to 3 / month") })
            QuestButton(bar, "RequestRate_" + rate, label, () =>
            {
                w.OfficerRequests.Frequency = rate;
                OpenQuests(null, filter);
            }, rate == w.OfficerRequests.Frequency);
    }

    private static string RequestEmpty(WorldState w, LocalizationService t, string filter)
    {
        bool zh = t.IsTraditionalChinese;
        if (filter == "request_history") return zh ? "近兩年沒有結案紀錄。" : "No closed requests in the last two years.";
        if (w.OfficerRequests.Frequency == RequestFrequency.Off) return zh ? "已停止新增請求。" : "New requests are disabled.";
        return zh ? "目前沒有待答覆的請求。換月時，武將會依人事、城況、親族及戰事提出請求。全授權城市仍可請戰、請援或申請調職。"
            : "No open requests. Officers may petition about local work, personnel, family and war. Full delegation still allows military and personal requests.";
    }

    private void RequestDetail(Control detail, Control card, WorldState w, int player, QuestRow row,
        LocalizationService t, string filter, bool confirm, bool pledge)
    {
        var r = row.Request!;
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        string Date(int date) => t.FormatYearMonth(date / 12, date % 12 + 1);
        var city = w.GetCity(r.CityId);
        string place = city == null ? $"#{r.CityId}" : t.GetCityName(city);
        string state = RequestLabel(r.Status, zh);
        var officer = w.GetOfficer(r.OfficerId);
        var nominee = w.GetOfficer(r.NomineeId);
        var destination = w.GetCity(r.DestinationId);
        string post = r.Kind == OfficerRequestKind.Appointment ? t.GetAppointmentName(r.Post) : "";
        string target = destination == null ? $"#{r.DestinationId}" : t.GetCityName(destination);
        string person = nominee == null ? $"#{r.NomineeId}" : t.GetOfficerName(nominee);
        bool sortie = OfficerRequests.IsSortie(r);
        string kin = w.GetOfficer(r.RelativeId) is { } relative ? t.GetOfficerName(relative) : $"#{r.RelativeId}";
        string enemy = t.GetFactionName(w, r.EnemyId);
        string relief = L($"步兵 {OfficerRequests.ReliefInfantry}、糧 {OfficerRequests.ReliefGrain}",
            $"{OfficerRequests.ReliefInfantry} infantry and {OfficerRequests.ReliefGrain} grain");
        QuestLabel(detail, $"{place}   ·   {state}   ·   {Date(r.Issued)}", 18, "abdac4");
        string speech = r.Kind switch
        {
            OfficerRequestKind.Sortie => L($"主公，若要進攻{target}，請讓我領兵出征！", $"Let me lead troops in the attack on {target}."),
            OfficerRequestKind.Revenge => L($"親人{kin}死於與{enemy}的衝突。請許我出征{target}，為親人報仇！",
                $"I lost my kin {kin} in the conflict with {enemy}. Let me march on {target} to avenge them."),
            OfficerRequestKind.Rescue => L($"親人{kin}被{enemy}囚於{target}。我願領軍攻城，設法救人。",
                $"My kin {kin} is held by {enemy} in {target}. Let me join the attack to try to free them."),
            OfficerRequestKind.Reunion => L($"主公，我與{kin}分居兩地，請准我調至{target}，與家人團聚。",
                $"May I transfer to {target} to reunite with {kin}?"),
            OfficerRequestKind.Reinforce => L($"{target}正遭{enemy}進攻，我願領兵馳援守軍！",
                $"{enemy} is attacking {target}. Let me reinforce the defenders!"),
            OfficerRequestKind.Audience => L("主公，末將近來心中有些疑慮，願得一席私談。", "My lord, I have misgivings. May I speak with you privately?"),
            OfficerRequestKind.Appointment => L($"主公，聽聞{post}一職尚有空缺，願請主公給我一試身手的機會。", $"My lord, may I fill the vacant post of {post}?"),
            OfficerRequestKind.Transfer => L($"主公，{target}人手較少，我願調往該城效力。", $"May I transfer to {target} to help the smaller garrison staff?"),
            OfficerRequestKind.Reward => L("主公，家中近來用度吃緊，懇請撥金相助。", "My household is short of funds. May I ask for a reward?"),
            OfficerRequestKind.Recommend => L($"主公，{person}現居本城，尚未出仕。我願親往延請。", $"{person} lives here and serves no lord. May I invite them to join us?"),
            OfficerRequestKind.Farming => L("主公，城外尚有田地待墾，請許我用一月時間督農。", "May I spend a month helping farmers bring more land into cultivation?"),
            _ => L("主公，商旅往來尚有不便，請許我用一月時間整頓商市。", "May I spend a month improving the market for local traders?")
        };
        QuestLabel(detail, speech, 20);
        bool work = OfficerRequests.Job(r.Kind) != null;
        bool promised = r.Status == RequestStatus.Promised;
        string condition = r.Kind switch
        {
            _ when sortie => L($"本人帶兵由{place}出征{target}，以成功下令為準。", $"Order this officer to lead troops from {place} against {target}."),
            OfficerRequestKind.Transfer or OfficerRequestKind.Reunion => L($"本人由{place}調動並抵達{target}。", $"Transfer the officer from {place} to {target}. Arrival required."),
            OfficerRequestKind.Appointment => L($"在{place}任命本人為{post}。", $"Appoint this officer as {post} in {place}."),
            OfficerRequestKind.Reward => L($"在{place}一次賞金至少 {OfficerRequests.Cost(r.Kind)}。", $"Grant at least {OfficerRequests.Cost(r.Kind)} gold in one reward in {place}."),
            OfficerRequestKind.Recommend => L($"由本人出使登用{person}，派令成功即履約。", $"Send this officer to recruit {person}. Issuing the order counts."),
            OfficerRequestKind.Reinforce => L($"本人率{relief}馳援{target}。", $"Dispatch this officer with {relief} to {target}."),
            _ => work ? L("本人在原城實際執行一個月指定內政。", "Complete one month of the requested work in the original city.")
                : L("在請求頁與本人面談。", "Hold the audience here.")
        };
        if (r.PromisedAt >= 0 || pledge)
        {
            int start = pledge ? QuestRules.Date(w) : r.PromisedAt;
            int due = pledge ? OfficerRequests.DueIfPromised(w, r) : r.PromiseDue;
            QuestLabel(detail, L("君主承諾　", "Promise · ") + Date(start) + " → " + Date(due) + "\n" + condition,
                18, due == QuestRules.Date(w) ? "ff967b" : "ffda76").Name = "PromiseTerms";
        }
        if (r.Status is RequestStatus.Kept or RequestStatus.Broken or RequestStatus.Released)
        {
            string Signed(int n) => n.ToString("+0;-0;0");
            string result = r.ReleaseReason switch
            {
                PromiseRelease.Succession => L("君主更替", "Ruler changed"),
                PromiseRelease.OfficerUnavailable => L("請求人離隊、被俘或身亡", "Officer left, was captured or died"),
                PromiseRelease.CityLost => L("城市失守", "City lost"),
                PromiseRelease.TargetChanged => L("對象或城況改變", "Target changed"),
                PromiseRelease.Treaty => L("停戰或結盟", "Truce or alliance"),
                PromiseRelease.CampaignEnded => L("戰役結束", "Campaign ended"),
                _ => L($"好感 {Signed(r.AffectionChange)}　忠誠 {Signed(r.LoyaltyChange)}　信任 {Signed(r.TrustChange)}",
                    $"Affection {Signed(r.AffectionChange)} · Loyalty {Signed(r.LoyaltyChange)} · Trust {Signed(r.TrustChange)}")
            };
            QuestLabel(detail, Date(r.Answered) + " · " + state + "\n" + result +
                (r.Status == RequestStatus.Released ? L("，不計獎懲。", ". No penalty or reward.") : ""),
                18, r.Status == RequestStatus.Broken ? "ff967b" : "abdac4").Name = "PromiseResult";
            return;
        }
        if (!OfficerRequests.Open(r))
        {
            string outcome = r.Kind switch
            {
                _ when sortie => L($"已下令出征{target}，戰果見戰報", $"Attack on {target} ordered. See the battle report."),
                OfficerRequestKind.Reinforce => L($"已派{relief}馳援{target}", $"Dispatched {relief} to {target}"),
                OfficerRequestKind.Reunion => L($"已下令調往{target}，抵達以月報為準", $"Transfer ordered to {target}. Check the monthly report."),
                OfficerRequestKind.Appointment => L($"已任命{post}", $"Appointed as {post}"),
                OfficerRequestKind.Transfer => L($"已下令調往{target}，抵達以月報為準", $"Transfer ordered to {target}. Check monthly reports for arrival."),
                OfficerRequestKind.Reward => L($"已賞 {OfficerRequests.Cost(r.Kind)} 金，忠誠 +2", $"Granted {OfficerRequests.Cost(r.Kind)} gold. Loyalty +2"),
                OfficerRequestKind.Recommend => L($"已派使登用{person}，成敗見月報", $"Envoy sent to {person}. Check the monthly report for the result."),
                _ => work ? L("已排定一個月內政", "One month scheduled") : L("已面談", "Audience held")
            };
            QuestLabel(detail, Date(r.Answered) + " · " + state +
                (r.Status == RequestStatus.Approved ? " · " + outcome : "") +
                L("　對君主好感 ", " · Affection ") + r.AffectionChange.ToString("+0;-0;0"), 18, "ffda76");
            if (r.Status == RequestStatus.Withdrawn)
                QuestLabel(detail, L("人事、委任或城況已改變，原請求不再適用。", "Changes to personnel, delegation or local conditions ended this request."));
            return;
        }
        int cost = OfficerRequests.Cost(r.Kind);
        int funds = city == null ? 0 : CityBudget.AfterPendingOrders(w, city).Gold;
        string effect = r.Kind switch
        {
            _ when sortie => L($"{place} → {target}　進入編成後由主公決定兵糧。只有請求人帶兵出征此城才算准許，取消編成保留請求。",
                $"{place} → {target} · Choose troops and supplies in deployment. Only an order sending this officer with troops against this city counts. Cancel to keep the request open.") +
                (r.Kind == OfficerRequestKind.Rescue ? L("\n出兵不保證救回俘虜。", "\nAn attack does not guarantee release.") : ""),
            OfficerRequestKind.Reinforce => L($"{place} → {target}　確認後立即派出{relief}，由請求人率領。至少保留守軍 1,000、糧 1,800。",
                $"{place} → {target} · Dispatch the applicant with {relief} immediately. Keep 1,000 troops and 1,800 grain at home."),
            OfficerRequestKind.Reunion => L($"{place} → {target}　月結只調動請求人，不攜帶兵糧。", $"{place} → {target} · Transfer the applicant alone at month end, without troops or cargo."),
            OfficerRequestKind.Appointment when officer != null =>
                L($"立即任命{post}，適任度 {OfficerRequests.Fit(officer, r.Post)}/100。現行委任權限不變。",
                    $"Appoint {post} immediately. Fit {OfficerRequests.Fit(officer, r.Post)}/100. Delegation stays unchanged."),
            OfficerRequestKind.Transfer =>
                L($"{place} → {target}　月結調動一人，不帶兵或物資，使用請求人本月行動。",
                    $"{place} → {target} · Orders a month-end transfer using the applicant’s action. No troops or cargo."),
            OfficerRequestKind.Reward when officer != null =>
                L($"立即支付 {cost} 金，忠誠 {officer.Loyalty} → {officer.Loyalty + 2}。",
                    $"Pay {cost} gold now. Loyalty {officer.Loyalty} → {officer.Loyalty + 2}."),
            OfficerRequestKind.Recommend when nominee != null =>
                L($"統率 {nominee.Leadership}　武力 {nominee.Strength}　智力 {nominee.Intelligence}　政治 {nominee.Politics}\n由請求人出使，使用本月行動。月結登用成功扣 {cost} 金，對方可能拒絕。",
                    $"Leadership {nominee.Leadership} · Strength {nominee.Strength} · Intelligence {nominee.Intelligence} · Politics {nominee.Politics}\nUse the applicant’s action as envoy. Pay {cost} gold on success at month end. The candidate may refuse."),
            _ => work ? L($"由請求人執行一個月，預算 {cost} 金。", $"One month of work by the applicant. Budget {cost} gold.") :
                L("立即面談，不消耗庫金或行動。", "Meet immediately. No gold or action required.")
        };
        if (cost > 0) effect += L($"\n扣除已排命令後可用 {funds} 金。", $"\nAvailable after pending orders · {funds} gold.");
        QuestLabel(detail, (promised || pledge ? "" : L("答覆期限　", "Due by ") + Date(r.Deadline) + "\n") + effect, 18, "ffda76").Name = "RequestEffect";
        QuestLabel(detail, promised || pledge ? L("當月履約僅好感 +2。次月起履約好感 +10、忠誠 +5。失信好感 −15、忠誠 −5。結果影響信任。承諾本身不派令或扣款。",
            "Same month: +2 affection only. Later: +10 affection, +5 loyalty. Broken: −15, −5. Results affect trust. No orders or costs on pledge.") :
            L("對君主好感　准許 +2　婉拒 −1　逾期或撤回不變",
            "Affection toward ruler · Approve +2, decline −1. No change on expiry or withdrawal."), 16);
        var feedback = QuestLabel(detail, "", 17, "ff967b");
        var actions = new HBoxContainer();
        card.AddChild(actions);
        void Answer(RequestStatus answer)
        {
            if (_commandResolver == null || _turnManager?.World != w || !actions.IsInsideTree()) return;
            if (answer == RequestStatus.Approved && sortie)
            {
                if (city != null && OfficerRequests.CanPrepare(w, r) && OpenCommandForms().Count == 0)
                {
                    _mapController?.FocusCityById(city.Id);
                    bool opened = false;
                    SwitchCommand(OnAttackPressed, () => opened = _militaryUiController?.OpenRequestedAttack(r) == true);
                    if (opened) { CloseQuests(); return; }
                }
                feedback.Text = L("請先關閉其他命令，並確認武將可行動及路線有效。",
                    "Close other orders and check officer and route availability.");
                return;
            }
            if (answer == RequestStatus.Approved && r.Kind == OfficerRequestKind.Reinforce && city != null &&
                !OfficerRequests.CanSupplyRelief(w, city))
            {
                feedback.Text = L("扣除已排調運後，步兵、留守兵力或糧食不足。", "Insufficient infantry, garrison or grain after scheduled transfers.");
                return;
            }
            if (!OfficerRequests.Respond(w, player, r, answer, _commandResolver, out var result))
            {
                if (!OfficerRequests.Open(r)) { OpenQuests(row.Id, "request_history"); return; }
                feedback.Text = result?.Message ?? (cost > funds ? L("可用庫金不足。", "Insufficient available gold.") : L("目前無法答覆，請檢查武將行動、君主及城市狀態。",
                    "Cannot respond. Check officer availability, ruler and city."));
                return;
            }
            AddLog(row.Title + " · " + RequestLabel(r.Status, zh), true);
            RefreshSelectedCity();
            OpenQuests(row.Id, r.Status == RequestStatus.Promised ? "promises" : OfficerRequests.Open(r) ? "requests" : "request_history");
        }
        if (pledge)
        {
            QuestButton(actions, "PromiseConfirm", L("確認承諾", "Confirm promise"), () => Answer(RequestStatus.Promised), true);
            QuestButton(actions, "PromiseBack", t.T("ui.cancel"), () => OpenQuests(row.Id, filter));
            return;
        }
        if (OfficerRequests.WaitingForOrder(w, r))
        {
            QuestLabel(actions, L("已排程，待月結履約。", "Scheduled. Awaiting settlement."), 17);
            return;
        }
        if (confirm)
        {
            QuestButton(actions, "RequestConfirm", promised ? L("確認履行", "Confirm action") : L("確認准許", "Confirm approval"), () => Answer(RequestStatus.Approved), true);
            QuestButton(actions, "RequestBack", t.T("ui.cancel"), () => OpenQuests(row.Id, filter));
            return;
        }
        if (sortie)
            QuestButton(actions, "RequestDeploy", L("出兵編成", "Deploy"), () => Answer(RequestStatus.Approved), true);
        else QuestButton(actions, "RequestApprove", promised ? L("履行承諾", "Fulfill") : L("准許", "Approve"), () => OpenQuests(row.Id, filter, true), true);
        if (!promised) QuestButton(actions, "RequestPromise", L("承諾", "Promise"), () => OpenQuests(row.Id, filter, pledge: true));
        if (r.Status == RequestStatus.Pending && QuestRules.Date(w) < r.Deadline)
            QuestButton(actions, "RequestDefer", L("下月再議", "Defer"), () => Answer(RequestStatus.Deferred));
        if (!promised) QuestButton(actions, "RequestDecline", L("婉拒", "Decline"), () => Answer(RequestStatus.Declined));
        if (city != null) QuestButton(actions, "QuestLocate", t.T("quest.locate"), () =>
        {
            CloseQuests();
            _mapController?.FocusCityById(city.Id);
        });
    }
}
