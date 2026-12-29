using System;
using System.Collections.Generic;
using System.Linq;
using ThreeKingdom.Data;

namespace ThreeKingdom.Core;

internal static class StoryDiagnostics
{
    internal sealed record Report(List<string> Errors, List<string> Warnings, List<string> Links);

    // Each field has an integer range minus the values excluded by NotEqual.
    internal static bool Possible(StoryEventPolicy.Conditions? conditions)
    {
        if (conditions == null) return true;
        var all = conditions.All ?? [];
        bool Satisfy(IEnumerable<StoryEventPolicy.Test> tests) => tests.GroupBy(t => t.Field).All(group =>
        {
            long min = 0, max = StoryEventPolicy.Maximum(group.Key);
            var excluded = new HashSet<int>();
            foreach (var test in group)
            {
                long v = test.Value;
                switch (test.Op)
                {
                    case StoryEventPolicy.Comparison.Below: max = Math.Min(max, v - 1); break;
                    case StoryEventPolicy.Comparison.AtMost: max = Math.Min(max, v); break;
                    case StoryEventPolicy.Comparison.Above: min = Math.Max(min, v + 1); break;
                    case StoryEventPolicy.Comparison.AtLeast: min = Math.Max(min, v); break;
                    case StoryEventPolicy.Comparison.Equal: min = Math.Max(min, v); max = Math.Min(max, v); break;
                    case StoryEventPolicy.Comparison.NotEqual: excluded.Add(test.Value); break;
                }
            }
            return max - min + 1 > excluded.Count(v => v >= min && v <= max);
        });
        return conditions.Any is { Length: > 0 } any ? any.Any(t => Satisfy(all.Append(t))) : Satisfy(all);
    }

    internal static string Branch(StoryEventRules.Definition d, bool zh) =>
        (d.ParentChoice == null ? "" : (StoryEventRules.Options(d.Parent!).FirstOrDefault(c => c.Id == d.ParentChoice)?.Title(zh) ?? d.ParentChoice) + " · ") +
        (d.Path switch
    {
        _ when d.ParentResult == StoryWeights.Normal => StoryWeights.Standard(d.Path == StoryEventRules.Branch.RollSuccess, zh),
        _ when d.ParentResult != null => StoryEventRules.OddsFor(d.Parent!, d.ParentChoice)?.Weights?.Results
            .FirstOrDefault(r => r.Id == d.ParentResult)?.Title(zh) ?? d.ParentResult,
        StoryEventRules.Branch.Accepted => zh ? "接受" : "Accepted",
        StoryEventRules.Branch.RollSuccess => zh ? "決策成功" : "Decision succeeded",
        StoryEventRules.Branch.RollFailure => zh ? "決策失敗" : "Decision failed",
        StoryEventRules.Branch.Declined => zh ? "拒絕" : "Declined",
        StoryEventRules.Branch.Success => zh ? "任務完成" : "Completed",
        StoryEventRules.Branch.Setback => zh ? "失敗或放棄" : "Failed or abandoned",
        _ => zh ? "起點" : "Start"
        });

