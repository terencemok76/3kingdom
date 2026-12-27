using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private void ShowSimulation(Control panel, WorldState preview, LocalizationService t, WorldRepository repo,
        string path, int faction, bool dirty, System.Action back)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var form = Add(panel, new VBoxContainer { Name = "Simulation" });
        form.AddThemeConstantOverride("separation", 12);
        var header = Row(form);
        LabelOf(header, L("流程模擬", "Simulation"), 26);
        var date = LabelOf(header, "", 24);
        date.Name = "SimDate";
        var player = Picker(header, "SimPlayer");
        foreach (var f in preview.Factions.Where(f => f.RulerOfficerId > 0 && preview.Cities.Any(c => c.OwnerFactionId == f.Id)))
            player.AddItem(t.GetFactionName(preview, f.Id), f.Id);
        player.Select(Math.Max(0, player.GetItemIndex(faction)));
        var reset = Action(header, "SimReset", L("重新開始", "Restart"));
        var next = Action(header, "SimNext", L("下個月", "Next month"));
        var skip = Action(header, "SimSkip", L("下個進展", "Next change"));
        skip.TooltipText = L("最多推進 120 個月。若有待決事件或詔書，請先回覆或手動推進月份。",
            "Up to 120 months. Resolve pending decisions first or advance one month manually.");
        var audit = Action(header, "SimAudit", L("關聯檢查", "Check links"));
        var close = Action(header, "SimBack", L("返回編輯器", "Back to editor"));
        close.Pressed += () => { form.Hide(); form.QueueFree(); back(); };
        var note = LabelOf(form, (dirty ? L("有未儲存修改。", "Unsaved changes. ") : "") +
            L("只使用已儲存資料。切換勢力會重設模擬。推進月份會結算任務及朝廷收支，略過一般經濟與戰爭 AI。",
              "Saved data only. Changing faction resets the simulation. Monthly steps settle quests and court finances without general economy or battle AI."), 17);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Add(form, new HSeparator());
        var summary = LabelOf(form, "", 19);
        summary.Name = "SimSummary";
        summary.ClipText = true;
        var body = Row(form);
        body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var left = Add(body, new VBoxContainer { CustomMinimumSize = new(400, 0) });
        LabelOf(left, L("本月事件、詔書與任務", "Events, edicts and quests"), 21);
        var list = Add(left, new ItemList { Name = "SimList", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            FixedColumnWidth = 375, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis });
        list.AddThemeFontSizeOverride("font_size", 18);
        list.AddThemeConstantOverride("v_separation", 12);
        var right = Add(body, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        RichTextLabel Output(Control parent, string name)
        {
            var field = Add(parent, new RichTextLabel { Name = name, SizeFlagsVertical = Control.SizeFlags.ExpandFill });
            field.AddThemeFontSizeOverride("normal_font_size", 19);
            field.AddThemeConstantOverride("line_separation", 6);
            return field;
        }
        var heading = Row(right);
        var caption = LabelOf(heading, "", 22);
        caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var play = Action(heading, "SimDialogue", L("演出對話", "Play dialogue"));
        System.Action? dialogue = null;
        play.Pressed += () => dialogue?.Invoke();
        caption.ClipText = true;
        var detail = Output(right, "SimDetail");
        var rollRow = Row(right);
        LabelOf(rollRow, L("測試點數 1–100（0 自動）", "Test roll 1–100 (0 automatic)"));
        var roll = Number(rollRow, "SimRoll", 0, 100);
        var ticketLabel = LabelOf(rollRow, L("組內點數", "Group roll"));
        var ticket = Number(rollRow, "SimWeight", 0, StoryWeights.Maximum * (StoryWeights.Limit + 1));
        var actions = Row(right);
        var accept = Action(actions, "SimAccept", "");
        var reject = Action(actions, "SimReject", "");
        var options = Picker(actions, "SimChoices");
        var choose = Action(actions, "SimChoose", L("選擇", "Choose"));
        System.Action? selectOption = null;
        Add(right, new HSeparator());
        LabelOf(right, L("模擬紀錄　最近的結果在上方", "History    Latest first"), 19);
        var history = Output(right, "SimLog");
        Add(form, new HSeparator());
        var inputs = Row(form);
        LabelOf(inputs, L("測試數值", "Test values"));
        var city = Picker(inputs, "SimCity");
        foreach (var c in preview.Cities) city.AddItem(t.GetCityName(c), c.Id);
        var person = Picker(inputs, "SimOfficer");
        foreach (var o in preview.Officers.Where(o => o.Id > 0).OrderBy(o => t.GetOfficerName(o)))
            person.AddItem($"{t.GetOfficerName(o)}  #{o.Id}", o.Id);
        person.Hide();
        var heir = Picker(inputs, "SimSuccessor");
        heir.Hide();
        var stat = Picker(inputs, "SimStat");
        var fields = Enum.GetValues<StoryEventPolicy.Stat>();
        foreach (var field in fields) stat.AddItem(StoryEventPolicy.Label(field, zh));
        stat.AddItem(L("御倉存糧", "Imperial grain"));
        var keys = StoryStateRules.Keys();
        foreach (var key in keys)
            stat.AddItem((key.Flag ? L("旗標 0/1　", "Flag 0/1    ") : L("變數　", "Variable    ")) + key.Key);
        int successionIndex = stat.ItemCount;
        stat.AddItem(L("君主更替", "Change ruler"));
        int loyaltyIndex = stat.ItemCount;
        stat.AddItem(L("武將忠誠", "Officer loyalty"));
        var value = Number(inputs, "SimValue", 0, 100);
        value.CustomMinimumSize = new(170, 40);
        var apply = Action(inputs, "SimApply", L("套用至模擬", "Apply to test"));
        var results = Output(form, "SimReport");
        results.Hide();
        var sim = new StorySimulation(repo, path, player.GetSelectedId(), t);
        var rows = new List<System.Action>();
        System.Action? yes = null, no = null;
        void ReadValue()
        {
            person.Visible = stat.Selected == loyaltyIndex;
            heir.Visible = stat.Selected == successionIndex;
            city.Visible = !person.Visible && !heir.Visible;
            value.Visible = !heir.Visible;
            apply.Disabled = false;
            if (heir.Visible)
            {
                int selectedId = heir.GetSelectedId();
                heir.Clear();
                var factionData = sim.World.GetFaction(sim.Player)!;
                foreach (var id in factionData.OfficerIds)
                    if (id != factionData.RulerOfficerId && sim.World.GetOfficer(id) is { CaptiveFactionId: <= 0, CityId: > 0 } candidate &&
                        candidate.IsAliveIn(sim.World.Year) && !BattleCampaignService.IsOfficerCommitted(sim.World, id))
                        heir.AddItem(t.GetOfficerName(candidate) + $"  #{id}", id);
                apply.Disabled = heir.ItemCount == 0;
                if (!apply.Disabled) heir.Select(Math.Max(0, heir.GetItemIndex(selectedId)));
                return;
            }
            if (person.Visible)
            {
                value.MinValue = 0;
                value.MaxValue = 100;
                value.Value = sim.World.GetOfficer(person.GetSelectedId())?.Loyalty ?? 0;
                return;
            }
            bool grain = stat.Selected == fields.Length;
            if (stat.Selected > fields.Length)
            {
                var key = keys[stat.Selected - fields.Length - 1];
                city.Disabled = true;
                value.MinValue = key.Flag ? 0 : int.MinValue;
                value.MaxValue = key.Flag ? 1 : int.MaxValue;
                value.Value = key.Flag ? sim.World.StoryFlags.Contains(key.Key) ? 1 : 0 :
                    sim.World.StoryVariables.GetValueOrDefault(key.Key);
                return;
            }
            value.MinValue = 0;
            city.Disabled = grain;
            value.MaxValue = grain ? 1000000 : Math.Min(10000000, StoryEventPolicy.Maximum(fields[stat.Selected]));
            value.Value = grain ? sim.World.ImperialCourt?.Granary ?? 0 :
                StoryEventPolicy.Read(sim.World.GetCity(city.GetSelectedId())!, fields[stat.Selected]);
        }
        void Show(int index)
        {
            yes = no = null;
            options.Clear();
            selectOption = null;
            rollRow.Hide();
            play.Hide();
            dialogue = null;
            caption.Text = detail.Text = "";
            if (index >= 0 && index < rows.Count)
            {
                list.Select(index);
                rows[index]();
            }
            accept.Visible = yes != null;
            reject.Visible = no != null;
            options.Visible = choose.Visible = options.ItemCount > 0;
            choose.Disabled = options.Selected < 0;
            detail.ScrollToLine(0);
            ReadValue();
        }
        void FocusCity(int id)
        {
            int index = city.GetItemIndex(id);
            if (index >= 0) city.Select(index);
        }
        string When(int n) => $"{n / 12}.{n % 12 + 1:00}";
        void Refresh(string? selected = null)
        {
            var w = sim.World;
            date.Text = sim.Date;
            skip.Disabled = sim.AwaitingDecision;
            var standing = ImperialCourtRules.Standing(w, sim.Player);
            int score = QuestAchievements.Score(w, sim.Player);
            int prestige = QuestAchievements.Prestige(w, w.GetFaction(sim.Player)!.RulerOfficerId);
            summary.Text = L($"好感 {standing?.Favor}　　功績 {standing?.Merit}　　任務積分 {score}　　聲望變動 {prestige}　　御倉 {w.ImperialCourt?.Granary}",
                $"Favor {standing?.Favor}      Merit {standing?.Merit}      Quest score {score}      Prestige change {prestige}      Court grain {w.ImperialCourt?.Granary}");
            list.Clear();
            rows.Clear();
            int start = 0;
            void AddRow(string id, string title, System.Action draw)
            {
                int index = list.AddItem(title);
                list.SetItemMetadata(index, id);
                list.SetItemTooltip(index, title + "    " + id);
                if (id == selected) start = index;
                rows.Add(draw);
            }
            foreach (var d in sim.Due.OrderBy(d => sim.Entry(d.Key.EventId)?.Status != StoryEventStatus.Pending)
                .ThenByDescending(d => d.Group?.Priority ?? 0))
            {
                string id = d.Key.EventId;
                var e = sim.Current(id);
                string state = e?.Status switch
                {
                    StoryEventStatus.Pending => L("待決", "Pending"),
                    StoryEventStatus.Accepted => (e.ChoiceTitle(zh) ?? L("接受", "Accepted")) +
                        (e.ResultTitle(zh) is { } result ? " · " + result :
                            e.OutcomeSuccess == null ? "" : e.OutcomeSuccess == true ? L(" · 成功", " · Success") : L(" · 失敗", " · Failure")),
                    StoryEventStatus.Declined => L("拒絕", "Declined"),
                    _ => L("未觸發", "Blocked")
                };
                if (e == null && w.StoryTimers.TryGetValue(id, out var timer))
                    state = L("預定 ", "Due ") + StorySchedule.Stamp(timer.Due);
                else if (e == null && d.Schedule != null && sim.Entry(id) is { } last &&
                    QuestRules.Date(w) < StorySchedule.Date(last) + d.Schedule.Interval)
                    state = L("間隔中", "Cooldown");
                if (e == null && d.Group is { Named: true } group)
                {
                    var s = group.Status(w, d.Key.FactionId);
                    if (s.Winner != null && s.Winner != id) state = L("互斥鎖定", "Excluded");
                    else if (s.Limit > 0 && s.Used >= s.Limit) state = L("群組已額滿", "Quota full");
                }
                string title = t.T("story." + id) + (e?.Occurrence > 1 ? $"    #{e.Occurrence}" : "");
                AddRow(id, state + "    " + title, () =>
                {
                    caption.Text = title + "    ·    " + id;
                    var binding = e ?? d.Targets?.Bind(w, d.Key, d.Conditions);
                    int actualCity = binding?.CityId ?? d.Key.CityId;
                    FocusCity(actualCity);
                    if (w.GetCity(actualCity) is not { } town) { detail.Text = L("缺少城市", "Missing city"); return; }
                    var lines = new List<string> { t.GetCityName(town) + "    " + StoryEventPolicy.Describe(d.Conditions, zh) };
                    if (d.Targets != null)
                    {
                        lines.Add(d.Targets.Describe(zh));
                        lines.Add(binding == null ? L("沒有符合條件的對象", "No matching target") :
                            StoryTargets.Summary(w, binding, t, e == null || e.Status == StoryEventStatus.Pending ? d.Targets : null));
                    }
                    if (d.Group is { } g)
                    {
                        lines.Add(g.Describe(zh));
                        if (g.Named)
                        {
                            var s = g.Status(w, d.Key.FactionId);
                            lines.Add(L("本月已發出 ", "Issued this month ") + s.Used + " / " + (s.Limit == 0 ? "∞" : s.Limit.ToString()));
                            if (s.Winner != null) lines.Add(L("整局鎖定 ", "Exclusive winner ") + t.T("story." + s.Winner));
                        }
                    }
                    if (d.State != null) lines.Add(d.State.Describe(zh, w, binding));
                    foreach (int officerId in StoryStateRules.For(d).SelectMany(s => s.Officers).Distinct())
                        if (w.GetOfficer(officerId) is { } o)
                        {
                            string type = StoryContent.Current.Rules.OfficerDecisions is { } policy ?
                                OfficerDecisions.Label(policy.Resolve(o).Type, zh) : "";
                            lines.Add(t.GetOfficerName(o) + $" #{o.Id}  {type}  " +
                                L($"忠誠 {o.Loyalty}　離心 {o.DiscontentMonths} 月", $"Loyalty {o.Loyalty}    Wavering {o.DiscontentMonths} mo."));
                        }
                    foreach (var pair in StoryStateRules.For(d).SelectMany(s => s.Pairs).Distinct())
                        lines.Add(pair.Describe(w, t));
                    if (d.Schedule is { } schedule)
                    {
                        lines.Add(schedule.Describe(zh));
                        if (sim.Entry(id) is { } prior && schedule.More(prior))
                        {
                            int earliest = StorySchedule.Date(prior) + schedule.Interval;
                            int now = QuestRules.Date(w);
                            if (earliest < now) earliest = schedule.Dynamic ? now :
                                earliest + (now - earliest + schedule.Interval - 1) / schedule.Interval * schedule.Interval;
                            if (schedule.Window == 0 || earliest < StorySchedule.Date(d.Key) + schedule.Window)
                                lines.Add(L("下次最早月份 ", "Earliest next month ") + StorySchedule.Stamp(earliest));
                        }
                    }
                    if (d.Parent != null)
                    {
                        var decision = StoryEventRules.Decision(w, d.Parent);
                        string actual = decision?.Status switch
                        {
                            StoryEventStatus.Accepted => decision.ChoiceTitle(zh) ?? L("已接受", "Accepted"),
                            StoryEventStatus.Declined => L("已拒絕", "Declined"),
                            _ => L("未決定", "No decision")
                        };
                        if (decision?.ResultTitle(zh) is { } outcome) actual += " · " + outcome;
                        else if (decision?.OutcomeSuccess is bool won)
                            actual += won ? L(" · 成功", " · Success") : L(" · 失敗", " · Failure");
                        if (d.RequiredQuest != null && sim.Tasks.FirstOrDefault(q => q.Id == d.RequiredQuest) is { } task)
                            actual += "    " + sim.Name(task) + " " + t.T("quest." + task.Status);
                        lines.Add(d.Parent + " → " + StoryDiagnostics.Branch(d, zh) + L("　實際　", "    Actual    ") + actual);
                    }
                    if (town.OwnerFactionId != sim.Player) lines.Add(L("城市歸屬不符", "City owner mismatch"));
                    int actingRuler = StoryEventRules.Follows(d.Key) ? StoryRules.CurrentRuler(w, sim.Player, d.Key.RulerId) : d.Key.RulerId;
                    if (w.GetFaction(sim.Player)?.RulerOfficerId != actingRuler ||
                        w.GetOfficer(actingRuler)?.IsAliveIn(w.Year) != true) lines.Add(L("君主條件不符", "Ruler mismatch"));
                    else if (actingRuler != d.Key.RulerId)
                        lines.Add(L("繼任君主　", "Successor    ") + t.GetOfficerName(w.GetOfficer(actingRuler)!));
                    if (d.Conditions?.Matches(town) == false) lines.Add(L("城市條件不符", "City conditions unmet"));
                    foreach (var reply in e?.Replies ?? []) lines.Add($"#{reply.Line}  →  {reply.Label}");
                    if (e?.Status == StoryEventStatus.Pending && StoryEventRules.Offer(w, e) is { } terms)
                    {
                        if (!e.DialogueSeen && StoryDialogue.Build(w, e, t) is { Start: not null } scene)
                        {
                            play.Show();
                            dialogue = () =>
                            {
                                panel.Hide();
                                var stage = Add(_root!, new StoryStage());
                                stage.Present(scene, t, title, BuildOfficerPortraitTexture, () =>
                                {
                                    panel.Show();
                                    sim.PlayDialogue(e, stage.Conversation!, (int)roll.Value, (int)ticket.Value);
                                    Refresh(Selection());
                                });
                            };
                        }
                        try { lines.Add(StoryDialogue.DecisionText(t, id, t.GetOfficerName(w.GetOfficer(e.RulerId)!), town, w, e)); }
                        catch (FormatException) { lines.Add(L("事件文字格式錯誤", "Invalid event formatting")); }
                        lines.Add(StoryEventPolicy.Describe(terms, zh));
                        rollRow.Visible = d.Odds != null || StoryEventRules.Options(id).Any(o => o.Odds != null);
                        if (d.Odds != null) lines.Add(d.Odds.Preview(town, zh));
                        ticketLabel.Visible = ticket.Visible = d.Odds?.Weights != null ||
                            StoryEventRules.Options(id).Any(o => o.Odds?.Weights != null);
                        if (d.Odds?.Weights is { } weights) lines.Add(weights.Describe(d.Odds.Chance(town), zh, town));
                        if (StoryEventRules.CanPay(town, terms, d.Odds, d.State, d.Targets)) yes = () => sim.Decide(e, true,
                            roll: (int)roll.Value, weight: (int)ticket.Value);
                        else lines.Add(L("資源不足或效果已達上限", "Insufficient resources or effect capped"));
                        no = () => sim.Decide(e, false);
                        var plan = StoryEventRules.Plan(w, e, out var route);
                        if (StoryContent.Current.Events.FirstOrDefault(item => item.Id == id)?.MainAi is { } mainAi)
                        {
                            var limits = StoryEventRules.MainThresholds(w, e, mainAi);
                            lines.Add(L("主選項　", "Main choice    ") + mainAi.Describe(w, e, t));
                            if (terms.Loyalty > 0) lines.Add(L($"民忠門檻 < {limits.Loyalty}", $"Loyalty threshold < {limits.Loyalty}"));
                            if (terms.Defense > 0) lines.Add(L($"城防門檻 < {limits.Defense}", $"Defense threshold < {limits.Defense}"));
                        }
                        if (route != null)
                            foreach (var reply in route.Replies)
                            {
                                lines.Add($"AI  #{reply.Line} → {reply.Label}");
                                if (route.DescribePreference(reply, t) is { } score) lines.Add(score);
                            }
                        var available = StoryEventRules.AvailableOptions(w, e);
                        string decisionName = !plan.Accept ? L("拒絕", "Decline") :
                            available.FirstOrDefault(c => c.Id == plan.Choice)?.Title(zh) ?? L("接受主選項", "Accept");
                        lines.Add(L("AI 預計選擇　", "AI prediction    ") + decisionName);
                        int first = -1;
                        foreach (var c in available)
                        {
                            lines.Add(StoryEventRules.Preview(w, e, c, zh, out bool enabled));
                            if (c.Ai != null) lines.Add(c.Ai.Describe(route?.State ?? w, e, t));
                            if (c.State != null) lines.Add(c.State.Describe(zh, w, e));
                            if (c.Odds?.Weights is { } group) lines.Add(group.Describe(c.Odds.Chance(town), zh, town));
                            int index = options.ItemCount;
                            options.AddItem(c.Title(zh));
                            options.SetItemMetadata(index, c.Id);
                            options.SetItemDisabled(index, !enabled);
                            if (enabled && first < 0) first = index;
                        }
                        options.Select(first);
                        selectOption = () => sim.Decide(e, true, options.GetItemMetadata(options.Selected).AsString(),
                            (int)roll.Value, (int)ticket.Value);
                        accept.Text = L("接受事件", "Accept");
                        reject.Text = L("拒絕事件", "Decline");
                    }
                    else lines.Add(e?.OutcomeSuccess != null ? StoryEventPolicy.Recorded(e, zh) : state);
                    foreach (var child in StoryEventRules.Events.Where(x => x.Parent == id))
                        lines.Add($"{StoryDiagnostics.Branch(child, zh)} → {child.Key.Year}.{child.Key.Month:00}  {t.T("story." + child.Key.EventId)}");
                    detail.Text = string.Join("\n", lines);
                });
            }
            foreach (var e in sim.Orders.Where(e => e.Status == EdictStatus.Pending))
            {
                string title = EdictWorkshop.Title(t, e);
                AddRow(e.Id, L("待奉詔　", "Edict    ") + title, () =>
                {
                    caption.Text = title + "    ·    " + e.Id;
                    FocusCity(e.CityId);
                    detail.Text = L("回覆期限　", "Reply by    ") + When(e.ReplyBy) + "\n" + EdictWorkshop.Objective(t, e) + "\n" +
                        (e.Design is { } terms ? EdictWorkshop.Effects(terms, zh, e.ScoreReward, e.PrestigeReward) : t.T("edict.effects"));
                    if (!EdictRules.CanReply(w, e)) return;
                    accept.Text = t.T("edict.accept");
                    reject.Text = t.T("edict.decline");
                    yes = () => sim.Reply(e, true);
                    no = () => sim.Reply(e, false);
                });
            }
            foreach (var q in sim.Tasks.OrderBy(q => q.Status switch { QuestStatus.Active => 0, QuestStatus.Available => 1, _ => 2 }))
            {
                AddRow(q.Id, t.T("quest." + q.Status) + "    " + sim.Name(q), () =>
                {
                    FocusCity(q.CityId);
                    caption.Text = sim.Name(q) + "    ·    " + q.Id;
                    var spec = QuestRules.Spec(q.Id);
                    var order = EdictRules.Find(w, sim.Player, q.Id);
                    string place = w.GetCity(q.CityId) is { } c ? t.GetCityName(c) : "";
                    detail.Text = place + "    " + t.T("quest." + q.Status) + "    " + q.Current + " / " + q.Goal +
                        (q.Deadline > 0 ? "    " + t.Format("quest.due", q.Deadline / 12, q.Deadline % 12 + 1) : "") + "\n" +
                        (order == null ? t.T("quest.desc." + q.Id) : EdictWorkshop.Objective(t, order)) +
                        (spec?.Requires is { } pre ? "\n" + L("前置任務　", "Requires    ") + pre : "");
                    if (FactionMissions.For(q.Id) is { } mission && w.GetOfficer(q.AssignedRulerId) is { } ruler)
                    {
                        detail.Text += "\n" + L("受命君主　", "Assigned ruler    ") + t.GetOfficerName(ruler);
                        if (q.HandoverCount > 0 && w.GetOfficer(q.OriginalRulerId) is { } firstRuler)
                            detail.Text += "\n" + t.Format("mission.inherited", t.GetOfficerName(firstRuler), q.HandoverCount);
                        if (mission.Successor && w.GetCity(q.CityId) is { } home)
                            detail.Text += "\n" + t.Format("mission.stability", home.Loyalty, home.Food, q.Current, q.Goal);
                    }
                    if (q.Status is not (QuestStatus.Available or QuestStatus.Active)) return;
                    accept.Text = q.Status == QuestStatus.Available ? L("接受任務", "Accept quest") :
                        spec?.Metric == "stability" ? L("備妥民忠與官糧", "Set loyalty and grain") : L("模擬達標", "Simulate goal");
                    yes = () => sim.Act(q, false);
                    if (order == null && q.Status == QuestStatus.Active)
                    {
                        reject.Text = L("放棄任務", "Abandon");
                        no = () => sim.Act(q, true);
                    }
                });
            }
            history.Text = sim.History;
            history.ScrollToLine(0);
            Show(start);
        }
        string? Selection() => list.GetSelectedItems() is [var i] ? list.GetItemMetadata(i).AsString() : null;
        void Reset()
        {
            sim = new StorySimulation(repo, path, player.GetSelectedId(), t);
            Refresh();
        }
        reset.Pressed += Reset;
        player.ItemSelected += _ => Reset();
        next.Pressed += () => { sim.Advance(); Refresh(); };
        skip.Pressed += () => { sim.UntilChange(); Refresh(); };
        list.ItemSelected += i => Show((int)i);
        accept.Pressed += () => { yes?.Invoke(); Refresh(Selection()); };
        choose.Pressed += () => { selectOption?.Invoke(); Refresh(Selection()); };
        reject.Pressed += () => { no?.Invoke(); Refresh(Selection()); };
        city.ItemSelected += _ => ReadValue();
        person.ItemSelected += _ => ReadValue();
        stat.ItemSelected += _ => ReadValue();
        apply.Pressed += () =>
        {
            if (stat.Selected == successionIndex) sim.ChangeRuler(heir.GetSelectedId());
            else if (stat.Selected == loyaltyIndex) sim.SetLoyalty(person.GetSelectedId(), (int)value.Value);
            else if (stat.Selected > fields.Length)
                sim.SetStoryState(keys[stat.Selected - fields.Length - 1], (int)value.Value);
            else if (stat.Selected == fields.Length) sim.SetGrain((int)value.Value);
            else sim.SetValue(city.GetSelectedId(), fields[stat.Selected], (int)value.Value);
            Refresh(Selection());
        };
        audit.Pressed += () =>
        {
            bool show = !results.Visible;
            results.Visible = show;
            body.Visible = inputs.Visible = summary.Visible = !show;
            player.Disabled = next.Disabled = reset.Disabled = show;
            skip.Disabled = show || sim.AwaitingDecision;
            audit.Text = show ? L("返回模擬", "Simulation") : L("關聯檢查", "Check links");
            if (!show) return;
            var report = StoryDiagnostics.Check(preview, t);
            results.Text = L($"錯誤 {report.Errors.Count}　提醒 {report.Warnings.Count}　關聯項目 {report.Links.Count}",
                $"Errors {report.Errors.Count}    Warnings {report.Warnings.Count}    Entries {report.Links.Count}") +
                "\n\n" + string.Join("\n", report.Errors.Select(x => "✖  " + x).Concat(report.Warnings.Select(x => "⚠  " + x))) +
                L("\n\n章節、分支、任務與詔書\n", "\n\nChapters, branches, quests and orders\n") + string.Join("\n", report.Links);
            results.ScrollToLine(0);
        };
        Refresh();
    }
}
