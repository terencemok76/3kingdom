using Godot;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private Control? _storyDialog;
    private StoryEventRecord? _deferredStory;

    private string StoryBranchHint(StoryEventRecord entry)
    {
        var text = _localization!;
        var tasks = StoryLinks.Tasks(entry.EventId).Where(task => StoryExperience.Options(_turnManager!.World!).Requests && _turnManager?.World?.Quests.Any(q =>
            q.Id == task.Id && q.FactionId == entry.FactionId) != true).ToArray();
        if (tasks.Length > 0)
            return string.Join("\n", tasks.Select(task => text.Format("chain.choice", text.T("quest." + task.Id), task.Months)));
        return StoryEventRules.ParentOf(entry.EventId) is { } parent
            ? text.Format("chain.parent", text.T("story." + parent)) : "";
    }

    private bool TryShowStoryEvent(bool beforeEndTurn = false)
    {
        if (_gameEnded) return false;
        if (_storyDialog != null) return true;
        if (!Visible || _turnManager?.World is not { } world || _localization is not { } text ||
            world.IsBattleResolutionPhase) return false;
        if (beforeEndTurn) StoryEventRules.CheckDynamic(world);
        if (world.Stories.Count == 0 && world.StoryEvents.Count == 0) return false;
        int player = _turnManager.GetPlayerFactionId();
        StoryExperience.Automate(world, player);
        var chapter = StoryRules.Pending(world, player);
        // Keep the original scene keys for old saves, workshop scripts and voice files.
        // A scripted decision still needs the stage, even on a historical report.
        while (chapter != null && StoryRules.IsHistoricalEvent(chapter.Id) &&
            StoryDialogue.ChapterPerformance(chapter.Id) == null)
        {
            var report = StoryDialogue.BuildChapter(world, chapter, text);
            StoryRules.Finish(world, player, chapter);
            StoryArchive.Capture(world, player, chapter.Id, report, text);
            AddLog((text.IsTraditionalChinese ? "【歷史事件】" : "[History] ") +
                text.T(chapter.ScriptKey) + "　" + report.Lines[0].Text, isPlayerRelated: true);
            chapter = StoryRules.Pending(world, player);
        }
        bool chooseStance = RulerStanceRules.Pending(world, player);
        if (!chooseStance && chapter == null && !world.StoryEvents.Exists(e => e.FactionId == player &&
            e.Status == StoryEventStatus.Pending)) return false;
        if (_personnelUiController?.HasPendingPlayerSuccession() == true)
        {
            if (beforeEndTurn) _personnelUiController.ShowSuccessionDialog();
            return true;
        }
        if (!chooseStance && chapter == null && !beforeEndTurn && _deferredStory?.Status == StoryEventStatus.Pending) return false;
        if (_monthlyEconomyReportDialog != null ||
            _pendingMonthlyEconomyReport != null || _activeEventPresentation != null || _pendingEventPresentations.Count > 0 ||
            _mapMenu?.Visible == true || !MapReady()) return true;
        if (chapter != null)
        {
            var stage = new StoryStage();
            _storyDialog = stage;
            GetNode<Control>("Root").AddChild(stage);
            var opening = StoryDialogue.BuildChapter(world, chapter, text);
            stage.Present(opening, text, text.T(chapter.ScriptKey),
                BuildOfficerPortraitTexture, () =>
                {
                    if (_storyDialog != stage || _turnManager.World != world) return;
                    StoryRules.Finish(world, player, chapter, stage.Conversation);
                    StoryArchive.Capture(world, player, chapter.Id, stage.Recording(), text);
                    StoryArchive.Sync(world, text);
                    foreach (var q in world.Quests.Where(q => q.FactionId == player &&
                        FactionMissions.For(q.Id)?.Chapter == chapter.Id && q.Status == QuestStatus.Active))
                        AddLog(text.Format("mission.assigned", text.T("quest." + q.Id),
                            text.GetCityName(world.GetCity(q.CityId)!), q.Deadline - QuestRules.Date(world)), isPlayerRelated: true);
                    _storyDialog = null;
                }, decision: false);
            return true;
        }
        if (chooseStance)
        {
            ShowStanceChoice(world, player, text);
            return true;
        }
        if (StoryEventRules.Pending(world, player) is not { } entry) return false;
        if (StoryEventRules.Offer(world, entry) is not { } terms) return false;
        var city = world.GetCity(entry.CityId)!;
        var ruler = world.GetOfficer(entry.RulerId)!;
        var dialog = _storyDialog = GD.Load<PackedScene>(FactionOutcomeDialogScenePath).Instantiate<Control>();
        dialog.Name = "StoryDecision";
        GetNode<Control>("Root").AddChild(dialog);
        dialog.MouseFilter = Control.MouseFilterEnum.Stop;
        var panel = dialog.GetNode<Control>("Center/OutcomePanel");
        panel.CustomMinimumSize = new(760, 330);
        string key = "story." + entry.EventId;
        var title = text.Format("story.heading", entry.Year, entry.Month, text.T(key));
        if (entry.Occurrence > 1) title += $"    #{entry.Occurrence}";
        panel.GetNode<Label>("Root/Header/TitleLabel").Text = title;
        var content = panel.GetNode<VBoxContainer>("Root/Body/Content");
        var effect = StoryEventPolicy.Describe(terms, text.IsTraditionalChinese);
        var odds = StoryEventRules.OddsFor(entry.EventId);
        if (odds != null) effect = (text.IsTraditionalChinese ? "成功 " : "Success ") + effect + "\n" +
            odds.Preview(city, text.IsTraditionalChinese);
        var targets = StoryEventRules.TargetsFor(entry.EventId);
        if (targets != null) effect += "\n" + (text.IsTraditionalChinese ? "對象（括號為主選項成功變化）　" : "Targets (main success deltas)    ") +
            StoryTargets.Summary(world, entry, text, targets);
        bool available = StoryEventRules.CanPay(city, terms, odds, StoryEventRules.StateFor(entry.EventId), targets);
        var message = content.GetNode<Label>("MessageLabel");
        message.Text = StoryDialogue.DecisionText(text, entry.EventId,
            text.GetOfficerName(ruler), city, world, entry) + "\n\n" + effect +
            (available ? "" : "\n" + text.T("story.unavailable")) + "\n\n" + StoryBranchHint(entry);
        if (entry.ExtraTargets?.Length > 0 || targets?.Effects?.Length > 0)
        {
            var details = new ScrollContainer { Name = "TargetDetails", CustomMinimumSize = new(0, 250),
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            content.RemoveChild(message);
            content.AddChild(details);
            content.MoveChild(details, 0);
            message.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            details.AddChild(message);
        }
        var row = content.GetNode<HBoxContainer>("ButtonRow");
        row.AddThemeConstantOverride("separation", 12);
        var later = row.GetNode<Button>("AcknowledgeButton");
        later.Name = "StoryLater";
        var decline = (Button)later.Duplicate();
        var accept = (Button)later.Duplicate();
        decline.Name = "StoryDecline";
        accept.Name = "StoryAccept";
        row.AddChild(decline);
        row.AddChild(accept);
        later.Text = text.T("story.later");
        decline.Text = text.T("story.decline");
        accept.Text = text.T(key + ".accept");
        accept.Disabled = !available;
        if (odds?.Weights is { } weights)
        {
            accept.Text += text.IsTraditionalChinese ? "（多重結果）" : " (weighted)";
            accept.TooltipText = weights.Describe(odds.Chance(city), text.IsTraditionalChinese, city);
        }
        void Finish(bool? decision, string? choiceId = null, StoryConversation? route = null, System.Action? record = null)
        {
            if (_storyDialog != dialog || _turnManager.World != world) return;
            _storyDialog = null;
            dialog.QueueFree();
            if (!decision.HasValue) { _deferredStory = entry; return; }
            _deferredStory = null;
            int priorTasks = world.Quests.Count;
            if (!StoryEventRules.Resolve(world, entry, decision.Value, choiceId, conversation: route)) return;
            record?.Invoke();
            if (entry.OutcomeSuccess != false && choiceId == null && entry.EventId == StoryContent.Current.Rules.ExpeditionDecision && world.ImperialCourt?.Edicts.FirstOrDefault(e =>
                e.FactionId == entry.FactionId && ExpeditionOrders.For(e.Id)?.Guard == entry.Status) is { } order)
                AddLog(text.T("quest." + order.Id) + "  ·  " + EdictRules.Message(text, order), isPlayerRelated: true);
            AddLog(title + "  " + (decision.Value ? StoryEventPolicy.Recorded(entry, text.IsTraditionalChinese) : decline.Text), isPlayerRelated: true);
            if (entry.TargetChanges?.Length > 0) AddLog(StoryTargets.Summary(world, entry, text), isPlayerRelated: true);
            if (decision.Value && entry.OutcomeSuccess != false)
                foreach (var task in StoryLinks.Tasks(entry.EventId, choiceId).Where(task =>
                    world.Quests.Skip(priorTasks).Any(q => q.Id == task.Id && q.FactionId == entry.FactionId)))
                    AddLog(text.Format("chain.started", text.T("quest." + task.Id)), isPlayerRelated: true);
            RefreshSelectedCity();
            RefreshMonth();
        }
        dialog.Show();
        if (StoryExperience.Options(world).Scenes && StoryLinks.Dialogue(entry.EventId) is { } sceneId && StoryDialogue.Build(world, entry, text) is { } scene)
        {
            var center = dialog.GetNode<Control>("Center");
            var replay = (Button)later.Duplicate();
            replay.Name = "StoryReplay";
            replay.Text = text.T("dialogue.replay");
            row.AddChild(replay);
            row.MoveChild(replay, 0);
            void Play()
            {
                if (_storyDialog != dialog || !center.Visible) return;
                center.Hide();
                var stage = new StoryStage();
                dialog.AddChild(stage);
                var playback = scene;
                if (entry.DialogueSeen && scene.Start != null && world.StoryRecordings.FirstOrDefault(r =>
                    r.Viewer == player && r.Scene == sceneId && r.Year == entry.Year && r.Month == entry.Month) is { } saved)
                    playback = scene with { Start = null, AudioKey = saved.AudioKey, Lines = saved.Lines.Select(l =>
                        new StoryDialogue.Line(l.Actor, l.Name, l.Text, l.Direction, l.AudioLine, l.Alternate)).ToArray() };
                stage.Present(playback, text, title, BuildOfficerPortraitTexture, () =>
                {
                    if (_storyDialog != dialog || _turnManager.World != world) return;
                    if (entry.DialogueSeen) { center.Show(); return; }
                    var route = stage.Conversation;
                    void Record()
                    {
                        StoryRules.FinishDialogue(world, entry, sceneId, route);
                        StoryArchive.Capture(world, player, sceneId, stage.Recording(), text, entry);
                        StoryArchive.Sync(world, text);
                    }
                    if (route?.Answer is { } answer)
                    {
                        Finish(answer.Accept, answer.Choice, route, Record);
                        return;
                    }
                    Record();
                    if (route?.Replies.Length > 0)
                    {
                        _storyDialog = null;
                        dialog.QueueFree();
                        TryShowStoryEvent(beforeEndTurn);
                        return;
                    }
                    center.Show();
                });
            }
            replay.Pressed += Play;
            if (entry.Occurrence > 1 ? !entry.DialogueSeen : StoryRules.Find(world, player, sceneId)?.Seen != true) Play();
        }
        var options = StoryEventRules.AvailableOptions(world, entry);
        if (options.Length > 0)
        {
            var scroll = new ScrollContainer { CustomMinimumSize = new(0, System.Math.Min(216, options.Length * 68)),
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            content.AddChild(scroll);
            content.MoveChild(scroll, row.GetIndex());
            var choices = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            scroll.AddChild(choices);
            foreach (var c in options)
            {
                var button = (Button)later.Duplicate();
                button.Name = c.Id == StoryEventRules.Limited ? "StoryLimited" : "StoryChoice_" + c.Id;
                button.Text = StoryEventRules.Preview(world, entry, c, text.IsTraditionalChinese, out bool enabled);
                button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                button.TooltipText = button.Text + "\n" + StoryEventPolicy.Describe(c.Conditions, text.IsTraditionalChinese);
                if (c.Id == StoryEventRules.Limited)
                    button.TooltipText = button.Text + (text.IsTraditionalChinese ?
                        "\n原方案會動用保留糧金。縮減方案仍會延續接受路線。" :
                        "\nFull funding would draw on reserves. Limited funding continues the accepted path.");
                if (c.Odds?.Weights is { } group)
                {
                    button.Text += text.IsTraditionalChinese ? "（多重結果）" : " (weighted)";
                    button.TooltipText += "\n" + group.Describe(c.Odds.Chance(city), text.IsTraditionalChinese, city);
                }
                button.Disabled = !enabled;
                button.Pressed += () => Finish(true, c.Id);
                choices.AddChild(button);
            }
        }
        later.Pressed += () => Finish(null);
        decline.Pressed += () => Finish(false);
        accept.Pressed += () => Finish(true);
        return true;
    }
}
