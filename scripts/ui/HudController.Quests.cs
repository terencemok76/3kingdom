using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private Control? _questDialog;
    internal void OpenEdicts() => OpenQuests(null, "court");
    private VBoxContainer? _questHud;
    private ScrollContainer? _trackerArea;
    private HBoxContainer? _rulerActions;
    private Texture2D? _missionIcon, _meetingIcon;

    private void LayoutTrackers()
    {
        if (_trackerArea == null || _questHud == null) return;
        _trackerArea.Visible = _questHud.Visible && _questHud.GetChildCount() > 0;
        if (!_trackerArea.Visible) return;
        var viewport = GetViewport().GetVisibleRect().Size;
        const float top = 106, width = 308, margin = 44, gap = 8;
        float x = viewport.X - margin - width, y = top, bottom = viewport.Y - margin;
        var log = _logPanelBg?.IsVisibleInTree() == true ? (Control)_logPanelBg : _logPanelHeader;
        if (log?.IsVisibleInTree() == true)
        {
            var area = log.GetRect();
            if (area.End.X > x && area.Position.X < x + width && area.End.Y > top)
            {
                float above = area.Position.Y - top - gap;
                float below = bottom - area.End.Y - gap;
                if (above >= 90) bottom = area.Position.Y - gap;
                else if (below >= 90) y = area.End.Y + gap;
                else if (area.Position.X >= width + margin + gap) x = area.Position.X - width - gap;
            }
        }
        _trackerArea.Position = new(x, y);
        _trackerArea.Size = new(width, Mathf.Min(bottom - y, _questHud.GetCombinedMinimumSize().Y));
    }

    private static Texture2D? RulerIcon(bool council)
    {
        const string hall = """
            <path fill="#efc570" d="M1 10L12 2l11 8-3 1H4zM3 19h18v2H3zM1 22h22v1H1z"/>
            <path stroke="#f7d68c" stroke-width="2.5" d="M6 12v6m6-6v6m6-6v6"/>
            """;
        const string slips = """
            <path stroke="#f1cf84" stroke-width="3" d="M4 4v16M8 3v18M12 3v18M16 3v18M20 4v16"/>
            <path stroke="#805324" stroke-width="1.4" d="M2 7h20M2 17h20"/>
            <path stroke="#93632b" d="M8 9v5m4-5v3m4-3v6"/>
            """;
        using var image = new Image();
        return image.LoadSvgFromString("<svg xmlns='http://www.w3.org/2000/svg' width='24' height='24'>" +
            (council ? hall : slips) + "</svg>") == Error.Ok ? ImageTexture.CreateFromImage(image) : null;
    }

    private Button RulerAction(Control parent, bool council, string caption, bool alert, Action click)
    {
        var button = QuestButton(parent, council ? "CouncilButton" : "QuestButton", "", click);
        button.TooltipText = caption;
        button.Icon = council ? (_meetingIcon ??= RulerIcon(true)) : (_missionIcon ??= RulerIcon(false));
        button.CustomMinimumSize = new(44, 42);
        button.IconAlignment = HorizontalAlignment.Center;
        button.ExpandIcon = true;
        button.AddThemeConstantOverride("icon_max_width", 24);
        var style = CreateMonthlyReportCardStyle();
        style.BgColor = new Color(council && alert ? "583716" : "161514");
        style.BorderColor = new Color(alert ? "ecc16a" : "976e32");
        style.SetContentMarginAll(6);
        var hover = (StyleBoxFlat)style.Duplicate();
        hover.BgColor = new Color("493d2c");
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", hover);
        button.AddThemeStyleboxOverride("normal", style);
        button.AddThemeColorOverride("font_color", new Color("f4d086"));
        if (alert && !council)
        {
            var dot = new Panel { Name = "QuestAlertDot", MouseFilter = Control.MouseFilterEnum.Ignore,
                AnchorLeft = 1, AnchorRight = 1, OffsetLeft = -13, OffsetRight = -4, OffsetTop = 4, OffsetBottom = 13 };
            var badge = new StyleBoxFlat { BgColor = new Color("ed5341") };
            badge.SetCornerRadiusAll(5);
            dot.AddThemeStyleboxOverride("panel", badge);
            button.AddChild(dot);
        }
        return button;
    }

    private static VBoxContainer Tracker(Control parent, string name, string title, bool folded, Action toggle)
    {
        var frame = CouncilFrame(parent, "151312ed", 4);
        frame.Name = name + "TrackerPanel";
        var body = new VBoxContainer();
        frame.AddChild(body);
        var header = QuestButton(body, name + "Fold", title + (folded ? "     +" : "     −"), toggle);
        header.Alignment = HorizontalAlignment.Left;
        header.CustomMinimumSize = new(0, 34);
        header.AddThemeFontSizeOverride("font_size", 15);
        return body;
    }
    private sealed record QuestRow(string Id, string Category, string Title, QuestStatus Status, int City,
        QuestProgress? Quest = null, StoryEventRecord? Story = null, string? Brief = null, OfficerRequest? Request = null);

    private static Button QuestButton(Control parent, string name, string text, Action click, bool gold = false)
    {
        var button = new Button { Name = name, Text = text, CustomMinimumSize = new(0, 40) };
        var style = CreateMonthlyReportCardStyle();
        style.BgColor = new Color(gold ? "d6bc80" : "24232a");
        style.BorderColor = new Color(gold ? "ffe2a0" : "77613f");
        var hover = (StyleBoxFlat)style.Duplicate();
        hover.BgColor = new Color(gold ? "f1d89e" : "493d2c");
        button.AddThemeStyleboxOverride("normal", style);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", hover);
        foreach (var prop in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color" })
            button.AddThemeColorOverride(prop, new Color(gold ? "21190f" : "f4dfb1"));
        parent.AddChild(button);
        button.Pressed += click;
        RegisterButtonClickSfx(button);
        return button;
    }

    private static Label QuestLabel(Control parent, string text, int size = 18, string color = "ede6d6")
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        label.AddThemeColorOverride("font_color", new Color(color));
        label.AddThemeFontSizeOverride("font_size", size);
        parent.AddChild(label);
        return label;
    }

    private void RefreshQuestHud()
    {
        if (_turnManager?.World is not { } world || _localization is not { } t) return;
        int player = _turnManager.GetPlayerFactionId();
        if (_questHud == null)
        {
            _trackerArea = new ScrollContainer { Name = "TrackerArea", FollowFocus = true,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            GetNode<Control>("Root").AddChild(_trackerArea);
            _questHud = new VBoxContainer { Name = "QuestHud", MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            _trackerArea.AddChild(_questHud);
            _questHud.AddThemeConstantOverride("separation", 5);
        }
        foreach (var child in _questHud.GetChildren()) { _questHud.RemoveChild(child); child.QueueFree(); }
        _rulerActions ??= GetNode<HBoxContainer>("Root/TopBarBg/RulerActions");
        foreach (var child in _rulerActions.GetChildren()) { _rulerActions.RemoveChild(child); child.QueueFree(); }
        QuestRules.Update(world, settle: false);
        StoryArchive.Sync(world, t);
        QuestPersonalBest.Update(QuestAchievements.Score(world, player));
        var quests = world.Quests.Where(q => q.FactionId == player && (QuestRules.Spec(q.Id) != null ||
            EdictRules.Find(world, player, q.Id)?.Design != null)).ToList();
        int count = quests.Count(q => !q.Seen && q.Status != QuestStatus.Locked) +
            world.StoryEvents.Count(e => e.FactionId == player && e.Status == StoryEventStatus.Pending);
        int pendingEdict = EdictRules.PendingCount(world, player);
        bool alerts = StoryExperience.Options(world).Alerts;
        OfficerRequests.Reconcile(world, player);
        int requests = alerts ? world.OfficerRequests.Entries.Count(r => r.FactionId == player &&
            r.Status == RequestStatus.Pending) : 0;
        count += requests;
        if (!alerts)
        {
            count = world.StoryEvents.Count(e => e.FactionId == player && e.Status == StoryEventStatus.Pending);
            pendingEdict = 0;
        }
        int help = alerts && world.GetFaction(player) is { } faction && Governance.Goal(world, faction) is { } goal
            ? AnnualMissions.Tasks(world, faction, goal).Count(NeedsIntervention) : 0;
        var launch = RulerAction(_rulerActions, false, t.T("quest.title") + (count > 0 ? $" ({count})" : ""),
            count > 0 || pendingEdict > 0 || help > 0, () => OpenQuests());
        if (help > 0)
            launch.TooltipText += t.IsTraditionalChinese ? $"\n需要君主介入 {help}" : $"\nIntervention needed · {help}";
        if (requests > 0)
            launch.TooltipText += t.IsTraditionalChinese ? $"\n武將請求 {requests}" : $"\nOfficer requests · {requests}";
        launch.TooltipText += "\n" + t.T("quest.tip") + (pendingEdict > 0 ? "\n" + t.T("edict.alert") + $" ({pendingEdict})" : "");
        AddCouncilHud(_rulerActions, _questHud, world, player, t);
        if (!alerts) return;
        var outcome = world.OfficerRequests.Entries.Where(r => r.FactionId == player && !r.PromiseResultSeen &&
            r.Status is RequestStatus.Kept or RequestStatus.Broken or RequestStatus.Released)
            .OrderByDescending(r => r.Answered).FirstOrDefault();
        if (outcome != null)
        {
            string name = world.GetOfficer(outcome.OfficerId) is { } actor ? t.GetOfficerName(actor) : $"#{outcome.OfficerId}";
            var notice = QuestButton(_questHud, "PromiseNotice", name + " · " + RequestLabel(outcome.Status, t.IsTraditionalChinese),
                () => OpenQuests($"request_{outcome.Issued}_{outcome.OfficerId}", "request_history"));
            notice.ClipText = true;
            notice.TooltipText = notice.Text;
            if (outcome.Status == RequestStatus.Broken) notice.AddThemeColorOverride("font_color", new Color("ff967b"));
        }
        var next = world.OfficerRequests.Entries.Where(r => r.FactionId == player && r.Status == RequestStatus.Promised)
            .OrderBy(r => r.PromiseDue).FirstOrDefault();
        if (next != null)
        {
            int left = next.PromiseDue - QuestRules.Date(world);
            string who = world.GetOfficer(next.OfficerId) is { } o ? t.GetOfficerName(o) : $"#{next.OfficerId}";
            var promise = QuestButton(_questHud, "PromiseTracker", t.IsTraditionalChinese
                ? $"承諾 · {who}　" + (left == 0 ? "本月到期" : $"含本月剩 {left + 1} 月")
                : $"Promise · {who} · " + (left == 0 ? "Due now" : $"{left + 1} mo. incl. this month"),
                () => OpenQuests($"request_{next.Issued}_{next.OfficerId}", "promises"));
            promise.ClipText = true;
            promise.TooltipText = promise.Text;
            if (left == 0) promise.AddThemeColorOverride("font_color", new Color("ff967b"));
        }
        if (StabilityForecast.For(world, player) is { AtRisk: true, TooLate: false } risk)
        {
            var alert = QuestButton(_questHud, "StabilityAlert", StabilityTitle(risk), () => OpenQuests(risk.Quest.Id));
            alert.ClipText = true;
            alert.TooltipText = StabilityAdvice(risk);
            alert.AddThemeColorOverride("font_color", new Color("ff967b"));
        }
        var tracked = quests.Where(q => q.Tracked).ToList();
        if (tracked.Count == 0) return;
        var tracker = Tracker(_questHud, "Quest", t.T("quest.tracker") + $"   {tracked.Count} / {QuestRules.TrackLimit}",
            world.QuestTrackerCollapsed, () =>
            {
                world.QuestTrackerCollapsed = !world.QuestTrackerCollapsed;
                RefreshQuestHud();
            });
        if (world.QuestTrackerCollapsed) return;
        foreach (var q in tracked)
        {
            string name = EdictRules.Find(world, player, q.Id) is { } pinned ? EdictWorkshop.Title(t, pinned) : t.T("quest." + DynamicEdicts.Key(q.Id));
            var item = QuestButton(tracker, "Pin_" + q.Id, name + $"   {q.Current}/{q.Goal}   " +
                t.Format("quest.left", q.Deadline - QuestRules.Date(world)), () => OpenQuests(q.Id));
            item.AddThemeFontSizeOverride("font_size", 15);
            item.ClipText = true;
            item.TooltipText = item.Text;
            if (QuestRules.Display(world, q) == QuestStatus.Urgent)
                item.AddThemeColorOverride("font_color", new Color("ff967b"));
        }
    }

    private void CloseQuests()
    {
        if (_questDialog == null) return;
        _questDialog.GetParent().RemoveChild(_questDialog);
        _questDialog.QueueFree();
        _questDialog = null;
    }

    private void OpenQuests(string? selected = null, string filter = "ruler", bool confirm = false, bool pledge = false)
    {
        if (_turnManager?.World is not { } world || _localization is not { } t ||
            (_questDialog == null && (!MapReady() || MainHudEndTurnButton?.Disabled == true))) return;
        CloseQuests();
        int player = _turnManager.GetPlayerFactionId();
        QuestRules.Update(world, settle: false);
        StoryEventRules.Pending(world, player);
        var rows = new List<QuestRow>();
        string OrderName(ImperialEdict order) => EdictWorkshop.Title(t, order) +
            (DynamicEdicts.Spec(order.Id) == null ? "" : "  ·  " + t.FormatYearMonth(order.Issued / 12, order.Issued % 12 + 1));
        foreach (var e in world.StoryEvents.Where(e => e.FactionId == player && e.StoryId == world.StoryId &&
            StoryEventRules.Events.Any(d => d.Key.EventId == e.EventId)))
            rows.Add(new(e.Occurrence == 1 ? e.EventId : $"{e.EventId}__{e.Occurrence}", "history",
                t.T("story." + e.EventId) + (e.Occurrence > 1 ? $"    #{e.Occurrence}    {e.Year}.{e.Month:00}" : ""), e.Status switch
            {
                StoryEventStatus.Accepted => e.OutcomeSuccess == false ? QuestStatus.Failed : QuestStatus.Completed,
                StoryEventStatus.Declined => QuestStatus.Abandoned,
                StoryEventStatus.Pending => QuestStatus.Pending,
                _ => QuestStatus.Expired
            }, e.CityId, Story: e));
        foreach (var order in world.ImperialCourt?.Edicts ?? new List<ImperialEdict>())
        {
            if (order.FactionId != player || order.Status is not (EdictStatus.Pending or EdictStatus.Declined or EdictStatus.Expired)) continue;
            if (world.Quests.Any(q => q.FactionId == player && q.Id == order.Id)) continue;
            rows.Add(new(order.Id, "court", OrderName(order), order.Status switch
            {
                EdictStatus.Pending => QuestStatus.Pending,
                EdictStatus.Declined => QuestStatus.Abandoned,
                _ => QuestStatus.Expired
            }, order.CityId));
        }
        foreach (var q in world.Quests.Where(q => q.FactionId == player && (DynamicEdicts.Spec(q.Id) != null || EdictWorkshop.Custom(q.Id))))
            if (EdictRules.Find(world, player, q.Id) is { } linked)
                rows.Add(new(q.Id, "court", OrderName(linked), QuestRules.Display(world, q), q.CityId, q));
        foreach (var task in QuestRules.Catalog)
        {
            var q = world.Quests.FirstOrDefault(q => q.FactionId == player && q.Id == task.Id);
            if (q != null) rows.Add(new(q.Id, task.Category, t.T("quest." + q.Id), QuestRules.Display(world, q), q.CityId, q));
        }
        if (world.GetFaction(player) is { } faction) AddAnnualRows(rows, world, faction, t);
        OfficerRequests.Reconcile(world, player);
        AddOfficerRequests(rows, world, player, t);
        var visible = rows.Where(r => filter switch
        {
            "ruler" when r.Request != null => r.Request.Status is RequestStatus.Pending or RequestStatus.Promised,
            "promises" => r.Request?.Status == RequestStatus.Promised,
            "requests" => r.Request != null && OfficerRequests.Open(r.Request),
            "request_history" => r.Request != null && !OfficerRequests.Open(r.Request),
            "ruler" => r.Category != "delegated" && (r.Category == "annual" ||
                r.Status is QuestStatus.Pending or QuestStatus.Active or QuestStatus.Urgent or QuestStatus.Available ||
                r.Id == selected || r.Quest is { Seen: false } && r.Status != QuestStatus.Locked),
            "all" => true,
            "done" => r.Status == QuestStatus.Completed,
            "closed" => r.Status is QuestStatus.Failed or QuestStatus.Abandoned or QuestStatus.Expired,
            _ => r.Category == filter
        }).OrderBy(r => r.Status switch
        {
            QuestStatus.Pending => 0, QuestStatus.Urgent => 1, QuestStatus.Active => 2,
            QuestStatus.Available => 3, QuestStatus.Locked => 4, _ => 5
        }).ToList();
        foreach (var r in visible)
            if (r.Quest != null && r.Status != QuestStatus.Locked) r.Quest.Seen = true;
        RefreshQuestHud();
        var root = _questDialog = new ColorRect { Name = "QuestDialog", Color = new Color("080910ab"),
            MouseFilter = Control.MouseFilterEnum.Stop };
        GetNode<Control>("Root").AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer { Size = new(1100, 660) };
        root.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);
        panel.AddThemeStyleboxOverride("panel", CreateMonthlyReportPanelStyle());
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 16);
        panel.AddChild(box);
        var header = new HBoxContainer();
        box.AddChild(header);
        QuestLabel(header, t.T("quest.book") + "    " + t.Format("fmt.hud_date", world.Year, world.Month), 26, "ffdc89");
        QuestButton(header, "QuestGallery", t.T("gallery.stories"), () =>
            StoryGallery.Open(root, t, world.StoryRecordings.Where(r => r.Viewer == player && r.Scenario == world.StoryId),
                id => _officerPortraitTextures.GetValueOrDefault(id), false));
        if (world.Mode == CampaignMode.Historical)
            QuestButton(header, "StorySettings", t.IsTraditionalChinese ? "劇情設定" : "Story settings", () =>
                StoryPreferencesDialog.Open(root, t, world.StoryOptions, options =>
                {
                    StoryExperience.Apply(world, options);
                    OpenQuests();
                }));
        QuestButton(header, "QuestClose", t.T("quest.close"), CloseQuests);
        var roles = new HBoxContainer();
        box.AddChild(roles);
        foreach (var (key, zh, en) in new[] { ("ruler", "君主待辦", "Ruler tasks"), ("annual", "勢力年度目標", "Annual goals"),
            ("delegated", "太守執行中", "Delegated"), ("help", "需要君主介入", "Intervention"),
            ("requests", "武將請求", "Requests"), ("promises", "君主承諾", "Promises") })
        {
            int n = rows.Count(r => r.Category == key && (r.Request == null || OfficerRequests.Open(r.Request)));
            if (key == "promises") n = rows.Count(r => r.Request?.Status == RequestStatus.Promised);
            QuestButton(roles, "Filter_" + key, (t.IsTraditionalChinese ? zh : en) +
                (key == "ruler" || n == 0 ? "" : $" ({n})"), () => OpenQuests(null, key),
                filter == key || key == "requests" && filter == "request_history")
                .SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        var tabs = new HBoxContainer();
        box.AddChild(tabs);
        foreach (var tab in new[] { "all", "history", "court", "realm", "officer", "battle", "done", "closed", "achievements" })
            QuestButton(tabs, "Filter_" + tab, t.T("quest." + tab), () => OpenQuests(null, tab), filter == tab)
                .SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        if (filter is "requests" or "request_history") RequestSettings(box, world, t, filter);
        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 22);
        box.AddChild(body);
        if (filter == "achievements")
        {
            ShowAchievements(body, world, player, t);
            return;
        }
        var current = visible.FirstOrDefault(r => r.Id == selected) ?? visible.FirstOrDefault();
        if (current == null)
        {
            if (filter == "promises")
            {
                QuestLabel(body, t.IsTraditionalChinese ? "尚無待履行的承諾。可在「武將請求」選擇「承諾」，過往結果可查「答覆紀錄」。"
                    : "No outstanding promises. Choose Promise in Requests. Past outcomes are in History.");
                return;
            }
            if (filter is "requests" or "request_history")
            {
                QuestLabel(body, RequestEmpty(world, t, filter));
                return;
            }
            QuestLabel(body, t.T(filter == "court" ? "edict.empty" : filter == "history" ? "quest.noStory" : "quest.empty"));
            return;
        }
        var scroll = new ScrollContainer { CustomMinimumSize = new(390, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(list);
        foreach (var row in visible)
        {
            var line = QuestButton(list, "Quest_" + row.Id, (row.Quest?.Tracked == true ? "★ " : "") + row.Title +
                "    ·    " + (row.Request != null ? RequestLabel(row.Request.Status, t.IsTraditionalChinese) :
                    row.Brief != null && row.Status == QuestStatus.Abandoned
                    ? t.IsTraditionalChinese ? "已免除" : "Waived" : t.T("quest." + row.Status)),
                () => OpenQuests(row.Id, filter), current == row);
            line.CustomMinimumSize = new(0, 54);
            line.ClipText = true;
            line.TooltipText = line.Text;
            if (row == current) scroll.CallDeferred(ScrollContainer.MethodName.EnsureControlVisible, line);
        }
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", CreateMonthlyReportCardStyle());
        body.AddChild(card);
        var detail = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        detail.AddThemeConstantOverride("separation", 14);
        var cardBody = new VBoxContainer();
        card.AddChild(cardBody);
        var detailScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        cardBody.AddChild(detailScroll);
        detailScroll.AddChild(detail);
        QuestLabel(detail, current.Title, 26, "ffda76");
        if (current.Request != null)
        {
            if (current.Request.Status is RequestStatus.Kept or RequestStatus.Broken or RequestStatus.Released)
            {
                current.Request.PromiseResultSeen = true;
                RefreshQuestHud();
            }
            RequestDetail(detail, cardBody, world, player, current, t, filter, confirm, pledge);
            return;
        }
        if (current.Brief != null)
        {
            QuestLabel(detail, current.Brief, 19, current.Category == "help" ? "ffb18a" : "abdac4").Name = "AnnualMissionBrief";
            return;
        }
        var city = world.GetCity(current.City);
        var edict = EdictRules.Find(world, player, current.Id);
        var route = ExpeditionOrders.For(current.Id);
        QuestLabel(detail, t.T("quest." + current.Status) + "   ·   " + t.T("quest." + current.Category) +
            (route == null ? "" : "   ·   " + t.T("chapter." + StoryRules.Expedition)) +
            (route?.Guard == null ? "" : "   ·   " + t.T("story." + StoryContent.Current.Rules.ExpeditionDecision)) +
            (city == null ? "" : "   ·   " + t.GetCityName(city)), 18,
            current.Status is QuestStatus.Urgent or QuestStatus.Failed ? "ff967b" : "a8d8bd");
        var actions = new HBoxContainer();
        void Reload() => OpenQuests(current.Id, filter);
        var source = current.Quest != null ? StoryLinks.Source(current.Id) :
            current.Story != null ? StoryEventRules.ParentOf(current.Id) ?? current.Id : null;
        if (source != null)
        {
            if (StoryLinks.Chapter(source) is { } chapter && StoryRules.Find(world, player, chapter)?.Seen == true)
                QuestLabel(detail, t.T("chapter." + chapter), 17, "e2c387");
            var chain = rows.Where(r => r.Id == source || StoryLinks.Source(r.Id) == source ||
                StoryEventRules.ParentOf(r.Id) == source).OrderBy(r => r.Id == source ? 0 : r.Quest != null ? 1 : 2).ToList();
            if (chain.Count > 1)
            {
                var links = new HBoxContainer();
                detail.AddChild(links);
                foreach (var step in chain)
                {
                    var link = QuestButton(links, "Chain_" + step.Id, step.Title,
                        () => OpenQuests(step.Id, "history"), step == current);
                    link.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                    link.ClipText = true;
                    link.TooltipText = step.Title + " · " + t.T("quest." + step.Status);
                }
            }
        }
        if (edict != null && current.Quest == null)
        {
            var emperor = world.ImperialCourt!.Emperor;
            string issuer = emperor == null ? t.T("ui.unknown") : t.IsTraditionalChinese ? emperor.NameZhHant : emperor.NameEn;
            detail.AddChild(new TextureRect
            {
                Texture = GD.Load<Texture2D>(StoryDialogue.BackgroundPath(StoryDialogue.Background.Palace)),
                CustomMinimumSize = new(0, 82), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
            });
            string bodyKey = DynamicEdicts.Spec(edict.Id) != null ? "edict." + DynamicEdicts.Key(edict.Id) :
                route == null ? "edict.body" : "edict.expedition";
            string issued = t.FormatYearMonth(edict.Issued / 12, edict.Issued % 12 + 1);
            string due = t.FormatYearMonth(edict.ReplyBy / 12, edict.ReplyBy % 12 + 1);
            string bodyText = edict.Design is { } d && EdictWorkshop.Words(d, t.IsTraditionalChinese) is { } words
                ? issuer + "    " + issued + (t.IsTraditionalChinese ? " 頒詔，請於 " + due + " 結束前答覆。" : " · Reply by " + due) + "\n" + words.Body
                : t.Format(bodyKey, issuer, issued, due);
            QuestLabel(detail, bodyText, 18, "ffdc89").Name = "EdictText";
            QuestLabel(detail, EdictWorkshop.Objective(t, edict));
            if (edict.Status == EdictStatus.Pending)
            {
                QuestLabel(detail, edict.Design is { } terms ? EdictWorkshop.Effects(terms, t.IsTraditionalChinese,
                    edict.ScoreReward, edict.PrestigeReward) : t.T("edict.effects"), 17, "a8d8bd");
                if (EdictRules.CanReply(world, edict))
                {
                    void Decide(bool accept)
                    {
                        if (EdictRules.Reply(world, edict, accept)) AddLog(EdictRules.Message(t, edict), isPlayerRelated: true);
                        Reload();
                    }
                    if (confirm)
                    {
                        var refusal = edict.Design is { } penalty ?
                            (t.IsTraditionalChinese ? $"確認拒詔（好感 {penalty.DeclinedFavor}、聲望 {penalty.DeclinedPrestige}）" :
                                $"Confirm ({penalty.DeclinedFavor} favor, {penalty.DeclinedPrestige} prestige)") : t.T("edict.confirm");
                        QuestButton(actions, "EdictConfirmDecline", refusal, () => Decide(false));
                        QuestButton(actions, "EdictCancel", t.T("ui.cancel"), Reload);
                    }
                    else
                    {
                        QuestButton(actions, "EdictAccept", t.T("edict.accept"), () => Decide(true), true);
                        QuestButton(actions, "EdictDecline", t.T("edict.decline"), () => OpenQuests(current.Id, filter, true));
                    }
                }
                else QuestLabel(detail, t.T("edict.blocked"));
            }
            else QuestLabel(detail, EdictRules.Message(t, edict), 18, "ffbd8a");
        }
        else if (current.Quest is { } taskState)
        {
            var q = taskState;
            var spec = edict?.Design is { } design ? EdictWorkshop.Task(design, q.Id) : QuestRules.Spec(q.Id)!;
            var mission = FactionMissions.For(q.Id);
            if (mission != null)
                QuestLabel(detail, (mission.Stance is { } choice ? t.Format("stance.stage", t.T("stance." + choice), mission.Stage)
                    : t.T("chapter." + mission.Chapter)) + "   ·   " +
                    (world.GetOfficer(q.AssignedRulerId) is { } assigned ? t.GetOfficerName(assigned) : t.T("ui.unknown")), 17, "e2c387");
            if (mission != null && q.HandoverCount > 0)
                QuestLabel(detail, t.Format("mission.inherited", world.GetOfficer(q.OriginalRulerId) is { } firstRuler ?
                    t.GetOfficerName(firstRuler) : t.T("ui.unknown"), q.HandoverCount), 16, "c2bdb4");
            QuestLabel(detail, edict == null ? t.T("quest.desc." + DynamicEdicts.Key(q.Id)) : EdictWorkshop.Objective(t, edict), 20);
            if (QuestWorkshop.General(spec))
            {
                QuestLabel(detail, QuestWorkshop.Objective(q.Metric ?? spec.Metric ?? q.Id,
                    q.Deadline > 0 ? q.Goal - q.Baseline : spec.Target, t.IsTraditionalChinese), 17, "f4cd81");
                if (spec.Requires != null)
                    QuestLabel(detail, (t.IsTraditionalChinese ? "前置任務　" : "Requires    ") + t.T("quest." + spec.Requires), 16);
            }
            if (mission is { Stance: { } stance, Stage: 1 } && q.Status == QuestStatus.Active)
            {
                var next = RulerStanceRules.Step(stance, 2).Task;
                QuestLabel(detail, t.Format("stance.step", 2, t.T("quest." + next.Id), next.Months, next.Reward), 16, "c2bdb4");
            }
            if (mission?.Successor == true && StabilityForecast.For(world, player) is { } forecast && forecast.Quest == q)
            {
                var seat = forecast.City;
                QuestLabel(detail, t.Format("mission.stability", seat.Loyalty, seat.Food, q.Current, q.Goal), 17,
                    StabilityForecast.MeetsGoal(seat.Loyalty, seat.Food) ? "9bd39d" : "f4cd81");
                if (!confirm && forecast.Relief() != default && !world.IsBattleResolutionPhase && OpenCommandForms().Count == 0)
                    QuestButton(detail, "StabilityRelief", t.IsTraditionalChinese ? "前往任務城賑濟" : "Review relief in mission city",
                        () =>
                        {
                            if (StabilityForecast.For(world, player) is not { } live || live.Quest != q ||
                                live.Relief() == default || world.IsBattleResolutionPhase || OpenCommandForms().Count > 0) return;
                            CloseQuests();
                            _mapController?.FocusCityById(seat.Id);
                            if (_selectedCity == seat)
                                SwitchCommand(OnCivilPressed, () => _civilUiController?.ShowSuggestedRelief(live.Relief()));
                        }, true);
                QuestLabel(detail, StabilityAdvice(forecast), 16, forecast.AtRisk || forecast.TooLate ? "ffb18a" : "9bd39d");
            }
            else QuestLabel(detail, t.Format("quest.progress", q.Current, q.Goal));
            var bar = new ProgressBar { Name = "QuestProgressBar", MaxValue = Math.Max(1, q.Goal - q.Baseline),
                Value = q.Current >= q.Goal ? Math.Max(1, q.Goal - q.Baseline) : Math.Max(0, q.Current - q.Baseline),
                ShowPercentage = false, CustomMinimumSize = new(0, 12) };
            bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color("cfaf6b") });
            bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color("403e43") });
            detail.AddChild(bar);
            QuestLabel(detail, q.Deadline == 0 ? t.Format("quest.duration", QuestRules.Duration(world, spec)) :
                t.Format("quest.due", q.Deadline / 12, q.Deadline % 12 + 1) +
                (q.Status == QuestStatus.Active ? "    " + t.Format("quest.left", q.Deadline - QuestRules.Date(world)) : ""));
            var bonus = QuestAchievements.Bonus(q);
            var reward = q.Status == QuestStatus.Completed
                ? QuestAchievements.Paid(t, q.Reward, q.ScoreEarned, q.PrestigeEarned)
                : t.Format("ach.reward", q.Reward, bonus.Score, bonus.Prestige);
            if (edict != null)
                reward = edict.Status != EdictStatus.Accepted ? EdictRules.Message(t, edict) :
                    edict.Design is { } accepted ? EdictWorkshop.Effects(accepted, t.IsTraditionalChinese,
                        edict.ScoreReward, edict.PrestigeReward) : t.T("edict.reward");
            QuestLabel(detail, new string('★', QuestAchievements.Difficulty(q)) + "   " + reward, 18, "f4cd81").Name = "QuestReward";
            if (edict is { Design: null } && q.Status == QuestStatus.Active)
                QuestLabel(detail, t.T("edict.commitment"), 16, "c2bdb4");
            else if (edict == null && q.Status != QuestStatus.Locked) QuestLabel(detail, t.T(mission != null && q.Status == QuestStatus.Expired ? "stance.expired" :
                (source != null ? "chain.note." : "quest.note.") + q.Status), 16, "c2bdb4");
            if (q.Status == QuestStatus.Available)
                QuestButton(actions, "QuestAccept", t.T("quest.accept"), () => { QuestRules.Accept(world, q); Reload(); }, true);
            if (q.Status == QuestStatus.Active)
            {
                if (confirm)
                {
                    QuestButton(actions, "ConfirmAbandon", t.T("quest.confirm"), () => { QuestRules.Abandon(world, q); Reload(); }, true);
                    QuestButton(actions, "CancelAbandon", t.T("ui.cancel"), Reload);
                }
                else
                {
                    bool full = !q.Tracked && rows.Count(r => r.Quest?.Tracked == true) >= QuestRules.TrackLimit;
                    QuestButton(actions, "QuestTrack", t.T(full ? "quest.full" : q.Tracked ? "quest.untrack" : "quest.track"),
                        () => { QuestRules.ToggleTrack(world, q); Reload(); }, true).Disabled = full;
                    if (edict == null)
                        QuestButton(actions, "QuestAbandon", t.T("quest.abandon"), () => OpenQuests(q.Id, filter, true));
                }
            }
        }
        else if (current.Story is { } story && city != null)
        {
            QuestLabel(detail, t.Format("fmt.hud_date", story.Year, story.Month));
            foreach (var reply in story.Replies ?? []) QuestLabel(detail, $"#{reply.Line}  →  {reply.Label}");
            if (story.SourceCityId != null) QuestLabel(detail, StoryTargets.Summary(world, story, t,
                story.Status == StoryEventStatus.Pending ? StoryEventRules.TargetsFor(story.EventId) : null));
            if (StoryEventRules.Offer(world, story) is { } offer)
            {
                QuestLabel(detail, StoryDialogue.DecisionText(t, story.EventId, t.GetOfficerName(world.GetOfficer(story.RulerId)!), city, world, story));
                QuestLabel(detail, StoryEventPolicy.Describe(offer, t.IsTraditionalChinese));
                if (StoryEventRules.OddsFor(story.EventId) is { } odds)
                {
                    QuestLabel(detail, odds.Preview(city, t.IsTraditionalChinese));
                    if (odds.Weights != null) QuestLabel(detail, odds.Weights.Describe(odds.Chance(city), t.IsTraditionalChinese, city));
                }
                foreach (var option in StoryEventRules.AvailableOptions(world, story))
                {
                    QuestLabel(detail, StoryEventRules.Preview(world, story, option, t.IsTraditionalChinese, out _));
                    if (option.Odds?.Weights is { } weights)
                        QuestLabel(detail, weights.Describe(option.Odds.Chance(city), t.IsTraditionalChinese, city));
                }
                QuestLabel(detail, t.T("quest.decideHint"));
                QuestLabel(detail, StoryBranchHint(story), 16, "f4cd81");
                QuestButton(actions, "QuestDecide", t.T("quest.decide"), () =>
                {
                    CloseQuests();
                    _deferredStory = null;
                    TryShowStoryEvent();
                }, true);
            }
            else QuestLabel(detail, story.Status == StoryEventStatus.Accepted ?
                StoryEventPolicy.Recorded(story, t.IsTraditionalChinese) :
                t.T(story.Status == StoryEventStatus.Pending ? "quest.succession" : "quest.noCost"));
            if (StoryExperience.Options(world).Requests && story.Status == StoryEventStatus.Declined && StoryLinks.Tasks(story.EventId).Length > 0 &&
                QuestRules.Date(world) == story.Year * 12 + story.Month - 1)
                QuestLabel(detail, t.T("chain.declined"), 16, "f4cd81");
        }
        detail.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        cardBody.AddChild(actions);
        if (city != null && !confirm && (_selectedCity == city || OpenCommandForms().Count == 0))
            QuestButton(actions, "QuestLocate", t.T("quest.locate"), () => { CloseQuests(); _mapController?.FocusCityById(city.Id); });
    }
}
