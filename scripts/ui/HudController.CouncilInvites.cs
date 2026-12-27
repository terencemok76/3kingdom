using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static string AttendanceText(CouncilSeat seat, bool zh) => seat.Attendance switch
    {
        CouncilAttendance.Present => zh ? "親自出席" : "At court",
        CouncilAttendance.Travel => zh ? "赴會" : "Visiting",
        _ => zh ? "書面奏議" : "Memorial"
    };

    private static string AttendanceReason(CouncilSeat seat, bool zh) => seat.Reason switch
    {
        CouncilAbsence.GuardDuty => zh ? "留守任城" : "Guarding the city",
        CouncilAbsence.Distance => zh ? "路途遙遠" : "Long journey",
        CouncilAbsence.NoRoute => zh ? "無己方通路，遙呈奏議" : "No friendly route",
        CouncilAbsence.RoadRisk => zh ? "沿途有險" : "Unsafe roads",
        CouncilAbsence.FloorLimit => zh ? "本次發言席已滿" : "Speaking seats filled",
        _ => ""
    };

    private static string SeatTitle(CouncilSeat seat, LocalizationService t, bool compact = false)
    {
        bool zh = t.IsTraditionalChinese;
        if (seat.Kind == CouncilSeatKind.Appointed) return t.GetAppointmentName(seat.Role);
        if (seat.Kind == CouncilSeatKind.Representative) return zh ? "地方代表" : "Local delegate";
        string prefix = seat.Kind == CouncilSeatKind.Summoned ? zh ? "欽點" : "Chosen" : zh ? "列席" : "Guest";
        return (compact && seat.Kind == CouncilSeatKind.Adviser ? "" : prefix + "·") + (seat.Role switch
        {
            OfficerAppointmentRules.Chancellor => zh ? "內政" : "Civil",
            OfficerAppointmentRules.ChiefStrategist => zh ? "軍略" : "Strategy",
            _ => zh ? "統兵" : "Military"
        });
    }

    private static void ShowCouncilInvites(PanelContainer panel, Control layout, WorldState w, FactionData f,
        AnnualCouncil.Session session, LocalizationService t, Action<AnnualCouncil.Session> apply)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string chinese, string english) => zh ? chinese : english;
        layout.Hide();
        var page = new VBoxContainer { Name = "CouncilInvitations" };
        panel.AddChild(page);
        page.AddThemeConstantOverride("separation", 10);
        QuestLabel(page, L("君主指定邀請　·　全國武將", "Ruler's invitations · All officers"), 24, "ffda86");
        int limit = CouncilDelegation.FloorLimit(session.Cities.Length);
        QuestLabel(page, L($"本次最多 {limit} 人當面發言。遠地、留守、路險或席滿時改呈奏議，同樣參與表態。邀請只限本次，不調任、不消耗行動力。",
            $"Up to {limit} speakers. Remote, guarding or overflow advisers file written opinions with equal votes. Invitations last one session and cost no actions or transfers."), 16);
        var filters = new HBoxContainer();
        page.AddChild(filters);
        var city = new OptionButton { Name = "CouncilInviteCity", CustomMinimumSize = new(190, 40) };
        city.AddItem(L("全部城市", "All cities"), 0);
        foreach (var x in session.Survey) city.AddItem(t.GetCityName(x.City), x.City.Id);
        filters.AddChild(city);
        var search = new LineEdit { Name = "CouncilInviteSearch", PlaceholderText = L("搜尋武將姓名", "Search officers"),
            ClearButtonEnabled = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        filters.AddChild(search);
        var pending = session.Summoned.ToHashSet();
        var compulsory = session.Seats.Where(x => x.Kind != CouncilSeatKind.Summoned).ToDictionary(x => x.OfficerId);
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        page.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(list);
        var status = QuestLabel(page, "", 17, "abdac4");
        void Count() => status.Text = L($"原定 {compulsory.Count} 人　·　欽點 {pending.Count} 人", $"Standing {compulsory.Count} · Chosen {pending.Count}");
        Count();
        var officers = f.OfficerIds.Distinct().Where(n => n != f.RulerOfficerId).Select(w.GetOfficer)
            .OfType<OfficerData>().Where(o => o.IsAliveIn(w.Year)).OrderBy(o => compulsory.ContainsKey(o.Id))
            .ThenBy(o => o.CityId).ThenBy(o => o.Id).ToArray();
        void Populate()
        {
            foreach (var child in list.GetChildren()) { list.RemoveChild(child); child.QueueFree(); }
            scroll.ScrollVertical = 0;
            foreach (var o in officers)
            {
                string name = t.GetOfficerName(o);
                if (city.GetSelectedId() > 0 && city.GetSelectedId() != o.CityId ||
                    !name.Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                string place = w.GetCity(o.CityId) is { } c && c.OwnerFactionId == f.Id ? t.GetCityName(c) : "—";
                string info = L($"政治 {o.Politics}　智力 {o.Intelligence}　統率 {o.Leadership}",
                    $"Politics {o.Politics}   Intellect {o.Intelligence}   Leadership {o.Leadership}");
                string reason = compulsory.TryGetValue(o.Id, out var seat) ? SeatTitle(seat, t) + " · " + L("已列席", "Included") :
                    o.CaptiveFactionId > 0 || o.JailedCityId > 0 ? L("被俘或監禁", "Held captive") :
                    OfficerAvailabilityRules.IsTravelingWithLogistics(w, o.Id) ? L("運輸途中", "In transit") :
                    BattleCampaignService.IsOfficerCommitted(w, o.Id) ? L("出征中", "On campaign") :
                    !AnnualCouncil.Available(w, f, o) ? L("無法聯絡", "Unavailable") : "";
                var button = QuestButton(list, "CouncilInvite_" + o.Id, "", () => {});
                button.ToggleMode = true;
                button.Alignment = HorizontalAlignment.Left;
                button.Disabled = reason != "";
                button.ButtonPressed = pending.Contains(o.Id);
                void Update() => button.Text = (reason != "" ? reason : pending.Contains(o.Id) ?
                    L("已欽點", "Chosen") : L("邀請", "Invite")) + $"　·　{name}　　{place}　　{info}";
                Update();
                button.Toggled += on =>
                {
                    if (on) pending.Add(o.Id); else pending.Remove(o.Id);
                    Update();
                    Count();
                };
            }
            if (list.GetChildCount() == 0) QuestLabel(list, L("沒有符合條件的武將。", "No matching officers."));
        }
        city.ItemSelected += _ => Populate();
        search.TextChanged += _ => Populate();
        Populate();
        var footer = new HBoxContainer();
        page.AddChild(footer);
        void Back() { page.QueueFree(); layout.Show(); }
        QuestButton(footer, "CouncilBack", L("取消", "Cancel"), Back);
        footer.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        QuestButton(footer, "CouncilInviteConfirm", L("確認名單", "Confirm invitations"), () =>
        {
            var next = AnnualCouncil.Prepare(w, f.Id, session.Extraordinary, pending.ToArray());
            if (next == null || next.RulerId != session.RulerId || next.Year != session.Year || next.Month != session.Month ||
                !next.Cities.SequenceEqual(session.Cities) || !ReferenceEquals(next.Prior, session.Prior))
            {
                status.Text = L("局勢有變，請重新召開會議。", "Conditions changed. Reopen the council.");
                return;
            }
            Back();
            apply(next);
        }, true);
    }
}