    internal static Report Check(WorldState world, LocalizationService t)
    {
        var report = new Report(new(), new(), new());
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        void Error(string id, string message) => report.Errors.Add(id + "    " + message);
        void Warn(string id, string message) => report.Warnings.Add(id + "    " + message);
        try { StoryMods.Check(new(StoryMods.Active, "check"), t, world); }
        catch (Exception ex) { Error("JSON", ex.Message); }
        if (StoryWorkshop.LoadFailed || ChapterWorkshop.LoadFailed || EdictWorkshop.LoadFailed || QuestWorkshop.LoadFailed)
            Error("JSON", L("部分編輯資料載入失敗，目前使用回退內容。", "Workshop load failed. Fallback data is active."));
        var tracks = StoryMusic.Tracks().ToHashSet();
        void Music(string id, string file)
        {
            if (file != "" && file != "silent" && !tracks.Contains(file)) Warn(id, L("找不到配樂 ", "Missing music ") + file);
        }
        void Actor(string id, int faction, int ruler, int year, bool officer = false)
        {
            if (world.GetFaction(faction) is not { } f) Error(id, L("找不到勢力 ", "Missing faction ") + faction);
            else if (world.GetOfficer(ruler) is not { } o) Error(id, L("找不到武將 ", "Missing officer ") + ruler);
            else if ((officer ? !f.OfficerIds.Contains(ruler) : f.RulerOfficerId != ruler) || !o.IsAliveIn(year))
                Warn(id, L("開局君主或生存年份不符", "Starting ruler or lifetime mismatch"));
        }
        void CheckPairs(string id, StoryStateRules state)
        {
            foreach (int officer in state.Officers)
                if (world.GetOfficer(officer) == null) Error(id, L("條件或效果找不到武將 ", "Missing rule officer ") + officer);
            foreach (var pair in state.Pairs)
                if (!pair.Exists(world)) Error(id, L("關係找不到武將 ", "Missing officer in bond ") + pair);
        }
        void Performance(string id, StoryPerformance? performance)
        {
            if (performance == null || performance.Lines.Length == 0) return;
            var lines = performance.Lines;
            var reachable = new System.Collections.Generic.HashSet<int> { 1 };
            for (int i = 1; i <= lines.Length; i++)
            {
                var cue = lines[i - 1];
                if (cue.Bgm != null) Music(id, cue.Bgm);
                if (cue.Role == StoryRole.Officer && world.GetOfficer(cue.Officer) == null)
                    Error(id, L("演出找不到武將 ", "Missing cast officer ") + cue.Officer);
                if (!reachable.Contains(i)) { Warn(id, L("無法到達段落 ", "Unreachable line ") + i); continue; }
                if (cue.Choices != null) foreach (var jump in cue.Choices) reachable.Add(jump.To);
                else reachable.Add(cue.Next ?? i + 1);
            }
        }
        foreach (var c in StoryRules.Chapters)
        {
            Performance(c.Id, StoryDialogue.ChapterPerformance(c.Id));
            foreach (var state in StoryDialogue.ChapterPerformance(c.Id)?.States ?? []) CheckPairs(c.Id, state);
            Actor(c.Id, c.Faction, c.Speaker, c.Year, StoryContent.Current.Calendar.Any(x => x.Id == c.Id && x.Chronicle));
            if (c.RequireLandOf != 0 && world.GetFaction(c.RequireLandOf) == null)
                Error(c.Id, L("缺少領地條件勢力 ", "Missing land requirement faction ") + c.RequireLandOf);
            Music(c.Id, StoryDialogue.ChapterBgm(c.Id));
            report.Links.Add($"{c.Year}.{c.Month:00}    {c.Id}    {t.T("chapter." + c.Id)}");
        }
        foreach (var d in StoryEventRules.Events.OrderBy(d => d.Key.Year).ThenBy(d => d.Key.Month))
        {
            var e = d.Key;
            string id = e.EventId;
            Performance(id, StoryDialogue.EventPerformance(StoryWorkshop.Find(id) ?? StoryWorkshop.Default(e)));
            Actor(id, e.FactionId, e.RulerId, e.Year);
            var source = StoryContent.Current.Events.Single(x => x.Id == (StoryWorkshop.Find(id)?.Template ?? id));
            if (source.Adviser > 0 && world.GetOfficer(source.Adviser) == null)
                Error(id, L("找不到對話武將 ", "Missing adviser ") + source.Adviser);
            foreach (var language in Enum.GetValues<GameLanguage>())
            {
                string body = t.TForLanguage(language, "story." + id + ".body");
                if (body == "story." + id + ".body") Warn(id, L("缺少事件文字 ", "Missing event text ") + language);
                else if (System.Text.RegularExpressions.Regex.IsMatch(
                    System.Text.RegularExpressions.Regex.Replace(body, StoryDialogue.FieldPattern, ""), "[{}]"))
                    Error(id, L("事件文字格式錯誤 ", "Invalid event formatting ") + language);
                string script = body + string.Concat(new[] { "intro", "report", "reply" }
                    .Select(s => t.TForLanguage(language, "dialogue." + id + "." + s)));
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(script, StoryDialogue.FieldPattern))
                {
                    var slot = (d.Targets ?? new StoryTargets()).Slot(m.Length == 3 ? 1 : m.Value[1] - '0');
                    if (slot == null || m.Value[^2] is '5' or '7' && slot.Officer == StoryOfficer.None ||
                        m.Value[^2] is '6' or '8' && slot.Faction == StoryFaction.None)
                        Warn(id, L("參數缺少對象 ", "Missing target for ") + m.Value + " " + language);
                }
            }
            if (world.GetCity(e.CityId) is not { } city) Error(id, L("找不到城市 ", "Missing city ") + e.CityId);
            else if (city.OwnerFactionId != e.FactionId && (d.Targets == null || d.Targets.City == StoryCity.Fixed))
                Warn(id, L("開局城市歸屬不符", "Initial owner mismatch"));
            if (d.Targets is { } targets)
            {
                report.Links.Add(id + "    " + targets.Describe(zh));
                if (!targets.Slots.Any(s => s.UsesMemory) && targets.Bind(world, e, d.Conditions) == null)
                    Warn(id, L("開局沒有符合條件的對象", "No eligible target at scenario start"));
            }
            if (!Possible(d.Conditions)) Error(id, L("條件互相矛盾，無法觸發", "Unsatisfiable conditions"));
            foreach (var state in StoryStateRules.For(d))
            {
                report.Links.Add(id + "    " + state.Describe(zh));
                CheckPairs(id, state);
                foreach (var check in state.Checks.Where(c => !c.Event && c.Pair == null && !c.Personal))
                {
                    bool flag = check.Kind != StoryCheckKind.Variable;
                    bool writer = StoryEventRules.Events.Where(a => a.Key.Year * 12 + a.Key.Month <= e.Year * 12 + e.Month)
                        .SelectMany(StoryStateRules.For).Concat(StoryStateRules.ChapterStates()).Any(s => s.Changes?.Any(c => c.Pair == null && c.Key == check.Key &&
                            flag == (c.Action is StoryWrite.FlagOn or StoryWrite.FlagOff)) == true);
                    if (!writer) Warn(id, L("找不到設定此劇情狀態的事件　", "No writer for state    ") + check.Key);
                }
                var conditions = state.All ?? [];
                if (conditions.Any(a => a.Kind == StoryCheckKind.FlagOn &&
                    conditions.Any(b => b.Key == a.Key && b.Kind == StoryCheckKind.FlagOff)))
                    Error(id, L("同一旗標不能同時開啟及關閉。", "Conflicting flag conditions."));
            }
            foreach (var option in d.Choices ?? [])
            {
                var field = id + " / " + option.Title(zh);
                var tests = new StoryEventPolicy.Conditions([.. d.Conditions?.All ?? [], .. option.Conditions?.All ?? []],
                    option.Conditions?.Any);
                if (!Possible(tests) || d.Conditions?.Any is { Length: > 0 } any &&
                    !any.Any(test => Possible(tests with { All = [.. tests.All!, test] })))
                    Error(field, L("選項與事件條件互相矛盾", "Conflicting choice and event conditions"));
                report.Links.Add(field + string.Concat(StoryLinks.Tasks(id, option.Id).Select(q => " → " + q.Id)));
            }
            if (d.Group is { Named: true } group)
            {
                var members = group.Members(e.FactionId).ToArray();
                report.Links.Add(id + "    " + group.Describe(zh));
                if (members.Any(m => m.Group!.Exclusive) && members.Any(m => m.Key.EventId == d.Parent))
                    Warn(id, L("前置事件屬於同一整局互斥群組，將阻止本事件出現。", "Exclusive parent blocks this event."));
                if (members.Select(m => m.Group!.MonthlyLimit).Where(n => n > 0).Distinct().Count() > 1)
                    Warn(id, L("群組月上限不同，採用最小正數。", "Group uses the lowest positive monthly cap."));
            }
            if (d.Schedule is { } schedule)
            {
                report.Links.Add(id + "    " + schedule.Describe(zh));
                if (schedule.Window > 0 && schedule.Interval > 0 && schedule.Delay + schedule.Interval >= schedule.Window)
                    Warn(id, L("有效期不足以觸發第二次。", "Window ends before the second occurrence."));
            }
            if (StorySchedule.Date(e) < QuestRules.Date(world) && !(d.Schedule is { Dynamic: true } active && active.Active(world, e)))
                Warn(id, L("早於劇本開局", "Before scenario start"));
            Music(id, StoryWorkshop.Find(id)?.Bgm ?? source.Bgm);
            var chapter = StoryLinks.Chapter(id);
            var tasks = QuestRules.Catalog.Where(q => StoryLinks.Source(q.Id) == id).Select(q => q.Id);
            string route = d.Parent == null ? "" : d.Parent + " [" + Branch(d, zh) + "] → ";
            report.Links.Add($"{e.Year}.{e.Month:00}    {chapter ?? "—"}    {route}{id}" +
                string.Concat(tasks.Select(q => " → " + q)));
        }
        foreach (var q in QuestRules.Catalog.Where(QuestWorkshop.General))
            report.Links.Add((q.Requires == null ? "" : q.Requires + " → ") + q.Id + "    " + t.T("quest." + q.Id));
        foreach (var route in FactionMissions.Routes)
        {
            if (route.Faction != 0) Actor(route.Task.Id, route.Faction, route.Ruler, world.Year);
            report.Links.Add(route.Chapter + " → " + route.Task.Id);
        }
        foreach (var route in ExpeditionOrders.Routes)
        {
            if (route.Faction != 0 && world.GetFaction(route.Faction) == null) Error(route.Id, L("找不到勢力", "Missing faction"));
            report.Links.Add(StoryRules.Expedition + " → " + route.Id);
        }
        foreach (var d in EdictWorkshop.Decrees)
        {
            if (d.Faction != 0 && world.GetFaction(d.Faction) == null) Error(d.Id, L("找不到接收勢力 ", "Missing recipient ") + d.Faction);
            if (d.Faction == StoryContent.Current.Rules.RebelFaction) Warn(d.Id, L("黃巾勢力不能收詔", "Rebels cannot receive edicts"));
            report.Links.Add($"{d.Year}.{d.Month:00}    {d.Id}    {EdictWorkshop.TriggerLabel(d.Trigger, zh)} → {d.Metric} +{d.Target}");
        }
        return report;
    }
}
