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
        var tasks = StoryLinks.Tasks(entry.EventId).Where(task => _turnManager?.World?.Quests.Any(q =>
            q.Id == task.Id && q.FactionId == entry.FactionId) != true).ToArray();
        if (tasks.Length > 0)
            return string.Join("\n", tasks.Select(task => text.Format("chain.choice", text.T("quest." + task.Id), task.Months)));
        return StoryEventRules.ParentOf(entry.EventId) is { } parent
            ? text.Format("chain.parent", text.T("story." + parent)) : "";
    }

    private bool TryShowStoryEvent(bool beforeEndTurn = false)
    {
        if (_storyDialog != null) return true;
        if (!Visible || _turnManager?.World is not { } world || _localization is not { } text ||
            world.IsBattleResolutionPhase) return false;
        if (beforeEndTurn) StoryEventRules.CheckDynamic(world);
        if (world.Stories.Count == 0 && world.StoryEvents.Count == 0) return false;
        int player = _turnManager.GetPlayerFactionId();
        var chapter = StoryRules.Pending(world, player);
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
            stage.Present(opening, text, text.T("chapter." + chapter.Id),
                BuildOfficerPortraitTexture, () =>
                {
                    if (_storyDialog != stage || _turnManager.World != world) return;
                    StoryRules.Finish(world, player, chapter);
                    StoryArchive.Capture(world, player, chapter.Id, opening, text);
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
        if (targets != null) effect += "\n" + (text.IsTraditionalChinese ? "主選項成功　" : "Main choice success    ") +
            StoryTargets.Summary(world, entry, text, targets);
        bool available = StoryEventRules.CanPay(city, terms, odds, StoryEventRules.StateFor(entry.EventId), targets);
        content.GetNode<Label>("MessageLabel").Text = StoryDialogue.DecisionText(text, entry.EventId,
            text.GetOfficerName(ruler), city, world, entry) + "\n\n" + effect +
            (available ? "" : "\n" + text.T("story.unavailable")) + "\n\n" + StoryBranchHint(entry);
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
        void Finish(bool? decision, string? choiceId = null)
        {
            if (_storyDialog != dialog || _turnManager.World != world) return;
            _storyDialog = null;
            dialog.QueueFree();
            if (!decision.HasValue) { _deferredStory = entry; return; }
            _deferredStory = null;
            int priorTasks = world.Quests.Count;
            if (!StoryEventRules.Resolve(world, entry, decision.Value, choiceId)) return;
            if (entry.OutcomeSuccess != false && choiceId == null && entry.EventId == StoryContent.Current.Rules.ExpeditionDecision && world.ImperialCourt?.Edicts.FirstOrDefault(e =>
                e.FactionId == entry.FactionId && ExpeditionOrders.For(e.Id)?.Guard == entry.Status) is { } order)
                AddLog(text.T("quest." + order.Id) + "  ·  " + EdictRules.Message(text, order), isPlayerRelated: true);
            AddLog(title + "  " + (decision.Value ? StoryEventPolicy.Recorded(entry, text.IsTraditionalChinese) : decline.Text), isPlayerRelated: true);
            if (decision.Value && entry.OutcomeSuccess != false)
                foreach (var task in StoryLinks.Tasks(entry.EventId, choiceId).Where(task =>
                    world.Quests.Skip(priorTasks).Any(q => q.Id == task.Id && q.FactionId == entry.FactionId)))
                    AddLog(text.Format("chain.started", text.T("quest." + task.Id)), isPlayerRelated: true);
            RefreshSelectedCity();
            RefreshMonth();
        }
        dialog.Show();
        if (StoryLinks.Dialogue(entry.EventId) is { } sceneId && StoryDialogue.Build(world, entry, text) is { } scene)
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
                stage.Present(scene, text, title, BuildOfficerPortraitTexture, () =>
                {
                    if (_storyDialog != dialog || _turnManager.World != world) return;
                    StoryRules.FinishDialogue(world, entry, sceneId);
                    StoryArchive.Capture(world, player, sceneId, scene, text, entry);
                    center.Show();
                });
            }
            replay.Pressed += Play;
            if (entry.Occurrence > 1 ? !entry.DialogueSeen : StoryRules.Find(world, player, sceneId)?.Seen != true) Play();
        }
        var options = StoryEventRules.Options(entry.EventId);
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
                button.Name = "StoryChoice_" + c.Id;
                button.Text = StoryEventRules.Preview(world, entry, c, text.IsTraditionalChinese, out bool enabled);
                button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                button.TooltipText = button.Text + "\n" + StoryEventPolicy.Describe(c.Conditions, text.IsTraditionalChinese);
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
