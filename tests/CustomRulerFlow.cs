#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.UI;

public partial class CustomRulerFlow : Node
{
    private GameBootstrap _main = null!;
    private T Find<T>(string name) where T : Node => (T)_main.FindChild(name, true, false);
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
    private async Task WaitFrames()
    {
        for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    private Task Press(string name) => Press(Find<Button>(name));
    private async Task Press(Button button)
    {
        Check(button.IsVisibleInTree() && !button.Disabled, button.Name);
        var point = button.GetGlobalRect().GetCenter();
        foreach (var down in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point,
                ButtonIndex = MouseButton.Left, Pressed = down }, true);
        await WaitFrames();
    }
    private async Task TestStoryGraph(WorldRepository repo, LocalizationService locale)
    {
        var world = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
        var graph = new StoryGraph(world, locale);
        foreach (var node in graph.Nodes.Values)
        {
            Check(node.Parent == null || graph.Nodes.ContainsKey(node.Parent), "graph parent " + node.Key);
            var layout = graph.Layout(node.Key);
            Check(layout.Select(n => n.Node.Key).Distinct().Count() == layout.Count &&
                layout.All(n => !layout.Any(m => m != n && m.Column == n.Column && Math.Abs(m.Row - n.Row) < 1)),
                "graph overlap " + node.Key);
        }
        Check(graph.Nodes["event/ye_settlement"].Parent == "quest/ye_fields" &&
            graph.Nodes["event/ye_shortage"].Parent == "quest/ye_fields" &&
            graph.Nodes["event/ye_reserve"].Parent == "event/ye_relief" &&
            graph.Nodes["quest/defense"].Parent == "quest/farm" &&
            graph.Nodes["edict/order_relief"].Parent == "event/luoyang_guard", "graph branch types");
        async Task Locate(string key)
        {
            var find = Find<LineEdit>("GraphSearch");
            find.Text = key;
            find.EmitSignal(LineEdit.SignalName.TextChanged, key);
            find.EmitSignal(LineEdit.SignalName.TextSubmitted, key);
            await WaitFrames();
        }
        var tabs = Find<TabBar>("EditorTabs");
        var title = Find<LineEdit>("EditTitle");
        string saved = title.Text;
        title.Text = "保留草稿";
        await Press("EditorGraph");
        Check(Find<Button>("GraphNew").Disabled, "protect unsaved draft from graph edits");
        Check(Find<Button>("GraphNode_event_ye_settlement").GetGlobalRect().End.X <= GetViewport().GetVisibleRect().End.X,
            "graph fits viewport");
        string scale = Find<Label>("GraphScale").Text;
        await Press("GraphMinus");
        Check(Find<Label>("GraphScale").Text != scale, "graph zoom");
        await Press("GraphFit");
        await Press("GraphFocus_quest_ye_fields");
        await Press("GraphPrevious");
        await Press("GraphNode_event_ye_settlement");
        Check(tabs.CurrentTab == 2 && Find<RichTextLabel>("EditorSummary").Text.StartsWith("ye_settlement"), "event navigation");
        await Press("EditorGraph");
        await Press("GraphDialogue");
        var discard = Find<ConfirmationDialog>("DiscardStory");
        Check(discard.Visible, "graph dirty dialogue guard");
        discard.Hide();
        discard.EmitSignal(ConfirmationDialog.SignalName.Canceled);
        await WaitFrames();
        Check(title.Text == "保留草稿" && tabs.CurrentTab == 2, "graph preserves draft");
        title.Text = saved;
        await Press("EditorGraph");
        await Press("GraphRules");
        Check(tabs.CurrentTab == 3 && Find<RichTextLabel>("EditorSummary").Text.Contains("ye_settlement"), "rules navigation");
        await Press("EditorGraph");
        await Press("GraphNode_quest_ye_fields");
        Check(tabs.CurrentTab == 4 && Find<RichTextLabel>("EditorSummary").Text.StartsWith("ye_fields"), "quest navigation");
        await Press("EditorGraph");
        await Locate("edict/imperial_grain");
        await Press("GraphRecord");
        Check(tabs.CurrentTab == 5 && Find<RichTextLabel>("EditorSummary").Text.StartsWith("imperial_grain"), "edict navigation");
        await Press("EditorGraph");
        await Locate("event/ye_relief");
        await Press("GraphChapter");
        await Press("GraphRecord");
        Check(tabs.CurrentTab == 1 && Find<RichTextLabel>("EditorSummary").Text.StartsWith("yellow_sky"), "chapter navigation");
        await Press("EditorGraph");
        await Locate("event/ye_relief");
        await Press("GraphDialogue");
        Check(tabs.CurrentTab == 0 && title.Text == saved, "dialogue navigation");
        GD.Print("GRAPH EDITOR OK");
    }

    private async Task TestGraphEdit(LocalizationService locale)
    {
        async Task Locate(string key)
        {
            var search = Find<LineEdit>("GraphSearch");
            search.Text = key;
            search.EmitSignal(LineEdit.SignalName.TextChanged, key);
            search.EmitSignal(LineEdit.SignalName.TextSubmitted, key);
            await WaitFrames();
        }
        async Task Drag(string source, string target)
        {
            var a = Find<Button>("GraphDrag_" + source).GetGlobalRect().GetCenter();
            var b = Find<Button>("GraphNode_" + target).GetGlobalRect().GetCenter();
            GetViewport().PushInput(new InputEventMouseButton { Position = a, GlobalPosition = a,
                ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left }, true);
            GetViewport().PushInput(new InputEventMouseMotion { Position = b, GlobalPosition = b,
                Relative = b - a, ButtonMask = MouseButtonMask.Left }, true);
            await WaitFrames();
            GetViewport().PushInput(new InputEventMouseButton { Position = b, GlobalPosition = b,
                ButtonIndex = MouseButton.Left, Pressed = false }, true);
            await WaitFrames();
            Check(Find<Control>("GraphEditForm")?.IsVisibleInTree() == true, "drag " + source + " to " + target);
        }
        await Press("EditorGraph");
        await Locate("event/ye_relief");
        await Press("GraphMinus");
        await Drag("event_ye_relief", "event_ye_reserve");
        var branch = Find<OptionButton>("GraphCondition");
        branch.Select(branch.GetItemIndex((int)StoryEventRules.Branch.Accepted));
        await Press("GraphEditSave");
        StoryWorkshop.Load(locale);
        Check(StoryWorkshop.Find("ye_reserve")?.Branch?.Path == StoryEventRules.Branch.Accepted, "drag saves to JSON");
        await Press("GraphUndo");
        Check(StoryWorkshop.Find("ye_reserve") == null, "undo restores original");
        await Press("GraphRedo");
        Check(StoryWorkshop.Find("ye_reserve")?.Branch?.Path == StoryEventRules.Branch.Accepted, "redo restores edit");
        await Press("GraphUndo");
        await Drag("quest_ye_fields", "event_ye_reserve");
        Check(Find<OptionButton>("GraphCondition").GetSelectedId() == (int)StoryEventRules.Branch.Success, "drag success branch");
        await Press("GraphEditCancel");
        await Press("GraphNew");
        Find<LineEdit>("GraphTitle").Text = "圖中新增";
        var task = Find<OptionButton>("GraphTask");
        task.Select(1);
        task.EmitSignal(OptionButton.SignalName.ItemSelected, 1);
        Find<SpinBox>("GraphGoal").Value = 7;
        Find<SpinBox>("GraphMonth").Value = 2;
        await Press("GraphEditSave");
        Check(Find<Label>("GraphEditStatus").Text.StartsWith("未儲存") && StoryEventRules.Events.Length == StoryEventRules.Originals.Length, "reject equal month");
        Find<SpinBox>("GraphMonth").Value = 3;
        await Press("GraphEditSave");
        var created = StoryEventRules.Events.Single(e => e.Key.EventId.StartsWith("custom_"));
        string id = created.Key.EventId;
        Check(created.Parent == "ye_relief" && StoryLinks.Tasks(id).Single().Target == 7 &&
            Find<Button>("GraphRedo").Disabled, "new branch and independent quest");
        await Press("GraphNew");
        var path = Find<OptionButton>("GraphCondition");
        path.Select(path.GetItemIndex((int)StoryEventRules.Branch.Success));
        await Press("GraphEditSave");
        await Locate("event/" + id);
        await Press("GraphEdit");
        Find<OptionButton>("GraphTask").Select(0);
        await Press("GraphEditSave");
        Check(Find<Label>("GraphEditStatus").Text.StartsWith("未儲存") && StoryLinks.Tasks(id).Length == 1, "protect dependent branch");
        await Press("GraphEditCancel");
        await Press("GraphUndo");
        await Press("GraphUndo");
        Check(StoryEventRules.Events.Length == StoryEventRules.Originals.Length, "restore events");
        await Locate("quest/farm");
        await Press("GraphPin");
        await Locate("quest/officers");
        await Press("GraphConnect");
        await Press("GraphEditSave");
        Check(QuestRules.Spec("officers")!.Requires == "farm", "pinned cross-tree quest link");
        await Drag("quest_officers", "quest_farm");
        await Press("GraphEditSave");
        Check(Find<Label>("GraphEditStatus").Text.StartsWith("未儲存") && QuestRules.Spec("farm")!.Requires == null, "reject cycle");
        await Press("GraphEditCancel");
        await Press("GraphUndo");
        await Locate("event/ye_relief");
        await Press("GraphPin");
        await Locate("event/luoyang_guard");
        await Press("GraphConnect");
        Check(Find<Label>("GraphHint").Text.Contains("同勢力"), "cross faction blocked");
        await Press("GraphClose");
        var restored = Find<OptionButton>("EditEvent");
        Check(restored.Selected >= 0 && StoryEventRules.Events.Any(e =>
            e.Key.EventId == restored.GetItemMetadata(restored.Selected).AsString()), "restored editor");
        StoryWorkshop.Load(locale);
        Check(StoryWorkshop.Find("ye_reserve") == null && QuestRules.Spec("officers")!.Requires == null &&
            !StoryWorkshop.LoadFailed && !QuestWorkshop.LoadFailed, "undo reload");
        var parent = StoryGraphEdits.Event("ye_relief");
        StoryWorkshop.Save(parent.Id, parent with { Zh = StoryWorkshop.Read(parent, locale, GameLanguage.TraditionalChinese),
            Choices = [new("relocate", "移民", new(0, 60, 3, 0))] }, locale);
        await Press("EditorGraph");
        await Locate("event/ye_relief");
        await Press("GraphMinus");
        await Drag("choice_ye_relief_relocate", "event_ye_reserve");
        await Press("GraphEditSave");
        StoryWorkshop.Load(locale);
        Check(StoryWorkshop.Find("ye_reserve")?.Branch?.ParentChoice == "relocate", "drag choice");
        await Press("GraphUndo");
        await Press("GraphClose");
        StoryWorkshop.Save(parent.Id, null, locale);
        GD.Print("GRAPH LINK EDITOR OK");
    }

    private async Task TestSimulation(WorldRepository repo, LocalizationService locale)
    {
        const string scenario = "res://data/scenarios/story1_scenario.json";
        var decline = new StorySimulation(repo, scenario, 4, locale);
        var setback = new StorySimulation(repo, scenario, 4, locale);
        decline.Advance();
        setback.Advance();
        decline.Decide(decline.Entry("ye_relief")!, false);
        decline.Advance();
        Check(decline.Entry("ye_reserve")?.Status == StoryEventStatus.Pending, "declined branch");
        setback.Decide(setback.Entry("ye_relief")!, true);
        for (int i = 0; i < 3; i++) setback.Advance();
        Check(setback.Entry("ye_shortage")?.Status == StoryEventStatus.Pending &&
            setback.Entry("ye_settlement") == null && decline.World.Month == 3, "failure branch and isolation");
        foreach (bool accept in new[] { true, false })
        {
            var court = new StorySimulation(repo, scenario, 1, locale);
            court.Advance();
            court.Advance();
            var order = court.Orders.Single(e => e.Id == EdictRules.Grain);
            court.Reply(order, accept);
            if (accept) court.Act(court.Tasks.Single(q => q.Id == order.Id), false);
            court.Advance();
            Check(order.Status == (accept ? EdictStatus.Completed : EdictStatus.Declined), "simulated edict");
        }
        var all = new[] { new StoryEventPolicy.Test(StoryEventPolicy.Stat.Farm, StoryEventPolicy.Comparison.AtLeast, 70) };
        var any = new[] { new StoryEventPolicy.Test(StoryEventPolicy.Stat.Farm, StoryEventPolicy.Comparison.Below, 70) };
        Check(!StoryDiagnostics.Possible(new(all, any)) && StoryDiagnostics.Possible(new(all,
            any.Append(new(StoryEventPolicy.Stat.Gold, StoryEventPolicy.Comparison.Equal, 1)).ToArray())), "AND/OR constraints");
        var source = StoryEventRules.Events.Single(d => d.Key.EventId == "ye_relief");
        var edit = StoryWorkshop.Default(source.Key) with { Zh = new("測試", "旁白", "稟報", "回覆", "測試", "好"),
            Policy = new(source.Effect, new(all, any)) };
        StoryWorkshop.Save(edit.Id, edit, locale);
        try
        {
            Check(StoryDiagnostics.Check(decline.World, locale).Errors.Any(s => s.Contains(edit.Id)), "contradiction reported");
            Check(new StoryGraph(decline.World, locale).Nodes["event/" + edit.Id].Warning, "graph contradiction");
            StoryWorkshop.Save(edit.Id, edit with { Policy = new(source.Effect, new(all)) }, locale);
            var probe = new StorySimulation(repo, scenario, 4, locale);
            probe.SetValue(5, StoryEventPolicy.Stat.Farm, 60);
            probe.Advance();
            Check(probe.Entry(edit.Id) == null, "blocked by farm");
            probe.SetValue(5, StoryEventPolicy.Stat.Farm, 70);
            Check(probe.Entry(edit.Id)?.Status == StoryEventStatus.Pending, "eligible after editing test city");
            probe.Decide(probe.Entry(edit.Id)!, true);
            probe.SetValue(5, StoryEventPolicy.Stat.Farm, 60);
            probe.SetValue(5, StoryEventPolicy.Stat.Farm, 70);
            Check(probe.Entry(edit.Id)?.Status == StoryEventStatus.Accepted && probe.Tasks.Count(q => q.Id == "ye_fields") == 1,
                "test values cannot replay decisions");
        }
        finally { StoryWorkshop.Save(edit.Id, null, locale); }
        await Press("EditorSimulate");
        var player = Find<OptionButton>("SimPlayer");
        player.Select(player.GetItemIndex(4));
        player.EmitSignal(OptionButton.SignalName.ItemSelected, player.Selected);
        await WaitFrames();
        await Press("SimAudit");
        string report = Find<RichTextLabel>("SimReport").Text;
        Check(report.StartsWith("錯誤 0") && report.Contains("ye_relief → ye_fields"), report);
        await Press("SimAudit");
        await Press("SimSkip");
        Check(Find<Button>("SimSkip").Disabled, "do not skip a pending decision");
        Check(Find<Label>("SimDate").Text == "184.02" && Find<RichTextLabel>("SimDetail").Text.Contains("200"), "February event");
        await Press("SimAccept");
        var list = Find<ItemList>("SimList");
        int task = Enumerable.Range(0, list.ItemCount).Single(i => list.GetItemMetadata(i).AsString() == "ye_fields");
        list.EmitSignal(ItemList.SignalName.ItemSelected, task);
        await WaitFrames();
        await Press("SimAccept");
        for (int i = 0; i < 3; i++) await Press("SimNext");
        Check(Find<RichTextLabel>("SimLog").Text.Contains(locale.T("story.ye_settlement")) &&
            !Find<RichTextLabel>("SimLog").Text.Contains(locale.T("story.ye_shortage")), "success branch");
        var field = Find<OptionButton>("SimStat");
        field.Select(field.ItemCount - 2);
        field.EmitSignal(OptionButton.SignalName.ItemSelected, field.Selected);
        await WaitFrames();
        Check(Find<OptionButton>("SimSuccessor").ItemCount > 0 && !Find<SpinBox>("SimValue").Visible, "successor picker");
        await Press("SimApply");
        Check(Find<RichTextLabel>("SimLog").Text.Contains(locale.T("quest.succession_stability")), "successor task in simulator");
        await Press("SimReset");
        Check(Find<Label>("SimDate").Text == "184.01" && !Find<RichTextLabel>("SimLog").Text.Contains("184.05"), "simulation reset");
        await Press("SimBack");
        GD.Print("SIMULATION EDITOR OK");
    }

    private async Task TestMods(LocalizationService locale, WorldState world, EdictDesign decree)
    {
        await Press("EditorMods");
        var name = Find<LineEdit>("ModsName");
        name.Text = "興漢測試";
        name.EmitSignal(LineEdit.SignalName.TextChanged, name.Text);
        await Press("ModsExport");
        var info = Find<RichTextLabel>("ModsInfo");
        Check(info.Text.Contains(".json"), info.Text);
        var path = System.IO.Directory.GetFiles(StoryMods.Exports, "*.json").Single();
        await Press("ModsImport");
        var pick = Find<FileDialog>("ModsFile");
        Check(pick.Visible, "mod file picker");
        pick.Hide();
        pick.EmitSignal(FileDialog.SignalName.FileSelected, path);
        await WaitFrames();
        Check(info.Text.Contains("驗證通過") && StoryMods.Next == "", info.Text);
        await Press("ModsValidate");
        var item = StoryMods.Items().Single();
        Check(StoryMods.Check(item, locale, world).Edicts.Single() == decree, "mod decree round-trip");
        await Press("ModsEnable");
        Check(StoryMods.Next == item.Id && StoryMods.Active == "", "switch only on restart");
        var root = System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(path))!;
        var bad = path + ".invalid.json";
        void Reject()
        {
            System.IO.File.WriteAllText(bad, root.ToJsonString());
            try { StoryMods.Import(bad, locale, world); }
            catch (System.IO.InvalidDataException)
            {
                Check(StoryMods.Items().Length == 1 && StoryMods.Next == item.Id, "invalid mod leaves selection intact");
                return;
            }
            throw new InvalidOperationException("invalid MOD imported");
        }
        root["edicts"]![0]!["months"] = 0;
        Reject();
        root["edicts"]![0]!["months"] = decree.Months;
        root["story"]!["events"]![2]!["parent"] = "missing";
        Reject();
        await Press("ModsDisable");
        Check(StoryMods.Next == "" && StoryMods.Items().Length == 1, "disable preserves library");
        await Press("ModsBack");
        GD.Print("MOD EDITOR OK");
    }

    private async Task TestEdictEditor(WorldRepository repo, LocalizationService locale, string path)
    {
        Check(!FileAccess.FileExists("user://edict-workshop-v1.json"), "use clean edict workshop");
        Find<TabBar>("EditorTabs").CurrentTab = 5;
        await WaitFrames();
        async Task Reset()
        {
            await Press("EdictEdit");
            await Press("EdictReset");
            var prompt = Find<ConfirmationDialog>("EdictEditorConfirm");
            Check(prompt.Visible, "edict reset confirmation");
            prompt.Hide();
            prompt.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
            await WaitFrames();
        }
        await Press("EdictEdit");
        Check(Find<TextEdit>("EdictBody").Text.Contains("600"), "grain amount independent of duration");
        Find<SpinBox>("EdictMonths").Value = 11;
        await Press("EdictSave");
        StoryWorkshop.Load(locale);
        Check(EdictWorkshop.Find(EdictRules.Grain)?.Months == 11, "built-in edict override");
        await Reset();
        Check(!EdictWorkshop.Edited(EdictRules.Grain), "restore edict");
        await Press("EdictNew");
        Check(Find<Button>("EdictSave").Disabled, "empty decree");
        Find<LineEdit>("EdictTitle").Text = "勸農令";
        Find<TextEdit>("EdictBody").Text = "命卿督促春耕。";
        var receiver = Find<OptionButton>("EdictFaction");
        receiver.Select(receiver.GetItemIndex(1));
        Find<OptionButton>("EdictTrigger").Select(Array.IndexOf(EdictWorkshop.Triggers, "lowGrain"));
        void Set(string name, int value) => Find<SpinBox>("Edict" + name).Value = value;
        Set("Year", 184);
        Set("Month", 4);
        Set("Months", 3);
        Set("Reply", 2);
        Set("Target", 5);
        Set("Gold", 321);
        Set("AcceptFavor", 0);
        Set("Favor", 9);
        Set("Merit", 15);
        Set("Refusal", -9);
        Set("RefusalPrestige", -4);
        Set("Failure", -6);
        Set("FailurePrestige", -2);
        await Press("EdictSave");
        StoryWorkshop.Load(locale);
        var d = EdictWorkshop.Decrees.Single();
        Check(d.Zh?.Title == "勸農令" && d.Faction == 1 && d.Trigger == "lowGrain", "edict reload");
        var w = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
        Check(new StoryGraph(w, locale).Nodes["edict/" + d.Id] is { Title: "勸農令", Parent: "edict/triggers" },
            "custom decree graph");
        foreach (var f in w.Factions) f.IsPlayer = f.Id == 1;
        w.Month = 3;
        w.ImperialCourt!.Granary = 0;
        EdictWorkshop.Collect(w, 1);
        w.Month = 4;
        w.ImperialCourt.Granary = w.ImperialCourt.MonthlyFoodCost;
        EdictWorkshop.Collect(w, 1);
        Check(EdictRules.Find(w, 1, d.Id) == null, "edict date and food gates");
        w.ImperialCourt.Granary = 0;
        EdictWorkshop.Collect(w, 1);
        EdictWorkshop.Collect(w, 1);
        Check(w.ImperialCourt.Edicts.Single(e => e.Id == d.Id).ReplyBy == QuestRules.Date(w) + 2 &&
            repo.SaveGame(path, w), "issue once and save");
        await TestMods(locale, w, d);
        await Reset();
        StoryWorkshop.Load(locale);
        Check(!EdictWorkshop.Decrees.Any(), "delete edict");
        foreach (var result in new[] { EdictStatus.Completed, EdictStatus.Failed, EdictStatus.Declined, EdictStatus.Expired })
        {
            var world = repo.LoadSavedGame(path)!;
            var e = EdictRules.Find(world, 1, d.Id)!;
            Check(e.Design == d, "saved edict terms");
            var home = world.GetCity(e.CityId)!;
            home.Farm = 30;
            int gold = home.Gold;
            var before = ImperialCourtRules.Standing(world, 1)!;
            if (result != EdictStatus.Expired)
                Check(EdictRules.Reply(world, e, result != EdictStatus.Declined), "reply after template deletion");
            if (e.Status == EdictStatus.Accepted)
            {
                var q = world.Quests.Single(q => q.Id == d.Id);
                QuestRules.Abandon(world, q);
                Check(q.Status == QuestStatus.Active && q.Goal == 35, "binding decree");
                if (result == EdictStatus.Completed) home.Farm += 5;
            }
            if (result is EdictStatus.Failed or EdictStatus.Expired) world.Month = 7;
            QuestRules.Update(world, true);
            QuestRules.Update(world, true);
            var after = ImperialCourtRules.Standing(world, 1)!;
            Check(e.Status == result && (result == EdictStatus.Completed ?
                home.Gold == gold + 321 && after.Favor == before.Favor + 9 && after.Merit == before.Merit + 15 :
                home.Gold == gold && after.Favor == before.Favor - (result == EdictStatus.Failed ? 6 : 9) &&
                e.PrestigeChange == (result == EdictStatus.Failed ? -2 : -4)), "edict settlement " + result);
        }
        GD.Print("EDICT EDITOR OK");
    }

    private async Task TestQuestEditor(WorldRepository repo, LocalizationService locale, string path)
    {
        Check(!FileAccess.FileExists("user://quest-workshop-v1.json"), "use clean quest workshop");
        var tabs = Find<TabBar>("EditorTabs");
        tabs.CurrentTab = 4;
        await WaitFrames();
        string originalFarm = locale.T("quest.farm");
        await Press("QuestEdit");
        Check(Find<OptionButton>("QuestRequires").ItemCount == 4, "excludes own ID and dependent defense");
        Find<LineEdit>("QuestTitle").Text = "春耕";
        Find<SpinBox>("QuestMonths").Value = 9;
        await Press("QuestSave");
        StoryWorkshop.Load(locale);
        Check(QuestRules.Spec("farm")?.Months == 9 && locale.T("quest.farm") == "春耕" &&
            locale.TForLanguage(GameLanguage.English, "quest.farm") == locale.Original(GameLanguage.English, "quest.farm"),
            "built-in quest overlay preserves English");
        await Press("QuestEdit");
        await Press("QuestReset");
        var restore = Find<ConfirmationDialog>("QuestConfirm");
        Check(restore.Visible, "restore confirmation");
        restore.Hide();
        restore.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        await WaitFrames();
        Check(QuestRules.Spec("farm")?.Months == 6 && locale.T("quest.farm") == originalFarm, "restore pack quest");
        await Press("QuestNew");
        Check(Find<Button>("QuestSave").Disabled && Find<PanelContainer>("StoryWorkshop").Size.Y <= 900, "new quest layout");
        void Pick(string name, int index)
        {
            var field = Find<OptionButton>(name);
            field.Select(index);
            field.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        }
        Find<LineEdit>("QuestTitle").Text = "重開市集";
        Find<TextEdit>("QuestDescription").Text = "恢復城內商業。";
        Pick("QuestMetric", Array.IndexOf(QuestWorkshop.Metrics, "commerce"));
        Pick("QuestDifficulty", 2);
        Find<SpinBox>("QuestTarget").Value = 4;
        Find<SpinBox>("QuestMonths").Value = 5;
        Find<SpinBox>("QuestGold").Value = 321;
        await Press("QuestSave");
        string first = QuestRules.Catalog.Single(q => q.Id.StartsWith("quest_")).Id;
        await Press("QuestNext");
        Check(Find<OptionButton>("QuestRequires").Selected > 0, "follow-up preset");
        Find<LineEdit>("QuestTitle").Text = "儲備糧食";
        Find<TextEdit>("QuestDescription").Text = "增加儲備。";
        Pick("QuestMetric", Array.IndexOf(QuestWorkshop.Metrics, "food"));
        Find<SpinBox>("QuestTarget").Value = 60;
        await Press("QuestSave");
        StoryWorkshop.Load(locale);
        Check(!QuestWorkshop.LoadFailed && locale.T("quest." + first) == "重開市集" &&
            locale.T("quest.desc." + first) == "恢復城內商業。", "quest localization reload");
        var second = QuestRules.Catalog.Single(q => q.Requires == first);
        var edit = QuestWorkshop.Find(first)!;
        void Reject(QuestWorkshop.Edit? invalid)
        {
            string before = FileAccess.GetFileAsString("user://quest-workshop-v1.json");
            try { QuestWorkshop.Save(first, invalid); }
            catch (System.IO.InvalidDataException)
            {
                Check(before == FileAccess.GetFileAsString("user://quest-workshop-v1.json"), "invalid chain never saved");
                return;
            }
            throw new InvalidOperationException("invalid quest accepted");
        }
        Reject(null);
        Reject(edit with { Task = edit.Task with { Requires = second.Id } });
        Reject(edit with { Task = edit.Task with { Requires = "missing" } });
        Reject(edit with { Task = edit.Task with { Target = 0 } });
        var world = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
        Check(new StoryGraph(world, locale).Nodes["quest/" + second.Id].Parent == "quest/" + first,
            "custom quest graph");
        foreach (var faction in world.Factions) faction.IsPlayer = faction.Id == 4;
        QuestRules.Prepare(world);
        var active = world.Quests.Single(q => q.Id == first);
        world.GetCity(active.CityId)!.Commercial = 40;
        Check(!QuestRules.Accept(world, world.Quests.Single(q => q.Id == second.Id)) &&
            QuestRules.Accept(world, active) && active.Goal == 44 && active.Deadline == QuestRules.Date(world) + 5 &&
            QuestRules.ToggleTrack(world, active), "locked prerequisite and active goal");
        Check(repo.SaveGame(path, world), "save active custom quest");
        QuestWorkshop.Save(first, edit with { Task = edit.Task with { Metric = "defense", Reward = 1, Difficulty = 1 } });
        world = repo.LoadSavedGame(path)!;
        active = world.Quests.Single(q => q.Id == first);
        Check(active.Tracked && active.Metric == "commerce" && active.Difficulty == 3, "active snapshot");
        var home = world.GetCity(active.CityId)!;
        int gold = home.Gold;
        home.Commercial = 44;
        QuestRules.Update(world, true);
        QuestRules.Update(world, true);
        Check(active.Status == QuestStatus.Completed && home.Gold == gold + 321 &&
            active.ScoreEarned == StoryContent.Current.Rewards[2].Score && !active.Tracked, "reward once");
        var unlocked = world.Quests.Single(q => q.Id == second.Id);
        Check(QuestRules.Accept(world, unlocked) && unlocked.Goal == home.Food + 60, "unlock next task");
        await Press("QuestEdit");
        await Press("QuestReset");
        var prompt = Find<ConfirmationDialog>("QuestConfirm");
        Check(prompt.Visible, "confirm quest deletion");
        prompt.Hide();
        prompt.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        await WaitFrames();
        QuestRules.Update(world, true);
        Check(unlocked.Status == QuestStatus.Expired && QuestRules.Spec(second.Id) == null, "retire deleted custom quest");
        QuestWorkshop.Save(first, null);
        StoryWorkshop.Load(locale);
        Check(QuestRules.Catalog.SequenceEqual(QuestRules.Originals), "quest cleanup");
        GD.Print("QUEST EDITOR OK");
    }

    private static void TestLoyalty()
    {
        var w = new WorldState { Year = 184, Month = 1 };
        var old = new FactionData { Id = 1, RulerOfficerId = 1, OfficerIds = [1, 3, 4, 5, 6, 7], ChancellorOfficerId = 3 };
        var next = new FactionData { Id = 2, RulerOfficerId = 2, OfficerIds = [2] };
        var origin = new CityData { Id = 1, OwnerFactionId = 1, OfficerIds = [..old.OfficerIds], ConnectedCityIds = [2] };
        var target = new CityData { Id = 2, OwnerFactionId = 2, OfficerIds = [2] };
        w.Factions.AddRange([old, next]);
        w.Cities.AddRange([origin, target]);
        for (int i = 1; i <= 7; i++) w.Officers.Add(new OfficerData { Id = i, CityId = i == 2 ? 2 : 1,
            Temperament = OfficerTemperament.Balanced, Loyalty = i is 4 or 5 ? 50 : 15 });
        var o = w.GetOfficer(3)!;
        o.Appointments.Add(OfficerAppointmentRules.Chancellor);
        w.OfficerBonds.AddRange([new(3, 1, -100, 0, 100, []), new(3, 2, 90, 0, 0, []),
            new(4, 3, 80, 0, 0, []), new(5, 3, -80, 0, 0, []), new(6, 2, 100, 0, 0, []),
            new(7, 2, 100, 0, 0, [])]);
        w.PendingCommands.Add(new() { OfficerIds = [7] });
        var first = OfficerLoyalty.Settle(w);
        var conditions = new StoryStateRules([new(StoryCheckKind.Loyalty, Officer: 3, Value: 12),
            new(StoryCheckKind.Temperament, "Balanced", Officer: 3),
            new(StoryCheckKind.DiscontentMonths, Officer: 3, Value: 1)]);
        Check(first.Any(n => n.Officer == 3 && n.Type == OfficerLoyalty.Kind.Warning) && o.Loyalty == 12 &&
            conditions.Valid(null, true, _ => false) && conditions.Matches(w) && o.CityId == 1 &&
            w.GetOfficer(1)!.DiscontentMonths == 0 && w.GetOfficer(7)!.DiscontentMonths == 0, "warning and protections");
        Check(!OfficerLoyalty.Settle(w).Any() && o.DiscontentMonths == 1, "monthly guard");
        w.Month++;
        var second = OfficerLoyalty.Settle(w);
        Check(second.Count(n => n.Type == OfficerLoyalty.Kind.Defection) == 1 && o.CityId == 2 && o.Loyalty == 55 &&
            !origin.OfficerIds.Contains(3) && !old.OfficerIds.Contains(3) && target.OfficerIds.Contains(3) &&
            next.OfficerIds.Contains(3) && old.ChancellorOfficerId == 0 && o.Appointments.Count == 0 &&
            new StoryCheck(StoryCheckKind.Defected, Officer: 3).Matches(w) &&
            new StoryCheck(StoryCheckKind.Remembers, "背叛", Pair: new(1, 3)).Matches(w), "strategic defection");
        Check(w.GetOfficer(4)!.Loyalty == 46 && w.GetOfficer(5)!.Loyalty == 54 && w.GetOfficer(6)!.CityId == 1,
            "opposite peer effects, no cascade");
        var restore = new StoryStateRules(Changes: [new(StoryWrite.AddLoyalty, Value: 50, Officer: 6)]);
        var preview = new StoryConversation(new([new("a", Choices: [new("b", 0, State: restore), new("c", 0)])]), w, null, null, true);
        Check(preview.Pick(0, 0, "b") && preview.State.GetOfficer(6)!.Loyalty == 65 && w.GetOfficer(6)!.Loyalty == 15,
            "temporary loyalty");
        preview.Rewind(0);
        Check(preview.State.GetOfficer(6)!.Loyalty == 15 && restore.Apply(w, null), "rewind and restore loyalty");
        w.Month++;
        Check(OfficerLoyalty.Settle(w).Any(n => n.Type == OfficerLoyalty.Kind.Recovered && n.Officer == 6) &&
            w.GetOfficer(6)!.CityId == 1, "recovery before transfer");
        GD.Print("LOYALTY DEFECT OK");
    }

    private static void TestOfficerDecisions(WorldRepository repo, LocalizationService t)
    {
        var w = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
        var city = w.GetCity(5)!;
        int actor = city.OwnerFactionId;
        var faction = w.GetFaction(actor)!;
        int ruler = faction.RulerOfficerId;
        var policy = StoryContent.Current.Rules.OfficerDecisions!;
        var o = new OfficerData { Id = w.Officers.Max(x => x.Id) + 1, Name = "Envoy", BirthYear = 150,
            CaptiveFactionId = actor, JailedCityId = city.Id, HomeCityId = city.Id, Charm = 80, Ambition = 30 };
        w.Officers.Add(o);
        var pair = new StoryPair(o.Id, ruler);
        var manager = new TurnManager();
        manager.Initialize(w);
        var commands = new CommandResolver();
        commands.Initialize(manager, new CombatResolver(), t);
        double Chance() => CommandResolver.CalculateCapturedOfficerRecruitChance(w, city, actor, o, new(), null);
        int Score() => OfficerDecisions.Score(w, o, actor);
        int Hire() => CommandResolver.GetHireAcceptanceScore(w, city, o, actor, 0, 0, null);
        double baseline = Chance();
        Check(policy.Resolve(o).Type == OfficerTemperament.Grateful && Score() == 0, "automatic personality");
        w.PendingCapturedOfficerRecords.Add(new() { WinnerFactionId = actor, WinnerCityId = city.Id, OfficerId = o.Id });
        Check(commands.ResolveCapturedOfficerDisposition(actor, o.Id, CapturedOfficerDisposition.Jail).Success &&
            Score() < 0 && Math.Abs(Chance() - baseline - Score() / 100.0) < 0.0001, "jail reduces recruitment");
        int previous = Score();
        commands.ResolveCapturedOfficerDisposition(actor, o.Id, CapturedOfficerDisposition.Jail);
        Check(Score() == previous, "no duplicate jail effect");
        o.Temperament = OfficerTemperament.Vindictive;
        Check(Score() < previous, "vindictive sensitivity");
        o.Temperament = OfficerTemperament.Grateful;
        Check(commands.ResolveCapturedOfficerDisposition(actor, o.Id, CapturedOfficerDisposition.Free).Success &&
            Score() > 0 && new StoryCheck(StoryCheckKind.Remembers, "釋放", Pair: pair).Matches(w), "release memory");
        int personal = Score();
        int hire = Hire();
        var original = w.OfficerBonds;
        w.OfficerBonds = [];
        Check(hire - Hire() == personal, "shared hire score");
        w.OfficerBonds = original;
        faction.RulerOfficerId = 0;
        Check(Score() == 0, "bonds do not transfer to a faction");
        faction.RulerOfficerId = ruler;
        pair.Apply(w, new(StoryWrite.Remember, "救援"));
        Check(Score() > personal && OfficerDecisions.Advice(w, o, actor, t, false).Contains("救援"), "weighted story memory");
        pair.Apply(w, new(StoryWrite.Forget, "救援"));
        Check(Score() == personal, "forgotten memory removed");
        city.Gold = 1000;
        city.Loyalty = 50;
        o.Charm = 30;
        o.Ambition = Hire() + o.Ambition - CommandResolver.GetHireAcceptanceThreshold(w, o);
        Check(!commands.ExecuteHireOfficer(actor, city.Id, o.Id, 9999).Success && Score() == personal, "failed hire has no effect");
        Check(commands.ExecuteHireOfficer(actor, city.Id, o.Id).Success &&
            new StoryCheck(StoryCheckKind.Remembers, "知遇", Pair: pair).Matches(w), "hire at adjusted threshold");
        pair.Apply(w, new(StoryWrite.AddGratitude, Value: 100));
        pair.Apply(w, new(StoryWrite.AddAffection, Value: 100));
        Check(Score() == policy.Limit && !(policy with { Limit = 101 }).Valid(), "bounded personal influence");
        var settings = OfficerDecisions.Entries(w, policy, true).ToArray();
        settings.Single(row => row.Id == "rules/bond/score").Fields.Single().Apply(3);
        Check(Score() == 3, "campaign decision override");
        GD.Print("OFFICER DECISIONS OK");
    }

    private async Task TestDialogueDecisions(WorldRepository repo, LocalizationService locale, string path)
    {
        void Select(string name, int index)
        {
            var p = Find<OptionButton>(name);
            p.Select(index);
            p.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        }
        void Field(string name, string value)
        {
            var field = Find<LineEdit>(name);
            field.Text = value;
            field.EmitSignal(LineEdit.SignalName.TextChanged, value);
        }
        await Press("EventPerformance");
        Select("ScriptMode", 1);
        Field("ScriptLabel0", "開倉");
        Field("ScriptLabel1", "暫緩");
        await WaitFrames();
        await Press("ScriptRule0");
        await Press("StateChangeAdd");
        Field("StateKey0", "援助");
        Find<SpinBox>("StateValue0").Value = 7;
        await Press("StateChangeAdd");
        Select("StateAction1", (int)StoryWrite.AddAffection);
        await WaitFrames();
        Select("StateFrom1", 1);
        Select("StateTo1", 2);
        Find<SpinBox>("StateValue1").Value = 25;
        await Press("StateChangeAdd");
        Select("StateAction2", (int)StoryWrite.Remember);
        await WaitFrames();
        Select("StateFrom2", 1);
        Select("StateTo2", 2);
        Field("StateKey2", "救援");
        Find<SpinBox>("ReplyGrateful0").Value = 8;
        await Press("StateChangeAdd");
        Select("StateAction3", (int)StoryWrite.AddLoyalty);
        await WaitFrames();
        Select("StateOfficer3", 1);
        Find<SpinBox>("StateValue3").Value = -5;
        Select("StateDecision", 1);
        await WaitFrames();
        await Press("StateApply");
        Check(Find<OptionButton>("ScriptTo0").Disabled, "terminal decision " + Find<Button>("ScriptRule0").Text +
            " / " + Find<Button>("ScriptRule1").Text + " / " + Find<Button>("ScriptRule0").IsVisibleInTree());
        await Press("ScriptRule1");
        Select("StateDecision", 2);
        await Press("StateApply");
        Select("ScriptList", 1);
        await WaitFrames();
        await Press("ScriptCondition");
        await Press("StateAllAdd");
        Field("StateAllKey0", "援助");
        Find<SpinBox>("StateAllValue0").Value = 7;
        await Press("StateAllAdd");
        Select("StateAllKind1", (int)StoryCheckKind.Remembers);
        await WaitFrames();
        Select("StateAllFrom1", 1);
        Select("StateAllTo1", 2);
        Field("StateAllKey1", "救援");
        await Press("StateAllAdd");
        Select("StateAllKind2", (int)StoryCheckKind.Loyalty);
        await WaitFrames();
        Select("StateAllOfficer2", 1);
        Select("StateAllOp2", (int)StoryEventPolicy.Comparison.AtMost);
        Find<SpinBox>("StateAllValue2").Value = 100;
        await Press("StateApply");
        await Press("ScriptPreview");
        var stage = Find<StoryStage>("StoryStage");
        stage._Process(20);
        await WaitFrames();
        await Press("StoryPath1");
        Check(stage.Conversation?.Answer == new StoryAnswer(false) &&
            stage.Recording().Lines.Single().Direction?.Choices == null, "preview and frozen path");
        await Press("ScriptApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var script = StoryWorkshop.Find("ye_relief")!.Performance!;
        Check(script.Lines[0].Choices![0].Ai?.Grateful == 8, "dialogue AI preference roundtrip");
        var sim = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
        var w = sim.World;
        var city = w.GetCity(5)!;
        city.Food = 1500;
        city.Loyalty = 40;
        sim.Advance();
        var e = sim.Current("ye_relief")!;
        var route = StoryDialogue.Build(w, e, locale)!.Start!();
        var pair = script.Lines[1].State!.Pairs.Single();
        int priorLoyalty = w.GetOfficer(pair.From)!.Loyalty;
        Check(script.Lines[1].State!.Officers.Single() == pair.From, "officer rule roundtrip");
        var reverse = new StoryPair(pair.To, pair.From);
        var remembers = new StoryCheck(StoryCheckKind.Remembers, "救援", Pair: pair);
        Check(!remembers.Matches(w) && !StoryStateRules.Keys().Any(k => k.Key == "救援"), "private memory");
        int before = city.Food;
        Check(route.Next(2) == 3 && route.Pick(0, 0, "開倉") && route.Next(2) == 2 &&
            !w.StoryVariables.ContainsKey("援助"), "conditions and isolated writes");
        Check(remembers.Matches(route.State) && !remembers.Matches(w), "temporary officer memory");
        route.Rewind(0);
        Check(!remembers.Matches(route.State), "rewind officer memory");
        Check(route.Next(2) == 3 && route.Pick(0, 0, "開倉") &&
            !StoryEventRules.Resolve(w, e, false, conversation: route), "rewind and mismatch");
        sim.PlayDialogue(e, route);
        int after = city.Food;
        sim.PlayDialogue(e, route);
        Check(w.GetOfficer(pair.From)!.Loyalty == Math.Max(0, priorLoyalty - 5), "dialogue loyalty once");
        Check(e.Status == StoryEventStatus.Accepted && after < before && city.Food == after &&
            e.DialogueSeen && w.StoryVariables["援助"] == 7, "single payment");
        w.GetOfficer(pair.From)!.Temperament = OfficerTemperament.Pragmatic;
        w.GetOfficer(pair.From)!.ActionPersonality = OfficerActionPersonality.Cautious;
        var wavering = city.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>().First(a => a.Id != e.RulerId);
        wavering.DiscontentMonths = 1;
        wavering.DiscontentFactionId = city.OwnerFactionId;
        wavering.Loyalty = 30;
        Check(repo.SaveGame(path, w), "save dialogue");
        var saved = repo.LoadSavedGame(path)!;
        Check(saved.GetOfficer(pair.From)!.Temperament == OfficerTemperament.Pragmatic, "personality survives save");
        Check(saved.GetOfficer(pair.From)!.ActionPersonality == OfficerActionPersonality.Cautious, "action personality survives save");
        var reload = saved.GetOfficer(wavering.Id)!;
        Check(reload.DiscontentMonths == 1 && saved.LastLoyaltyMonth == w.Year * 12 + w.Month, "saved warning");
        var turn = new TurnManager();
        turn.Initialize(saved);
        turn.AdvanceMonth();
        Check(reload.DiscontentMonths == 2, "warning continues after reload");
        Check(remembers.Matches(saved) && !(remembers with { Pair = reverse }).Matches(saved) &&
            new StoryCheck(StoryCheckKind.Affection, Value: 25, Pair: pair).Matches(saved) &&
            saved.OfficerBonds.Single().Affection == 25, "directional bond save and single application");
        var adjust = new StoryStateRules(Changes: [new(StoryWrite.AddGratitude, Value: 12, Pair: pair),
            new(StoryWrite.AddGrudge, Value: 8, Pair: pair), new(StoryWrite.AddAffection, Value: int.MaxValue, Pair: pair),
            new(StoryWrite.Remember, "救援", Pair: pair)]);
        Check(adjust.Valid(null, true, _ => false) && adjust.Apply(saved, null) &&
            saved.OfficerBonds.Single() is { Affection: 100, Gratitude: 12, Grudge: 8, Memories.Length: 1 },
            "independent bounded scores and unique memories");
        var remove = new StoryStateRules(Changes: [new(StoryWrite.Forget, "救援", Pair: pair),
            new(StoryWrite.AddGrudge, Value: -20, Pair: pair), new(StoryWrite.AddAffection, Value: int.MinValue, Pair: pair)]);
        Check(remove.Apply(saved, null) && !remembers.Matches(saved) && remembers.Matches(w) &&
            saved.OfficerBonds.Single() is { Affection: -100, Grudge: 0, Gratitude: 12 }, "forget and reduce");
        Check(!new StoryStateRules([remembers with { Pair = new(pair.From, pair.From) }]).Valid(null, true, _ => false) &&
            !new StoryStateRules([remembers with { Pair = null }]).Valid(null, true, _ => false), "invalid bond");
        GD.Print("OFFICER BONDS OK");
        Check(saved.StoryVariables["援助"] == 7 && saved.StoryEvents.Single(x => x.EventId == e.EventId)
            .Replies!.Single().Label == "開倉", "saved route");
        StoryPerformance Linked(int to, string? key) => new([new("a", Choices:
            [new("b", to, Decision: new(true, key)), new("c", 0)]), new("d")]);
        Check(!script.Valid(true, null) && !Linked(2, null).Valid(false, null) &&
            !Linked(0, "missing").Valid(false, null), "invalid links");
        var chapterSim = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
        var campaign = chapterSim.World;
        chapterSim.Advance();
        var chapter = StoryRules.Pending(campaign, 4) ?? throw new InvalidOperationException("February proclamation");
        var memory = new StoryStateRules(Changes: [new(StoryWrite.Add, "信任", 1)]);
        var gate = new StoryStateRules([new(StoryCheckKind.Variable, "信任", Value: 1)]);
        var intro = new StoryPerformance([new("使者求見", Choices: [new("召見", 2, State: memory), new("請回", 0)]),
            new("答覆", Choices: [new("賜座", 0, State: gate), new("告退", 0)])]);
        var pathTaken = new StoryConversation(intro, campaign, null, null, true);
        Check(intro.Valid(true, null) && !pathTaken.Available(1, 0, out _) && pathTaken.Pick(0, 0, "召見") &&
            pathTaken.Pick(1, 0, "賜座"), "conditional chapter option");
        StoryRules.Finish(campaign, 4, chapter, pathTaken);
        StoryRules.Finish(campaign, 4, chapter, pathTaken);
        Check(campaign.StoryVariables["信任"] == 1 && StoryRules.Find(campaign, 4, chapter.Id)?.Replies?.Length == 2,
            "chapter memory committed once");
        var pending = chapterSim.Current("ye_relief")!;
        var follow = new StoryConversation(new([new("答覆", State: gate), intro.Lines[1]]), campaign, pending, null, true);
        Check(follow.Next(1) == 1 && follow.Pick(1, 0, "賜座"), "cross-scene conditions");
        chapterSim.PlayDialogue(pending, follow);
        Check(pending.Status == StoryEventStatus.Pending && pending.Replies?.Length == 1, "leave decision pending");
        await Press("EditorSimulate");
        Select("SimPlayer", Find<OptionButton>("SimPlayer").GetItemIndex(4));
        await WaitFrames();
        await Press("SimSkip");
        await Press("SimDialogue");
        Find<StoryStage>("StoryStage")._Process(20);
        await WaitFrames();
        await Press("StoryPath1");
        Check(Find<RichTextLabel>("SimLog").Text.Contains("暫緩") && !Find<Button>("SimDialogue").Visible,
            "simulated dialogue decline");
        Select("SimStat", Find<OptionButton>("SimStat").ItemCount - 1);
        await WaitFrames();
        Select("SimOfficer", 1);
        Find<SpinBox>("SimValue").Value = 18;
        await Press("SimApply");
        Check(Find<RichTextLabel>("SimLog").Text.Contains("忠誠 18"), "simulation loyalty control");
        await Press("SimBack");
        await Press("EditorReset");
        await Press("EditorReset");
        GD.Print("DIALOGUE DECISIONS OK");
    }

    private async Task TestPerformance(WorldRepository repo, LocalizationService locale, string path)
    {
        void Select(string name, int index)
        {
            var p = Find<OptionButton>(name);
            p.Select(index);
            p.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        }
        void SetText(string value)
        {
            var field = Find<TextEdit>("ScriptText");
            field.Text = value;
            field.EmitSignal(TextEdit.SignalName.TextChanged);
        }
        await Press("EventPerformance");
        Check(Find<OptionButton>("ScriptList").ItemCount == 3, "script fallback");
        await Press("ScriptAdd");
        Check(Find<Button>("ScriptApply").Disabled, "blank cue");
        SetText("第四幕 {1}");
        Select("ScriptRole", (int)StoryRole.Officer);
        var actors = Find<OptionButton>("ScriptOfficer");
        int actor = Enumerable.Range(0, actors.ItemCount).First(i => actors.GetItemId(i) != 66);
        Select("ScriptOfficer", actor);
        int actorId = actors.GetSelectedId();
        Select("ScriptSide", 1);
        Select("ScriptExit", 3);
        Select("ScriptBackground", (int)StoryDialogue.Background.Prison + 1);
        Select("ScriptCG", 1);
        Select("ScriptBgm", 2);
        await Press("ScriptCopy");
        SetText("結尾");
        await Press("ScriptUp");
        await Press("ScriptDown");
        await Press("ScriptDelete");
        Select("ScriptList", 0);
        SetText("第一幕");
        Select("ScriptMode", 1);
        foreach (int i in new[] { 0, 1 })
        {
            var label = Find<LineEdit>("ScriptLabel" + i);
            label.Text = i == 0 ? "回報" : "查問";
            label.EmitSignal(LineEdit.SignalName.TextChanged, label.Text);
        }
        var to = Find<OptionButton>("ScriptTo1");
        Select("ScriptTo1", to.GetItemIndex(4));
        await Press("ScriptPreview");
        var stage = Find<StoryStage>("StoryStage");
        stage._Process(20);
        await WaitFrames();
        Check(Find<Button>("StoryNext").Disabled && Find<Button>("StoryAuto").Disabled &&
            Find<Button>("StoryPath1").Text == "查問", "wait for player choice");
        await Press("StoryRestart");
        stage._Process(20);
        await WaitFrames();
        Check(Find<Button>("StoryPath1").IsVisibleInTree() && Find<Button>("StoryNext").Disabled,
            "restart restores opening choices");
        await Press("StoryPath1");
        Check(Find<Label>("StoryLine").Text.StartsWith("第四幕") && !Find<Label>("StoryLine").Text.Contains("{1}") &&
            Find<TextureRect>("StoryBackground").Texture.ResourcePath.EndsWith("bg11_prison.png") &&
            !Find<Control>("StoryRuler").Visible && Find<Control>("StoryAdviser").Visible &&
            !Find<Label>("StoryRulerName").IsVisibleInTree() &&
            Find<Label>("StoryAdviserName").Text == Find<Label>("StorySpeaker").Text &&
            !Find<AudioStreamPlayer>("StoryBgmPlayer").Playing, "jump, stage, speaker and silence");
        await Press("StoryPrevious");
        Check(Find<Label>("StoryLine").Text == "第一幕", "return along selected path");
        stage._Process(20);
        await WaitFrames();
        await Press("StoryPath1");
        await Press("StoryRestart");
        Check(Find<Label>("StoryLine").Text == "第一幕" && Find<Button>("StoryPrevious").Disabled &&
            stage.Conversation?.Replies.Any() != true, "restart resets branch history");
        stage._Process(20);
        await WaitFrames();
        await Press("StoryPath0");
        Check(!Find<Label>("StoryLine").Text.StartsWith("第四幕"), "alternate path");
        await Press("StorySkip");
        await Press("ScriptApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var edit = StoryWorkshop.Find("ye_relief")!;
        var performance = edit.Performance!;
        Check(performance.Lines.Length == 4 && performance.Lines[0].Choices?[1].To == 4, "script roundtrip");
        var sim = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
        sim.Advance();
        var w = sim.World;
        var e = sim.Current("ye_relief")!;
        var scene = StoryDialogue.Build(w, e, locale)!;
        Check(scene.Lines[3].OfficerId == actorId && scene.Lines[3].Direction?.Right == true, "script gameplay");
        StoryRules.FinishDialogue(w, e, e.EventId);
        StoryArchive.Capture(w, 4, e.EventId, scene, locale, e);
        Check(repo.SaveGame(path, w), "save script");
        var archived = repo.LoadSavedGame(path)!.StoryRecordings.Single(r => r.Event == e.EventId);
        Check(StoryArchive.Valid(archived) && archived.Lines[0].Direction?.Choices?[1].To == 4 &&
            archived.Lines[3].Portrait == w.GetOfficer(actorId)!.EffectivePortraitId && archived.Lines[3].Direction?.Bgm == "silent",
            "archived presentation");
        Check(!new StoryPerformance([new("cycle", Next: 1)]).Valid(false, null) &&
            !new StoryPerformance([new("path", Bgm: "../test.ogg")]).Valid(false, null) &&
            !new StoryPerformance([new("missing", StoryRole.Target3)]).Valid(false, null), "invalid scripts rejected");
        await Press("EditorReset");
        await Press("EditorReset");
        GD.Print("PERFORMANCE EDITOR OK");
    }

    private async Task TestAnnualCouncil(WorldRepository repo, string path, HudController hud)
    {
        var turn = hud.MainHudTurnManager!;
        var world = turn.World!;
        int id = turn.GetPlayerFactionId();
        var faction = world.GetFaction(id)!;
        var old = (faction.DomesticPolicy, faction.ForeignPolicy);
        var ruler = faction.RulerOfficerId;
        var opening = AnnualCouncil.Prepare(world, id)!;
        void CheckRulerBar()
        {
            var bar = hud.GetNode<Control>("Root/TopBarBg").GetGlobalRect();
            var quests = Find<Button>("QuestButton");
            var meeting = Find<Button>("CouncilButton");
            var report = hud.GetNode<Button>("Root/MonthlyReportButton").GetGlobalRect();
            Check(quests.Icon != null && meeting.Icon != null && bar.Encloses(quests.GetGlobalRect()) &&
                quests.Text == "" && meeting.Text == "" && quests.Size == report.Size && meeting.Size == report.Size &&
                quests.TooltipText.Length > 0 && meeting.TooltipText.Length > 0 &&
                bar.Encloses(meeting.GetGlobalRect()) && quests.GetGlobalRect().End.X <= meeting.GlobalPosition.X &&
                meeting.GetGlobalRect().End.X <= report.Position.X &&
                hud.GetNode<Control>("Root/TopBar").GetGlobalRect().End.X <= quests.GlobalPosition.X,
                $"ruler actions {bar} {quests.GetGlobalRect()} {meeting.GetGlobalRect()} {report}");
            GD.Print($"RULER BAR OK {GetViewport().GetVisibleRect().Size}");
        }
        CheckRulerBar();
        Check(opening.Proposals.Length >= 3 && opening.Proposals.Any(p => p.Invited), "opening advisers without prior appointments");
        await Press("CouncilButton");
        Check(Find<OptionButton>("CouncilCity").GetSelectedId() == AnnualCouncil.Nationwide &&
            Find<Label>("CouncilReason").Text.Contains("主公") && Find<Label>("CouncilGoal").Text.Contains("全國"),
            "opening advice and national draft");
        var guest = opening.Proposals.First(p => p.Invited && p.Scope == AnnualCouncil.Nationwide);
        var hall = Find<TextureRect>("CouncilHall");
        var chamber = Find<Control>("CouncilPanel");
        var councilMap = Find<LordPreviewMap>("CouncilMap");
        var dais = Find<Control>("CouncilDais");
        Check(councilMap.IsVisibleInTree() && councilMap.Size.Y >= 120 &&
            councilMap.GetGlobalRect().End.X <= Find<OptionButton>("CouncilCity").GetGlobalRect().Position.X &&
            dais.GetGlobalRect().End.Y <= councilMap.GetGlobalRect().Position.Y &&
            Find<TextureRect>("CouncilSeat_" + ruler).Texture != null &&
            opening.Proposals.All(p => Find<TextureRect>("CouncilSeat_" + p.OfficerId) is { Texture: not null } face &&
                face.IsVisibleInTree() && face.Size.X > 0 && dais.GetGlobalRect().Encloses(face.GetGlobalRect())) &&
            opening.Seats.All(s => Find<Label>("MilitaryBadge_" + s.OfficerId).Text.Contains("軍事")),
            $"council stage and atlas {dais.GetGlobalRect()} {councilMap.GetGlobalRect()}");
        Check(world.Cities.Where(c => c.OwnerFactionId != id && !world.CanFactionViewCity(id, c.Id))
            .All(c => councilMap.CityHint(c).Contains("？")), "council atlas respects intelligence");
        GD.Print($"COUNCIL ATLAS OK {GetViewport().GetVisibleRect().Size} {councilMap.GetGlobalRect()}");
        Check(hall.Texture != null && GetViewport().GetVisibleRect().Encloses(chamber.GetGlobalRect()) &&
            Find<TextureRect>("CouncilPortrait").Texture != null &&
            Find<Button>("CouncilOfficer_" + guest.OfficerId).Icon != null &&
            Find<Label>("CouncilStrategy").Text.Length > 5, $"council chamber {chamber.GetGlobalRect()}");
        await Press("CouncilSurveyButton");
        Check(Find<Control>("CouncilSurvey").IsVisibleInTree() &&
            opening.Cities.All(n => Find<Control>("District_" + n).IsVisibleInTree()), "realm overview includes owned cities");
        await Press("CouncilBack");
        Check(Find<Control>("CouncilSurvey") == null && !Find<Label>("CouncilBreakdown").Visible,
            "return from strategic overview");
        Check(Find<Button>("CouncilOfficer_" + guest.OfficerId).Text.Contains("全國") &&
            opening.Proposals.All(p => !new[] { "列席", "書面", "出席", "赴會" }.Any(term =>
                Find<Button>("CouncilOfficer_" + p.OfficerId).Text.Contains(term))), "proposal list omits attendance");
        var rulerDraft = Find<Button>("CouncilRulerDraft");
        bool OnlyHighlighted(int owner) => opening.Proposals.Select(p => p.OfficerId).Prepend(ruler)
            .All(id => (Find<TextureRect>("CouncilSeat_" + id).SelfModulate == Colors.White) == (id == owner));
        Check(OnlyHighlighted(ruler), "initial ruler draft highlights only the ruler");
        Check(rulerDraft.ButtonPressed && rulerDraft.Icon != null && rulerDraft.Text.Contains("君主草案") &&
            rulerDraft.GetGlobalRect().End.Y <= Find<Button>("CouncilOfficer_" + guest.OfficerId).GetGlobalRect().Position.Y &&
            Find<Button>("CouncilReturnDraft") == null, "pinned ruler draft leads proposals");
        await Press("CouncilOfficer_" + guest.OfficerId);
        Check(Find<Label>("CouncilComparison").IsVisibleInTree() && Find<Button>("CouncilConfirm").Disabled &&
            Find<Label>("CouncilResponse").Text.StartsWith(hud.MainHudLocalization!.GetOfficerName(world.GetOfficer(guest.OfficerId)!) + "草案") &&
            Find<Label>("CouncilTally").Text.Contains("預評"), "proposal preview has independent votes");
        Check(!rulerDraft.ButtonPressed && OnlyHighlighted(guest.OfficerId), "proposal selection follows preview");
        var summaryText = Find<Label>("CouncilPolicySummary");
        Check(summaryText.Text.Split('\n').Length == 2 && !summaryText.Text.Contains("治下") &&
            summaryText.TooltipText.Contains("結盟"), "compact policy summary with diplomacy details on hover");
        await Press("CouncilRulerDraft");
        string personal = Find<Label>("CouncilReason").Text;
        var policy = Find<OptionButton>("CouncilDomestic");
        policy.Select(policy.GetItemIndex((int)DomesticPolicy.Expansion));
        policy.EmitSignal(OptionButton.SignalName.ItemSelected, policy.Selected);
        var numeric = Find<SpinBox>("CouncilTarget");
        numeric.Value = numeric.MinValue;
        await WaitFrames();
        string feasible = Find<Label>("CouncilComment").Text;
        string oldTally = Find<Label>("CouncilTally").Text;
        numeric.Value += 100000;
        await WaitFrames();
        Check(feasible.Contains("已達標") && Find<Label>("CouncilComment").Text.Contains("尚差") &&
            Find<Label>("CouncilEstimate").Text.Contains("難度高") && Find<Label>("CouncilReason").Text == personal &&
            Find<Label>("CouncilTally").Text != oldTally && faction.LastAnnualPlan == null,
            "target alone changes evaluation without rewriting the personal proposal");
        GD.Print("COUNCIL LIVE COMMENT OK");
        int editedGoal = (int)numeric.Value;
        await Press("CouncilOfficer_" + guest.OfficerId);
        Check(rulerDraft.Text.Contains(editedGoal.ToString()), "pinned ruler target remains during preview");
        await Press("CouncilRulerDraft");
        Check(rulerDraft.ButtonPressed && OnlyHighlighted(ruler), "ruler proposal selected after preview");
        GD.Print("COUNCIL PORTRAIT SELECTION OK");
        Check((int)numeric.Value == editedGoal && !Find<Button>("CouncilConfirm").Disabled &&
            Find<Label>("CouncilResponse").Text.StartsWith("君主草案") &&
            !Find<Label>("CouncilComparison").Visible, "preview restores edited target");
        await Press("CouncilUse");
        Check(Find<OptionButton>("CouncilCity").GetSelectedId() == AnnualCouncil.Nationwide &&
            Find<Button>("CouncilUse").Disabled && Find<Label>("CouncilDivision").Text.Contains("協力") &&
            Find<Label>("CouncilReason").Text.Contains("另請"), "guest national proposal");
        GD.Print("COUNCIL STRATEGY UI OK");
        var remote = faction.OfficerIds.Select(world.GetOfficer).OfType<OfficerData>().First(o =>
            o.CityId != world.GetOfficer(ruler)!.CityId && AnnualCouncil.Available(world, faction, o) &&
            !opening.Seats.Any(s => s.OfficerId == o.Id));
        int origin = remote.CityId;
        string originalGoal = Find<Label>("CouncilGoal").Text;
        async Task ToggleInvitation(bool confirm)
        {
            await Press("CouncilInviteButton");
            var filter = Find<OptionButton>("CouncilInviteCity");
            filter.Select(filter.GetItemIndex(origin));
            filter.EmitSignal(OptionButton.SignalName.ItemSelected, filter.Selected);
            await WaitFrames();
            await Press("CouncilInvite_" + remote.Id);
            await Press(confirm ? "CouncilInviteConfirm" : "CouncilBack");
        }
        await ToggleInvitation(false);
        Check(Find<Button>("CouncilOfficer_" + remote.Id) == null, "cancel an invitation");
        await ToggleInvitation(true);
        Check(Find<Button>("CouncilOfficer_" + remote.Id).Text.Contains("欽點") &&
            Find<TextureRect>("CouncilSeat_" + remote.Id)?.Texture != null &&
            Find<Label>("CouncilOrigin").Text.Contains(hud.MainHudLocalization!.GetCityName(world.GetCity(origin)!)) &&
            Find<Label>("CouncilGoal").Text == originalGoal && remote.CityId == origin && faction.LastAnnualPlan == null,
            "summon across cities without moving or changing draft");
        await Press("CouncilUse");
        await ToggleInvitation(true);
        Check(Find<Button>("CouncilOfficer_" + remote.Id) == null && Find<TextureRect>("CouncilSeat_" + remote.Id) == null &&
            !Find<Button>("CouncilUse").Disabled,
            "withdraw summoned sponsor without losing the draft");
        GD.Print("COUNCIL INVITATIONS OK");
        await Press("CouncilLater");
        GD.Print("OPENING COUNCIL ADVICE OK");
        var ministers = faction.OfficerIds.Where(n => n != ruler && world.GetOfficer(n) is { } o &&
            o.IsAliveIn(world.Year) && world.GetCity(o.CityId)?.OwnerFactionId == id).Distinct().Take(4).ToArray();
        faction.ChancellorOfficerId = ministers[0];
        faction.ChiefStrategistOfficerId = ministers[1];
        OfficerAppointmentRules.AddAppointment(world.GetOfficer(ministers[2])!, OfficerAppointmentRules.GrandGeneral);
        OfficerAppointmentRules.AddAppointment(world.GetOfficer(ministers[3])!, OfficerAppointmentRules.Governor);
        var session = AnnualCouncil.Prepare(world, id)!;
        Check(session.Proposals.Select(p => p.OfficerId).Distinct().Count() == session.Proposals.Length &&
            ministers.All(n => session.Proposals.Any(p => p.OfficerId == n)), "annual council roster");
        await Press("CouncilButton");
        await Press("CouncilOfficer_" + ministers[1]);
        await Press("CouncilUse");
        var tally = Find<Label>("CouncilTally");
        Check(tally.IsVisibleInTree() && Find<Button>("CouncilUse").Disabled &&
            Find<Label>("CouncilReason").Text.Length > 30, "live tally and author attribution");
        string originalTally = tally.Text;
        var foreign = Find<OptionButton>("CouncilForeign");
        foreign.Select((foreign.Selected + 1) % foreign.ItemCount);
        foreign.EmitSignal(OptionButton.SignalName.ItemSelected, foreign.Selected);
        await WaitFrames();
        Check(!Find<Button>("CouncilUse").Disabled && tally.Text != originalTally,
            "custom edits remove sponsorship and update opinions");
        Check((faction.DomesticPolicy, faction.ForeignPolicy) == old && faction.LastAnnualPlan == null,
            "proposal is only a draft");
        await Press("CouncilLater");
        var rival = world.Factions.First(x => !x.IsPlayer && x.RulerOfficerId > 0 && x.DomesticPolicy == DomesticPolicy.Auto &&
            world.Cities.Any(c => c.OwnerFactionId == x.Id));
        AiNationalPlanning.Review(world, rival);
        var savedPlan = System.Text.Json.JsonSerializer.Serialize(rival.NationalPlan);
        int priorCredit = rival.DiplomaticCredit;
        rival.DiplomaticCredit = 37;
        var paused = new AiSetback(world.Cities.First(c => c.OwnerFactionId == id).Id, id, QuestRules.Date(world) + 3);
        rival.AvoidedTargets.Add(paused);
        var autoLoss = new AiDefeat(QuestRules.Date(world), rival.Id, rival.NationalPlan!.CityId, paused.CityId, id, false, [42, 43]);
        world.RecentAutoDefeats.Add(autoLoss);
        Check(faction.CouncilDeferredYear == world.Year && repo.SaveGame(path, world), "save council deferral");
        hud.ApplyLoadedWorld(repo.LoadSavedGame(path)!);
        await WaitFrames();
        world = turn.World!;
        faction = world.GetFaction(id)!;
        Check(Find<Control>("AnnualCouncil") == null, "postponed meeting stays closed");
        var restoredRival = world.GetFaction(rival.Id)!;
        Check(restoredRival.DiplomaticCredit == 37, "BA5 diplomatic credit reload");
        Check(restoredRival.AvoidedTargets.Remove(paused), "BA6 strategic memory reload");
        Check(world.RecentAutoDefeats.RemoveAll(d => d.Actor == rival.Id && d.Source == autoLoss.Source &&
            d.Target == paused.CityId && d.Date == autoLoss.Date && d.Defender == id && !d.Heavy &&
            d.OtherSources is [42, 43]) == 1, "BA9 joint auto defeat reload");
        GD.Print("BA9 JOINT MEMORY RELOAD OK");
        GD.Print("BA7 AUTO DEFEAT RELOAD OK");
        AiNationalPlanning.Review(world, restoredRival);
        Check(restoredRival.NationalPlan != null && savedPlan == System.Text.Json.JsonSerializer.Serialize(restoredRival.NationalPlan)
            && faction.NationalPlan == null, "BA2 save, reload and repeat review leave AI goal intact");
        GD.Print("BA2 NATIONAL PLAN RELOAD OK");
        var anchor = Find<Button>("CouncilButton");
        bool originalReveal = world.ViewAllInformationEnabled;
        foreach (bool reveal in new[] { false, true })
        {
            world.ViewAllInformationEnabled = reveal;
            FactionStrategyPanel.Show(anchor, world, restoredRival, id, hud.MainHudLocalization!,
                world.GetCity(restoredRival.NationalPlan!.CityId));
            await WaitFrames();
            var intel = anchor.GetNode<PopupPanel>("FactionStrategy");
            Check(intel.Visible && (intel.FindChild("StrategyPlan", true, false) != null) == reveal &&
                intel.FindChild("StrategyCoverage", true, false) is Label credit && credit.Text.Contains("37") &&
                (intel.FindChild("StrategyCityRole", true, false) != null) == reveal &&
                (intel.FindChild("StrategyFront", true, false) != null) == reveal &&
                (intel.FindChild("StrategyReview", true, false) != null) == reveal &&
                intel.Size.Y <= GetViewport().GetVisibleRect().Size.Y, "BA2 AI plan visibility");
            intel.Hide();
            await WaitFrames();
        }
        world.ViewAllInformationEnabled = originalReveal;
        GD.Print("BA2 PLAN PRIVACY OK");
        GD.Print("BA3 CITY ROLE PRIVACY OK");
        GD.Print("BA4 FRONT PRIVACY OK");
        restoredRival.DiplomaticCredit = priorCredit;
        GD.Print("BA6 REVIEW RELOAD AND PRIVACY OK");
        GD.Print("BA5 CREDIT RELOAD AND VISIBILITY OK");
        await Press("CouncilButton");
        await Press("CouncilOfficer_" + ministers[0]);
        await Press("CouncilUse");
        var proposal = session.Proposals.Single(p => p.OfficerId == ministers[0]);
        var expectedVotes = CouncilDeliberation.Poll(world, session, world.GetCity(proposal.Scope),
            proposal.Domestic, proposal.Foreign, proposal.OfficerId, CouncilDeliberation.Assess(world, faction,
                world.GetCity(proposal.Scope), proposal.Domestic, proposal.Foreign, (int)Find<SpinBox>("CouncilTarget").Value));
        Check(Find<OptionButton>("CouncilCity").GetSelectedId() == proposal.Scope &&
            Find<OptionButton>("CouncilDomestic").GetSelectedId() == (int)proposal.Domestic &&
            Find<Button>("CouncilConfirm").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y,
            "proposal preview and visible ratification");
        await Press("CouncilConfirm");
        Check(faction.LastAnnualPlan is { } plan && plan.SponsorId == ministers[0] && plan.RulerId == ruler &&
            plan.Participants.Length == session.Proposals.Length + 1 && plan.CityId == proposal.Scope &&
            faction.DomesticPolicy == proposal.Domestic && faction.ForeignPolicy == proposal.Foreign &&
            !AnnualCouncil.Due(world, faction) && repo.SaveGame(path, world), "ratify annual policy");
        hud.ApplyLoadedWorld(repo.LoadSavedGame(path)!);
        await WaitFrames();
        world = turn.World!;
        faction = world.GetFaction(id)!;
        Check(faction.LastAnnualPlan?.SponsorId == ministers[0] && faction.LastAnnualPlan.Opinions.SequenceEqual(expectedVotes) &&
            faction.LastAnnualPlan.Seats.SequenceEqual(session.Seats) &&
            faction.LastAnnualPlan.Division != null && faction.LastAnnualPlan.Division == proposal.Strategy!.Division &&
            Find<Control>("AnnualCouncil") == null && Find<Button>("CouncilButton").IsVisibleInTree(),
            "council remains accessible without a second annual prompt");
        var original = faction.LastAnnualPlan!;
        await Press("CouncilButton");
        Check(Find<Button>("CouncilSkip") == null && Find<SpinBox>("CouncilTarget").Value == original.Target,
            "extraordinary session starts from the ratified plan");
        await Press("CouncilReview");
        Check(Find<Button>("CouncilConfirm").Disabled, "cannot republish unchanged plan");
        await Press("CouncilBack");
        var diplomacy = Find<OptionButton>("CouncilForeign");
        diplomacy.Select((diplomacy.Selected + 1) % diplomacy.ItemCount);
        diplomacy.EmitSignal(OptionButton.SignalName.ItemSelected, diplomacy.Selected);
        await Press("CouncilReset");
        Check(diplomacy.GetSelectedId() == (int)original.Foreign, "reset draft");
        await Press("CouncilLater");
        Check(ReferenceEquals(faction.LastAnnualPlan, original) && faction.PreviousAnnualPlans.Count == 0,
            "cancelling extraordinary session keeps the plan");
        world.Month = 7;
        hud.RefreshMonth();
        await WaitFrames();
        var delegated = world.GetCity(world.GetOfficer(ministers[3])!.CityId)!;
        delegated.PrefectAuthorizationType = PrefectAuthorizationType.Full;
        delegated.Gold = delegated.Food = 20000;
        delegated.Population = 60000;
        delegated.Loyalty = 95;
        delegated.Defense = 65;
        var neighbor = world.GetCity(delegated.ConnectedCityIds.First())!;
        neighbor.OwnerFactionId = id;
        neighbor.Food = 100;
        neighbor.Gold = 1000;
        neighbor.Defense = neighbor.Loyalty = 80;
        neighbor.PrefectAuthorizationType = PrefectAuthorizationType.Full;
        var localGovernor = world.GetOfficer(ministers[2])!;
        world.GetCity(localGovernor.CityId)!.OfficerIds.Remove(localGovernor.Id);
        localGovernor.CityId = neighbor.Id;
        neighbor.OfficerIds.Add(localGovernor.Id);
        OfficerAppointmentRules.AddAppointment(localGovernor, OfficerAppointmentRules.Governor);
        int existingOrders = world.PendingCommands.Count;
        await Press("CouncilButton");
        var location = Find<OptionButton>("CouncilCity");
        location.Select(location.GetItemIndex(delegated.Id));
        location.EmitSignal(OptionButton.SignalName.ItemSelected, location.Selected);
        var focus = Find<OptionButton>("CouncilDomestic");
        focus.Select(focus.GetItemIndex((int)DomesticPolicy.Expansion));
        focus.EmitSignal(OptionButton.SignalName.ItemSelected, focus.Selected);
        var target = Find<SpinBox>("CouncilTarget");
        target.Value += 250;
        int revised = (int)target.Value;
        await WaitFrames();
        await Press("CouncilReview");
        var projection = Find<Label>("CouncilImpact_" + delegated.Id).Text;
        Check((projection.Contains("徵步兵") || projection.Contains("infantry")) && delegated.Gold == 20000,
            "annual prefect preview without payment " + projection);
        GD.Print("ANNUAL PREFECT UI OK");
        var supplyText = Find<Label>($"CouncilSupply_{neighbor.Id}_Food").Text;
        int foodGoal = AiConstructionRules.IsFrontlineCity(world, neighbor) ? 2500 : 1800;
        int deficit = Math.Min(MarketRules.GetCapacity(neighbor, MarketProductType.Food),
            Math.Max(foodGoal, 2 * TurnManager.MonthlyTroopUpkeep(neighbor.Troops))) - neighbor.Food;
        Check(supplyText.Contains(deficit.ToString()) &&
            neighbor.Food == 100 && delegated.Food == 20000 && world.PendingCommands.Count == existingOrders,
            $"supply preview {supplyText}, expected gap {deficit}, food {neighbor.Food}/{delegated.Food}, orders {existingOrders}/{world.PendingCommands.Count}");
        GD.Print("PREFECT SUPPLY UI OK");
        Check(Find<Label>("CouncilNewPlan").Text.Contains(revised.ToString()) &&
            Find<Label>("CouncilOldPlan").Text.Contains(original.Target.ToString()) &&
            ReferenceEquals(original, faction.LastAnnualPlan),
            $"compare without committing {original.Target} -> {revised}, displayed {Find<Label>("CouncilOldPlan").Text} -> {Find<Label>("CouncilNewPlan").Text}");
        await Press("CouncilConfirm");
        Check(faction.LastAnnualPlan is { Extraordinary: true, Version: 2, Month: 7 } update &&
            update.Target == revised && faction.DomesticPolicy == DomesticPolicy.Expansion &&
            faction.PreviousAnnualPlans.Single() == original && repo.SaveGame(path, world),
            "midyear revision updates policy and retains history");
        var saved = repo.LoadSavedGame(path)!.GetFaction(id)!;
        Check(saved.LastAnnualPlan!.Target == revised && saved.PreviousAnnualPlans.Single().Opinions.SequenceEqual(expectedVotes),
            "old and new council votes survive saving");
        GD.Print("SPECIAL COUNCIL UI OK");
        delegated.AddTroops(TroopType.Infantry, 375);
        var governorRow = Governance.Local(world, delegated)!;
        governorRow.Extracted[StrategicResourceType.Metal] = 24;
        Governance.Produced(governorRow, world.Month);
        await Press("CouncilButton");
        await Press("CouncilProgress");
        string progress = Find<Label>("GovernanceGoal").Text;
        Check(progress.Contains("50%") && progress.Contains("#2"), "governance progress " + progress);
        await Press("CouncilBack");
        Check(Find<SpinBox>("CouncilTarget").Value == revised, "report keeps open draft");
        await Press("CouncilLater");
        world.Month = 12;
        turn.AdvanceMonth();
        delegated.AddTroops(TroopType.Infantry, 375);
        Check(repo.SaveGame(path, world) && repo.LoadSavedGame(path)!.GetFaction(id)!.LastYearReview is { } archive &&
            archive.Records.Single().Extracted[StrategicResourceType.Metal] == 24 &&
            Governance.Percent(archive.ClosingGoal!) == 50, "governance archive survives reload");
        hud.RefreshMonth();
        await WaitFrames();
        Check(Find<Control>("AnnualCouncil")?.IsVisibleInTree() == true, "automatic January meeting");
        await Press("CouncilYearEnd");
        Check(Find<Label>("GovernanceGoal").Text == progress, "year-end review retains closing value");
        await Press("CouncilBack");
        GD.Print("GOVERNANCE REVIEW UI OK");
        var unchanged = (faction.DomesticPolicy, faction.ForeignPolicy);
        await Press("CouncilSkip");
        Check(!AnnualCouncil.Due(world, faction) && unchanged == (faction.DomesticPolicy, faction.ForeignPolicy),
            "skip keeps policy");
        GD.Print("ANNUAL COUNCIL UI OK");
        GD.Print("COUNCIL OPINIONS UI OK");
        await Press("CouncilButton");
        var national = Find<OptionButton>("CouncilDomestic");
        national.Select(national.GetItemIndex((int)DomesticPolicy.Expansion));
        national.EmitSignal(OptionButton.SignalName.ItemSelected, national.Selected);
        int total = world.Cities.Where(c => c.OwnerFactionId == id).Sum(c => c.Troops);
        Check(Find<Label>("CouncilGoal").Text.Contains($"總兵力 {total}"), "national troops preview");
        await Press("CouncilReview");
        Check(Find<Label>("CouncilNewPlan").Text.Contains("全國"), "national review");
        await Press("CouncilConfirm");
        Check(faction.LastAnnualPlan is { CityId: AnnualCouncil.Nationwide } published &&
            published.Baseline == total && Find<Label>("CouncilHudProgress").Text.Contains("全國") &&
            repo.SaveGame(path, world) && repo.LoadSavedGame(path)!.GetFaction(id)!.LastAnnualPlan!.CityId == AnnualCouncil.Nationwide,
            "national adoption and persistence");
        var ayPlan = faction.LastAnnualPlan!;
        Check(ayPlan.Objectives.Length > 0 && repo.LoadSavedGame(path)!.GetFaction(id)!.LastAnnualPlan!
            .Objectives.SequenceEqual(ayPlan.Objectives), "AY quota persistence");
        var ayCity = delegated;
        var ayAuth = ayCity.PrefectAuthorizationType;
        ayCity.PrefectAuthorizationType = PrefectAuthorizationType.None;
        int ayOrders = world.PendingCommands.Count;
        await Press("QuestButton");
        await Press("Quest_annual_city_" + ayCity.Id);
        Check(Find<Label>("AnnualMissionBrief").Text.Contains("直轄"), "AY direct work");
        await Press("Filter_delegated");
        Check(Find<Button>("Quest_annual_city_" + ayCity.Id) == null, "AY delegated filter excludes direct work");
        await Press("Filter_annual");
        Check(Find<Label>("AnnualMissionBrief").Text.Contains("總兵力"), "AY annual summary");
        await Press("QuestClose");
        ayCity.PrefectAuthorizationType = ayAuth;
        await Press("QuestButton");
        Check(Find<Button>("Quest_annual_city_" + ayCity.Id) == null &&
            Find<Button>("Quest_annual_goal") != null, "AY full hides local task only");
        await Press("Filter_delegated");
        await Press("Quest_annual_city_" + ayCity.Id);
        Check(Find<Label>("AnnualMissionBrief").Text.Contains("太守"), "AY governor detail");
        await Press("Filter_help");
        await Press("Quest_annual_city_" + neighbor.Id);
        Check(Find<Label>("AnnualMissionBrief").Text.Contains("官糧不足"), "AY governor grain alert");
        await Press("QuestClose");
        Check(world.PendingCommands.Count == ayOrders, "AY journal never orders transfers");
        GD.Print("AY JOURNAL OK");
        Check(Find<ProgressBar>("CouncilHudBar").IsVisibleInTree() &&
            Find<Control>("CouncilTrackerPanel").GlobalPosition.Y >= hud.GetNode<Control>("Root/TopBarBg").GetGlobalRect().End.Y,
            "annual tracker under ruler bar");
        await Press("CouncilFold");
        Check(world.CouncilTrackerCollapsed && Find<Label>("CouncilHudProgress") == null &&
            repo.SaveGame(path, world) && repo.LoadSavedGame(path)!.CouncilTrackerCollapsed, "annual fold saved");
        await Press("CouncilFold");
        Check(!world.CouncilTrackerCollapsed && Find<Label>("CouncilHudProgress").IsVisibleInTree(), "annual fold restored");
        var pins = world.Quests.Where(q => q.FactionId == id && QuestRules.Spec(q.Id) != null && !q.Tracked)
            .Take(QuestRules.TrackLimit).ToArray();
        foreach (var pin in pins) pin.Tracked = true;
        hud.RefreshMonth();
        await WaitFrames();
        var stack = Find<ScrollContainer>("TrackerArea");
        Check(Find<Control>("QuestTrackerPanel").IsVisibleInTree() &&
            stack.GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y, "combined tracker stack fits");
        await Press("CouncilFold");
        Check(!world.QuestTrackerCollapsed && Find<Button>("QuestFold").IsVisibleInTree(), "annual fold independent of quests");
        await Press("CouncilFold");
        foreach (var pin in pins) pin.Tracked = false;
        hud.RefreshMonth();
        await WaitFrames();
        GD.Print("ANNUAL TRACKER OK");
        await Press("CouncilButton");
        await Press("CouncilProgress");
        Check(Find<Label>("GovernanceGoal").Text.Contains("全國") &&
            Find<Label>("CouncilSeatHistory").IsVisibleInTree(), "national governance and attendance");
        await Press("CouncilBack");
        await Press("CouncilLater");
        GD.Print("NATIONAL COUNCIL UI OK");
        var beforeMilitary = faction.LastAnnualPlan!;
        int pendingBefore = world.PendingCommands.Count;
        await Press("CouncilButton");
        Check(Find<Button>("CouncilMilitaryButton") == null && Find<OptionButton>("MilitaryPosture").IsVisibleInTree(),
            "military fields on ruler draft");
        var militarySession = AnnualCouncil.Prepare(world, id, true)!;
        var routes = CouncilMilitary.Routes(world, id);
        var suggestions = militarySession.Proposals.Select(p => CouncilMilitary.Suggest(world, p, routes)).ToArray();
        foreach (var order in suggestions)
        {
            var entry = Find<Button>("CouncilOfficer_" + order.AuthorId);
            if (CouncilMilitary.Attacking(order.Posture))
                Check(entry.Text.Contains(hud.MainHudLocalization!.GetCityName(world.GetCity(order.SourceId)!) +
                    " → " + hud.MainHudLocalization.GetCityName(world.GetCity(order.TargetId)!)) &&
                    entry.Text.Contains("進攻"), "proposal row shows attack posture and route");
            else
                Check(entry.Text.Contains(order.Posture == MilitaryPosture.Rest ? "休養生息" : "固守防線"),
                    "proposal row shows non-attacking posture");
        }
        var suggestion = suggestions.OrderByDescending(p => CouncilMilitary.Attacking(p.Posture)).First();
        var policyAuthor = militarySession.Proposals.First(p => p.OfficerId != suggestion.AuthorId);
        async Task PressInColumn(string name)
        {
            var button = Find<Button>(name);
            Node container = button.GetParent();
            while (container is not ScrollContainer) container = container.GetParent();
            ((ScrollContainer)container).EnsureControlVisible(button);
            await WaitFrames();
            await Press(button);
        }
        await PressInColumn("CouncilOfficer_" + suggestion.AuthorId);
        var previewMap = Find<LordPreviewMap>("CouncilMap");
        var previewSummary = Find<Label>("CouncilMilitarySummary").Text;
        Check(previewMap.PrimaryTarget == suggestion.TargetId && Find<Button>("CouncilReview").Disabled &&
            Find<OptionButton>("MilitaryPosture").GetSelectedId() == 0, "preview map without drafting");
        var otherVoice = Find<Button>("CouncilVoice_" + policyAuthor.OfficerId);
        otherVoice.GetParent().GetParent().GetParent<ScrollContainer>().EnsureControlVisible(otherVoice);
        await WaitFrames();
        await Press(otherVoice);
        Check(Find<TextureRect>("CouncilSeat_" + suggestion.AuthorId).SelfModulate == Colors.White &&
            Find<TextureRect>("CouncilSeat_" + policyAuthor.OfficerId).SelfModulate != Colors.White,
            "listening keeps the proposal owner's portrait highlighted");
        Check(otherVoice.ButtonPressed && Find<Button>("CouncilOfficer_" + suggestion.AuthorId).ButtonPressed &&
            Find<Label>("CouncilResponse").Text.StartsWith(hud.MainHudLocalization!.GetOfficerName(world.GetOfficer(suggestion.AuthorId)!) + "草案") &&
            Find<Label>("CouncilResponse").Text.Contains(hud.MainHudLocalization.GetOfficerName(world.GetOfficer(policyAuthor.OfficerId)!)) &&
            Find<Label>("CouncilMilitarySummary").Text == previewSummary, "listen without changing preview owner");
        await Press("CouncilUseAll");
        var both = militarySession.Proposals.Single(x => x.OfficerId == suggestion.AuthorId);
        Check(Find<OptionButton>("CouncilDomestic").GetSelectedId() == (int)both.Domestic &&
            Find<OptionButton>("CouncilForeign").GetSelectedId() == (int)both.Foreign &&
            Find<OptionButton>("MilitaryPosture").GetSelectedId() == (int)suggestion.Posture + 1 &&
            Find<Button>("CouncilUse").Disabled && Find<Button>("CouncilUseMilitary").Disabled &&
            faction.LastAnnualPlan == beforeMilitary && Find<Button>("CouncilReview").Disabled == false,
            "use both from preview owner only");
        await Press("CouncilReset");
        GD.Print("COUNCIL PREVIEW OK");
        await PressInColumn("CouncilOfficer_" + policyAuthor.OfficerId);
        await Press("CouncilUse");
        await PressInColumn("CouncilOfficer_" + suggestion.AuthorId);
        Check(Find<Button>("CouncilUseMilitary").IsVisibleInTree() && !Find<Button>("CouncilUseMilitary").Disabled,
            $"military adoption available · {Find<Label>("CouncilMilitarySummary").Text} / {Find<Label>("MilitaryResponse").Text} / {Find<Button>("CouncilUseMilitary").Text}");
        await Press("CouncilUseMilitary");
        Check(Find<OptionButton>("MilitaryPosture").GetSelectedId() == (int)suggestion.Posture + 1 &&
            Find<Label>("CouncilResponse").Text.StartsWith(hud.MainHudLocalization!.GetOfficerName(world.GetOfficer(policyAuthor.OfficerId)!) + "草案") &&
            Find<Label>("MilitaryResponse").Text.StartsWith(hud.MainHudLocalization.GetOfficerName(world.GetOfficer(suggestion.AuthorId)!) + "草案") &&
            Find<Label>("MilitaryResponse").Text.Contains("提案") &&
            Find<OptionButton>("CouncilDomestic").GetSelectedId() == (int)policyAuthor.Domestic &&
            Find<Label>("MilitaryTally").IsVisibleInTree(), "military proposal preview and separate vote");
        await PressInColumn("CouncilOfficer_" + policyAuthor.OfficerId);
        Check(Find<Button>("CouncilUse").Disabled && !Find<Button>("CouncilUseMilitary").Disabled,
            "separate policy and military authors");
        await Press("CouncilReset");
        Check(Find<Label>("CouncilMilitarySummary").Text.Contains("未指定"), "reset both drafts");
        void ChooseMilitary(string name, int choice)
        {
            var field = Find<OptionButton>(name);
            field.Select(field.GetItemIndex(choice));
            field.EmitSignal(OptionButton.SignalName.ItemSelected, field.Selected);
        }
        var route = routes.First();
        ChooseMilitary("CouncilDomestic", (int)DomesticPolicy.Recovery);
        ChooseMilitary("CouncilForeign", (int)ForeignPolicy.Peaceful);
        ChooseMilitary("MilitaryPosture", (int)MilitaryPosture.Offensive + 1);
        Check(Find<Label>("CouncilCoordination").Text.Contains("休養生息") &&
            Find<Label>("MilitaryResponse").Text.Contains("求和"), "live policy conflict");
        await Press("CouncilReview");
        Check(Find<Label>("CouncilCoordinationReview").Text.Contains("求和"), "review retains policy conflict");
        await Press("CouncilBack");
        await Press("CouncilReset");
        Check(!Find<Label>("CouncilCoordination").Visible, "reset clears conflict");
        GD.Print("UNIFIED COUNCIL UI OK");
        var atlas = Find<LordPreviewMap>("CouncilMap");
        void MapButton(Vector2 point, MouseButton key, bool down)
        {
            var pointOnScreen = atlas.GlobalPosition + point;
            GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = key, Pressed = down,
                Position = pointOnScreen, GlobalPosition = pointOnScreen }, true);
        }
        async Task PickCity(int cityId)
        {
            var point = atlas.CityPoint(cityId);
            MapButton(point, MouseButton.Left, true);
            MapButton(point, MouseButton.Left, false);
            await WaitFrames();
        }
        var center = atlas.Size / 2;
        MapButton(center, MouseButton.WheelUp, true);
        MapButton(center, MouseButton.WheelUp, false);
        await WaitFrames();
        Check(atlas.Zoom > 1, "wheel zoom on council atlas");
        var beforePan = atlas.CityPoint(route.Source.Id);
        MapButton(center, MouseButton.Left, true);
        var end = center + new Vector2(24, 12);
        GetViewport().PushInput(new InputEventMouseMotion { Position = atlas.GlobalPosition + end,
            GlobalPosition = atlas.GlobalPosition + end, ButtonMask = MouseButtonMask.Left, Relative = end - center }, true);
        MapButton(end, MouseButton.Left, false);
        await WaitFrames();
        Check(atlas.CityPoint(route.Source.Id).DistanceTo(beforePan) > 10 && atlas.PendingSource == 0,
            "pan without selecting a city");
        await Press("AtlasReset");
        await PickCity(route.Source.Id);
        Check(atlas.PendingSource == route.Source.Id && atlas.PrimaryTarget == 0, "staged city leaves draft unchanged");
        await PickCity(route.Target.Id);
        var pathOnMap = atlas.AttackPath(atlas.PrimaryTarget);
        Check(pathOnMap.Length >= 2 && pathOnMap[0].DistanceTo(atlas.CityPoint(route.Source.Id)) < 1 &&
            pathOnMap[^1].DistanceTo(atlas.CityPoint(route.Target.Id)) < 1, "arrow follows road from base to target");
        Check(atlas.PrimaryTarget == route.Target.Id && Find<OptionButton>("MilitaryTarget").GetSelectedId() == route.Target.Id &&
            Find<OptionButton>("MilitarySource").GetSelectedId() == route.Source.Id &&
            Find<OptionButton>("MilitaryEnemy").GetSelectedId() == route.Target.OwnerFactionId &&
            faction.LastAnnualPlan == beforeMilitary && world.PendingCommands.Count == pendingBefore, "map updates only draft");
        ChooseMilitary("AtlasLayer", (int)CouncilIntel.Layer.Military);
        Check(atlas.CityHint(route.Source).Contains("可調") && world.Cities.Where(c => !world.CanFactionViewCity(id, c.Id))
            .All(c => atlas.CityHint(c).Contains("？")), "military layer respects scouting");
        ChooseMilitary("AtlasLayer", (int)CouncilIntel.Layer.Threat);
        Check(atlas.CityHint(route.Source).Contains("出兵後留守"), "threat layer after sortie");
        ChooseMilitary("AtlasLayer", (int)CouncilIntel.Layer.Supply);
        foreach (var stock in Enum.GetValues<CouncilIntel.Stock>())
        {
            ChooseMilitary("AtlasStock", (int)stock);
            Check(atlas.CityHint(route.Source).Contains(LordPreviewMap.StockName(stock, true)) &&
                world.Cities.Where(c => !world.CanFactionViewCity(id, c.Id)).All(c => atlas.CityHint(c).Contains("？")),
                "supply visibility " + stock);
        }
        ChooseMilitary("AtlasLayer", (int)CouncilIntel.Layer.Support);
        Check(atlas.SupportTarget == route.Target.Id && atlas.LayerKey.Contains("估援"), "reinforcement overlay");
        var alternateCity = world.Cities.First(c => c.OwnerFactionId > 0 && c.OwnerFactionId != id && c.Id != route.Target.Id);
        atlas.Highlight(route.Source.Id, route.Target.Id, alternateCity.Id, 0);
        ChooseMilitary("AtlasMode", 1);
        Check(atlas.SupportTarget == alternateCity.Id, "secondary support overlay");
        ChooseMilitary("AtlasMode", 0);
        Check(atlas.SupportTarget == route.Target.Id, "primary support restored");
        atlas.Highlight(route.Source.Id, route.Target.Id, 0, 0);
        await PressInColumn("CouncilOfficer_" + suggestion.AuthorId);
        Check(atlas.SupportTarget == suggestion.TargetId && atlas.IntelLayer == CouncilIntel.Layer.Support,
            "adviser preview refreshes intelligence");
        await Press("CouncilRulerDraft");
        Check(atlas.SupportTarget == route.Target.Id && world.PendingCommands.Count == pendingBefore,
            "intelligence returns to ruler route");
        ChooseMilitary("AtlasLayer", (int)CouncilIntel.Layer.Realm);
        Check(atlas.SupportTarget == 0 && !Find<OptionButton>("AtlasStock").Visible, "clear layer");
        GD.Print("ATLAS INTELLIGENCE OK");
        ChooseMilitary("AtlasMode", 1);
        await PickCity(route.Target.Id);
        Check(atlas.SecondaryTarget == 0 && atlas.PrimaryTarget == route.Target.Id, "duplicate target rejected");
        ChooseMilitary("AtlasMode", 2);
        await PickCity(route.Source.Id);
        Check(Find<OptionButton>("CouncilCity").GetSelectedId() == route.Source.Id &&
            atlas.PrimaryTarget == route.Target.Id, "map policy scope retains military order");
        ChooseMilitary("AtlasMode", 3);
        await PickCity(route.Target.Id);
        Check(Find<Label>("AtlasHint").Text == atlas.CityHint(route.Target), "inspect city");
        await Press("AtlasFocus");
        Check(new Rect2(Vector2.Zero, atlas.Size).HasPoint(atlas.CityPoint(route.Target.Id)), "focus selected route");
        await Press("CouncilReset");
        Check(atlas.PrimaryTarget == 0 && atlas.PendingSource == 0, "reset clears route");
        GD.Print("INTERACTIVE ATLAS OK");
        await PressInColumn("CompareTargets");
        Check(Find<VBoxContainer>("CouncilCandidates").GetChildCount() == routes.Length + 1 &&
            atlas.PrimaryTarget == 0, "comparison shows all eligible routes without editing");
        if (suggestion.TargetId > 0)
            Check(Find<Label>($"Advice_{suggestion.SourceId}_{suggestion.TargetId}").Text.Contains(
                hud.MainHudLocalization!.GetOfficerName(world.GetOfficer(suggestion.AuthorId)!)), "named officer recommendation");
        await PressInColumn($"Target_{route.Source.Id}_{route.Target.Id}");
        Check(atlas.PrimaryTarget == route.Target.Id && !Find<VBoxContainer>("CouncilCandidates").Visible &&
            Find<OptionButton>("MilitarySource").GetSelectedId() == route.Source.Id &&
            world.PendingCommands.Count == pendingBefore && faction.LastAnnualPlan == beforeMilitary, "comparison updates only ruler draft");
        await Press("CouncilReset");
        GD.Print("COUNCIL TARGETS OK");
        ChooseMilitary("MilitaryPosture", (int)MilitaryPosture.Limited + 1);
        ChooseMilitary("MilitaryEnemy", route.Target.OwnerFactionId);
        ChooseMilitary("MilitarySource", route.Source.Id);
        ChooseMilitary("MilitaryTarget", route.Target.Id);
        ChooseMilitary("MilitaryMonth", 6);
        await WaitFrames();
        Check(Find<OptionButton>("MilitarySecondary").GetItemIndex(route.Target.Id) < 0 &&
            Find<Button>("CouncilIntelligence").IsVisibleInTree(), "distinct campaign targets");
        await PressInColumn("CouncilIntelligence");
        var siege = Find<Label>("MilitarySiege");
        Check(siege.IsVisibleInTree() && siege.Text.Contains("側翼威脅") &&
            siege.Text.Contains(route.Scouted ? "攻城基準" : "敵情未明"), "live siege intelligence");
        await Press("CouncilBack");
        ChooseMilitary("MilitaryPosture", (int)MilitaryPosture.Defend + 1);
        Check(atlas.PrimaryTarget == 0 && !Find<Button>("CouncilIntelligence").Visible && !Find<OptionButton>("MilitaryTarget").IsVisibleInTree(),
            "no stale siege forecast on defense");
        ChooseMilitary("MilitaryPosture", (int)MilitaryPosture.Limited + 1);
        string objective = hud.MainHudLocalization!.GetCityName(route.Target);
        Check(Find<Label>("CouncilMilitarySummary").Text.Contains(objective) && faction.LastAnnualPlan == beforeMilitary,
            "military draft does not issue orders");
        await Press("CouncilReview");
        Check(Find<Label>("CouncilSiegeReview").Text.Contains(objective) &&
            Find<Label>("CouncilMilitaryReview").Text.Contains(objective) && !Find<Button>("CouncilConfirm").Disabled,
            "military-only revision");
        await Press("CouncilConfirm");
        Check(faction.LastAnnualPlan is { Military: { Month: 6 } action } issued &&
            action.TargetId == route.Target.Id && issued.Baseline == beforeMilitary.Baseline &&
            issued.Opinions.All(v => v.MilitaryPosition != null) &&
            issued.Target == beforeMilitary.Target && world.PendingCommands.Count == pendingBefore &&
            repo.SaveGame(path, world) && repo.LoadSavedGame(path)!.GetFaction(id)!.LastAnnualPlan!.Military == action,
            "military target survives reload without dispatch");
        await Press("CouncilButton");
        await Press("CouncilProgress");
        Check(Find<Label>("GovernanceMilitary").Text.Contains(objective), "military objective in report");
        Check(Find<Label>("GovernanceSiege").Text.Contains(objective) &&
            Find<Label>("GovernanceSiege").Text.StartsWith(AnnualReadiness.Summary(world, faction, faction.LastAnnualPlan!, true)),
            "current siege assessment in report");
        GD.Print("SIEGE OUTLOOK UI OK");
        await Press("CouncilBack");
        await Press("CouncilLater");
        GD.Print("MILITARY COUNCIL UI OK");
        var window = GetWindow();
        var designSize = window.ContentScaleSize;
        try
        {
            window.ContentScaleSize = new Vector2I(1280, 720);
            await WaitFrames();
            CheckRulerBar();
            await Press("CouncilButton");
            var compact = Find<Control>("CouncilPanel");
            ChooseMilitary("AtlasLayer", (int)CouncilIntel.Layer.Supply);
            await WaitFrames();
            Check(Find<OptionButton>("AtlasStock").IsVisibleInTree() &&
                Find<Label>("AtlasHint").Size.X >= 240 &&
                Find<Button>("AtlasReset").GetGlobalRect().End.X <= Find<Control>("CouncilMap").GetGlobalRect().End.X + 5,
                "compact supply controls fit");
            Check(GetViewport().GetVisibleRect().Encloses(compact.GetGlobalRect()) &&
                Find<Control>("CouncilMap").Size.Y >= 120 && Find<Button>("CouncilReview").IsVisibleInTree(),
                $"compact council {compact.GetGlobalRect()}");
            GD.Print($"COUNCIL ATLAS COMPACT OK {GetViewport().GetVisibleRect().Size} {Find<Control>("CouncilMap").GetGlobalRect()}");
            var committed = faction.LastAnnualPlan!;
            await PressInColumn("CompareTargets");
            var candidates = Find<Control>("CouncilCandidates");
            Check(candidates.IsVisibleInTree() && candidates.GetGlobalRect().End.X <= compact.GetGlobalRect().End.X,
                "compact comparison fits");
            await PressInColumn("CompareTargets");
            Check(!candidates.Visible, "collapse comparison");
            ChooseMilitary("MilitaryPosture", (int)MilitaryPosture.Defend + 1);
            await Press("CouncilReview");
            Check(!Find<Button>("CouncilConfirm").Disabled && Find<Label>("CouncilMilitaryReview").Text.Contains("固守"),
                "compact military revision");
            await Press("CouncilBack");
            await Press("CouncilLater");
            Check(faction.LastAnnualPlan == committed && world.PendingCommands.Count == pendingBefore &&
                Find<Label>("CouncilHudMilitary").Text.Contains(objective), "cancel retains ratified route");
            GD.Print("COMPACT COUNCIL CANCEL OK");
        }
        finally { window.ContentScaleSize = designSize; }
        await WaitFrames();
        // Reopen the saved military plan, then change authority and diplomacy without re-ratifying it.
        var restoredCouncil = repo.LoadSavedGame(path)!;
        var restoredBase = restoredCouncil.GetCity(route.Source.Id)!;
        restoredBase.PrefectAuthorizationType = PrefectAuthorizationType.None;
        hud.ApplyLoadedWorld(restoredCouncil);
        await WaitFrames();
        Check(Find<Label>("CouncilHudMilitary").Text.Contains("直轄，手動整備") &&
            Find<Control>("AnnualCouncil") == null, "restored route explains direct control");
        restoredBase.PrefectAuthorizationType = PrefectAuthorizationType.Half;
        hud.RefreshMonth();
        await WaitFrames();
        Check(Find<Label>("CouncilHudMilitary").Text.Contains("半權，手動整備"), "partial control status");
        var ceasefire = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(restoredCouncil, id, route.Target.OwnerFactionId);
        ceasefire.Status = DiplomacyStatusType.Truce;
        ceasefire.RemainingMonths = 2;
        hud.RefreshMonth();
        await WaitFrames();
        Check(Find<Label>("CouncilHudMilitary").Text.Contains("停戰") &&
            restoredCouncil.PendingCommands.Count == pendingBefore, "treaty overrides preparation status");
        await Press("CouncilButton");
        await Press("CouncilProgress");
        Check(Find<Label>("GovernanceMilitary").Text.Contains("停戰") && Find<Label>("GovernanceSiege") == null,
            "report suppresses obsolete forecast");
        await Press("CouncilBack");
        await Press("CouncilLater");
        GD.Print("COUNCIL READINESS RELOAD OK");
        await TestOfficerRequests(repo, path, hud, restoredCouncil, id);
    }

    private async Task TestOfficerRequests(WorldRepository repo, string path, HudController hud, WorldState w, int id)
    {
        var f = w.GetFaction(id)!;
        var officer = f.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>().First(o => o.Id != f.RulerOfficerId &&
            AnnualCouncil.Available(w, f, o) && w.GetCity(o.CityId)!.OfficerIds.Contains(o.Id));
        foreach (var member in f.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()) member.Loyalty = 90;
        officer.Loyalty = 45;
        w.OfficerRequests = new();
        OfficerRequests.Advance(w, id);
        var entry = w.OfficerRequests.Entries.Single();
        Check(entry.OfficerId == officer.Id && entry.Kind == OfficerRequestKind.Audience, "AZ1 applicant");
        hud.RefreshMonth();
        await WaitFrames();
        string key = $"Quest_request_{entry.Issued}_{entry.OfficerId}";
        await Press("QuestButton");
        Check(Find<Button>(key) != null, "AZ1 ruler inbox");
        await Press("Filter_requests");
        await Press("RequestRate_Off");
        await Press("RequestDefer");
        Check(entry.Status == RequestStatus.Deferred && Find<Button>("RequestDefer") == null &&
            repo.SaveGame(path, w), "AZ1 defer and save");
        await Press("QuestClose");
        var loaded = repo.LoadSavedGame(path)!;
        var board = loaded.OfficerRequests;
        Check(board.Frequency == RequestFrequency.Off && board.Entries.Single().Status == RequestStatus.Deferred,
            "AZ1 persisted frequency and deferral");
        hud.ApplyLoadedWorld(loaded);
        await WaitFrames();
        await Press("QuestButton");
        Check(Find<Button>(key) == null, "AZ1 deferred request hidden in ruler inbox");
        await Press("Filter_requests");
        await Press("RequestApprove");
        await Press("RequestBack");
        Check(board.Entries.Single().Status == RequestStatus.Deferred, "AZ1 preview has no effect");
        await Press("RequestApprove");
        await Press("RequestConfirm");
        Check(board.Entries.Single() is { Status: RequestStatus.Approved, AffectionChange: 2 } &&
            Find<Button>("RequestApprove") == null && Find<Button>(key).Text.Contains("已准許"), "AZ1 archive");
        await Press("RequestHistory");
        Check(Find<Button>(key) == null, "AZ1 closed request removed");
        await Press("QuestClose");
        GD.Print("AZ1 REQUESTS OK");
        await TestPersonnelRequests(repo, path, hud, loaded, id, officer.Id);
    }

    private async Task TestPersonnelRequests(WorldRepository repo, string path, HudController hud, WorldState w, int id, int actor)
    {
        var f = w.GetFaction(id)!;
        var o = w.GetOfficer(actor)!;
        var c = w.GetCity(o.CityId)!;
        int now = QuestRules.Date(w);
        o.Loyalty = 75;
        c.Gold = 5000;
        w.OfficerRequests = new();
        var reward = new OfficerRequest(id, f.RulerOfficerId, actor, c.Id, OfficerRequestKind.Reward, now, now + 1);
        w.OfficerRequests.Entries.Add(reward);
        await Press("QuestButton");
        await Press("Filter_requests");
        Check(Find<Label>("RequestEffect").Text.Contains("200") && Find<Label>("RequestEffect").Text.Contains("75 → 77"),
            "AZ2 shows payment and loyalty");
        await Press("RequestApprove");
        await Press("RequestBack");
        Check(c.Gold == 5000 && o.Loyalty == 75, "AZ2 preview is free");
        await Press("RequestApprove");
        await Press("RequestConfirm");
        Check(reward.Status == RequestStatus.Approved && c.Gold == 4800 && o.Loyalty == 77, "AZ2 payment once");
        await Press("QuestClose");
        var nominee = w.Officers.First(x => FreeOfficerMovement.IsFreeOfficer(w, x) && x.DisplacedRulerFactionId == 0);
        nominee.CityId = c.Id;
        w.OfficerRequests = new();
        w.OfficerRequests.Entries.Add(new(id, f.RulerOfficerId, actor, c.Id, OfficerRequestKind.Recommend, now, now + 1)
            { NomineeId = nominee.Id });
        Check(repo.SaveGame(path, w), "AZ2 save recommendation");
        var restored = repo.LoadSavedGame(path)!;
        Check(restored.OfficerRequests.Entries.Single().NomineeId == nominee.Id, "AZ2 fixed nominee after reload");
        hud.ApplyLoadedWorld(restored);
        await WaitFrames();
        await Press("QuestButton");
        await Press("Filter_requests");
        Check(Find<Label>("RequestEffect").Text.Contains("登用成功") &&
            Find<Button>($"Quest_request_{now}_{actor}").Text.Contains("舉薦"), "AZ2 pending hire and risk");
        await Press("RequestApprove");
        await Press("RequestConfirm");
        Check(restored.PendingCommands.Any(p => p.Type == CommandType.HireOfficer && p.TargetOfficerId == nominee.Id &&
            p.OfficerIds.SequenceEqual([actor])) && restored.GetCity(c.Id)!.Gold == 4800, "AZ2 envoy scheduled without advance payment");
        await Press("QuestClose");
        GD.Print("AZ2 PERSONNEL OK");
        await TestFieldRequest(repo, path, hud, restored, id);
    }

    private async Task TestFieldRequest(WorldRepository repo, string path, HudController hud, WorldState w, int id)
    {
        var f = w.GetFaction(id)!;
        var pair = (from city in w.Cities where city.OwnerFactionId == id
                    from next in city.ConnectedCityIds
                    let target = w.GetCity(next)
                    where target != null && target.OwnerFactionId > 0 && target.OwnerFactionId != id
                    from officer in city.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()
                    where officer.Id != f.RulerOfficerId && officer.CityId == city.Id && AnnualCouncil.Available(w, f, officer)
                        && CommandOfficerAssignmentRules.CanReceiveOrder(w, officer)
                    select (city, target, officer)).First();
        var (source, destination, volunteer) = pair;
        CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, id, destination.OwnerFactionId).RemainingMonths = 0;
        source.InfantryTroops = 4000;
        f.ForeignPolicy = ForeignPolicy.Assertive;
        f.LastAnnualPlan = null;
        volunteer.ActionPersonality = OfficerActionPersonality.Bold;
        volunteer.Leadership = 90;
        w.OfficerRequests = new();
        int now = QuestRules.Date(w);
        w.OfficerRequests.Entries.Add(new(id, f.RulerOfficerId, volunteer.Id, source.Id, OfficerRequestKind.Sortie, now, now + 1)
            { DestinationId = destination.Id, EnemyId = destination.OwnerFactionId });
        Check(repo.SaveGame(path, w), "AZ3 save sortie");
        var loaded = repo.LoadSavedGame(path)!;
        var request = loaded.OfficerRequests.Entries.Single();
        hud.ApplyLoadedWorld(loaded);
        await WaitFrames();
        int before = loaded.PendingCommands.Count;
        await Press("QuestButton");
        await Press("Filter_requests");
        Check(Find<Label>("RequestEffect").Text.Contains("編成") && Find<Button>("RequestApprove") == null,
            "AZ3 deployment replaces direct approval");
        await Press("RequestDeploy");
        var overlay = Find<Control>("AttackDialogOverlay");
        Check(overlay?.IsVisibleInTree() == true, "AZ3 attack editor visible");
        var options = (OptionButton)overlay!.FindChild("TargetCityOption", true, false);
        var tree = (Tree)overlay.FindChild("OfficerTable", true, false);
        Check(options.ItemCount == 1 && options.GetItemMetadata(0).AsInt32() == destination.Id &&
            hud.MilitaryGetCheckedTreeMetadataIds(tree).SequenceEqual([volunteer.Id]), "AZ3 fixed target and volunteer");
        await Press((Button)overlay.FindChild("CloseButton", true, false));
        Check(!overlay.IsVisibleInTree() && OfficerRequests.Open(request) && loaded.PendingCommands.Count == before &&
            loaded.GetCity(source.Id)!.InfantryTroops == 4000, "AZ3 cancel preserves request and resources");
        GD.Print("AZ3 FIELD OK");
        await TestRulerPromises(repo, path, hud, loaded, id, volunteer.Id);
    }

    private async Task TestRulerPromises(WorldRepository repo, string path, HudController hud, WorldState w, int id, int actor)
    {
        var f = w.GetFaction(id)!;
        var o = w.GetOfficer(actor)!;
        var c = w.GetCity(o.CityId)!;
        o.Loyalty = 75;
        c.Gold = 5000;
        int now = QuestRules.Date(w);
        var reward = new OfficerRequest(id, f.RulerOfficerId, actor, c.Id, OfficerRequestKind.Reward, now, now + 1);
        w.OfficerRequests = new() { Frequency = RequestFrequency.Off, Entries = [reward] };
        await Press("QuestButton");
        await Press("Filter_requests");
        await Press("RequestPromise");
        Check(Find<Label>("PromiseTerms").Text.Contains("200"), "AZ4 promise terms");
        await Press("PromiseBack");
        Check(reward.Status == RequestStatus.Pending, "AZ4 cancel preview");
        await Press("RequestPromise");
        await Press("PromiseConfirm");
        Check(reward.Status == RequestStatus.Promised && reward.PromiseDue == now + 5 && c.Gold == 5000 &&
            Find<Button>("RequestDecline") == null && repo.SaveGame(path, w), "AZ4 binding promise saved");
        await Press("QuestClose");
        var restored = repo.LoadSavedGame(path)!;
        hud.ApplyLoadedWorld(restored);
        await WaitFrames();
        Check(restored.OfficerRequests.Entries.Single().PromiseDue == now + 5, "AZ4 deadline restored");
        var missed = repo.LoadSavedGame(path)!;
        missed.Year = (now + 5) / 12;
        missed.Month = (now + 5) % 12 + 1;
        OfficerRequests.ClosePromiseMonth(missed, id);
        Check(missed.OfficerRequests.Entries.Single().Status == RequestStatus.Broken &&
            missed.GetOfficer(actor)!.Loyalty == 70 && repo.SaveGame(path, missed), "AZ4 save broken promise");
        var missedReload = repo.LoadSavedGame(path)!;
        OfficerRequests.ClosePromiseMonth(missedReload, id);
        OfficerRequests.Reconcile(missedReload, id);
        Check(missedReload.GetOfficer(actor)!.Loyalty == 70 &&
            missedReload.OfficerBonds.Any(b => b.From == actor && b.To == f.RulerOfficerId &&
                b.Memories.Contains("ruler_broke_word")), "AZ4 reload cannot repeat penalty");
        await Press("QuestButton");
        await Press("Filter_promises");
        Check(Find<Button>("RequestApprove").Text.Contains("履行"), "AZ4 promises tab");
        await Press("RequestApprove");
        await Press("RequestConfirm");
        Check(Find<Label>("PromiseResult").Text.Contains("已履約") &&
            restored.GetCity(c.Id)!.Gold == 4800 && restored.GetOfficer(actor)!.Loyalty == 77 &&
            restored.OfficerRequests.Entries.Single().AffectionChange == 2 &&
            repo.SaveGame(path, restored), "AZ4 journal settles once");
        await Press("QuestClose");
        var settled = repo.LoadSavedGame(path)!;
        OfficerRequests.Reconcile(settled, id);
        Check(settled.OfficerRequests.Entries.Single().Status == RequestStatus.Kept &&
            settled.OfficerBonds.Any(b => b.From == actor && b.To == f.RulerOfficerId && b.Memories.Contains("ruler_kept_word")) &&
            settled.GetOfficer(actor)!.Loyalty == 77, "AZ4 reload preserves memory without replay");
        GD.Print("AZ4 PROMISE OK");
    }

    private static void TestFreeStory(WorldRepository repo, string path)
    {
        WorldState Start(int faction)
        {
            var w = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
            foreach (var f in w.Factions) f.IsPlayer = f.Id == faction;
            w.Month = faction == 4 ? 2 : 3;
            return w;
        }
        foreach (int faction in new[] { 4, 2 })
        foreach (bool improve in new[] { false, true })
        {
            var w = Start(faction);
            int id = faction == 4 ? 5 : 9;
            var city = w.GetCity(id)!;
            city.Farm = city.Defense = 50;
            city.Gold = city.Food = 2000;
            bool convert = faction == 2 && improve;
            if (!convert) StoryExperience.Apply(w, StoryPreferences.Free);
            StoryRules.Collect(w);
            FactionMissions.Collect(w);
            StoryEventRules.Collect(w);
            var parent = StoryEventRules.Pending(w, faction)!;
            Check(StoryRules.Pending(w, faction) != null && StoryEventRules.Resolve(w, parent, true), "story choices remain");
            if (convert) StoryExperience.Apply(w, StoryPreferences.Free);
            Check(!w.Quests.Any(q => q.FactionId == faction) && w.StoryDevelopments.Count == 1 &&
                !EdictRules.IssueOrder(w, faction, EdictRules.Grain, 0), "free story suppresses player tasks");
            Check(repo.SaveGame(path, w), "save story settings");
            w = repo.LoadSavedGame(path)!;
            Check(w.StoryOptions == StoryPreferences.Free, "free story saved");
            city = w.GetCity(id)!;
            int gold = city.Gold;
            if (improve) city.Farm = city.Defense = 90;
            if (convert) StoryExperience.Apply(w, StoryPreferences.Full);
            w.Month += 3;
            QuestRules.Update(w, true);
            StoryEventRules.Collect(w);
            string expected = faction == 4 ? (improve ? "ye_settlement" : "ye_shortage") :
                (improve ? "luoyang_watch" : "luoyang_repairs");
            Check(StoryEventRules.Pending(w, faction)?.EventId == expected && city.Gold == gold, "independent route " + expected);
            city.Farm = city.Defense = improve ? 1 : 100;
            Check(StoryEventRules.Pending(w, faction)?.EventId == expected, "issued outcome stable");
        }
        var auto = Start(4);
        StoryExperience.Apply(auto, StoryPreferences.Strategy);
        StoryRules.Collect(auto);
        StoryEventRules.Collect(auto);
        StoryExperience.Automate(auto, 4);
        Check(StoryRules.Pending(auto, 4) == null && StoryEventRules.Pending(auto, 4) == null &&
            auto.StoryEvents.Any(e => e.FactionId == 4 && e.Status is StoryEventStatus.Accepted or StoryEventStatus.Declined),
            "strategy resolves story");
        var active = Start(2);
        QuestRules.Prepare(active);
        var farm = active.Quests.Single(q => q.Id == "farm");
        Check(QuestRules.Accept(active, farm) && EdictRules.IssueOrder(active, 2, EdictRules.Grain, 0), "active requests");
        int deadline = farm.Deadline, reply = EdictRules.Find(active, 2)!.ReplyBy;
        StoryExperience.Apply(active, StoryPreferences.Free);
        Check(repo.SaveGame(path, active), "save paused requests");
        active = repo.LoadSavedGame(path)!;
        active.Month += 4;
        QuestRules.Update(active, true);
        Check(EdictRules.PendingCount(active, 2) == 0 && active.Quests.All(q => q.FactionId != 2), "requests paused");
        StoryExperience.Apply(active, StoryPreferences.Full);
        Check(active.Quests.Single(q => q.Id == "farm").Deadline == deadline + 4 &&
            EdictRules.Find(active, 2)!.ReplyBy == reply + 4, "restore remaining months");
        GD.Print("FREE STORY ROUTES OK");
    }

    private async Task TestStabilityWarning(WorldRepository repo, HudController hud)
    {
        var world = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
        foreach (var faction in world.Factions) faction.IsPlayer = faction.Id == 1;
        world.Month = 2;
        StoryRules.Collect(world);
        StoryRules.Finish(world, 1, StoryRules.Pending(world, 1)!);
        var seat = world.Cities.First(c => c.OwnerFactionId == 1 && c.OfficerIds.Count > 0);
        QuestRules.StartTask(world, 1, seat.Id, FactionMissions.For("succession_stability")!.Task);
        world.QuestTrackerCollapsed = true;
        seat.Gold = 200;
        seat.Food = 1499;
        seat.Loyalty = 60;
        hud.ApplyLoadedWorld(world);
        await WaitFrames();
        await Press("StabilityAlert");
        await Press("QuestLocate");
        Check(hud.MainHudSelectedCity == seat, "locate untracked successor city");
        await Press("EndTurnButton");
        await Press("ReviewStability");
        await Press("StabilityRelief");
        var dialog = Find<Control>("CivilReliefDialogOverlay");
        var food = (SpinBox)dialog.FindChild("FoodSpinBox", true, false);
        var gold = (SpinBox)dialog.FindChild("GoldSpinBox", true, false);
        Check(dialog.IsVisibleInTree() && gold.Value == 100 && food.Value == 0 && seat.Gold == 200,
            "relief suggestion without spending");
        food.Value = 1000;
        Check(((Label)dialog.FindChild("SummaryLabel", true, false)).Text.Contains("499/500"), "live grain warning");
        food.Value = 0;
        var confirm = (Button)dialog.FindChild("ConfirmButton", true, false);
        Check(!confirm.Disabled, "relief officer selected");
        await Press(confirm);
        Check(seat.Gold == 100 && seat.Loyalty == 60 && Find<Button>("StabilityAlert") == null &&
            StabilityForecast.For(world, 1) is { QueuedGain: 10, Loyalty: 70, Used: true }, "queued relief clears alert");
        seat.Food = 499;
        hud.RefreshMonth();
        await WaitFrames();
        await Press("StabilityAlert");
        Check(Find<Button>("StabilityRelief") == null, "no duplicate relief for grain shortage");
        await Press("QuestClose");
        GD.Print("STABILITY WARNING UI OK");
    }

    private static void TestMissionHandover(WorldRepository repo, string path)
    {
        var locale = new LocalizationService();
        locale.Load();
        var w = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
        foreach (var f in w.Factions) f.IsPlayer = f.Id == 1;
        w.Month = 2;
        StoryRules.Collect(w);
        FactionMissions.Collect(w);
        var levy = w.Quests.Single(q => q.Id == "levies");
        int founder = levy.AssignedRulerId;
        int deadline = levy.Deadline;
        levy.Tracked = true;
        w.GetCity(levy.CityId)!.AddTroops(TroopType.Infantry, 300);
        var turn = new TurnManager();
        turn.Initialize(w);
        var resolver = new CommandResolver();
        resolver.Initialize(turn, new CombatResolver(), locale);
        Check(resolver.ResolvePlayerRulerChange(1, 1).Success, "voluntary handover");
        QuestRules.Update(w, false);
        Check(levy.AssignedRulerId == 1 && levy.OriginalRulerId == founder && levy.Tracked &&
            levy.Current - levy.Baseline == 300 && levy.Deadline == deadline, "preserve levy and tracker");
        var stability = w.Quests.Single(q => q.Id == "succession_stability");
        var city = w.GetCity(stability.CityId)!;
        city.Gold = 100;
        city.Loyalty = 50;
        city.Food = 1500;
        Check(StabilityForecast.For(w, 1)!.Relief() == (100, 1000), "mixed relief keeps grain reserve");
        city.Food--;
        Check(StabilityForecast.For(w, 1)!.Relief() == (100, 0), "partial plan preserves 500 grain");
        city.Loyalty = 70;
        city.Food = 500;
        Check(StabilityForecast.For(w, 1) is { AtRisk: false }, "exact stability thresholds");
        var recruit = new PendingCommandData { Type = CommandType.Recruit, ActorFactionId = 1,
            SourceCityId = city.Id, TroopsToSend = 200 };
        w.PendingCommands.Add(recruit);
        Check(StabilityForecast.For(w, 1) is { RecruitLoss: 2, AtRisk: true }, "recruitment risk");
        w.PendingCommands.Remove(recruit);
        int originalDeadline = stability.Deadline;
        stability.Deadline = QuestRules.Date(w) + stability.Goal;
        Check(StabilityForecast.For(w, 1) is { MustMaintain: true, TooLate: false }, "last chance to start streak");
        stability.Deadline--;
        Check(StabilityForecast.For(w, 1) is { TooLate: true }, "cannot restart before deadline");
        stability.Deadline = originalDeadline;
        QuestRules.Update(w, true);
        Check(stability.Current == 0, "no credit in issue month");
        w.Month++;
        QuestRules.Update(w, true);
        QuestRules.Update(w, true);
        Check(stability.Current == 1 && repo.SaveGame(path, w), "one credit per month");
        w = repo.LoadSavedGame(path)!;
        levy = w.Quests.Single(q => q.Id == "levies");
        stability = w.Quests.Single(q => q.Id == "succession_stability");
        city = w.GetCity(stability.CityId)!;
        Check(levy.HandoverCount == 1 && stability.Current == 1 && levy.OriginalRulerId == founder, "handover save");
        w.PendingSuccessionRecords.Add(new() { FactionId = 1, PreviousRulerOfficerId = 1, CandidateOfficerIds = [founder] });
        w.GetFaction(1)!.RulerOfficerId = 0;
        QuestRules.Update(w, true);
        Check(levy.Status == QuestStatus.Active && stability.Current == 1, "suspend while succession pending");
        turn.Initialize(w);
        Check(resolver.ResolvePlayerSuccession(1, founder).Success && levy.HandoverCount == 2 &&
            stability.HandoverCount == 1 && stability.AssignedRulerId == founder && stability.Current == 1 &&
            levy.Deadline == deadline, "second succession keeps deadlines");
        w.Month++;
        city.Food = 499;
        QuestRules.Update(w, true);
        Check(stability.Current == 0, "low grain breaks streak");
        city.Food = 500;
        w.GetCity(levy.CityId)!.AddTroops(TroopType.Infantry, 300);
        for (int i = 0; i < 2; i++) { w.Month++; QuestRules.Update(w, true); }
        Check(stability.Current == 2 && levy.Status == QuestStatus.Completed && levy.RewardedRulerId == founder,
            "mission reward goes to completing ruler");
        int gold = city.Gold;
        w.Month++;
        QuestRules.Update(w, true);
        QuestRules.Update(w, true);
        Check(stability.Status == QuestStatus.Completed && stability.RewardedRulerId == founder &&
            city.Gold == gold + stability.Reward && resolver.ResolvePlayerRulerChange(1, 1).Success &&
            w.Quests.Count(q => q.Id == stability.Id) == 1 && levy.RewardedRulerId == founder &&
            stability.AssignedRulerId == founder, "no reward replay after changing back");
        GD.Print("MISSION HANDOVER OK");
    }

    private static void TestStoryContinuity(WorldRepository repo, string path)
    {
        var locale = new LocalizationService();
        locale.Load();
        var w = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
        foreach (var f in w.Factions) f.IsPlayer = f.Id == 2;
        w.Month = 3;
        var faction = w.GetFaction(2)!;
        var city = w.GetCity(9)!;
        city.Gold = 100;
        city.Defense = 50;
        StoryRules.Collect(w);
        StoryEventRules.Collect(w);
        var entry = StoryEventRules.Pending(w, 2)!;
        Check(entry.RulerId == 127 && entry.EventId == "luoyang_guard", "original guard ruler");
        w.PendingSuccessionRecords.Add(new() { FactionId = 2, PreviousRulerOfficerId = 127, CandidateOfficerIds = [21] });
        faction.RulerOfficerId = 0;
        Check(StoryEventRules.Pending(w, 2) == null && entry.Status == StoryEventStatus.Pending, "suspend pending decision");
        var turn = new TurnManager();
        turn.Initialize(w);
        var resolver = new CommandResolver();
        resolver.Initialize(turn, new CombatResolver(), locale);
        resolver.ResolvePlayerSuccession(2, 21);
        var chapter = StoryRules.Pending(w, 2)!;
        Check(chapter.Speaker == 21 && StoryDialogue.BuildChapter(w, chapter, locale).Lines.Last().OfficerId == 21 &&
            StoryDialogue.Build(w, entry, locale)!.Lines.Last().OfficerId == 21 &&
            StoryEventRules.Pending(w, 2) == entry && entry.RulerId == 21, "successor speaks and decides");
        city.Gold = 450;
        Check(!StoryEventRules.Resolve(w, entry, true, StoryEventRules.Limited), "reject stale partial funding");
        city.Gold = 74;
        Check(!StoryEventRules.Resolve(w, entry, true, StoryEventRules.Limited), "cannot overspend partial funding");
        city.Gold = 100;
        Check(!StoryEventRules.Resolve(w, entry, true) && StoryEventRules.Resolve(w, entry, true, StoryEventRules.Limited) &&
            !StoryEventRules.Resolve(w, entry, true, StoryEventRules.Limited) && city.Gold == 25 && city.Defense == 53 &&
            w.Quests.Single(q => q.Id == "luoyang_walls").AssignedRulerId == 21 && repo.SaveGame(path, w),
            "limited funding starts main quest exactly once");
        w = repo.LoadSavedGame(path)!;
        var previous = StoryEventRules.Decision(w, "luoyang_guard")!;
        Check(previous.RulerId == 21 && previous.ChoiceId == StoryEventRules.Limited && previous.ChoiceLabel == "先補門閂",
            "save actual decision maker and option");
        w.GetFaction(2)!.RulerOfficerId = 127;
        var task = w.Quests.Single(q => q.Id == "luoyang_walls");
        w.GetCity(9)!.Defense = task.Goal;
        w.Month = 4;
        QuestRules.Update(w, true);
        w.Month = 6;
        StoryEventRules.Collect(w);
        Check(task.Status == QuestStatus.Completed && previous.RulerId == 21 &&
            StoryEventRules.Pending(w, 2) is { EventId: "luoyang_watch", RulerId: 127 }, "inherited quest follow-up");
        GD.Print("STORY SUCCESSION AND LIMITED FUNDING OK");
    }

    private static void TestOriginalPreferences(WorldRepository repo)
    {
        var rules = StoryContent.Current.Rules;
        int cases = 0;
        foreach (var source in StoryContent.Current.Events)
        {
            var ai = source.MainAi!;
            Check(ai is { Slot: 0, Action: not null } && ai.Valid(null), source.Id + " ruler preference");
            var world = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
            world.Year = source.Year;
            world.Month = source.Month;
            StoryEventRecord Copy(string id) => StoryEventRules.Originals.Single(d => d.Key.EventId == id).Key with { };
            if (source.Parent != null)
            {
                var parent = Copy(source.Parent);
                parent.ChoiceId = source.ParentChoice;
                parent.Status = source.Path == StoryEventRules.Branch.Declined ? StoryEventStatus.Declined : StoryEventStatus.Accepted;
                world.StoryEvents.Add(parent);
                if (source.RequiredQuest != null)
                {
                    world.Quests.RemoveAll(q => q.Id == source.RequiredQuest);
                    world.Quests.Add(new QuestProgress { Id = source.RequiredQuest, CityId = parent.CityId,
                        FactionId = parent.FactionId, Status = source.Path == StoryEventRules.Branch.Success ?
                            QuestStatus.Completed : QuestStatus.Failed });
                }
            }
            var entry = Copy(source.Id);
            if (source.Targets != null)
                entry = source.Targets.Bind(world, entry, source.Conditions) ?? throw new InvalidOperationException(source.Id);
            world.StoryEvents.Add(entry);
            var ruler = world.GetOfficer(source.Ruler)!;
            var city = world.GetCity(entry.CityId)!;
            bool relief = source.Effect.Loyalty > 0;
            int baseline = relief ? rules.AiLoyaltyBelow : rules.AiDefenseBelow;
            void SetNeed(int value)
            {
                if (relief) city.Loyalty = value;
                else city.Defense = value;
            }
            bool Accept() => StoryEventRules.Plan(world, entry, out _).Accept;
            int original = ai.Score(world, entry);
            GD.Print($"MAIN AI {source.Id} {ruler.Temperament}/{ruler.ActionPersonality} {baseline} -> {baseline + original}");
            Check(original != 0, source.Id + " original ruler bias");
            foreach (var tone in Enum.GetValues<OfficerTemperament>().Where(v => v != OfficerTemperament.Auto))
            foreach (var action in Enum.GetValues<OfficerActionPersonality>())
            {
                ruler.Temperament = tone;
                ruler.ActionPersonality = action;
                int threshold = baseline + ai.Score(world, entry);
                city.Food = rules.AiFoodReserve + source.Effect.Food;
                city.Gold = rules.AiGoldReserve + source.Effect.Gold;
                SetNeed(threshold);
                Check(!Accept(), source.Id + " strict threshold");
                SetNeed(threshold - 1);
                Check(Accept(), source.Id + " accepts at reserve");
                if (source.Effect.Food > 0) city.Food--;
                else city.Gold--;
                if (source.Limited != null)
                    Check(StoryEventRules.Plan(world, entry, out _) is { Accept: true, Choice: StoryEventRules.Limited },
                        source.Id + " reduced cost at reserve");
                else
                {
                    Check(!Accept(), source.Id + " both options below reserve");
                    var alternative = source.Choices!.Single();
                    city.Food = rules.AiFoodReserve + alternative.Effect.Food;
                    city.Gold = rules.AiGoldReserve + alternative.Effect.Gold;
                    if (relief) city.Defense = 50;
                    else city.Loyalty = 50;
                    var plan = StoryEventRules.Plan(world, entry, out _);
                    Check(plan.Accept && plan.Choice == alternative.Id, source.Id + " affordable alternative");
                }
                city.Food = rules.AiFoodReserve + (source.Effect.Food + 1) / 2 - 1;
                city.Gold = rules.AiGoldReserve + (source.Effect.Gold + 1) / 2 - 1;
                Check(!Accept() && entry.Status == StoryEventStatus.Pending, source.Id + " protects reserve");
                cases++;
            }
        }
        GD.Print($"ORIGINAL PERSONALITY {cases} OK");
    }

    private async Task TestStoryPersonality(WorldRepository repo, LocalizationService locale)
    {
        const string id = "ye_relief";
        void Select(string field, int index)
        {
            var picker = Find<OptionButton>(field);
            picker.Select(index);
            picker.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        }
        await Press("StoryBranch");
        await Press("BranchTargets");
        Select("TargetCity", (int)StoryCity.OfficerHome);
        Select("TargetOfficer", (int)StoryOfficer.Closest);
        Select("TargetTemperament", (int)OfficerTemperament.Grateful);
        Select("TargetActionPersonality", (int)OfficerActionPersonality.Bold + 1);
        await Press("TargetApply");
        await Press("BranchApply");
        await Press("StoryChoices");
        await Press("ChoiceAdd");
        var title = Find<LineEdit>("ChoiceTitle0");
        title.Text = "答謝";
        title.EmitSignal(LineEdit.SignalName.TextChanged, title.Text);
        Select("ChoiceActor0", 1);
        Find<SpinBox>("ChoiceGrateful0").Value = 10;
        Find<SpinBox>("ChoiceActionBold0").Value = 6;
        Find<SpinBox>("ChoiceActionCalm0").Value = -20;
        Find<SpinBox>("ChoiceBond0").Value = 2;
        await Press("ChoicePolicy0");
        await Press("PolicyState");
        await Press("StateAllAdd");
        Select("StateAllKind0", (int)StoryCheckKind.Temperament);
        await WaitFrames();
        Select("StateAllOfficer0", 1);
        Select("StateAllTemperament0", (int)OfficerTemperament.Grateful - 1);
        await Press("StateAllAdd");
        Select("StateAllKind1", (int)StoryCheckKind.ActionPersonality);
        await WaitFrames();
        Select("StateAllOfficer1", 1);
        Select("StateAllActionPersonality1", (int)OfficerActionPersonality.Bold);
        await Press("StateChangeAdd");
        Select("StateAction0", (int)StoryWrite.AddLoyalty);
        await WaitFrames();
        Select("StateOfficer0", 1);
        Find<SpinBox>("StateValue0").Value = 7;
        await Press("StateApply");
        await Press("PolicyApply");
        await Press("ChoiceApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var edit = StoryWorkshop.Find(id)!;
        var choice = edit.Choices!.Single();
        Check(choice.Ai is { Slot: 1, Grateful: 10, BondWeight: 2 } &&
            choice.Ai.Action is { Bold: 6, Calm: -20 } && edit.Targets!.ActionPersonality == OfficerActionPersonality.Bold &&
            choice.State!.All! is [{ Slot: 1 }, { Slot: 1, Kind: StoryCheckKind.ActionPersonality, Key: "Bold" }] &&
            choice.State.Changes!.Single().Slot == 1 &&
            edit.Targets!.Temperament == OfficerTemperament.Grateful, "AI and actor editor roundtrip");
        Check(!choice.Ai!.Valid(null) && !choice.State!.Valid(null, true, _ => false) &&
            !(choice.Ai with { Slot = 0 }).Valid(edit.Targets), "reject missing actor or ruler self-bond");
        Check(!(choice.Ai! with { Action = new(Cunning: -101) }).Valid(edit.Targets) &&
            !(choice.Ai with { Action = new(Balanced: 101) }).Valid(edit.Targets), "action score limits");
        var allScores = new StoryActionScores(1, 2, 3, 4, 5, 6, 7);
        Check(Enum.GetValues<OfficerActionPersonality>().Select(allScores.For).SequenceEqual(Enumerable.Range(1, 7)),
            "seven independent action modifiers");
        foreach (int affinity in new[] { 80, -60, -100, 0 })
        {
            var w = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
            var faction = w.GetFaction(4)!;
            foreach (var f in w.Factions) f.IsPlayer = false;
            w.Month = 2;
            var city = w.GetCity(5)!;
            city.Loyalty = 40;
            city.Food = affinity == 0 ? 500 : 1500;
            foreach (int officer in faction.OfficerIds) w.GetOfficer(officer)!.Temperament = OfficerTemperament.Balanced;
            var actor = city.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>().First(o => o.Id != faction.RulerOfficerId);
            actor.Temperament = OfficerTemperament.Grateful;
            actor.Loyalty = 50;
            w.OfficerBonds.Add(new(actor.Id, faction.RulerOfficerId, affinity, 0, 0, []));
            var key = StoryEventRules.Events.Single(d => d.Key.EventId == id).Key;
            actor.ActionPersonality = OfficerActionPersonality.Balanced;
            Check(edit.Targets!.Bind(w, key, null) == null &&
                (edit.Targets with { ActionPersonality = OfficerActionPersonality.Balanced }).Bind(w, key, null)?.TargetOfficerId == actor.Id,
                "balanced is a specific action filter");
            actor.ActionPersonality = OfficerActionPersonality.Bold;
            var binding = edit.Targets!.Bind(w, key, null)!;
            int boldScore = choice.Ai!.Score(w, binding);
            actor.ActionPersonality = OfficerActionPersonality.Calm;
            Check(!choice.State!.Matches(w, binding) && choice.Ai.Score(w, binding) == boldScore - 26,
                "action condition and additive scoring");
            actor.ActionPersonality = OfficerActionPersonality.Bold;
            if (affinity == -60)
                Check(boldScore == 4 && (choice.Ai with { Action = null }).Score(w, binding) == -2, "bold changes ranking");
            Check(binding.TargetOfficerId == actor.Id && choice.State!.Matches(w, binding) && !choice.State.Matches(w),
                "bound personality and no missing actor fallback");
            var condition = new StoryStateRules([new(StoryCheckKind.Loyalty, Value: 57, Slot: 1)]);
            var script = new StoryPerformance([new("選擇", Choices: [new("答謝", 2, State: choice.State), new("略過", 0)]),
                new("領命", StoryRole.Target1, State: condition)]);
            var route = new StoryConversation(script, w, binding, null, true);
            Check(script.Valid(false, edit.Targets) && !script.Valid(true, null) && route.Next(2) == 0 &&
                route.Pick(0, 0, "答謝") && route.Next(2) == 2 && actor.Loyalty == 50, "bound dialogue reaction");
            route.Rewind(0);
            Check(route.Next(2) == 0, "rewind bound effect");
            StoryEventRules.Collect(w);
            var result = w.StoryEvents.Single(e => e.EventId == id);
            Check(result.TargetOfficerId == actor.Id && (affinity == 0 ? result.Status == StoryEventStatus.Declined :
                result.Status == StoryEventStatus.Accepted && result.ChoiceId == (affinity != -100 ? choice.Id : null)) &&
                actor.Loyalty == (affinity is 80 or -60 ? 57 : 50), "AI personality ranking and reserve " + affinity);
        }
        var flag = new StoryStateRules(Changes: [new(StoryWrite.FlagOn, "聽取")]);
        var listen = new StoryAiPreference(1, Action: new(Bold: 6, Calm: -6));
        var act = new StoryPerformance([new("提議", Choices: [
            new("聽取", 2, State: flag, Ai: listen),
            new("拒絕", 0, Decision: new(false), Ai: new(1, Grateful: 2))]),
            new("答覆", Choices: [
                new("同意", 0, State: new([new(StoryCheckKind.FlagOn, "聽取")]), Decision: new(true, choice.Id), Ai: listen),
                new("放棄", 0, Decision: new(false), Ai: new(1, Grateful: 1))])]);
        foreach (bool linked in new[] { true, false })
        {
            var performance = linked ? act : new StoryPerformance([act.Lines[0], new("完")]);
            StoryWorkshop.Save(id, edit with { Performance = performance }, locale);
            var sim = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
            var w = sim.World;
            foreach (int officer in w.GetFaction(4)!.OfficerIds) w.GetOfficer(officer)!.Temperament = OfficerTemperament.Grateful;
            foreach (int officer in w.GetFaction(4)!.OfficerIds) w.GetOfficer(officer)!.ActionPersonality = OfficerActionPersonality.Bold;
            w.GetCity(5)!.Food = 1600;
            w.GetCity(5)!.Loyalty = 45;
            sim.Advance();
            var pending = sim.Current(id)!;
            var speaker = w.GetOfficer(pending.TargetOfficerId!.Value)!;
            speaker.ActionPersonality = OfficerActionPersonality.Calm;
            Check(!StoryEventRules.Plan(w, pending, out var refusal).Accept && refusal?.Replies.Length == 1,
                "calm actor prefers refusal");
            speaker.ActionPersonality = OfficerActionPersonality.Bold;
            var answer = StoryEventRules.Plan(w, pending, out var preview);
            Check(answer.Choice == choice.Id && preview?.Replies.Length == (linked ? 2 : 1) &&
                !w.StoryFlags.Contains("聽取") && !pending.DialogueSeen, "AI preview isolation");
            w.GetFaction(4)!.IsPlayer = false;
            StoryEventRules.Collect(w);
            Check(pending.ChoiceId == choice.Id && pending.DialogueSeen && pending.Replies!.Length == (linked ? 2 : 1) &&
                w.StoryFlags.Contains("聽取") && w.GetCity(5)!.Food == 1400, "AI dialogue and one payment");
        }
        await Press("EditorReset");
        await Press("EditorReset");
        GD.Print("STORY PERSONALITY OK");
    }

    private async Task TestMultiTargets(WorldRepository repo, LocalizationService locale, string path)
    {
        const string id = "ye_relief";
        void Select(string field, int n)
        {
            var picker = Find<OptionButton>(field);
            picker.Select(n);
            picker.EmitSignal(OptionButton.SignalName.ItemSelected, n);
        }
        await Press("StoryBranch");
        await Press("BranchTargets");
        Select("TargetOfficer", (int)StoryOfficer.LeastLoyal);
        Select("TargetFaction", (int)StoryFaction.StrongestRival);
        await Press("TargetAdd");
        Select("TargetCity", (int)StoryCity.Fixed);
        Select("TargetOfficer", (int)StoryOfficer.LeastLoyal);
        Select("TargetFaction", (int)StoryFaction.StrongestRival);
        await Press("TargetEffects");
        await Press("ImpactAdd");
        Check(Find<Button>("ImpactApply").Disabled, "reject empty effects");
        Find<SpinBox>("ImpactLoyalty").Value = 8;
        await Press("ImpactApply");
        Check(Find<Button>("TargetRemove").Disabled, "referenced slot protected");
        await Press("TargetApply");
        await Press("BranchApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var edit = StoryWorkshop.Find(id)!;
        var rules = edit.Targets!;
        Check(rules.Extra?.Length == 1 && rules.Effects?.Single() is { Slot: 2, Loyalty: 8 }, "multiple slots UI roundtrip");
        async Task OpenEvent(string eventId)
        {
            var list = Find<OptionButton>("EditEvent");
            Select("EditEvent", Enumerable.Range(0, list.ItemCount).Single(i => list.GetItemMetadata(i).AsString() == eventId));
            await WaitFrames();
        }
        await OpenEvent("ye_reserve");
        await Press("StoryBranch");
        await Press("BranchTargets");
        Select("TargetSource", 2);
        Select("TargetCity", (int)StoryCity.Remembered);
        Select("TargetOfficer", (int)StoryOfficer.Remembered);
        Select("TargetFaction", (int)StoryFaction.Remembered);
        await Press("TargetApply");
        await Press("BranchApply");
        await Press("EditorSave");
        Check(StoryWorkshop.Find("ye_reserve")?.Targets is { FromEvent: id, FromSlot: 2 }, "memory picker roundtrip");
        await OpenEvent(id);
        var zero = new StoryEventRules.Terms(0, 0, 0, 0);
        var odds = new StoryOdds(50, zero, Weights: new(1, 1, [new("great", "大成功", true, 1, zero)]));
        var copy = StoryWorkshop.Read(edit, locale, GameLanguage.TraditionalChinese) with { Body = "{5}/{2.5}/{2.6}/{2.1}" };
        rules = rules with { Effects = [rules.Effects![0], new(1, StoryWhen.Declined, Loyalty: -4),
            new(2, StoryWhen.Failure, "help", Relation: -7), new(2, StoryWhen.Success, "help", "great", Loyalty: 5),
            new(1, StoryWhen.Selected, "help", Defense: 3), new(2, StoryWhen.Success, "help", Popularity: 2)] };
        edit = edit with { Zh = copy, En = copy, Policy = new(zero, null), Targets = rules,
            Choices = [new("help", "派人協助", zero, Odds: odds)] };
        StoryWorkshop.Save(id, edit, locale);
        var child = StoryGraphEdits.Event("ye_reserve");
        var recall = new StoryTargets(StoryCity.Remembered, StoryOfficer.Remembered, StoryFaction.Remembered,
            FromEvent: id, FromSlot: 2);
        Check(child.Targets == recall, "source slot selectors");
        child = child with { Zh = StoryWorkshop.Read(child, locale, GameLanguage.TraditionalChinese),
            Targets = recall, Branch = StoryWorkshop.Routing(child) with { Parent = null, Path = StoryEventRules.Branch.Start } };
        StoryWorkshop.Save(child.Id, child, locale);
        foreach (var invalid in new[] { recall with { FromSlot = 3 }, recall with { FromEvent = child.Id } })
        {
            bool rejected = false;
            try { StoryWorkshop.Save(child.Id, child with { Targets = invalid }, locale); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected, "reject missing or cyclic target memory");
        }
        StoryWorkshop.Load(locale);
        var sim = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
        var world = sim.World;
        var city = world.GetCity(5)!;
        city.Defense = 40;
        city.Loyalty = 40;
        foreach (int officer in city.OfficerIds) world.GetOfficer(officer)!.Loyalty = 50;
        sim.Advance();
        var pending = sim.Current(id)!;
        var second = StoryTargets.Binding(pending, 2)!;
        Check(second.OfficerId != pending.TargetOfficerId && second.FactionId != pending.TargetFactionId, "distinct auto targets");
        string name = locale.GetOfficerName(world.GetOfficer(second.OfficerId!.Value)!);
        Check(StoryDialogue.DecisionText(locale, id, "", city, world, pending).Contains("/" + name + "/" +
            locale.GetFactionName(world, second.FactionId!.Value) + "/" + locale.GetCityName(city)), "indexed fields");
        Check(recall.Bind(world, pending, null) == null, "pending decisions cannot provide memory");
        var different = new StoryTargets(StoryCity.LeastFood, Extra: [new(StoryCity.LeastFood)]).Bind(world, pending, null);
        Check(different != null && different.CityId != different.ExtraTargets!.Single().CityId, "distinct ranked cities");
        Check(repo.SaveGame(path, world), "save multi-target event");
        foreach (string outcome in new[] { "primary", "decline", "failure", "normal", "great" })
        {
            var w = repo.LoadSavedGame(path)!;
            var e = w.StoryEvents.Single(a => a.EventId == id);
            var secondary = w.GetOfficer(second.OfficerId.Value)!;
            var primary = w.GetOfficer(e.TargetOfficerId!.Value)!;
            var relation = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 4, second.FactionId.Value);
            relation.RelationScore = 0;
            bool option = outcome is "failure" or "normal" or "great";
            Check(StoryEventRules.Resolve(w, e, outcome != "decline", option ? "help" : null,
                outcome == "failure" ? 99 : 1, outcome == "great" ? 2 : 1) && !StoryEventRules.Resolve(w, e, true),
                "independent resolution " + outcome);
            Check(secondary.Loyalty == (outcome == "primary" ? 58 : outcome == "great" ? 55 : 50) &&
                primary.Loyalty == (outcome == "decline" ? 46 : 50) && relation.RelationScore == (outcome == "failure" ? -7 : 0) &&
                w.GetCity(5)!.Defense == (option ? 43 : 40) && w.GetCity(5)!.Loyalty == (outcome is "great" or "normal" ? 42 : 40),
                "effects isolated by choice and result " + outcome);
            secondary.Loyalty = 99;
            w.Month = 3;
            StoryEventRules.Collect(w);
            var next = w.StoryEvents.Single(x => x.EventId == child.Id);
            Check(next.TargetOfficerId == second.OfficerId && next.TargetFactionId == second.FactionId &&
                next.TargetLoyalty == 99 && next.CityId == second.CityId, "reuse identity with fresh stats");
            if (outcome == "great")
            {
                Check(repo.SaveGame(path + ".result", w) && repo.LoadSavedGame(path + ".result")!.StoryEvents
                    .Single(a => a.EventId == id).TargetChanges?.Length == 2, "actual target changes survive reload");
            }
        }
        StoryWorkshop.Save(child.Id, null, locale);
        await Press("EditorReset");
        await Press("EditorReset");
        GD.Print("MULTI TARGET EDITOR OK");
    }

    private async Task TestTargets(WorldRepository repo, LocalizationService locale, string path)
    {
        const string id = "ye_relief";
        await Press("StoryBranch");
        await Press("BranchTargets");
        void Select(string field, int index)
        {
            var picker = Find<OptionButton>("Target" + field);
            picker.Select(index);
            picker.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        }
        Select("City", (int)StoryCity.OfficerHome);
        Check(Find<Button>("TargetApply").Disabled, "officer home requires officer");
        Select("Officer", (int)StoryOfficer.Named);
        var named = Find<OptionButton>("TargetNamedOfficer");
        Check(named.Visible && Find<Button>("TargetApply").Disabled, "named officer needs an ID");
        Select("NamedOfficer", named.GetItemIndex(67));
        Check(!Find<Button>("TargetApply").Disabled && Find<Label>("TargetPreview").Text.Contains(
            locale.GetOfficerName(repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!.GetOfficer(67)!)),
            "preview Zhang Bao by ID");
        Select("Officer", (int)StoryOfficer.LeastLoyal);
        Select("Faction", (int)StoryFaction.StrongestRival);
        Find<SpinBox>("TargetMaxLoyalty").Value = 60;
        Find<SpinBox>("TargetLoyaltyDelta").Value = 9;
        Find<SpinBox>("TargetRelationDelta").Value = 7;
        Check(!Find<Button>("TargetApply").Disabled && Find<Label>("TargetPreview").Text.Length > 0, "target preview");
        await Press("TargetApply");
        await Press("BranchApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var edit = StoryWorkshop.Find(id)!;
        var targets = new StoryTargets(StoryCity.OfficerHome, StoryOfficer.LeastLoyal, StoryFaction.StrongestRival, 60, 100, 9, 7);
        Check(edit.Targets == targets, "target roundtrip");
        const string words = "{1}/{5}/{6}/{7}/{8}";
        var copy = StoryWorkshop.Read(edit, locale, GameLanguage.TraditionalChinese) with { Body = words, Report = words };
        StoryWorkshop.Save(id, edit with { Zh = copy, En = copy, Schedule = new(true, 0, 1),
            Policy = new(new(0, 0, 0, 0), null, new(60, new(0, 0, 0, 0))) }, locale);
        var sim = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
        var w = sim.World;
        var source = StoryEventRules.Events.Single(d => d.Key.EventId == id).Key;
        var actor = w.GetFaction(4)!;
        var officers = actor.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>().Where(o =>
            o.Id != actor.RulerOfficerId && o.CityId == 5 && o.IsAliveIn(w.Year)).ToArray();
        var first = officers.First();
        foreach (var oid in actor.OfficerIds) w.GetOfficer(oid)!.Loyalty = 80;
        var home = w.GetCity(5)!;
        var town = w.Cities.First(c => c.Id != 5 && c.OwnerFactionId != 4);
        town.OwnerFactionId = 4;
        home.OfficerIds.Remove(first.Id);
        first.CityId = town.Id;
        town.OfficerIds.Add(first.Id);
        home.Food = 1000;
        town.Food = 10;
        var food = new StoryTargets(StoryCity.LeastFood);
        Check(food.Bind(w, source, null)?.CityId == town.Id &&
            food.Bind(w, source, new([new(StoryEventPolicy.Stat.Food, StoryEventPolicy.Comparison.AtLeast, 500)]))?.CityId != town.Id,
            "filter cities before ranking");
        sim.Advance();
        Check(sim.Current(id) == null, "no eligible officer");
        first.Loyalty = 30;
        StoryEventRules.CheckDynamic(w);
        var e = sim.Current(id)!;
        Check(e != null && e.TargetOfficerId == first.Id && e.CityId == town.Id && e.SourceCityId == 5 &&
            e.TargetFactionId != null && repo.SaveGame(path, w), "dynamic officer, city and rival");
        w = repo.LoadSavedGame(path)!;
        e = w.StoryEvents.Single(x => x.EventId == id);
        int rival = e.TargetFactionId!.Value;
        var treaty = CommandDiplomacyRules.GetOrCreateDiplomacyRelation(w, 4, rival);
        var originalStatus = treaty.Status;
        int duration = treaty.RemainingMonths;
        treaty.Status = DiplomacyStatusType.Alliance;
        treaty.RemainingMonths = 3;
        Check(targets.Bind(w, source, null)?.TargetFactionId != rival && !targets.ValidBinding(w, e) &&
            (targets with { Faction = StoryFaction.StrongestAlly }).Bind(w, source, null)?.TargetFactionId != null,
            "rivals exclude active allies");
        treaty.Status = originalStatus;
        treaty.RemainingMonths = duration;
        first = w.GetOfficer(first.Id)!;
        int score = e.TargetRelation!.Value;
        var expected = $"{locale.GetCityName(w.GetCity(town.Id)!)}/{locale.GetOfficerName(first)}/{locale.GetFactionName(w, rival)}/30/{score}";
        var scene = StoryDialogue.Build(w, e, locale);
        Check(scene?.Adviser == first.Id && scene.Lines[1].Text == expected &&
            StoryDialogue.DecisionText(locale, id, "", w.GetCity(e.CityId)!, w, e) == expected, "bound conversation and decision");
        var other = w.GetCity(5)!.OfficerIds.Select(w.GetOfficer).OfType<OfficerData>()
            .First(o => o.Id != actor.RulerOfficerId && actor.OfficerIds.Contains(o.Id));
        other.Loyalty = 15;
        Check(StoryEventRules.Resolve(w, e, true, simulationRoll: 1) && !StoryEventRules.Resolve(w, e, true) &&
            first.Loyalty == 39 && other.Loyalty == 15 && w.GetDiplomacyRelation(4, rival)?.RelationScore == Math.Min(100, score + 7) &&
            w.Quests.Any(q => q.Id == "ye_fields" && q.CityId == town.Id) && StoryEventRules.AcceptedAt(w, id, 4, town.Id),
            "fixed binding, one settlement and task at selected city");
        w.Month++;
        StoryEventRules.Collect(w);
        var next = w.StoryEvents.Last(x => x.EventId == id);
        Check(next.TargetOfficerId == other.Id && StoryEventRules.Resolve(w, next, true, simulationRoll: 100) &&
            other.Loyalty == 15 && next.RelationChange == 0, "repeat retargets, failure skips target effects");
        w.Month++;
        StoryEventRules.Collect(w);
        var stale = w.StoryEvents.Last(x => x.EventId == id);
        other.CityId = town.Id;
        Check(!StoryEventRules.Resolve(w, stale, true) && stale.Status == StoryEventStatus.Expired, "no silent replacement");
        bool invalid = false;
        try { StoryWorkshop.Save(id, edit with { Targets = new(RelationDelta: 10) }, locale); }
        catch (System.IO.InvalidDataException) { invalid = true; }
        Check(invalid, "reject unbound relation effect");
        await Press("EditorReset");
        await Press("EditorReset");
        GD.Print("TARGET EDITOR OK");
    }

    private async Task TestSchedule(WorldRepository repo, LocalizationService locale, string path)
    {
        const string id = "ye_relief";
        const string scenario = "res://data/scenarios/story1_scenario.json";
        await Press("StoryBranch");
        await Press("BranchSchedule");
        var mode = Find<OptionButton>("ScheduleMode");
        mode.Select(1);
        mode.EmitSignal(OptionButton.SignalName.ItemSelected, 1);
        Find<SpinBox>("ScheduleDelay").Value = 1;
        Find<SpinBox>("ScheduleInterval").Value = 2;
        Find<SpinBox>("ScheduleLimit").Value = 3;
        Find<SpinBox>("ScheduleWindow").Value = 1;
        Check(Find<Button>("ScheduleApply").Disabled, "delay outside window");
        Find<SpinBox>("ScheduleWindow").Value = 12;
        Check(Find<Label>("SchedulePreview").Text.Contains("184.07"), "schedule preview");
        await Press("ScheduleApply");
        await Press("BranchGroup");
        Find<SpinBox>("GroupLimit").Value = 1;
        Check(Find<Button>("GroupApply").Disabled, "cap requires group");
        var name = Find<LineEdit>("GroupId");
        name.Text = "救濟";
        name.EmitSignal(LineEdit.SignalName.TextChanged, name.Text);
        Find<SpinBox>("GroupPriority").Value = 8;
        Find<SpinBox>("GroupWeight").Value = 3;
        Find<CheckBox>("GroupExclusive").ButtonPressed = true;
        Check(!Find<Button>("GroupApply").Disabled && Find<Label>("GroupPreview").Text.Contains("救濟"), "group preview");
        await Press("GroupApply");
        await Press("BranchApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var edit = StoryWorkshop.Find(id)!;
        Check(edit.Schedule == new StorySchedule(true, 1, 2, 3, 12), "schedule roundtrip");
        Check(edit.Group == new StoryGroup("救濟", 8, 1, true, 3), "group roundtrip");
        TestEventGroups(repo, locale, path);
        var sim = new StorySimulation(repo, scenario, 4, locale);
        sim.Advance();
        Check(sim.World.StoryTimers[id].Due == 184 * 12 + 2 && sim.Current(id) == null &&
            repo.SaveGame(path, sim.World), "save countdown");
        sim.UntilChange();
        Check(sim.Current(id)?.Status == StoryEventStatus.Pending && sim.World.Month == 3, "skip to delayed event");
        var w = repo.LoadSavedGame(path)!;
        var city = w.GetCity(5)!;
        city.Food = 1500;
        city.Loyalty = 40;
        for (int month = 3; month <= 9; month++)
        {
            w.Month = month;
            StoryEventRules.Collect(w);
            StoryEventRules.CheckDynamic(w);
            var e = w.StoryEvents.SingleOrDefault(x => x.EventId == id && x.Month == month);
            if (month is not (3 or 5 or 7)) { Check(e == null, "cooldown or limit"); continue; }
            Check(e?.Occurrence == (month - 1) / 2 && StoryEventRules.Resolve(w, e!, month != 5) &&
                !StoryEventRules.Resolve(w, e!, true), "one decision per occurrence");
            Check(StoryEventRules.Decision(w, id) == e && StoryEventRules.AcceptedAt(w, id, 4, 5),
                "latest branch and original task eligibility");
            StoryEventRules.Collect(w);
        }
        Check(city.Food == 1100 && w.Quests.Count(q => q.Id == "ye_fields") == 1 &&
            w.StoryEvents.Count(e => e.EventId == id) == 3 && w.StoryTimers.Count == 0 &&
            repo.SaveGame(path, w) && repo.LoadSavedGame(path)!.StoryEvents.SequenceEqual(w.StoryEvents),
            "no repeated quest or payment, preserve history");
        var gate = StoryWorkshop.PolicyFor(edit) with { State = new([new(StoryCheckKind.FlagOn, "信使")]) };
        StoryWorkshop.Save(id, edit with { Policy = gate, Schedule = new(true, 2, 1, 0, 14) }, locale);
        var late = new StorySimulation(repo, scenario, 4, locale);
        late.Advance();
        Check(!late.World.StoryTimers.ContainsKey(id), "blocked start");
        late.World.Month = 9;
        late.SetStoryState(("信使", true), 1);
        Check(late.World.StoryTimers[id].Due == 184 * 12 + 10, "late trigger");
        late.Advance();
        late.SetStoryState(("信使", true), 0);
        Check(!late.World.StoryTimers.ContainsKey(id), "cancel interrupted timer");
        late.Advance();
        late.SetStoryState(("信使", true), 1);
        late.Advance();
        late.Advance();
        Check(late.Current(id) is { Year: 185, Month: 1, Occurrence: 1 }, "restart across year");
        late.SetStoryState(("信使", true), 0);
        late.SetStoryState(("信使", true), 1);
        Check(late.Current(id)?.Status == StoryEventStatus.Expired && !late.World.StoryTimers.ContainsKey(id),
            "simulation edits cannot reset an issued event");
        late.Advance();
        Check(late.Current(id)?.Occurrence == 2 && late.World.StoryEvents.Any(e =>
            e.EventId == id && e.Status == StoryEventStatus.Expired), "expiry counts");
        late.Advance();
        late.Advance();
        Check(late.Current(id) == null && late.Entry(id)?.Occurrence == 3, "window closes");
        StoryWorkshop.Save(id, edit with { Schedule = new(false, 1, 2, 2) }, locale);
        var ai = new StorySimulation(repo, scenario, 2, locale);
        ai.World.GetCity(5)!.Food = 100000;
        ai.World.GetCity(5)!.Loyalty = 20;
        for (int i = 0; i < 6; i++) ai.Advance();
        Check(ai.World.StoryEvents.Where(e => e.EventId == id && e.Status == StoryEventStatus.Accepted)
            .Select(e => e.Month).SequenceEqual(new[] { 3, 5 }), "fixed delayed AI repeat limit");
        bool invalid = false;
        try { StoryWorkshop.Save(id, edit with { Schedule = new(true, -1) }, locale); }
        catch (System.IO.InvalidDataException) { invalid = true; }
        Check(invalid, "invalid schedule");
        invalid = false;
        try { StoryWorkshop.Save(id, edit with { Group = new("bad/id", 1) }, locale); }
        catch (System.IO.InvalidDataException) { invalid = true; }
        Check(invalid, "invalid group");
        await Press("EditorReset");
        await Press("EditorReset");
        Check(StoryEventRules.Events.Single(d => d.Key.EventId == id).Schedule == null, "restore fixed event");
        GD.Print("SCHEDULE EDITOR OK");
    }

    private void TestEventGroups(WorldRepository repo, LocalizationService locale, string path)
    {
        var originals = StoryEventRules.Events;
        var source = originals.Single(d => d.Key.EventId == "ye_relief");
        StoryEventRules.Definition Make(string id, StoryGroup rule, StorySchedule? schedule = null) =>
            source with { Key = source.Key with { EventId = id }, Group = rule, Schedule = schedule };
        WorldState Fresh() => new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale).World;
        try
        {
            var w = Fresh();
            var delayed = Make("late", new("a", 1, 2), new(true, 1));
            var high = Make("high", new("a", 20, 1), new(false, 1));
            var other = Make("other", new("b", 10, 1), new(false, 1));
            StoryEventRules.Events = [delayed, other, high];
            w.Month = 2;
            StoryEventRules.Collect(w);
            w.Month = 3;
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Select(e => e.EventId).SequenceEqual(new[] { "high", "other" }), "priority across groups");
            Check(StoryEventRules.Resolve(w, w.StoryEvents[0], false), "reject high");
            StoryEventRules.CheckDynamic(w);
            Check(w.StoryEvents.Count == 2 && w.StoryTimers.ContainsKey("late"), "refusal consumes slot");
            w.Month = 4;
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Last().EventId == "late" && w.StoryTimers.Count == 0, "mature timer retries without delay");
            w = Fresh();
            StoryEventRules.Events = [Make("low", new("g", Exclusive: true), new(true)),
                Make("winner", new("g", 9), new(true, 0, 1))];
            w.Month = 2;
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Single().EventId == "winner" && repo.SaveGame(path, w), "exclusive group winner");
            w = repo.LoadSavedGame(path)!;
            w.Month = 3;
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Count == 2 && w.StoryEvents.All(e => e.EventId == "winner"), "exclusive lock persists");
            StoryEventRules.Events = [Make("x", new("draw", 0, 1, false, 1)), Make("y", new("draw", 0, 1, false, 9))];
            w = Fresh();
            w.Month = 2;
            int hits = 0;
            for (int seed = 1; seed <= 100; seed++)
            {
                w.StorySeed = seed;
                w.StoryEvents.Clear();
                StoryEventRules.Collect(w);
                string pick = w.StoryEvents.Single().EventId;
                if (pick == "y") hits++;
                w.StoryEvents.Clear();
                StoryEventRules.Collect(w);
                Check(w.StoryEvents.Single().EventId == pick, "stable weighted pick");
            }
            Check(hits is > 70 and < 100, "weighted distribution");
            w.StoryEvents.Clear();
            StoryEventRules.Events = [Make("first", new("g", MonthlyLimit: 1)), Make("second", new("g"))];
            w.StoryEvents.Add(source.Key with { EventId = "second", FactionId = 2, Status = StoryEventStatus.Declined });
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Count == 2 && StoryEventRules.Pending(w, 4)?.EventId == "first",
                "stable ties and separate faction caps");
            GD.Print("GROUP EDITOR OK");
        }
        finally { StoryEventRules.Events = originals; }
    }

    private async Task TestStoryState(WorldRepository repo, LocalizationService locale, string path)
    {
        const string id = "ye_relief";
        void TextField(string field, string key)
        {
            var input = Find<LineEdit>(field);
            input.Text = key;
            input.EmitSignal(LineEdit.SignalName.TextChanged, key);
        }
        async Task Pick(string field, int index)
        {
            var input = Find<OptionButton>(field);
            input.Select(index);
            input.EmitSignal(OptionButton.SignalName.ItemSelected, index);
            await WaitFrames();
        }
        await Press("StoryPolicy");
        await Press("PolicyState");
        await Press("StateAllAdd");
        await Pick("StateAllKind0", (int)StoryCheckKind.FlagOff);
        TextField("StateAllKey0", "已賑災");
        await Press("StateChangeAdd");
        await Pick("StateAction0", (int)StoryWrite.Add);
        TextField("StateKey0", "民望");
        Find<SpinBox>("StateValue0").Value = 5;
        await Press("StateChangeAdd");
        await Pick("StateAction1", (int)StoryWrite.FlagOn);
        TextField("StateKey1", "已賑災");
        await Press("StateChangeAdd");
        await Pick("StateWhen2", (int)StoryWhen.Declined);
        TextField("StateKey2", "民望");
        Find<SpinBox>("StateValue2").Value = -2;
        await Press("StateApply");
        await Press("PolicyApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        Check(StoryEventRules.StateFor(id) is { Changes.Length: 3, All.Length: 1 }, "state editor roundtrip");
        var child = StoryGraphEdits.Event("ye_reserve");
        StoryStateRules gate = new([new(StoryCheckKind.Variable, "民望", Value: 5), new(StoryCheckKind.FlagOn, "已賑災")],
            [new(StoryCheckKind.Accepted, id), new(StoryCheckKind.FlagOn, "備用")],
            [new(StoryWrite.FlagOff, "已賑災"), new(StoryWrite.Add, "民望", -1)]);
        var edit = child with { Zh = StoryWorkshop.Read(child, locale, GameLanguage.TraditionalChinese),
            Branch = StoryWorkshop.Routing(child) with { Parent = null, Path = StoryEventRules.Branch.Start },
            Policy = new(new(0, 0, 0, 0), null, State: gate),
            Choices = [new("report", "上報", new(0, 0, 0, 0), State: new(
                [new(StoryCheckKind.Variable, "民望", Value: 6)], Changes: [new(StoryWrite.FlagOn, "通知洛陽")]))] };
        StoryWorkshop.Save(child.Id, edit, locale);
        var other = StoryGraphEdits.Event("luoyang_guard");
        StoryWorkshop.Save(other.Id, other with { Zh = StoryWorkshop.Read(other, locale, GameLanguage.TraditionalChinese),
            Policy = new(new(0, 0, 0, 0), null, State: new([new(StoryCheckKind.FlagOn, "通知洛陽"),
                new(StoryCheckKind.Accepted, id)], Changes: [new(StoryWrite.Add, "洛陽回應", 1)])) }, locale);
        bool rejected = false;
        try { StoryWorkshop.Save(child.Id, edit with { Policy = edit.Policy! with {
            State = gate with { All = [new(StoryCheckKind.Accepted, "ye_settlement")] } } }, locale); }
        catch (System.IO.InvalidDataException) { rejected = true; }
        Check(rejected && !StoryStateRules.KeyValid("a/b"), "reject future references and invalid names");
        StoryWorkshop.Load(locale);
        foreach (bool accept in new[] { true, false })
        {
            var sim = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
            sim.Advance();
            var w = sim.World;
            var e = sim.Entry(id)!;
            Check(w.StoryVariables.Count == 0 && w.StoryFlags.Count == 0, "isolated initial state");
            sim.Decide(e, accept);
            Check(!StoryEventRules.Resolve(w, e, true) && w.StoryVariables["民望"] == (accept ? 5 : -2) &&
                w.StoryFlags.Contains("已賑災") == accept && sim.History.Contains("民望") && repo.SaveGame(path, w),
                "single state mutation");
            w = repo.LoadSavedGame(path)!;
            w.Month = 3;
            StoryEventRules.Collect(w);
            var next = StoryEventRules.Pending(w, 4);
            Check((next?.EventId == child.Id) == accept, "cross month state and event checks");
            if (accept) Check(StoryEventRules.Resolve(w, next!, true) && !w.StoryFlags.Contains("已賑災") &&
                w.StoryVariables["民望"] == 4, "state-only decision");
            if (!accept) continue;
            w = repo.LoadSavedGame(path)!;
            w.Month = 3;
            StoryEventRules.Collect(w);
            next = StoryEventRules.Pending(w, 4)!;
            Check(!StoryEventRules.Resolve(w, next, true, "report") && w.StoryEvents.All(x => x.EventId != other.Id),
                "blocked state choice");
            w.StoryVariables["民望"] = 6;
            Check(StoryEventRules.Resolve(w, next, true, "report") && w.StoryVariables["民望"] == 6 &&
                w.StoryFlags.Contains("已賑災") && w.StoryVariables["洛陽回應"] == 1,
                "same month cross faction AI state chain");
            StoryEventRules.Collect(w);
            Check(w.StoryVariables["洛陽回應"] == 1, "AI state once");
        }
        StoryWorkshop.Save(other.Id, null, locale);
        StoryWorkshop.Save(child.Id, null, locale);
        await Press("EditorSimulate");
        var stat = Find<OptionButton>("SimStat");
        await Pick("SimStat", Enumerable.Range(0, stat.ItemCount).Single(i => stat.GetItemText(i).Contains("民望")));
        Find<SpinBox>("SimValue").Value = -9;
        await Press("SimApply");
        Check(Find<RichTextLabel>("SimLog").Text.Contains("民望 = -9"), "sim state input");
        await Press("SimBack");
        await Press("EditorReset");
        await Press("EditorReset");
        Check(StoryEventRules.StateFor(id) == null, "state cleanup");
        GD.Print("STORY STATE EDITOR OK");
    }

    private async Task TestWeights(WorldRepository repo, LocalizationService locale, string path)
    {
        const string id = "ye_relief";
        await Press("StoryPolicy");
        await Press("PolicyOdds");
        Find<SpinBox>("OddsPercent").Value = 60;
        await Press("OddsWeights");
        Find<SpinBox>("WeightSuccess").Value = 3;
        Find<SpinBox>("WeightFailure").Value = 2;
        await Press("WeightGreat");
        Find<SpinBox>("WeightLoyalty0").Value = 18;
        await Press("WeightDisaster");
        Find<SpinBox>("WeightGold1").Value = -90;
        Find<SpinBox>("WeightValue1").Value = 2;
        await Press("WeightsApply");
        await Press("OddsApply");
        await Press("PolicyState");
        await Press("StateChangeAdd");
        var when = Find<OptionButton>("StateWhen0");
        when.Select((int)StoryWhen.Failure);
        when.EmitSignal(OptionButton.SignalName.ItemSelected, (int)StoryWhen.Failure);
        await WaitFrames();
        var resultPicker = Find<OptionButton>("StateResult0");
        resultPicker.Select(2);
        resultPicker.EmitSignal(OptionButton.SignalName.ItemSelected, 2);
        Find<LineEdit>("StateKey0").EmitSignal(LineEdit.SignalName.TextChanged, "disaster");
        Find<SpinBox>("StateValue0").Value = 1;
        await Press("StateApply");
        await Press("PolicyApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var odds = StoryEventRules.OddsFor(id)!;
        var weights = odds.Weights!;
        Check(weights.Valid() && weights.Probability(60, true, 1) == "15%" && weights.Total(false) == 4 &&
            weights.Pick(true, 3) == null && weights.Pick(true, 4)?.Id == "great_success" &&
            weights.Pick(false, 2) == null && weights.Pick(false, 3)?.Id == "great_failure", "weight boundaries");
        Check(!(weights with { Failure = 0 }).Valid() && !(weights with { Results = [weights.Results[0], weights.Results[0]] }).Valid(),
            "reject invalid weights");
        var custom = new StoryResult("bonus", "增援", true, 4, new(0, -25, 0, 0));
        var many = weights with { Results = [.. weights.Results, custom] };
        Check(many.Valid() && Enumerable.Range(1, 8).Count(i => many.Pick(true, i) == custom) == 4, "custom distribution");
        await Press("EditorSimulate");
        var player = Find<OptionButton>("SimPlayer");
        player.Select(player.GetItemIndex(4));
        player.EmitSignal(OptionButton.SignalName.ItemSelected, player.Selected);
        await WaitFrames();
        await Press("SimSkip");
        Find<SpinBox>("SimRoll").Value = 60;
        Find<SpinBox>("SimWeight").Value = 4;
        await Press("SimAccept");
        Check(Find<RichTextLabel>("SimLog").Text.Contains("大成功"), "weighted simulation");
        await Press("SimBack");
        var child = StoryGraphEdits.Event("ye_reserve");
        await Press("EditorGraph");
        var search = Find<LineEdit>("GraphSearch");
        search.Text = "event/" + child.Id;
        search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
        search.EmitSignal(LineEdit.SignalName.TextSubmitted, search.Text);
        await WaitFrames();
        await Press("GraphEdit");
        var field = Find<OptionButton>("GraphCondition");
        field.Select(Enumerable.Range(0, field.ItemCount).Single(i => field.GetItemText(i) == "大失敗"));
        await Press("GraphEditSave");
        await Press("GraphClose");
        StoryWorkshop.Load(locale);
        Check(StoryWorkshop.Find(child.Id)?.Branch is { Path: StoryEventRules.Branch.RollFailure,
            ParentResult: "great_failure", ParentChoice: null }, "graph exact outcome link");
        var edit = StoryWorkshop.Find(id)!;
        bool rejected = false;
        try { StoryWorkshop.Save(id, edit with { Policy = edit.Policy! with { Odds = odds with { Weights = null } } }, locale); }
        catch (System.IO.InvalidDataException) { rejected = true; }
        Check(rejected, "protect result branch");
        var sim = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
        sim.Advance();
        var city = sim.World.GetCity(5)!;
        city.Food = 500;
        city.Loyalty = 55;
        city.Gold = 89;
        var pending = sim.Entry(id)!;
        Check(!StoryEventRules.Resolve(sim.World, pending, true), "unaffordable special result");
        city.Gold = 90;
        Check(!StoryEventRules.Resolve(sim.World, pending, true, simulationWeight: 5) && pending.OutcomeRoll == null &&
            repo.SaveGame(path, sim.World), "invalid ticket has no effects");
        int ticket = StoryOdds.Roll(sim.World, pending, null, 4);
        foreach (int roll in new[] { 60, 61 })
        foreach (int test in new[] { 0, 1, 4 })
        {
            var w = repo.LoadSavedGame(path)!;
            var entry = w.StoryEvents.Single(e => e.EventId == id);
            bool won = roll == 60;
            int pick = test == 0 ? ticket : test;
            var result = weights.Pick(won, pick);
            Check(StoryEventRules.Resolve(w, entry, true, simulationRoll: roll, simulationWeight: test) &&
                entry.ResultId == (result?.Id ?? "normal") && entry.WeightRoll == pick &&
                w.Quests.Any(q => q.Id == "ye_fields") == won, "weighted task and record");
            var town = w.GetCity(5)!;
            Check(w.StoryVariables.ContainsKey("disaster") == (entry.ResultId == "great_failure"), "result state filter");
            Check(town.Gold == (entry.ResultId == "great_failure" ? 0 : 90) &&
                town.Loyalty == (won ? result == null ? 63 : 73 : 55) && town.Food == (won ? 300 : 500), "one weighted effect");
            w.Month = 3;
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Any(e => e.EventId == child.Id) == (entry.ResultId == "great_failure"), "exact branch");
        }
        sim.Decide(pending, true, roll: 61, weight: 4);
        Check(repo.SaveGame(path, sim.World) && repo.LoadSavedGame(path)!.StoryEvents.Single(e => e.EventId == id)
            is { ResultId: "great_failure", WeightRoll: 4, WeightTotal: 4, ResultLabel: "大失敗" }, "weight save");
        StoryWorkshop.Save(child.Id, null, locale);
        await Press("EditorReset");
        await Press("EditorReset");
        GD.Print("WEIGHTS EDITOR OK");
    }

    private async Task TestOdds(WorldRepository repo, LocalizationService locale, string path)
    {
        await Press("StoryPolicy");
        await Press("PolicyOdds");
        Find<SpinBox>("OddsPercent").Value = 15;
        Find<SpinBox>("OddsGold").Value = -30;
        Find<SpinBox>("OddsLoyalty").Value = -5;
        await Press("OddsAdd");
        Find<SpinBox>("OddsValue0").Value = 400;
        Find<SpinBox>("OddsRate0").Value = 60;
        await Press("OddsAdd");
        Find<SpinBox>("OddsValue1").Value = 500;
        Find<SpinBox>("OddsRate1").Value = 80;
        await Press("OddsUp1");
        await Press("OddsApply");
        await Press("PolicyApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        const string id = "ye_relief";
        var odds = StoryEventRules.OddsFor(id)!;
        Check(odds is { Percent: 15, Rules.Length: 2, Failure.Gold: 30 } && odds.Rules[0].Percent == 80,
            "odds editing and ordering");
        var parent = StoryWorkshop.Find(id)!;
        var child = StoryGraphEdits.Event("ye_reserve");
        var route = StoryWorkshop.Routing(child);
        void Link(StoryEventRules.Branch branch) => StoryWorkshop.Save(child.Id, child with {
            Zh = StoryWorkshop.Read(child, locale, GameLanguage.TraditionalChinese), Branch = route with { Path = branch } }, locale);
        Link(StoryEventRules.Branch.RollFailure);
        bool rejected = false;
        try { StoryWorkshop.Save(id, null, locale); }
        catch (System.IO.InvalidDataException) { rejected = true; }
        Check(rejected && !StoryOdds.Valid(odds with { Percent = 101 }) &&
            !StoryOdds.Valid(odds with { Failure = new(0, 0, -101, 0) }), "invalid odds or dangling branch");
        var sim = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
        sim.Advance();
        var city = sim.World.GetCity(5)!;
        city.Food = 399;
        Check(odds.Chance(city) == 15, "fallback chance");
        city.Food = 400;
        Check(odds.Chance(city) == 60, "conditional chance");
        city.Food = 500;
        city.Gold = 29;
        city.Loyalty = 55;
        var pending = sim.Entry(id)!;
        Check(!StoryEventRules.Resolve(sim.World, pending, true) && pending.OutcomeRoll == null && city.Food == 500,
            "all possible costs required before rolling");
        city.Gold = 30;
        Check(repo.SaveGame(path, sim.World), "save before rolling");
        Check(sim.World.StorySeed != null && repo.LoadSavedGame(path)!.StorySeed == sim.World.StorySeed, "campaign story seed");
        int roll = StoryOdds.Roll(sim.World, pending, null);
        foreach (int test in new[] { 0, 80, 81 })
        {
            var w = repo.LoadSavedGame(path)!;
            var e = w.StoryEvents.Single(x => x.EventId == id);
            var town = w.GetCity(5)!;
            bool win = (test == 0 ? roll : test) <= 80;
            Check(StoryEventRules.Resolve(w, e, true, simulationRoll: test) && e.OutcomeRoll == (test == 0 ? roll : test)
                && e.SuccessPercent == 80 && e.OutcomeSuccess == win && !StoryEventRules.Resolve(w, e, true)
                && w.Quests.Any(q => q.Id == "ye_fields") == win, "stable roll and quest gating");
            Check(win ? town.Food == 300 && town.Gold == 30 && town.Loyalty == 63 :
                town.Food == 500 && town.Gold == 0 && town.Loyalty == 50, "exclusive effects");
            Link(win ? StoryEventRules.Branch.RollSuccess : StoryEventRules.Branch.RollFailure);
            w.Month = 3;
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Any(x => x.EventId == child.Id), "roll branch");
        }
        sim.Decide(pending, true, roll: 81);
        Check(repo.SaveGame(path, sim.World) && repo.LoadSavedGame(path)!.StoryEvents.Single(e => e.EventId == id)
            is { OutcomeRoll: 81, OutcomeSuccess: false, SuccessPercent: 80 }, "saved result");
        StoryWorkshop.Save(child.Id, null, locale);
        var zero = odds with { Percent = 0, Rules = null };
        StoryWorkshop.Save(id, parent with { Policy = parent.Policy! with { Odds = zero } }, locale);
        var forced = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
        forced.Advance();
        forced.World.GetCity(5)!.Food = 0;
        forced.World.GetCity(5)!.Gold = 30;
        forced.Decide(forced.Entry(id)!, true, roll: 1);
        Check(forced.Entry(id)?.OutcomeSuccess == false && forced.World.GetCity(5)!.Gold == 0,
            "zero chance charges failure only");
        await Press("EditorReset");
        await Press("EditorReset");
        Check(StoryEventRules.OddsFor(id) == null, "odds cleanup");
        GD.Print("ODDS EDITOR OK");
    }

    private async Task TestChoices(WorldRepository repo, LocalizationService locale, string path)
    {
        await Press("StoryChoices");
        await Press("ChoiceAdd");
        var title = Find<LineEdit>("ChoiceTitle0");
        title.Text = "開墾";
        title.EmitSignal(LineEdit.SignalName.TextChanged, title.Text);
        var picker = Find<OptionButton>("ChoiceTask0");
        int index = Array.FindIndex(StoryLinks.OriginalQuests, link => link.Quest == "ye_fields") + 1;
        picker.Select(index);
        picker.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        Find<SpinBox>("ChoiceTarget0").Value = 4;
        await Press("ChoicePolicy0");
        Find<SpinBox>("PolicyGold").Value = -75;
        await Press("PolicyOdds");
        Find<SpinBox>("OddsPercent").Value = 100;
        await Press("OddsApply");
        await Press("PolicyApply");
        await Press("ChoiceApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var first = StoryEventRules.Options("ye_relief").Single();
        Check(first.Label == "開墾" && first.Target == 4 && first.Effect.Gold == 75, "choice reload");
        Check(first.Odds?.Percent == 100, "choice odds reload");
        await Press("EditorSimulate");
        var player = Find<OptionButton>("SimPlayer");
        player.Select(player.GetItemIndex(4));
        player.EmitSignal(OptionButton.SignalName.ItemSelected, player.Selected);
        await WaitFrames();
        await Press("SimSkip");
        Find<SpinBox>("SimRoll").Value = 100;
        await Press("SimChoose");
        Check(Find<RichTextLabel>("SimLog").Text.Contains("開墾"), "simulation choice");
        await Press("SimBack");
        var edit = StoryWorkshop.Find("ye_relief")!;
        StoryEventRules.Choice blocked = new("blocked", "封閉", first.Effect,
            new([new(StoryEventPolicy.Stat.Gold, StoryEventPolicy.Comparison.Above, 1000)]));
        StoryWorkshop.Save(edit.Id, edit with { Choices = [first, blocked] }, locale);
        string[] children = ["ye_reserve", "ye_settlement", "ye_shortage"];
        foreach (string id in children)
        {
            var child = StoryGraphEdits.Event(id);
            var route = StoryWorkshop.Routing(child);
            StoryWorkshop.Save(id, child with { Zh = StoryWorkshop.Read(child, locale, GameLanguage.TraditionalChinese),
                Branch = route with { ParentChoice = first.Id, Path = id == "ye_reserve" ? StoryEventRules.Branch.Accepted : route.Path } }, locale);
        }
        bool rejected = false;
        try { StoryWorkshop.Save(edit.Id, null, locale); }
        catch (System.IO.InvalidDataException) { rejected = true; }
        Check(rejected, "protect linked choice");
        StoryWorkshop.Load(locale);
        var alternate = new StorySimulation(repo, "res://data/scenarios/story1_scenario.json", 4, locale);
        alternate.Advance();
        alternate.Decide(alternate.Entry(edit.Id)!, true);
        alternate.Advance();
        Check(alternate.Tasks.Any(q => q.Id == "ye_fields") && alternate.Entry("ye_reserve") == null,
            "default acceptance cannot trigger another choice");
        var ai = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
        ai.Month = 2;
        ai.GetFaction(4)!.IsPlayer = false;
        ai.GetCity(5)!.Food = 0;
        StoryWorkshop.Save(edit.Id, edit with { Choices = [first, blocked, new("gift", "受贈", new(0, -10, 0, 0))] }, locale);
        StoryEventRules.Collect(ai);
        Check(ai.StoryEvents.Single(e => e.EventId == edit.Id).ChoiceId == "gift", "AI fallback option");
        foreach (bool win in new[] { true, false })
        {
            var w = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
            foreach (var f in w.Factions) f.IsPlayer = f.Id == 4;
            w.Month = 2;
            var city = w.GetCity(5)!;
            city.Gold = 74;
            city.Food = 500;
            city.Loyalty = 50;
            city.Farm = 40;
            StoryEventRules.Collect(w);
            var e = StoryEventRules.Pending(w, 4)!;
            Check(!StoryEventRules.Resolve(w, e, true, first.Id) && city.Food == 500, "choice cost");
            city.Gold++;
            Check(!StoryEventRules.Resolve(w, e, true, blocked.Id) && !StoryEventRules.Resolve(w, e, true, "unknown") &&
                StoryEventRules.Resolve(w, e, true, first.Id) && !StoryEventRules.Resolve(w, e, true) &&
                city.Gold == 0 && city.Food == 300 && repo.SaveGame(path, w), "exclusive decision");
            w = repo.LoadSavedGame(path)!;
            var task = w.Quests.Single(q => StoryLinks.Source(q.Id) == edit.Id);
            var graph = new StoryGraph(w, locale);
            Check(task.Goal == 44 && graph.Nodes["quest/" + task.Id].Parent == $"choice/{edit.Id}/{first.Id}" &&
                graph.Nodes["event/ye_settlement"].Parent == "quest/" + task.Id, "choice graph");
            w.Month = 3;
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Any(r => r.EventId == "ye_reserve"), "selected route");
            w.Month = 5;
            if (win) w.GetCity(5)!.Farm = 44;
            QuestRules.Update(w, true);
            StoryEventRules.Collect(w);
            Check(w.StoryEvents.Single(r => r.EventId is "ye_shortage" or "ye_settlement").EventId ==
                (win ? "ye_settlement" : "ye_shortage"), "choice outcome");
        }
        foreach (string id in children) StoryWorkshop.Save(id, null, locale);
        await Press("EditorReset");
        await Press("EditorReset");
        Check(StoryEventRules.Options(edit.Id).Length == 0, "choice cleanup");
        GD.Print("CHOICES EDITOR OK");
    }

    private async Task TestEventPolicy(WorldRepository repo, LocalizationService locale)
    {
        var tabs = Find<TabBar>("EditorTabs");
        tabs.CurrentTab = 2;
        await WaitFrames();
        await Press("EventChoices");
        await Press("ChoiceCancel");
        Check(tabs.CurrentTab == 2, "return from event choice editor");
        tabs.CurrentTab = 3;
        await WaitFrames();
        await Press("EventPolicy");
        Check(Find<SpinBox>("PolicyFood").Value == -200, "cost displayed as loss");
        await Press("PolicyAllAdd");
        await Press("PolicyAnyAdd");
        await Press("PolicyAnyAdd");
        void Pick(string control, int index)
        {
            var picker = Find<OptionButton>(control);
            picker.Select(index);
            picker.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        }
        Find<SpinBox>("PolicyAllValue0").Value = 100;
        Pick("PolicyAnyField0", (int)StoryEventPolicy.Stat.Loyalty);
        Pick("PolicyAnyOp0", (int)StoryEventPolicy.Comparison.Below);
        Find<SpinBox>("PolicyAnyValue0").Value = 50;
        Pick("PolicyAnyField1", (int)StoryEventPolicy.Stat.Defense);
        Find<SpinBox>("PolicyAnyValue1").Value = 90;
        Find<SpinBox>("PolicyLoyalty").Value = -8;
        Check(Find<Button>("PolicyApply").Disabled, "reject effects without benefit");
        Find<SpinBox>("PolicyFood").Value = 150;
        Find<SpinBox>("PolicyGold").Value = -75;
        Find<SpinBox>("PolicyDefense").Value = 7;
        await Press("PolicyApply");
        Check(StoryWorkshop.Find("ye_relief") == null, "draft only");
        await Press("StoryPolicy");
        await Press("PolicyAnyRemove0");
        await Press("PolicyCancel");
        Find<TextEdit>("EditBody").Text = "{2}/{3}/{4}";
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var definition = StoryEventRules.Events.First(d => d.Key.EventId == "ye_relief");
        Check(definition.Conditions is { All.Length: 1, Any.Length: 2 } &&
            definition.Effect == new StoryEventRules.Terms(-150, 75, -8, 7), "save mixed effects and conditions");
        var world = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
        foreach (var faction in world.Factions) faction.IsPlayer = faction.Id == 4;
        world.Month = 2;
        var city = world.GetCity(5)!;
        city.Food = 99;
        city.Gold = 74;
        Check(StoryDialogue.DecisionText(locale, "ye_relief", "", city) == "99/99/74", "template and explicit stock fields");
        city.Loyalty = 5;
        city.Defense = 80;
        StoryEventRules.Collect(world);
        Check(StoryEventRules.Pending(world, 4) == null, "AND prevents trigger");
        city.Food = 100;
        Check(definition.Conditions!.Matches(city), "OR first alternative");
        city.Loyalty = 50;
        StoryEventRules.Collect(world);
        Check(StoryEventRules.Pending(world, 4) == null, "OR requires one match");
        city.Defense = 98;
        city.Food = MarketRules.GetCapacity(city, MarketProductType.Food) - 20;
        StoryEventRules.Collect(world);
        var entry = StoryEventRules.Pending(world, 4)!;
        Check(entry != null && !StoryEventRules.Resolve(world, entry, true) && city.Gold == 74 && city.Defense == 98,
            "unaffordable event cannot partially apply");
        city.Gold = 75;
        city.Loyalty = 5;
        var offer = StoryEventRules.Offer(world, entry!)!;
        Check(offer == new StoryEventRules.Terms(-20, 75, -5, 2) && StoryEventRules.Resolve(world, entry!, true) &&
            city.Food == MarketRules.GetCapacity(city, MarketProductType.Food) && city.Gold == 0 &&
            city.Loyalty == 0 && city.Defense == 100 && StoryEventPolicy.Recorded(entry!, true) ==
            StoryEventPolicy.Describe(offer, true) && !StoryEventRules.Resolve(world, entry!, true), "capped, recorded, once");
        await Press("StoryPolicy");
        await Press("PolicyReset");
        await Press("PolicyApply");
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        Check(StoryWorkshop.Find("ye_relief")?.Policy == null &&
            StoryEventRules.Events.First() == StoryEventRules.Originals.First(), "restore pack policy");
        await Press("EditorReset");
        await Press("EditorReset");
        GD.Print("EVENT POLICY EDITOR OK");
    }

    private async Task TestEventBranches(WorldRepository repo, LocalizationService locale)
    {
        var tabs = Find<TabBar>("EditorTabs");
        tabs.CurrentTab = 2;
        await WaitFrames();
        await Press("EventStandalone");
        Check(Find<OptionButton>("BranchPath").Disabled && Find<OptionButton>("BranchParent").Selected == 0, "standalone start");
        await Press("BranchCancel");
        Check(tabs.CurrentTab == 2 && StoryEventRules.Events.Length == StoryEventRules.Originals.Length, "cancel new event");
        await Press("EventNew");
        Check(Find<OptionButton>("BranchPath").GetSelectedId() == (int)StoryEventRules.Branch.Accepted &&
            Find<OptionButton>("BranchPath").ItemCount == 4, "follow-up choices");
        Find<SpinBox>("BranchMonth").Value = 7;
        var task = Find<OptionButton>("BranchTask");
        int index = Enumerable.Range(0, task.ItemCount).Single(i => task.GetItemMetadata(i).AsString() == "luoyang_walls");
        task.Select(index);
        task.EmitSignal(OptionButton.SignalName.ItemSelected, index);
        Find<SpinBox>("BranchTarget").Value = 6;
        await Press("BranchApply");
        Find<LineEdit>("EditTitle").Text = "分支測試";
        await Press("EditorSave");
        StoryWorkshop.Load(locale);
        var branch = StoryEventRules.Events.Single(e => e.Key.EventId.StartsWith("custom_"));
        string id = branch.Key.EventId;
        var edit = StoryWorkshop.Find(id)!;
        Check(branch.Parent == "ye_relief" && branch.Path == StoryEventRules.Branch.Accepted &&
            StoryLinks.Tasks(id).Single() is { Metric: "defense", Target: 6 }, "saved branch links");
        foreach (var path in new[] { StoryEventRules.Branch.Accepted, StoryEventRules.Branch.Declined,
            StoryEventRules.Branch.Success, StoryEventRules.Branch.Setback })
        {
            StoryWorkshop.Save(id, edit with { Branch = edit.Branch! with { Path = path } }, locale);
            StoryWorkshop.Load(locale);
            foreach (QuestStatus? outcome in new QuestStatus?[] { null, QuestStatus.Active, QuestStatus.Completed,
                QuestStatus.Failed, QuestStatus.Abandoned, QuestStatus.Expired })
            {
                var world = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
                if (outcome == null)
                {
                    var graph = new StoryGraph(world, locale);
                    string expectedParent = path is StoryEventRules.Branch.Success or StoryEventRules.Branch.Setback ?
                        "quest/ye_fields" : "event/ye_relief";
                    Check(graph.Nodes["event/" + id].Parent == expectedParent &&
                        graph.Nodes["quest/task_" + id].Parent == "event/" + id, "custom graph " + path);
                }
                foreach (var f in world.Factions) f.IsPlayer = f.Id == 4;
                var city = world.GetCity(5)!;
                city.Food = 2000;
                city.Loyalty = 50;
                world.Month = 2;
                StoryEventRules.Collect(world);
                var parent = world.StoryEvents.Single(e => e.EventId == "ye_relief");
                Check(StoryEventRules.Resolve(world, parent, outcome != null), "parent decision");
                if (outcome != null) world.Quests.Single(q => q.Id == "ye_fields").Status = outcome.Value;
                world.Month = 7;
                StoryEventRules.Collect(world);
                var child = world.StoryEvents.SingleOrDefault(e => e.EventId == id);
                bool expected = path switch
                {
                    StoryEventRules.Branch.Accepted => outcome != null,
                    StoryEventRules.Branch.Declined => outcome == null,
                    StoryEventRules.Branch.Success => outcome == QuestStatus.Completed,
                    _ => outcome is QuestStatus.Failed or QuestStatus.Abandoned
                };
                Check((child != null) == expected, $"branch {path} outcome {outcome}");
                if (child != null)
                    Check(StoryEventRules.Resolve(world, child, true) && world.Quests.Any(q => q.Id == "task_" + id),
                        "start independent quest");
            }
        }
        string next = "custom_" + Guid.NewGuid().ToString("N");
        StoryWorkshop.Save(next, edit with { Id = next, Month = 8,
            Branch = new(null, id, StoryEventRules.Branch.Success, null) }, locale);
        void Reject(StoryWorkshop.Edit? change)
        {
            string before = FileAccess.GetFileAsString("user://story-workshop-v1.json");
            try { StoryWorkshop.Save(id, change, locale); }
            catch (InvalidOperationException)
            {
                Check(before == FileAccess.GetFileAsString("user://story-workshop-v1.json") &&
                    StoryLinks.Tasks(id).Length == 1, "invalid change leaves file and runtime intact");
                return;
            }
            throw new InvalidOperationException("accepted invalid branch");
        }
        Reject(null);
        Reject(edit with { Month = 8 });
        Reject(edit with { Faction = 2 });
        Reject(edit with { Branch = edit.Branch! with { Task = null } });
        Reject(edit with { Branch = edit.Branch! with { Parent = next } });
        StoryWorkshop.Save(next, null, locale);
        StoryWorkshop.Save(id, null, locale);
        StoryWorkshop.Load(locale);
        Check(!StoryWorkshop.LoadFailed && StoryEventRules.Events.SequenceEqual(StoryEventRules.Originals), "branch cleanup");
        GD.Print("EVENT BRANCH EDITOR OK");
    }

    private async Task CheckRandomStats(string button, string prefix, int budget, int min, int max)
    {
        var fields = Enumerable.Range(0, 6).Select(i => Find<SpinBox>(prefix + i)).ToArray();
        var previous = fields.Select(s => s.Value).ToArray();
        for (int roll = 0; roll < 3; roll++)
        {
            fields[0].Value = min;
            fields[1].Value = min;
            await Press(button);
            Check(fields.Sum(s => s.Value) == budget && fields.All(s => s.Value >= min && s.Value <= max),
                $"random allocation {button}");
        }
        for (int i = 0; i < fields.Length; i++) fields[i].Value = previous[i];
    }

    private void EnterRulerName(string name)
    {
        var input = Find<LineEdit>("RulerName");
        input.Text = name;
        input.EmitSignal(LineEdit.SignalName.TextChanged, name);
    }
    private void Choose(string control, int id)
    {
        var options = Find<OptionButton>(control);
        var index = options.GetItemIndex(id);
        Check(index >= 0, control);
        options.Select(index);
        options.EmitSignal(OptionButton.SignalName.ItemSelected, index);
    }
    private async Task Pick(string button, int portrait)
    {
        await Press(button);
        var list = Find<ItemList>("PortraitChoices");
        Check(list.ItemCount == 500 && Enumerable.Range(0, 500).All(i => list.GetItemIcon(i) != null), "all portraits");
        Choose("PortraitFilter", 1);
        Check(list.ItemCount == 50, "custom portraits");
        Choose("PortraitFilter", 0);
        var query = Find<LineEdit>("PortraitQuery");
        query.Text = portrait.ToString();
        query.EmitSignal(LineEdit.SignalName.TextChanged, query.Text);
        Check(list.GetItemMetadata(0).AsInt32() == portrait, "portrait search");
        await Press("AcceptPortrait");
    }

    private async Task TestMenuNavigation()
    {
        var hud = _main.GetNode<HudController>("HUD");
        var exit = Find<Button>("ExitGameButton");
        var menu = _main.GetNode<GameStartMenuController>("GameStartMenu");
        async Task Answer(Button trigger, bool accept)
        {
            Check(GetViewport().GetVisibleRect().Encloses(trigger.GetGlobalRect()), "button fits " + trigger.Name);
            await Press(trigger);
            var dialog = Find<Control>("MenuConfirmation");
            var yes = (Button)dialog.FindChild("ConfirmYesButton", true, false);
            var no = (Button)dialog.FindChild("ConfirmNoButton", true, false);
            var frame = (NinePatchRect)dialog.FindChild("Frame", true, false);
            Check(dialog.IsVisibleInTree() && frame.Texture != null && frame.Size.X >= 500 &&
                dialog.GetGlobalRect().Encloses(frame.GetGlobalRect()) &&
                yes.Text is "確認" or "Confirm" && no.Text is "取消" or "Cancel" && no.HasFocus() &&
                yes.HasThemeStyleboxOverride("normal") && no.HasThemeStyleboxOverride("hover") &&
                frame.GetGlobalRect().Encloses(yes.GetGlobalRect()) && frame.GetGlobalRect().Encloses(no.GetGlobalRect()),
                $"styled confirmation {trigger.Name} {frame.Size}/{dialog.Size} {yes.Text}/{no.Text} {yes.GetGlobalRect()}");
            await Press(accept ? yes : no);
            Check(Find<Control>("MenuConfirmation") == null, "prompt dismissed " + trigger.Name);
        }
        Check(exit.Text is "退出遊戲" or "Exit Game", "exit label");
        await Answer(exit, false);
        Check(menu.Visible && !hud.Visible, "cancel exit");
        bool audioTest = OS.GetCmdlineUserArgs().Contains("--test-story-audio");
        bool weatherTest = OS.GetCmdlineUserArgs().Contains("--test-map-weather");
        async Task CheckPage(Node root, string tab, string shown, string hidden)
        {
            await Press((Button)root.FindChild(tab, true, false));
            var visible = (Control)root.FindChild(shown, true, false);
            Check(visible.IsVisibleInTree() && GetViewport().GetVisibleRect().Encloses(visible.GetGlobalRect()) &&
                !((Control)root.FindChild(hidden, true, false)).IsVisibleInTree(), "option page " + tab);
            if (OS.GetCmdlineUserArgs().Contains("--capture-tabs"))
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var shot = GetViewport().GetTexture().GetImage();
                shot.SavePng($"user://{root.Name}-{tab}.png");
            }
        }
        if (weatherTest)
        {
            await Press(menu.GetNode<Button>("Root/CenterContainer/MenuPanel/MenuRoot/MainMenuPanel/OptionButton"));
            var panel = menu.GetNode("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot");
            var weatherButton = panel.GetNode<Button>("MapDisplayRow/MapWeatherButton");
            await CheckPage(panel, "SoundTab", "StoryVoiceAudioRow", "MapDisplayRow");
            await CheckPage(panel, "GameplayTab", "OptionLanguageButton", "SfxAudioRow");
            await Press(panel.GetNode<Button>("MonthlyEconomyReportButton"));
            await Press(panel.GetNode<Button>("MapPresentationSpeedButton"));
            await CheckPage(panel, "GraphicsTab", "MapDisplayRow", "OptionLanguageButton");
            var quality = panel.GetNode<Button>("MapDisplayRow/MapQualityButton");
            Check(OptionSettingsStore.LoadOrDefault().MapWeatherEnabled &&
                weatherButton.Text is "主地圖天氣特效：開" or "Map Weather: On", "weather default and label");
            await Press(quality);
            Check(OptionSettingsStore.LoadOrDefault().MapQuality == MapQuality.Medium, "medium saved");
            await Press(quality);
            Check(weatherButton.Disabled && OptionSettingsStore.LoadOrDefault().MapWeatherEnabled, "low keeps preference");
            await Press(quality);
            Check(!weatherButton.Disabled, "high restores weather button");
            await Press(weatherButton);
            Check(!OptionSettingsStore.LoadOrDefault().MapWeatherEnabled, "menu saved weather off");
            await Press(panel.GetNode<Button>("OptionDialogCloseButton"));
        }
        if (audioTest)
        {
            await Press(menu.GetNode<Button>("Root/CenterContainer/MenuPanel/MenuRoot/MainMenuPanel/OptionButton"));
            var panel = menu.GetNode("Root/OptionDialogCenter/OptionDialogPanel/OptionDialogRoot");
            await Press(panel.GetNode<Button>("OptionTabs/SoundTab"));
            var toggle = panel.GetNode<Button>("StoryBgmAudioRow/StoryBgmToggleButton");
            var narration = panel.GetNode<Button>("StoryVoiceAudioRow/StoryVoiceToggleButton");
            foreach (var mode in new[] { StoryVoiceMode.Cantonese, StoryVoiceMode.Mandarin, StoryVoiceMode.English, StoryVoiceMode.Off })
            {
                await Press(narration);
                Check(OptionSettingsStore.LoadOrDefault().StoryAudio.Voice == mode, "voice mode " + mode);
            }
            var legacy = OptionSettingsStore.LoadOrDefault();
            var savedLanguage = legacy.Language;
            foreach (int oldMode in new[] { 1, 4 })
            foreach (var language in new[] { GameLanguage.TraditionalChinese, GameLanguage.English })
            {
                legacy.Language = language;
                legacy.StoryAudio.Voice = (StoryVoiceMode)oldMode;
                OptionSettingsStore.Save(legacy);
                Check(OptionSettingsStore.LoadOrDefault().StoryAudio.Voice ==
                    (language == GameLanguage.English ? StoryVoiceMode.English : StoryVoiceMode.Cantonese),
                    "legacy voice mode " + oldMode + " " + language);
            }
            legacy.Language = savedLanguage;
            legacy.StoryAudio.Voice = StoryVoiceMode.Off;
            OptionSettingsStore.Save(legacy);
            GD.Print("BB1 VOICE OPTIONS OK");
            Check(toggle.Disabled && Find<AudioStreamPlayer>("BgmPlayer").StreamPaused, "master starts off");
            await Press(panel.GetNode<Button>("BgmAudioRow/BgmToggleButton"));
            Check(!toggle.Disabled, "master enables story controls");
            await Press(toggle);
            Check(!OptionSettingsStore.LoadOrDefault().StoryAudio.MusicEnabled, "save story mute");
            await Press(toggle);
            panel.GetNode<HSlider>("StoryBgmAudioRow/StoryBgmVolumeSlider").Value = 70;
            await Press(panel.GetNode<Button>("OptionDialogCloseButton"));
        }
        await Press("StartGameButton");
        await Press("HistoricalMode");
        await Press("StoryConfirmButton");
        var list = Find<ItemList>("LordList");
        int index = Enumerable.Range(0, list.ItemCount).Single(i => list.GetItemMetadata(i).AsInt32() == 2);
        list.Select(index);
        list.EmitSignal(ItemList.SignalName.ItemSelected, index);
        await Press("LordConfirmButton");
        await Press("DeployTo0");
        var world = hud.MainHudTurnManager!.World;
        if (audioTest)
        {
            Check(hud.SystemBgmEnabled, "menu BGM survives map initialization");
            var bilingual = StoryDialogue.BuildChapter(world!, StoryRules.Originals.First(), hud.MainHudLocalization!);
            Check(bilingual.Lines.All(l => !string.IsNullOrEmpty(l.Alternate) && l.Alternate != l.Text),
                "BB1 bilingual original chapter");
            GD.Print("BB1 BILINGUAL CHAPTER OK");
            if (Find<StoryStage>("StoryStage") == null)
            {
                var stage = new StoryStage();
                hud.AddChild(stage);
                var scene = StoryDialogue.BuildChapter(world!, StoryRules.Originals.First(), hud.MainHudLocalization!);
                stage.Present(scene, hud.MainHudLocalization!, "Audio", _ => null, () => {}, decision: false);
                await WaitFrames();
            }
            var player = Find<AudioStreamPlayer>("StoryBgmPlayer");
            var wind = Find<AudioStreamPlayer>("StoryAmbiencePlayer");
            var audio = GameAudioController.Instance!;
            Check(player.Playing && !player.StreamPaused && wind.Playing &&
                Mathf.IsEqualApprox(player.VolumeDb, Mathf.LinearToDb(0.7f)), "original story audio");
            audio.SetBgmEnabled(false);
            Check(player.StreamPaused && wind.Playing, "BGM off keeps SFX");
            audio.SetBgmEnabled(true);
            audio.SetSfxEnabled(false);
            Check(!player.StreamPaused && !wind.Playing, "SFX off keeps music");
            // Sample the story player in isolation so menu clicks or ambience cannot pass this check.
            int bus = AudioServer.BusCount;
            AudioServer.AddBus();
            AudioServer.SetBusName(bus, "StoryTest");
            var capture = new AudioEffectCapture { BufferLength = 2 };
            AudioServer.AddBusEffect(bus, capture);
            player.Bus = "StoryTest";
            try
            {
                bool signal = false;
                for (int i = 0; i < 30 && !signal; i++)
                {
                    await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
                    int frames = capture.GetFramesAvailable();
                    if (frames > 0) signal = capture.GetBuffer(frames).Any(v => v.LengthSquared() > 0.000001f);
                }
                Check(signal, "original story track produces nonzero samples");
                GD.Print("STORY AUDIO SIGNAL OK");
            }
            finally
            {
                player.Bus = "Master";
                AudioServer.RemoveBus(bus);
            }
            audio.SetSfxEnabled(true);
            await Press("StorySkip");
            var map = Find<AudioStreamPlayer>("BgmPlayer");
            Check(!wind.Playing && !player.Playing && !map.StreamPaused && map.Playing,
                $"map resumes wind={wind.Playing} story={player.Playing} paused={map.StreamPaused} stage={Find<StoryStage>("StoryStage")}");
            GD.Print("ORIGINAL STORY AUDIO OK");
        }
        if (OS.GetCmdlineUserArgs().Contains("--map-fps"))
        {
            await MeasureMapQuality(hud);
            await ReleaseTestAudio();
            GetTree().Quit();
            return;
        }
        await Press(hud.SystemOptionEntryButton!);
        if (weatherTest)
        {
            var layer = _main.GetNode<ThreeKingdom.Map.MapWeather>("MapScene/WorldRoot/MapWeather");
            var options = hud.FindChild("MapWeatherButton", true, false).GetParent().GetParent();
            await CheckPage(options, "SoundTab", "SfxAudioRow", "MapDisplayRow");
            await CheckPage(options, "GameplayTab", "AiDecisionDebugButton", "BgmAudioRow");
            var saved = OptionSettingsStore.LoadOrDefault();
            Check(hud.SystemMonthlyEconomyReportEnabled == saved.MonthlyEconomyReportEnabled &&
                hud.SystemMapPresentationSpeed == saved.MapPresentationSpeed, "start menu gameplay settings");
            await CheckPage(options, "GraphicsTab", "RestoreLayoutButton", "LanguageButton");
            GD.Print("OPTIONS TABS PASS");
            var toggle = (Button)hud.FindChild("MapWeatherButton", true, false);
            Check(!layer.Visible && !layer.IsProcessing() &&
                toggle.Text is "主地圖天氣特效：關" or "Map Weather: Off", "map inherits weather off");
            var quality = (Button)hud.FindChild("MapQualityButton", true, false);
            var terrain = _main.GetNode<Sprite2D>("MapScene/WorldRoot/BackgroundSprite");
            var original = terrain.Material;
            await Press(quality);
            Check(terrain.Material != original && terrain.Material != null, "medium shader");
            await Press(quality);
            Check(terrain.Material == null && toggle.Disabled && !layer.Visible, "low stops effects");
            await Press((Button)hud.FindChild("SaveSettingsButton", true, false));
            Check(OptionSettingsStore.LoadOrDefault().MapQuality == MapQuality.Low, "low retained");
            await Press(quality);
            Check(terrain.Material == original && !toggle.Disabled && !layer.Visible, "restore high");
            Check(GetViewport().GetVisibleRect().Encloses(toggle.GetGlobalRect()), "weather button fits");
            await Press(toggle);
            Check(layer.Visible && OptionSettingsStore.LoadOrDefault().MapWeatherEnabled, "weather on");
            await Press(toggle);
            await Press((Button)hud.FindChild("SaveSettingsButton", true, false));
            Check(!OptionSettingsStore.LoadOrDefault().MapWeatherEnabled, "save retains weather off");
            layer.SetSeason(new Vector4(1,0,0,0));
            Check(!layer.Visible && !layer.IsProcessing(), "weather stays disabled across seasons");
            await Press(toggle);
            Check(layer.Visible && layer.IsProcessing(), "spring effects resume immediately");
            GD.Print("MAP WEATHER OPTIONS PASS");
        }
        if (audioTest)
        {
            await Press((Button)hud.FindChild("SoundTab", true, false));
            var toggle = (Button)hud.FindChild("StoryAmbienceToggleButton", true, false);
            await Press(toggle);
            Check(!OptionSettingsStore.LoadOrDefault().StoryAudio.AmbienceEnabled, "map ambience toggle");
            await Press(toggle);
        }
        var leave = Find<Button>("ReturnMainMenuButton");
        Check(leave.Text is "返回主選單" or "Return to Main Menu", "return label");
        await Answer(leave, false);
        Check(leave.IsVisibleInTree() && !menu.Visible && world == hud.MainHudTurnManager.World, "cancel return");
        await Answer(leave, true);
        Check(menu.Visible && exit.IsVisibleInTree() && !hud.Visible && !_main.GetNode<Node2D>("MapScene").Visible,
            "return to main menu");
        GD.Print("RETURN MAIN MENU OK");
        await Press("StartGameButton");
        await Press("StoryBackButton");
        if (weatherTest || audioTest) await ReleaseTestAudio();
        GD.Print("CONFIRMING EXIT GAME");
        await Answer(exit, true);
        throw new InvalidOperationException("exit did not quit");
    }

    private async Task ReleaseTestAudio()
    {
        // Give the dummy mixer time to release the menu track resumed by the last replay.
        foreach (var player in GameAudioController.Instance!.GetChildren().OfType<AudioStreamPlayer>())
            player.Stop();
        await ToSignal(GetTree().CreateTimer(0.25), SceneTreeTimer.SignalName.Timeout);
    }

    private async Task TestLegacyChapterAudio()
    {
        Check(OS.GetCmdlineUserArgs().Contains("--test-story-audio"), "also pass --test-story-audio to enable the dummy mixer");
        StoryArchive.UseTestProfile("user://test-legacy-gallery");
        var locale = new LocalizationService();
        locale.Load();
        locale.SetLanguage(OptionSettingsStore.LoadOrDefault().Language);
        var records = StoryArchive.Load();
        Check(records.Count > 0, "expected pre-BB1 chapter fixtures in test-legacy-gallery");
        foreach (var r in records)
        {
            var resolved = StoryGallery.ForDisplay(r, locale);
            string key = r.Event == null ? "chapter." + r.Scene : "event." + r.Event;
            Check(string.IsNullOrEmpty(r.AudioKey) && resolved.AudioKey == key &&
                resolved.Lines[0].AudioLine == 1 && resolved.Lines[1].AudioLine == 2, "legacy audio " + r.Scene);
            Check(resolved.Title == locale.T(r.Event == null ? key : "story." + r.Event) &&
                resolved.Lines[0].Name == locale.T("dialogue.narrator") &&
                resolved.Lines.Select((l, i) => l.Text == locale.T(GameAudioController.StoryVoiceCaption(key, i + 1)!)).All(x => x),
                "localized gallery " + r.Scene);
            var reverse = new LocalizationService();
            reverse.Load();
            reverse.SetLanguage(locale.IsTraditionalChinese ? GameLanguage.English : GameLanguage.TraditionalChinese);
            var translated = StoryGallery.ForDisplay(resolved, reverse);
            var english = locale.IsTraditionalChinese ? translated : resolved;
            Check(!english.Effect.Any(c => c is >= '\u3400' and <= '\u9fff'), "English archive effect " + english.Effect);
            if (r.Effect == "徵才調度京畿  ·  詔書待覆，請開啟「任務 → 朝廷」。")
                Check(english.Effect == "Recruit for the capital  ·  Edict awaiting reply. Open Quests → Court.",
                    "English gallery pending edict");
            Check((locale.IsTraditionalChinese ? resolved : translated).Effect == r.Effect, "retain Chinese result " + r.Scene);
            Check(translated.Lines[0].Text == resolved.Lines[0].Alternate &&
                translated.Lines[0].Alternate == resolved.Lines[0].Text, "reverse translation " + r.Scene);
            var edited = r with { Lines = new[] { r.Lines[0] with { Text = "edited" }, r.Lines[1] } };
            Check(StoryGallery.ForDisplay(edited, locale) == edited, "skip edited replay");
        }
        await Press("StoryGalleryButton");
        if (!locale.IsTraditionalChinese)
        {
            var gallery = Find<Control>("StoryGallery");
            var buttons = gallery.FindChildren("Recording_*", "Button", true, false).OfType<Button>().ToArray();
            Check(buttons.Length > 0, "English gallery entries");
            foreach (var button in buttons)
            {
                button.EmitSignal(Button.SignalName.Pressed);
                string result = Find<Label>("ArchiveResult").Text;
                Check(!result.Any(c => c is >= '\u3400' and <= '\u9fff'), "English gallery result " + result);
            }
            GD.Print($"ENGLISH GALLERY RESULTS OK {buttons.Length}");
        }
        foreach (var (mode, lang) in new[] { (StoryVoiceMode.Cantonese, "can"), (StoryVoiceMode.Mandarin, "chi"), (StoryVoiceMode.English, "en") })
        foreach (string id in records.Where(r => r.Event == null).Select(r => r.Scene).Distinct())
        {
            GameAudioController.Instance!.SetStoryAudio(new() { Voice = mode });
            await Press("Recording_" + id);
            await Press("ArchivePlay");
            var voice = Find<AudioStreamPlayer>("StoryVoicePlayer");
            for (int n = 1; n <= 2; n++)
            {
                string expected = $"res://assets/story/voice/{lang}/chapter.{id}.{(n == 1 ? "intro" : "speech")}.{lang}.ogg";
                Check(Find<Label>("StoryHeading").Text == locale.T("chapter." + id) &&
                    Find<Label>("StoryLine").Text == locale.T($"chapter.{id}." + (n == 1 ? "intro" : "speech")) &&
                    (n == 1 ? Find<Label>("StorySpeaker").Text == locale.T("dialogue.narrator") :
                        Find<Label>("StorySpeaker").Text.Any(c => c > 127) == locale.IsTraditionalChinese),
                    "replay language " + locale.CurrentLanguage + " " + expected);
                Check(voice.Playing && voice.Stream.ResourcePath == expected, "legacy replay " + expected);
                await Press("StoryRestart");
                Check(voice.Playing && voice.Stream.ResourcePath == $"res://assets/story/voice/{lang}/chapter.{id}.intro.{lang}.ogg" &&
                    Find<Label>("StoryLine").Text == locale.T($"chapter.{id}.intro") &&
                    Find<Label>("StorySpeaker").Text == locale.T("dialogue.narrator") &&
                    Find<Button>("StoryPrevious").Disabled && !Find<Control>("StoryRuler").IsVisibleInTree() &&
                    Find<Button>("StoryRestart").Text == locale.T("dialogue.restart"), "restart from opening " + expected);
                GD.Print("REPLAY OK " + expected);
                if (n == 1)
                {
                    var line = Find<Label>("StoryLine");
                    if (line.VisibleCharacters < line.GetTotalCharacterCount()) await Press("StoryNext");
                    await Press("StoryNext");
                }
            }
            await Press("StorySkip");
            Check(!voice.Playing, "stop legacy replay");
        }
        await Press("ArchiveClose");
        GD.Print($"LEGACY GALLERY PASS {records.Count}");
    }

    public override async void _Ready()
    {
        var path = ProjectSettings.GlobalizePath($"user://custom-{Guid.NewGuid():N}.json");
        string profile = $"user://test-gallery-{Guid.NewGuid():N}";
        StoryArchive.UseTestProfile(profile);
        QuestPersonalBest.UseTestProfile(profile + "-best.txt");
        try
        {
            await WaitFrames();
            if (OS.GetCmdlineUserArgs().Contains("--test-menu-navigation") &&
                OS.GetCmdlineUserArgs().Contains("--test-story-audio") && !FileAccess.FileExists(OptionSettingsStore.OptionSettingsPath))
                OptionSettingsStore.Save(new OptionSettingsData { BgmEnabled = false });
            _main = GD.Load<PackedScene>("res://scenes/main/Main.tscn").Instantiate<GameBootstrap>();
            GetTree().Root.AddChild(_main);
            GetTree().CurrentScene = _main;
            await WaitFrames();
            if (OS.GetCmdlineUserArgs().Contains("--test-legacy-chapter-audio"))
            {
                await TestLegacyChapterAudio();
                await ReleaseTestAudio();
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--test-menu-navigation"))
            {
                await TestMenuNavigation();
                return;
            }
            var repo = new WorldRepository();
            var storyArgs = OS.GetCmdlineUserArgs();
            if (storyArgs.Contains("--branch-audit"))
            {
                await AuditBranches(repo, path);
                await ReleaseTestAudio();
                GetTree().Quit();
                return;
            }
            if (storyArgs.Contains("--chapter-window"))
            {
                await PlayChapterWindows(repo, storyArgs.Contains("--english"));
                await ReleaseTestAudio();
                GetTree().Quit();
                return;
            }
            if (storyArgs.Contains("--test-dz") || storyArgs.Contains("--test-rw") || storyArgs.Contains("--test-gd") ||
                storyArgs.Contains("--test-lz") || storyArgs.Contains("--test-cb") || storyArgs.Contains("--test-tk"))
            {
                await TestLaterChronicle(repo, path, storyArgs.Contains("--test-tk") ? 7 : storyArgs.Contains("--test-cb") ? 6 : storyArgs.Contains("--test-lz") ? 5 :
                    storyArgs.Contains("--test-gd") ? 4 : storyArgs.Contains("--test-rw") ? 3 : 2);
                if (OS.GetCmdlineUserArgs().Contains("--test-story-audio")) await ReleaseTestAudio();
                GetTree().Quit();
                return;
            }
            if (OS.GetCmdlineUserArgs().Contains("--test-bb2"))
            {
                await TestYellowTurbanChronicle(repo, path);
                if (OS.GetCmdlineUserArgs().Contains("--test-story-audio")) await ReleaseTestAudio();
                GetTree().Quit();
                return;
            }
            var backgrounds = Enum.GetValues<StoryDialogue.Background>().Select(StoryDialogue.BackgroundPath).ToArray();
            Check(backgrounds.Distinct().Count() == 24, "unique story backgrounds");
            foreach (string background in backgrounds)
            {
                var picture = GD.Load<Texture2D>(background);
                Check(picture != null && (Array.IndexOf(backgrounds, background) < 12
                    ? picture.GetWidth() >= 1500 && picture.GetHeight() >= 490 && picture.GetWidth() >= 2 * picture.GetHeight()
                    : picture.GetWidth() == 1920 && picture.GetHeight() == 1080), "story texture " + background);
            }
            GD.Print($"STORY BACKGROUNDS {backgrounds.Length} OK");
            var pictures = StoryDialogue.Illustrations;
            Check(pictures.Distinct().Count() == 74 &&
                StoryGallery.Titles(true).Length == pictures.Length && StoryGallery.Titles(false).Length == pictures.Length && pictures.All(p => GD.Load<Texture2D>(p) is { } img &&
                img.GetWidth() >= 1500 && img.GetHeight() >= 490), "story CG");
            if (OS.GetCmdlineUserArgs().Contains("--test-workshop"))
            {
                Check(!FileAccess.FileExists("user://story-workshop-v1.json"), "use a clean test profile");
                TestOriginalPreferences(repo);
                TestStoryContinuity(repo, path);
                TestMissionHandover(repo, path);
                TestFreeStory(repo, path);
                await Press("StoryEditorButton");
                var tabs = Find<TabBar>("EditorTabs");
                var records = Find<ItemList>("EditorRecords");
                var summary = Find<RichTextLabel>("EditorSummary");
                Check(tabs.TabCount == 10 && Find<Label>("EditorSource").Text.Contains(StoryContent.Source), "editor source");
                for (int page = 1; page < tabs.TabCount; page++)
                {
                    tabs.CurrentTab = page;
                    await WaitFrames();
                    Check(records.ItemCount > 0 && records.IsVisibleInTree(), $"editor page {page}");
                    if (page == 9) Check(Find<OptionButton>("DataTemperament").ItemCount == 5 &&
                        Find<OptionButton>("DataActionPersonality").ItemCount == 7, "officer personality pickers");
                    if (page == 3)
                    {
                        int index = Enumerable.Range(0, records.ItemCount).Single(i => records.GetItemText(i).Contains("人際性格　重恩"));
                        records.Select(index);
                        records.EmitSignal(ItemList.SignalName.ItemSelected, index);
                        await WaitFrames();
                        Check(Find<SpinBox>("DataGratitude").Value == 20 && Find<SpinBox>("DataMemory").Value == 125,
                            "profile weights in rules tab");
                        records.Select(0);
                        records.EmitSignal(ItemList.SignalName.ItemSelected, 0);
                        await WaitFrames();
                    }
                    if (page <= 5) Check(summary.IsVisibleInTree() && summary.Text.Length > 0, $"summary {page}");
                    Check(Find<PanelContainer>("StoryWorkshop").Size.Y <= 900, $"height {page}");
                }
                tabs.CurrentTab = 1;
                await WaitFrames();
                Check(!FileAccess.FileExists("user://chapter-workshop-v1.json"), "clean chapter profile");
                var chapterText = new LocalizationService();
                chapterText.Load();
                var firstChapter = StoryRules.Originals.First();
                string chapterKey = "chapter." + firstChapter.Id;
                string originalTitle = chapterText.T(chapterKey);
                async Task ResetChapter()
                {
                    await Press("ChapterEdit");
                    await Press("ChapterReset");
                    var confirm = Find<ConfirmationDialog>("DiscardStory");
                    Check(confirm.Visible, "chapter reset confirmation");
                    confirm.Hide();
                    confirm.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
                    await WaitFrames();
                    ChapterWorkshop.Load();
                }
                await Press("ChapterEdit");
                Check(!Find<SpinBox>("ChapterYear").Editable && Find<PanelContainer>("StoryWorkshop").Size.Y <= 900, "chapter layout");
                Find<LineEdit>("ChapterTitle").Text = "編輯測試";
                Find<TextEdit>("ChapterIntro").Text = "第一幕\n第二幕";
                Find<TextEdit>("ChapterSpeech").Text = new string('甲', 221);
                await Press("ChapterSave");
                Check(!FileAccess.FileExists("user://chapter-workshop-v1.json"), "reject long chapter line");
                Find<TextEdit>("ChapterSpeech").Text = "君主發言";
                Find<OptionButton>("ChapterCG").Select(4);
                bool testAudio = OS.GetCmdlineUserArgs().Contains("--test-story-audio");
                var music = Find<OptionButton>("ChapterBgm");
                Check(music.ItemCount >= 12 && music.GetItemMetadata(music.Selected).AsString() == firstChapterMusic(),
                    "chapter music catalog");
                string firstChapterMusic() => StoryContent.Current.Chapters.First().Bgm;
                string track = firstChapterMusic();
                if (testAudio)
                {
                    track = "test-" + Guid.NewGuid().ToString("N") + ".ogg";
                    DirAccess.MakeDirRecursiveAbsolute(StoryMusic.Folder);
                    Check(DirAccess.CopyAbsolute("res://assets/bgm/bgm_palace_02.ogg", StoryMusic.Folder + track) == Error.Ok,
                        "test custom BGM");
                    await Press("ChapterBgmRefresh");
                    music.Select(Enumerable.Range(0, music.ItemCount).Single(i => music.GetItemMetadata(i).AsString() == track));
                    Check(!StoryMusic.Valid("../test.ogg") && !StoryMusic.Valid("C:\\test.mp3"), "music path validation");
                    Check(GameAudioController.StoryClipName("chapter.../out", 1) == null &&
                        GameAudioController.StoryClipName("event.a", 0) == null, "voice path validation");
                    Check(!ProjectSettings.GetSetting("audio/general/text_to_speech", false).AsBool(), "TTS disabled");
                    foreach (string folder in new[] { "voice/yue", "voice/en", "sfx" })
                    {
                        string dir = "user://mods/" + folder + "/";
                        DirAccess.MakeDirRecursiveAbsolute(dir);
                        string dest = dir + chapterKey + ".001.ogg";
                        Check(!FileAccess.FileExists(dest) &&
                            DirAccess.CopyAbsolute("res://assets/sfx/events/wind.ogg", dest) == Error.Ok, "BB1 test cue");
                    }
                    GameAudioController.Instance!.SetSfxEnabled(true);
                    GameAudioController.Instance.SetSfxVolume(1);
                    GameAudioController.Instance.SetStoryAudio(new() { Voice = StoryVoiceMode.Cantonese, VoiceVolume = 0.5f });
                    GameAudioController.Instance!.SetBgmEnabled(false);
                }
                await Press("ChapterPreview");
                if (testAudio)
                {
                    var audio = GameAudioController.Instance!;
                    var player = Find<AudioStreamPlayer>("StoryBgmPlayer");
                    var speech = Find<AudioStreamPlayer>("StoryVoicePlayer");
                    var effect = Find<AudioStreamPlayer>("StoryEffectPlayer");
                    var previewStage = Find<StoryStage>("StoryStage");
                    Check(speech.Playing && effect.Playing && audio.Speaking(previewStage) &&
                        Mathf.IsEqualApprox(speech.VolumeDb, Mathf.LinearToDb(0.5f)), "BB1 independent voice and cue");
                    audio.SetSfxEnabled(false);
                    Check(speech.Playing && !effect.Playing, "BB1 voice independent of effects");
                    audio.SetSfxEnabled(true);
                    audio.PlayStoryLine(previewStage, chapterKey, 2, "No recording");
                    Check(!speech.Playing && !effect.Playing && !audio.Speaking(previewStage),
                        "BB1 missing recording clears previous line without waiting for speech");
                    var subtitles = Find<Label>("StoryLine");
                    string displayed = subtitles.Text;
                    audio.SetStoryAudio(new() { Voice = StoryVoiceMode.Off });
                    audio.PlayStoryLine(previewStage, chapterKey, 1, displayed);
                    Check(!speech.Playing && subtitles.IsVisibleInTree() && displayed.Length > 0, "BB1 subtitles without voice");
                    audio.SetStoryAudio(new() { Voice = StoryVoiceMode.English });
                    audio.PlayStoryLine(previewStage, chapterKey, 1, displayed);
                    Check(speech.Playing && effect.Playing && subtitles.IsVisibleInTree() && subtitles.Text == displayed,
                        "BB1 English recording leaves subtitles unchanged");
                    Check(GameAudioController.StoryVoiceCaption("event.ye_relief", 1) == "dialogue.ye_relief.intro" &&
                        GameAudioController.StoryVoiceCaption("event.ye_relief", 2) == "dialogue.ye_relief.report" &&
                        GameAudioController.StoryVoiceCaption("event.ye_relief", 3) == "dialogue.ye_relief.reply" &&
                        GameAudioController.StoryVoiceCaption("event.ye_relief", 4) == null, "BB1 event voice keys");
                    foreach (var (mode, lang) in new[] { (StoryVoiceMode.Cantonese, "can"), (StoryVoiceMode.Mandarin, "chi"), (StoryVoiceMode.English, "en") })
                    foreach (string id in new[] { "chapter.yellow_sky", "chapter.three_armies" })
                    for (int n = 1; n <= 2; n++)
                    {
                        audio.SetStoryAudio(new() { Voice = mode, VoiceVolume = 0.5f });
                        string scriptKey = id + (n == 1 ? ".intro" : ".speech");
                        audio.PlayStoryLine(previewStage, id, n, chapterText.Original(GameLanguage.TraditionalChinese, scriptKey),
                            chapterText.Original(GameLanguage.English, scriptKey), chapterText);
                        string voicePath = $"res://assets/story/voice/{lang}/{scriptKey}.{lang}.ogg";
                        var builtIn = ResourceLoader.Load<AudioStreamOggVorbis>(voicePath);
                        Check(builtIn != null && !builtIn.Loop && builtIn.GetLength() > 0 && speech.Playing &&
                            (id == chapterKey && n == 1 && lang != "chi" ? speech.Stream != builtIn : speech.Stream == builtIn),
                            "BB1 bundled asset and MOD priority " + voicePath);
                    }
                    audio.SetStoryAudio(new() { Voice = StoryVoiceMode.Cantonese, VoiceVolume = 0.5f });
                    audio.PlayStoryLine(previewStage, chapterKey, 2, "修改過的台詞", text: chapterText);
                    Check(!speech.Playing, "BB1 no stale narration for edited dialogue");
                    audio.PlayStoryLine(previewStage, chapterKey, 1, "English");
                    GD.Print("BB1 VOICE AND CUE OK");
                    Check(!player.Playing && Find<AudioStreamPlayer>("BgmPlayer").StreamPaused, "no story music on muted entry");
                    audio.SetBgmEnabled(true);
                    Check(Find<AudioStreamPlayer>("BgmPlayer").StreamPaused && player.Playing && !player.StreamPaused,
                        "custom music playing");
                    audio.SetBgmEnabled(false);
                    Check(player.StreamPaused, "story mute");
                    audio.SetBgmEnabled(true);
                    audio.SetBgmVolume(0.5f);
                    Check(Mathf.IsEqualApprox(player.VolumeDb, Mathf.LinearToDb(0.5f)), "story volume");
                    audio.SetStoryAudio(new() { MusicEnabled = false });
                    Check(player.StreamPaused && Find<AudioStreamPlayer>("BgmPlayer").StreamPaused, "story music only mute");
                    audio.SetStoryAudio(new() { MusicVolume = 0.5f, AmbienceEnabled = false });
                    Check(!player.StreamPaused && Mathf.IsEqualApprox(player.VolumeDb, Mathf.LinearToDb(0.25f)) &&
                        !Find<AudioStreamPlayer>("StoryAmbiencePlayer").Playing, "relative gain and ambience off");
                    audio.SetBgmVolume(0);
                    Check(player.StreamPaused, "zero master gain");
                    audio.SetStoryAudio(new());
                    audio.SetBgmVolume(1);
                }
                Check(Find<Label>("StoryLine").Text == "第一幕" && Find<TextureRect>("StoryBackground").Texture.ResourcePath == pictures[3],
                    "preview chapter art");
                await Press("StorySkip");
                if (testAudio) Check(!Find<AudioStreamPlayer>("StoryVoicePlayer").Playing &&
                    !Find<AudioStreamPlayer>("StoryEffectPlayer").Playing, "BB1 skip stops line audio");
                if (testAudio) Check(!Find<AudioStreamPlayer>("BgmPlayer").StreamPaused &&
                    !Find<AudioStreamPlayer>("StoryBgmPlayer").Playing, "resume menu BGM");
                Check(chapterText.T(chapterKey) == originalTitle && !FileAccess.FileExists("user://chapter-workshop-v1.json"), "preview is isolated");
                await Press("ChapterSave");
                ChapterWorkshop.Load();
                var chapterWorld = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
                var chapterScene = StoryDialogue.BuildChapter(chapterWorld, StoryRules.Chapters.First(), chapterText);
                Check(chapterScene.Bgm == track, "chapter music reload");
                Check(chapterText.T(chapterKey) == "編輯測試" && chapterScene.Illustration == 4 && chapterScene.Lines.Length == 3 &&
                    chapterScene.Lines[1].Text == "第二幕" && chapterScene.Lines[2].OfficerId == firstChapter.Speaker, "chapter reload");
                await ResetChapter();
                Check(chapterText.T(chapterKey) == originalTitle && StoryRules.Chapters.First() == firstChapter, "restore chapter");
                await Press("ChapterCopy");
                Find<SpinBox>("ChapterMonth").Value = 7;
                Find<LineEdit>("ChapterTitle").Text = "獨立章節";
                await Press("ChapterPerformance");
                await Press("ScriptCopy");
                await Press("ScriptApply");
                await Press("ChapterSave");
                ChapterWorkshop.Load();
                foreach (var f in chapterWorld.Factions) f.IsPlayer = f.Id == firstChapter.Faction;
                chapterWorld.Month = 7;
                StoryRules.Collect(chapterWorld);
                var dispatch = StoryRules.Pending(chapterWorld, firstChapter.Faction);
                Check(dispatch?.Id == "dong_zhuo", "July chronicle before independent chapter");
                StoryRules.Finish(chapterWorld, firstChapter.Faction, dispatch!);
                var chapterPending = StoryRules.Pending(chapterWorld, firstChapter.Faction);
                Check(chapterPending != null && chapterText.T("chapter." + chapterPending.Id) == "獨立章節", "custom chapter scheduled");
                Check(StoryDialogue.BuildChapter(chapterWorld, chapterPending!, chapterText).Lines[0].Direction != null, "chapter performance");
                await ResetChapter();
                Check(StoryRules.Chapters.SequenceEqual(StoryRules.Originals), "delete independent chapter");
                GD.Print("CHAPTER EDITOR OK");
                tabs.CurrentTab = 5;
                await WaitFrames();
                var window = Find<SpinBox>("DataReply");
                var originalReply = window.Value;
                window.Value = originalReply + 1;
                tabs.CurrentTab = 2;
                await WaitFrames();
                await Press("EditorClose");
                var warning = Find<ConfirmationDialog>("DiscardStory");
                Check(warning.Visible, "hidden data draft protected");
                warning.Hide();
                warning.EmitSignal(ConfirmationDialog.SignalName.Canceled);
                tabs.CurrentTab = 5;
                await WaitFrames();
                Check(Find<SpinBox>("DataReply").Value == originalReply + 1, "data draft preserved");
                Find<SpinBox>("DataReply").Value = originalReply;
                tabs.CurrentTab = 2;
                var search = Find<LineEdit>("EditorSearch");
                search.Text = "ye_relief";
                search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
                await WaitFrames();
                Check(records.ItemCount == 1 && summary.Text.Contains("ye_relief"), "catalog search");
                await Press("EditorDialogue");
                Check(tabs.CurrentTab == 0, "link to dialogue");
                GD.Print("UNIFIED EDITOR OK");
                Check(Find<TextureRect>("StoryPreview").Texture.ResourcePath == pictures[1], "CG preview");
                var query = Find<LineEdit>("StorySearch");
                query.Text = "luoyang_guard";
                query.EmitSignal(LineEdit.SignalName.TextChanged, query.Text);
                var events = Find<OptionButton>("EditEvent");
                Check(events.ItemCount == 1 && events.GetItemMetadata(0).AsString() == "luoyang_guard", "event filter");
                events.EmitSignal(OptionButton.SignalName.ItemSelected, 0);
                Check(events.GetItemMetadata(events.Selected).AsString() == "luoyang_guard", "filtered selection");
                events.EmitSignal(OptionButton.SignalName.ItemSelected, 0);
                Check(events.GetItemMetadata(events.Selected).AsString() == "ye_relief", "return to original");
                await Press("StoryCopy");
                Find<LineEdit>("EditTitle").Text = "測試開倉";
                Find<SpinBox>("EditTarget").Value = 7;
                Find<SpinBox>("EditMonth").Value = 7;
                Find<OptionButton>("EditCG").Select(4);
                Find<OptionButton>("EventBgm").Select(1);
                Find<OptionButton>("EditBackground").Select(3);
                Find<TextEdit>("EditIntro").Text = "編輯中預覽";
                tabs.CurrentTab = 2;
                await WaitFrames();
                Check(tabs.GetTabTitle(0).EndsWith("*"), "hidden dialogue indicator");
                await Press("EditorDialogue");
                Check(warning.Visible, "switch protects unsaved dialogue");
                warning.Hide();
                warning.EmitSignal(ConfirmationDialog.SignalName.Canceled);
                tabs.CurrentTab = 0;
                await WaitFrames();
                await Press("EditorPreview");
                if (testAudio)
                {
                    Check(Find<AudioStreamPlayer>("BgmPlayer").StreamPaused && !Find<AudioStreamPlayer>("StoryBgmPlayer").Playing,
                        "silent event preview");
                    var draftAudio = Find<StoryStage>("StoryStage").Recording();
                    Check(draftAudio.AudioKey.StartsWith("event.") && draftAudio.AudioKey != "event.ye_relief" &&
                        draftAudio.Lines.First().Alternate == null, "BB1 copied event isolates template audio");
                    GD.Print("STORY AUDIO OK");
                }
                Check(Find<Label>("StoryLine").Text == "編輯中預覽" &&
                    Find<TextureRect>("StoryBackground").Texture.ResourcePath == pictures[3], "unsaved dialogue preview");
                await Press("StorySkip");
                Check(Find<LineEdit>("EditTitle").Text == "測試開倉" && !FileAccess.FileExists("user://story-workshop-v1.json"),
                    "preview preserves draft without saving");
                await Press("EditorClose");
                var prompt = Find<ConfirmationDialog>("DiscardStory");
                Check(prompt.Visible, "discard warning");
                prompt.Hide();
                prompt.EmitSignal(ConfirmationDialog.SignalName.Canceled);
                await WaitFrames();
                await Press("EditorSave");
                var locale = new LocalizationService();
                locale.Load();
                StoryWorkshop.Load(locale);
                var w = repo.LoadScenario("res://data/scenarios/story1_scenario.json", CampaignMode.Historical)!;
                w.Month = 7;
                foreach (var f in w.Factions) f.IsPlayer = f.Id == 4;
                var home = w.GetCity(5)!;
                home.Food = 1000;
                home.Loyalty = 70;
                home.Farm = 50;
                StoryEventRules.Collect(w);
                var custom = StoryEventRules.Pending(w, 4)!;
                Check(custom != null && locale.T("story." + custom.EventId) == "測試開倉" &&
                    StoryDialogue.Build(w, custom, locale) is { Illustration: 4, Picture: StoryDialogue.Background.Street, Bgm: "silent" } &&
                    StoryEventRules.Resolve(w, custom, true) && w.Quests.Any(q => q.Goal == 57), "custom story quest");
                await Press("EditorReset");
                await Press("EditorReset");
                Check(StoryEventRules.Events.Length == StoryEventRules.Originals.Length && QuestRules.Catalog.SequenceEqual(QuestRules.Originals), "remove copy");
                QuestRules.Update(w, true);
                Check(w.Quests.Any(q => q.Goal == 57 && q.Status == QuestStatus.Expired), "retire removed task");
                var originalBody = Find<TextEdit>("EditBody").Text;
                Find<TextEdit>("EditBody").Text = "{99}";
                await Press("EditorSave");
                Check(StoryWorkshop.Find("ye_relief") == null, "reject malformed body");
                Find<TextEdit>("EditBody").Text = originalBody;
                Find<SpinBox>("EditTarget").Value = 5;
                await Press("EditorSave");
                Check(StoryLinks.Tasks("ye_relief").Single().Target == 5, "edit original target");
                await Press("EditorReset");
                await Press("EditorReset");
                StoryWorkshop.Load(locale);
                Check(StoryLinks.Tasks("ye_relief").Single().Target == 3 && StoryWorkshop.Find("ye_relief") == null,
                    "restore original target");
                await TestStoryGraph(repo, locale);
                StoryArchive.UseTestProfile(profile + "-performance");
                try
                {
                    TestLoyalty();
                    TestOfficerDecisions(repo, locale);
                    await TestDialogueDecisions(repo, locale, path);
                    await TestPerformance(repo, locale, path);
                }
                finally { StoryArchive.UseTestProfile(profile); }
                await TestStoryPersonality(repo, locale);
                await TestMultiTargets(repo, locale, path);
                await TestTargets(repo, locale, path);
                await TestSchedule(repo, locale, path);
                await TestStoryState(repo, locale, path);
                await TestWeights(repo, locale, path);
                await TestOdds(repo, locale, path);
                await TestChoices(repo, locale, path);
                await TestEventPolicy(repo, locale);
                await TestEventBranches(repo, locale);
                await TestQuestEditor(repo, locale, path);
                await TestEdictEditor(repo, locale, path);
                await TestSimulation(repo, locale);
                await TestGraphEdit(locale);
                await Press("EditorClose");
                GD.Print("STORY WORKSHOP AND CG OK");
                await Press("StoryGalleryButton");
                Check(Find<Label>("GalleryProgress").Text.Contains($"0 / {pictures.Length}"), "preview cannot unlock CG");
                await Press("ArchiveClose");
            }
            bool previewDialogue = OS.GetCmdlineUserArgs().Contains("--preview-dialogue");
            foreach (var rules in new[] { CampaignMode.Historical, CampaignMode.NonHistorical })
            foreach (int mode in new[] { 0, 1, 2 })
            {
                if (previewDialogue) continue;
                await Press("StartGameButton");
                await Press(rules == CampaignMode.Historical ? "HistoricalMode" : "NonHistoricalMode");
                await Press("StoryConfirmButton");
                if (mode == 0)
                {
                    await Press("LordBackButton");
                    Check(Find<CheckBox>(rules == CampaignMode.Historical ? "HistoricalMode" : "NonHistoricalMode").ButtonPressed,
                        "mode retained on back");
                    await Press("StoryConfirmButton");
                }
                await Press("CustomRulerButton");
                var confirm = Find<Button>("LordConfirmButton");
                Check(confirm.Disabled, "blank name");
                EnterRulerName("曹操");
                Check(confirm.Disabled, "duplicate name");
                EnterRulerName("青川");
                Find<SpinBox>("Stat0").Value = 80;
                Check(confirm.Disabled, "budget");
                Find<SpinBox>("Stat1").Value = 60;
                Check(!confirm.Disabled, "valid draft");
                await CheckRandomStats("RandomRulerStats", "Stat", 420, 20, 95);
                Check(!confirm.Disabled && Find<LineEdit>("RulerName").Text == "青川", "random founder identity");
                if (mode == 2) await Press("LordBackButton");
                else
                {
                    Choose("StartMode", 1);
                    Choose("StartTarget", 3);
                    Check(!confirm.Disabled && Find<SpinBox>("Stat0").Value == 90 &&
                        Find<OptionButton>("RulerSex").Disabled && !Find<SpinBox>("RulerAge").Editable, "Sun Jian defaults");
                    if (mode == 0)
                    {
                        Choose("StartMode", 0);
                        Check(Find<LineEdit>("RulerName").Text == "青川", "founder draft restored");
                        foreach (var islandCity in new[] { 41, 48 })
                        {
                            Choose("StartTarget", islandCity);
                            Check(!confirm.Disabled && Find<OptionButton>("StartTarget").GetSelectedId() == islandCity,
                                "island city available to founder");
                        }
                        Choose("StartTarget", 8);
                        Choose("RulerSex", 1);
                        Find<SpinBox>("RulerAge").Value = 28;
                        await Pick("RulerPicture", 500);
                        await Press("FamilyButton");
                        Find<LineEdit>("KinName0").Text = "青竹";
                        Find<LineEdit>("KinName1").Text = "青梅";
                        Find<SpinBox>("KinYear1").Value = 185;
                        Find<SpinBox>("KinAge0").Value = 23;
                        Find<SpinBox>("KinAge1").Value = 60;
                        await CheckRandomStats("RandomKinStats0", "KinStat0_", 360, 20, 90);
                        await CheckRandomStats("RandomKinStats3", "KinStat3_", 360, 20, 90);
                        Check(Enumerable.Range(0, 6).All(i => Find<SpinBox>($"KinStat1_{i}").Value == 60) &&
                            Find<SpinBox>("KinYear1").Value == 185, "independent relative rolls");
                        int[] levels = { 90, 81, 72, 53, 44, 20 };
                        for (int j = 0; j < levels.Length; j++)
                            Find<SpinBox>($"KinStat0_{j}").Value = levels[j];
                        Find<SpinBox>("KinStat1_2").Value = 99;
                        Find<SpinBox>("KinStat1_5").Value = 31;
                        Find<SpinBox>("KinStat0_0").Value = 89;
                        await Press("AcceptFamily");
                        Check(Find<Label>("KinPoints1").Text == "361 / 360" &&
                            Find<Label>("KinPoints0").Text == "359 / 360", "no pooled family points");
                        Find<SpinBox>("KinStat0_0").Value = 90;
                        Find<SpinBox>("KinStat1_5").Value = 30;
                        await Pick("KinPicture0", 1);
                        await Pick("KinPicture1", 476);
                        await Press("AcceptFamily");
                        await Press("FamilyButton");
                        Check(Find<SpinBox>("KinAge0").Value == 23 && Find<SpinBox>("KinStat1_2").Value == 90,
                            "family draft restored");
                        Find<SpinBox>("KinStat0_0").Value = 20;
                        await Press("CancelFamily");
                    }
                    else
                    {
                        int Points() => Enumerable.Range(0, 6).Sum(i => (int)Find<SpinBox>($"Stat{i}").Value);
                        var original = Points();
                        await CheckRandomStats("RandomRulerStats", "Stat", original, 1, 100);
                        Find<SpinBox>("Stat0").Value = 91;
                        Check(confirm.Disabled && Find<Label>("RulerBudget").Text.Contains($"{original + 1} / {original}"),
                            "one over original total");
                        Choose("StartTarget", 1);
                        var other = Points();
                        await CheckRandomStats("RandomRulerStats", "Stat", other, 1, 100);
                        Check(!confirm.Disabled && Find<Label>("RulerBudget").Text.Contains($"{other} / {other}"),
                            "target budget refreshed");
                        Choose("StartTarget", 3);
                        Check(Points() == original && !confirm.Disabled, "original budget restored");
                        EnterRulerName("孫權");
                        Check(confirm.Disabled, "no duplicate on edit");
                        EnterRulerName("青川");
                        Find<SpinBox>("Stat0").Value = 100;
                        Check(confirm.Disabled, "rename preserves original limit");
                        Find<SpinBox>("Stat1").Value = 79;
                        Check(!confirm.Disabled, "unused points allowed");
                        Find<SpinBox>("Stat1").Value = 80;
                        Check(!confirm.Disabled && Points() == original, "redistribute at limit");
                        await Pick("RulerPicture", 475);
                    }
                    await WaitFrames();
                    Check(confirm.GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y, "form fits");
                }
                await Press("LordConfirmButton");
                var hud = _main.GetNode<HudController>("HUD");
                var world = hud.MainHudTurnManager!.World!;
                var player = world.Factions.Single(f => f.IsPlayer);
                Check(world.OpeningDecisions.Count == (rules == CampaignMode.Historical ? 2 : 0),
                    "opening decisions follow campaign mode");
                var ruler = world.GetOfficer(player.RulerOfficerId)!;
                Check(world.Mode == rules, "selected campaign mode");
                Check(repo.SaveGame(path, world) && repo.LoadSavedGame(path)?.Mode == rules &&
                    repo.LoadSaveSlotSummary(path, 1).Mode == rules, "mode round trip");
                Check(hud.Visible && world.Officers.Count == (mode == 0 ? 453 : 450) &&
                    world.Factions.Count == (mode == 0 ? 11 : 10), "fresh world");
                async Task CheckCourt(int expected)
                {
                    var before = System.Text.Json.JsonSerializer.Serialize(world);
                    hud.MainHudOpenDiplomacy();
                    await WaitFrames();
                    var dialog = Find<Control>("DiplomacyDialogOverlay");
                    var target = (OptionButton)dialog.FindChild("TargetFactionOption", true, false);
                    int selected = target.Selected;
                    await Press("CourtButton");
                    GD.Print($"COURT VIEW back={Find<Button>("CourtBack").GetGlobalRect()} viewport={GetViewport().GetVisibleRect()}");
                    Check(Find<Label>("CourtEmperor").IsVisibleInTree() &&
                        Find<Label>("CourtEmperor").Text.Contains("劉宏") && Find<Label>("CourtSeat").Text.Contains("洛陽") &&
                        Find<Label>("CourtProtector").Text.Contains("何進") &&
                        Find<Label>("CourtFavor").Text.EndsWith(expected.ToString("+0;-0;0")) &&
                        Find<Button>("CourtBack").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y,
                        "court panel contents");
                    await Press("CourtFinance");
                    Check(Find<Label>("CourtReserves").Text.Contains(world.ImperialCourt!.Treasury.ToString()) &&
                        Find<Label>("CourtReserves").Text.Contains(world.ImperialCourt.Granary.ToString()) &&
                        Find<Label>("CourtUpkeep").Text.Contains("60") && Find<Label>("CourtUpkeep").Text.Contains("40") &&
                        Find<Button>("FinanceBack").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y,
                        "independent court finances");
                    await Press("FinancePalace");
                    Check(Find<Label>("CourtSecurity").Text.Contains("100 / 100") &&
                        Find<Label>("ImperialGuards").Text.Contains("3000 / 3000") &&
                        Find<Label>("PalaceForecast").Text.Contains("威望") &&
                        Find<Button>("FinanceBack").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y,
                        "palace defense and forecast");
                    await Press("FinanceSupport");
                    Check(Find<OptionButton>("SupportPolicy").Disabled &&
                        Find<Label>("SupportBenefits").Text.Contains("50"), "only protector may change policy");
                    await Press("FinanceLedger");
                    await Press("FinanceBack");
                    GD.Print($"COURT FINANCE {rules} OK");
                    await Press("CourtBack");
                    Check(target.IsVisibleInTree() && target.Selected == selected &&
                        before == System.Text.Json.JsonSerializer.Serialize(world), "court inspection is read-only");
                    foreach (bool down in new[] { true, false })
                        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = down }, true);
                    await WaitFrames();
                    Check(!dialog.IsVisibleInTree(), "close diplomacy");
                    GD.Print($"IMPERIAL COURT {rules} favor={expected} OK");
                }
                if (mode == 2)
                {
                    await CheckCourt(0);
                    var map = hud.MainHudMapController!;
                    var original = hud.MainHudSelectedCity;
                    var court = world.ImperialCourt!;
                    var snapshot = System.Text.Json.JsonSerializer.Serialize(world);
                    map.CenterOnCity(court.SeatCityId);
                    await WaitFrames();
                    foreach (var name in new[] { "WorldCourtMarker", "StrategyCourtMarker" })
                    {
                        if (name == "StrategyCourtMarker")
                        {
                            hud.MainHudOpenStrategicMap();
                            await WaitFrames();
                            await Press("FactionStrategyButton");
                            var strategy = Find<Button>("FactionStrategyButton").GetNode<PopupPanel>("FactionStrategy");
                            Check(strategy.Visible && strategy.FindChildren("*", "ProgressBar", true, false).Count == 7 &&
                                strategy.FindChild("StrategyCoverage", true, false) is Label cover && cover.Text.Contains("%") &&
                                strategy.Size.Y <= GetViewport().GetVisibleRect().Size.Y, "BA1 seven strategic indicators");
                            strategy.Hide();
                            await WaitFrames();
                            GD.Print("BA1 STRATEGY PANEL OK");
                            var marker = Find<Button>(name);
                            if (marker == null) throw new InvalidOperationException($"Missing marker, canvas {Find<Control>("StrategicMapCanvas")?.Size}");
                            Check(!marker.GetParent().GetChildren().OfType<Button>().Any(b => b != marker &&
                                b.GetRect().Intersects(marker.GetRect())), "court icon overlaps city");
                        }
                        await Press(name);
                        var popup = Find<Button>(name).GetNodeOrNull<PopupPanel>("CourtMapInfo");
                        Check(popup?.Visible == true, $"open {name} at {Find<Button>(name).GetGlobalRect()}");
                        Check(popup!.FindChildren("*", "Label", true, false).OfType<Label>().Any(l =>
                            l.Text == hud.MainHudLocalization!.Format("finance.balance", court.Treasury, court.Granary)),
                            "court balance");
                        Check(popup.FindChildren("*", "Label", true, false).OfType<Label>().Any(l =>
                            l.Text == hud.MainHudLocalization!.Format("palace.forces", court.ImperialGuards, court.PalaceDefense)),
                            "map palace strength");
                        popup.Hide();
                        await WaitFrames();
                    }
                    foreach (bool down in new[] { true, false })
                        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = down }, true);
                    await WaitFrames();
                    Check(!Find<Button>("StrategyCourtMarker").IsVisibleInTree() && original == hud.MainHudSelectedCity &&
                        snapshot == System.Text.Json.JsonSerializer.Serialize(world), "map inspection is read-only");
                    var seat = world.GetCity(court.SeatCityId)!;
                    var icon = Find<Button>("WorldCourtMarker");
                    var position = icon.Position;
                    court.ImperialGuards = 0;
                    map.RefreshVisuals();
                    Check(icon.TooltipText.Contains(hud.MainHudLocalization!.T("palace.alert")), "court on alert");
                    court.PalaceDefense = 0;
                    map.RefreshVisuals();
                    Check(icon.TooltipText.Contains(hud.MainHudLocalization!.T("palace.critical")), "court critical");
                    court.ImperialGuards = CourtSecurity.Capacity;
                    court.PalaceDefense = 100;
                    court.SeatCityId = world.Cities.First(c => c.Id != seat.Id && c.OwnerFactionId <= 0).Id;
                    map.RefreshVisuals();
                    Check(icon.Position != position && icon.TooltipText.Contains(hud.MainHudLocalization!.T("court.unprotected")),
                        "court moved to neutral city");
                    court.SeatCityId = seat.Id;
                    var grain = court.Granary;
                    court.Granary = 0;
                    map.RefreshVisuals();
                    Check(icon.TooltipText.Contains(hud.MainHudLocalization!.T("courtMap.low")), "court shortage");
                    court.Granary = grain;
                    map.RefreshVisuals();
                    Check(icon.Position == position, "court returned");
                    GD.Print($"MAP COURT {rules} OK");
                }
                async Task CheckSharedChapter()
                {
                    hud.MainHudTurnManager!.AdvanceMonth();
                    hud.MainHudTurnManager.ApplyMonthlyEconomy();
                    hud.RefreshMonth();
                    await WaitFrames();
                    if (rules == CampaignMode.NonHistorical)
                    {
                        Check(world.Stories.Count == 0 && world.StoryEvents.Count == 0 &&
                            !world.Quests.Any(q => FactionMissions.For(q.Id) != null), "sandbox skips shared story");
                        return;
                    }
                    Check(Find<TextureRect>("StoryBackground").Texture.ResourcePath == pictures[0] &&
                        StoryRules.Pending(world, player.Id)?.Id == StoryRules.Proclamation &&
                        StoryEventRules.Pending(world, player.Id) == null, "shared chapter without local decision");
                    Check(repo.SaveGame(path, world) && StoryRules.Pending(repo.LoadSavedGame(path)!, player.Id) != null,
                        "unseen chapter survives load");
                    var before = world.Quests.Count;
                    if (mode == 0)
                    {
                        Find<StoryStage>("StoryStage")._Process(20);
                        await Press("StoryNext");
                        Check(Find<Label>("StorySpeaker").Text == hud.MainHudLocalization!.GetOfficerName(world.GetOfficer(66)!) &&
                            Find<Button>("StoryNext").Text == hud.MainHudLocalization.T("dialogue.finish"), "shared speaker");
                        Find<StoryStage>("StoryStage")._Process(20);
                        await Press("StoryNext");
                    }
                    else await Press("StorySkip");
                    StoryRules.Collect(world);
                    Check(world.Stories.Single().Seen && world.Quests.Count == before &&
                        !world.Quests.Any(q => q.FactionId == player.Id && StoryLinks.Source(q.Id) != null) &&
                        repo.SaveGame(path, world) && repo.LoadSavedGame(path)!.Stories.SequenceEqual(world.Stories),
                        "chapter never grants foreign tasks or repeats");
                    var id = mode == 0 ? "foothold" : mode == 1 ? "vanguard" : "levies";
                    var mission = world.Quests.Single(q => FactionMissions.For(q.Id) != null);
                    Check(mission.Id == id && mission.AssignedRulerId == ruler.Id && mission.FactionId == player.Id &&
                        world.StoryRecordings.Single().Quests.Single().Id == id &&
                        repo.LoadSavedGame(path)!.Quests.Single(q => q.Id == id).Goal == mission.Goal, "mission identity");
                    if (mode == 0)
                    {
                        Check(Find<Button>("ConfirmStance").Disabled && RulerStanceRules.Pending(repo.LoadSavedGame(path)!, player.Id),
                            "pending stance survives load");
                        foreach (var choice in Enum.GetValues<RulerStance>())
                        {
                            await Press("Stance_" + choice);
                            Check(world.CustomStance == null && world.Quests.Count == before, "preview only");
                        }
                        await Press("Stance_Court");
                        await Press("ConfirmStance");
                        Check(world.CustomStance?.Choice == RulerStance.Court && world.Quests.Count == before + 1 &&
                            world.StoryRecordings.Single().Quests.Any(q => q.Id == "han_muster") &&
                            repo.SaveGame(path, world) && repo.LoadSavedGame(path)!.CustomStance == world.CustomStance,
                            "confirmed stance and mission survive reload");
                        await Press("QuestButton");
                        await Press("Filter_achievements");
                        Check(Find<Label>("HonorsActive").Text == "2" && Find<Label>("HonorsCG").Text == $"1 / {pictures.Length}" &&
                            Find<Label>("HonorsScore").Text == "0" && Find<TextureRect>("HonorsPortrait").Texture != null,
                            "custom honors and campaign CG");
                        await Press("QuestClose");
                        Check(ImperialCourtRules.Standing(repo.LoadSavedGame(path)!, player.Id)?.Favor == 20,
                            "court standing persisted");
                        await CheckCourt(20);
                        GD.Print("CUSTOM STANCE UI OK");
                    }
                    await Press("QuestButton");
                    await Press("Filter_history");
                    await Press("Quest_" + id);
                    await Press("QuestTrack");
                    await Press("QuestClose");
                    Check(mission.Tracked, "mission tracking");
                    GD.Print($"SHARED CHAPTER mode={mode} player={player.Id} mission={id} OK");
                }
                if (mode == 2)
                {
                    Check(ruler.Id == 142 && world.GetCity(8)!.OwnerFactionId == 0, "historical start after cancel");
                    await CheckSharedChapter();
                    hud.MainHudOpenDiplomacy();
                    await WaitFrames();
                    await Press("CourtButton");
                    await Press("CourtTribute");
                    await Press("OfferingBack");
                    Check(!world.PendingCommands.Any(c => CourtOfferingRules.IsOffering(c.DiplomacyActionType)), "cancel offering");
                    await Press("CourtOffice");
                    Check(_main.FindChild("OfficeApply", true, false) == null &&
                        Find<Label>("OfficeStatus").Text.Contains("尚未達標"), "automatic review only");
                    await Press("OfficeBack");
                    world.ImperialCourt!.Standings[player.Id] = new(10, 12);
                    await Press("CourtOffice");
                    var nextDate = CourtOfficeRules.NextReview(world, false);
                    Check(Find<Label>("OfficeStatus").Text.Contains("已達標") &&
                        Find<Label>("OfficeDates").Text.Contains(hud.MainHudLocalization!.FormatYearMonth(nextDate.Year, nextDate.Month)) &&
                        Find<Button>("OfficeBack").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y &&
                        world.ImperialCourt.Standings[player.Id].Rank == 0, "read-only review forecast");
                    await Press("OfficeBack");
                    bool goldGift = rules == CampaignMode.Historical;
                    await Press(goldGift ? "CourtTribute" : "CourtGrain");
                    var quantity = Find<OptionButton>("OfferingAmount");
                    quantity.Select(1);
                    quantity.EmitSignal(OptionButton.SignalName.ItemSelected, 1L);
                    await WaitFrames();
                    var preview = Find<Label>("OfferingPreview");
                    Check(!Find<Button>("OfferingConfirm").Disabled && preview.IsVisibleInTree() &&
                        preview.Text.Contains("→") && Find<Button>("OfferingBack").GetGlobalRect().End.Y <=
                        GetViewport().GetVisibleRect().End.Y, "offering preview " + preview.Text);
                    await Press("OfferingConfirm");
                    hud.MainHudOpenDiplomacy();
                    await WaitFrames();
                    await Press("CourtButton");
                    await Press(goldGift ? "CourtGrain" : "CourtTribute");
                    Check(Find<Button>("OfferingConfirm").Disabled &&
                        Find<Label>("OfferingPreview").Text == hud.MainHudLocalization!.T("offering.pending"), "pending offering blocks both actions");
                    await Press("OfferingBack");
                    await Press("CourtBack");
                    foreach (bool down in new[] { true, false })
                        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = down }, true);
                    await WaitFrames();
                    Check(repo.SaveGame(path, world), "save pending offering");
                    var savedCourt = repo.LoadSavedGame(path)!;
                    var manager = new TurnManager();
                    manager.Initialize(savedCourt);
                    var settlement = new CommandResolver();
                    settlement.Initialize(manager, new CombatResolver(), hud.MainHudLocalization!);
                    var gift = savedCourt.PendingCommands.Single(c => CourtOfferingRules.IsOffering(c.DiplomacyActionType));
                    var source = savedCourt.GetCity(gift.SourceCityId)!;
                    int goldBefore = source.Gold, foodBefore = source.Food;
                    int treasuryBefore = savedCourt.ImperialCourt!.Treasury, granaryBefore = savedCourt.ImperialCourt.Granary;
                    Check(settlement.ResolvePendingCommand(gift).Success && !settlement.ResolvePendingCommand(gift).Success &&
                        savedCourt.ImperialCourt.Treasury == treasuryBefore + (goldGift ? 200 : 0) &&
                        savedCourt.ImperialCourt.Granary == granaryBefore + (goldGift ? 0 : 400) &&
                        source.Gold == goldBefore - (goldGift ? 200 : 0) && source.Food == foodBefore - (goldGift ? 0 : 400),
                        "settle loaded offering once");
                    savedCourt.PendingCommands.Remove(gift);
                    Check(repo.SaveGame(path, savedCourt) &&
                        ImperialCourtRules.Standing(repo.LoadSavedGame(path)!, player.Id) is { LastOffering: { } receipt } standing &&
                        standing.Favor == (goldGift ? 16 : 14) && standing.Merit == (goldGift ? 16 : 20) &&
                        receipt.OfficerId == gift.OfficerIds.Single(), "save court receipt");
                    savedCourt.Month = 3;
                    manager.AdvanceMonth();
                    Check(repo.SaveGame(path, savedCourt) && ImperialCourtRules.Standing(repo.LoadSavedGame(path)!, player.Id)
                        is { Rank: 1, LastAward.Rank: 1, LastOffering: not null }, "saved appointment");
                    world.Month = 6;
                    world.ImperialCourt.Standings[player.Id] = new(10, 50);
                    hud.MainHudTurnManager!.AdvanceMonth();
                    hud.MainHudOpenDiplomacy();
                    await WaitFrames();
                    await Press("CourtButton");
                    await Press("CourtOffice");
                    Check(Find<Label>("OfficeDecree").Text.Contains("校尉") &&
                        Find<Button>("OfficeBack").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y, "decree display");
                    Check(Find<Label>("OfficeTier10").Text.Contains("丞相"), "extended office ladder");
                    await Press("OfficeTitleTab");
                    Check(Find<Label>("OfficeTier5").Text.Contains("公") &&
                        Find<Label>("OfficeStatus").Text.Contains("50/100") &&
                        Find<Label>("OfficeDecree").Text.Contains("關內侯") &&
                        Find<Label>("OfficeDates").Text.Contains(hud.MainHudLocalization!.FormatYearMonth(world.Year + 1, 1)) &&
                        repo.SaveGame(path, world), "automatic dual grant and title forecast");
                    var titled = repo.LoadSavedGame(path)!;
                    CourtOfficeRules.Settle(titled);
                    Check(ImperialCourtRules.Standing(titled, player.Id) is { Rank: 1, Title: 1 } &&
                        QuestAchievements.Prestige(titled, ruler.Id) == 5, "no re-award on reload");
                    GD.Print($"COURT TITLE {rules} OK");
                    await Press("OfficeBack");
                    Check(Find<Button>("CourtEdicts").Text.Contains("(1)") &&
                        EdictRules.Find(titled, player.Id)?.Status == EdictStatus.Pending, "saved pending edict");
                    await Press("CourtEdicts");
                    Check(Find<Label>("EdictText").Text.Contains("劉宏") &&
                        Find<Button>("EdictAccept").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y, "edict preview");
                    await Press("EdictDecline");
                    await Press("EdictCancel");
                    Check(EdictRules.Find(world, player.Id)?.Status == EdictStatus.Pending, "cancel refusal");
                    if (rules == CampaignMode.Historical)
                    {
                        await Press("EdictAccept");
                        await Press("QuestTrack");
                        Check(world.Quests.Single(q => q.Id == EdictRules.Grain).Tracked &&
                            Find<Label>("QuestReward").Text.Contains("+100"), "edict quest tracked");
                    }
                    else
                    {
                        await Press("EdictDecline");
                        await Press("EdictConfirmDecline");
                        Check(QuestAchievements.Prestige(world, ruler.Id) == 0 &&
                            !world.Quests.Any(q => q.Id == EdictRules.Grain), "decline without task");
                    }
                    Check(repo.SaveGame(path, world) && EdictRules.Find(repo.LoadSavedGame(path)!, player.Id)?.Status ==
                        (rules == CampaignMode.Historical ? EdictStatus.Accepted : EdictStatus.Declined), "saved edict decision");
                    await Press("QuestClose");
                    GD.Print($"EDICT {rules} OK");
                    world.ImperialCourt.SeatCityId = 1;
                    world.ImperialCourt.Granary = 0;
                    world.GetCity(1)!.Food = 5000;
                    world.GetCity(1)!.Gold = 1000;
                    hud.MainHudOpenDiplomacy();
                    await WaitFrames();
                    await Press("CourtButton");
                    await Press("CourtFinance");
                    await Press("FinanceSupport");
                    var policy = Find<OptionButton>("SupportPolicy");
                    Check(!policy.Disabled && policy.ItemCount == 4 && policy.GetSelectedId() == (int)CourtPolicy.Normal,
                        "new protector starts normal");
                    policy.Select(3);
                    policy.EmitSignal(OptionButton.SignalName.ItemSelected, 3L);
                    await WaitFrames();
                    Check(Find<Label>("SupportPayment").Text.Contains("80") &&
                        Find<Label>("SupportAlert").Text.Contains("預警") &&
                        Find<Button>("FinanceBack").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y &&
                        repo.SaveGame(path, world) && CourtProtection.Preview(repo.LoadSavedGame(path)!)?.Requested == CourtPolicy.Generous,
                        "protector policy preview and save");
                    await Press("FinanceBack");
                    await Press("CourtBack");
                    foreach (bool down in new[] { true, false })
                        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = down }, true);
                    await WaitFrames();
                    GD.Print($"COURT SUPPORT {rules} OK");
                    DynamicEdicts.Collect(world, player.Id);
                    var urgent = world.ImperialCourt.Edicts.Single(e => DynamicEdicts.Key(e.Id) == DynamicEdicts.Stock);
                    await Press("QuestButton");
                    await Press("Filter_court");
                    await Press("Quest_" + urgent.Id);
                    Check(Find<Label>("EdictText").Text.Contains("御倉") &&
                        Find<Button>("EdictAccept").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y,
                        "dynamic order preview");
                    await Press("EdictAccept");
                    await Press("QuestTrack");
                    await Press("QuestClose");
                    Check(repo.SaveGame(path, world), "dynamic order save");
                    var crisis = repo.LoadSavedGame(path)!;
                    Check(crisis.ImperialCourt!.Granary == 0 && crisis.GetCity(1)!.Food == 5000, "separate stores saved");
                    crisis.ImperialCourt.Granary = 400;
                    QuestRules.Update(crisis, true);
                    QuestRules.Update(crisis, true);
                    Check(EdictRules.Find(crisis, player.Id, urgent.Id)?.Status == EdictStatus.Completed &&
                        QuestAchievements.Score(crisis, player.Id) == 100, "dynamic order restored and paid once");
                    GD.Print($"DYNAMIC EDICT {rules} OK");
                    GD.Print($"COURT OFFICE {rules} OK");
                    GD.Print($"OFFERING {rules} OK");
                    GD.Print($"CUSTOM original rules={rules} OK");
                    _main.ReturnToMainMenu();
                    await WaitFrames();
                    continue;
                }
                Check(ruler.Name == "青川" &&
                    player.OfficerIds.Contains(ruler.Id) && OfficerAppointmentRules.HasAppointment(ruler, OfficerAppointmentRules.Lord) &&
                    hud.MainHudSelectedCity?.Id == ruler.CityId, "custom ruler and capital");
                if (mode == 0)
                    Check(ruler.IsCustomRuler && ruler.Sex == "Female" && ruler.BirthYear == 156 &&
                        ruler.Leadership == 80 && ruler.Strength == 60 &&
                        ruler.CityId == 8 && player.OfficerIds.Count is 5 or 6 && world.GetCity(8)!.Troops == 1400 &&
                        world.GetCity(8)!.OwnerFactionId == player.Id, "neutral city");
                else
                    Check(player.Id == 3 && player.OfficerIds.Count == 6 && ruler.Id == 43 &&
                        !ruler.IsCustomRuler && ruler.IsRenamedRuler && ruler.BirthYear == 155 &&
                        ruler.Leadership == 100 && ruler.Strength == 80 &&
                        world.GetOfficer(41)!.RelationshipType["青川"] == "family,blood", "edited ruler");
                var loaded = repo.LoadSavedGame(path)!;
                Check(loaded.GetOfficer(ruler.Id)!.EffectivePortraitId == (mode == 0 ? 500 : 475), "saved portrait");
                if (mode == 0)
                {
                    var now = loaded.Officers.Single(o => o.Name == "青竹");
                    var later = loaded.Officers.Single(o => o.Name == "青梅");
                    Check(now is { BirthYear: 161, Leadership: 90, Strength: 81, Intelligence: 72,
                        Politics: 53, Charm: 44, Combat: 20 } && later is { BirthYear: 125, Intelligence: 90, Strength: 60,
                        DebutYear: 185 } && !FreeOfficerMovement.IsFreeOfficer(loaded, later), "independent family attributes");
                    Check(now.EffectivePortraitId == 1 && now.CityId == 8 && later.CityId == 0 &&
                        later.EffectivePortraitId == 476 && later.DebutFactionId == player.Id &&
                        OfficerRelationshipRules.GetSuccessionRelationshipPriority(loaded.GetOfficer(ruler.Id), later) == 2,
                        "family portraits survive reload");
                    Check(hud.ViewBuildOfficerPortraitTexture(now.Id) == hud.ViewBuildOfficerPortraitTexture(1) &&
                        hud.ViewBuildOfficerPortraitTexture(ruler.Id) != null, "HUD uses selected portraits");
                    var turn = new TurnManager();
                    turn.Initialize(loaded);
                    for (var month = 0; month < 11; month++) turn.AdvanceMonth();
                    Check(later.CityId == 0 && later.DebutFactionId == player.Id, "no early debut");
                    turn.AdvanceMonth();
                    Check(later.CityId == 8 && loaded.GetFaction(player.Id)!.OfficerIds.Contains(later.Id) &&
                        loaded.Year - later.BirthYear == 60 && later.DebutYear == 0 && later.Intelligence == 90,
                        "scheduled adult relative");
                }
                Check(loaded.GetOfficer(ruler.Id) is { Name: "青川" } saved && saved.Leadership == ruler.Leadership &&
                    loaded.GetFaction(player.Id)!.RulerOfficerId == ruler.Id &&
                    loaded.GetCity(ruler.CityId)!.OfficerIds.Contains(ruler.Id) &&
                    (mode == 0 ? player.OfficerIds.All(id => loaded.GetOfficer(id)!.CityId == 8 &&
                        loaded.GetCity(8)!.OfficerIds.Contains(id) && !FreeOfficerMovement.IsFreeOfficer(loaded, loaded.GetOfficer(id)!))
                        : loaded.GetOfficer(41)!.RelationshipType["青川"] == "family,blood" &&
                          saved.RelationshipType["孫權"] == "family,blood"),
                    "reload");
                await CheckSharedChapter();
                Check(world.GetFaction(player.Id)!.RulerOfficerId == ruler.Id, "advance month");
                GD.Print($"CUSTOM mode={mode} rules={rules} player={player.Id} city={ruler.CityId} OK");
                _main.ReturnToMainMenu();
                await WaitFrames();
            }
            foreach (var (faction, target) in new[] { (4, 15), (4, 16), (2, 9), (2, 10), (2, 0) })
            {
                await Press("StartGameButton");
                await Press("HistoricalMode");
                if (target == 0)
                {
                    await Press("NewStorySettings");
                    await Press("StoryFree");
                    await Press("StorySettingsApply");
                }
                await Press("StoryConfirmButton");
                var list = Find<ItemList>("LordList");
                int index = Enumerable.Range(0, list.ItemCount).Single(i => list.GetItemMetadata(i).AsInt32() == faction);
                list.Select(index);
                list.EmitSignal(ItemList.SignalName.ItemSelected, index);
                await Press("LordConfirmButton");
                await Press($"DeployTo{target}");
                var state = _main.GetNode<HudController>("HUD").MainHudTurnManager!.World!;
                if (target == 0)
                {
                    Check(state.StoryOptions == StoryPreferences.Free && !state.Quests.Any(q => q.FactionId == faction),
                        "new game free story");
                    await Press("QuestButton");
                    await Press("StorySettings");
                    await Press("StoryFull");
                    await Press("StorySettingsCancel");
                    Check(state.StoryOptions == StoryPreferences.Free, "cancel settings");
                    await Press("StorySettings");
                    await Press("StoryFull");
                    await Press("StoryFlag6");
                    await Press("StorySettingsApply");
                    Check(state.StoryOptions == (StoryPreferences.Full with { DelegateObjectives = true }) &&
                        state.Quests.Any(q => q.FactionId == faction) && repo.SaveGame(path, state) &&
                        repo.LoadSavedGame(path)!.StoryOptions.DelegateObjectives, "restore requests and save delegation");
                    await Press("QuestClose");
                    GD.Print("STORY SETTINGS UI OK");
                }
                var choice = state.OpeningDecisions.Single(d => d.FactionId == faction);
                Check(state.OpeningDecisions.Count == 2 && choice.ToCityId == target, "player and AI decisions");
                int seat = faction == 4 ? 5 : 10;
                int before = faction == 4 ? 1500 : 2400;
                int sent = faction == 4 ? 300 : 400;
                Check(state.GetCity(seat)!.Troops == before + (target == 0 ? 0 : target == seat ? sent : -sent),
                    "seat troops");
                if (target != 0)
                {
                    var source = state.GetCity(choice.FromCityId)!;
                    Check(source.Food == (faction == 4 ? 1400 : 1800) - sent / 2 &&
                        state.GetCity(target)!.InfantryTroops == (faction == 4 ? 500 : 1200) + sent, "deployment cost");
                }
                Check(repo.SaveGame(path, state), "deployment save");
                var restored = repo.LoadSavedGame(path)!;
                OpeningDeployment.ResolveAi(restored);
                Check(restored.OpeningDecisions.SequenceEqual(state.OpeningDecisions) &&
                    !OpeningDeployment.TryApply(restored, choice) &&
                    restored.GetCity(seat)!.Troops == state.GetCity(seat)!.Troops, "deployment once after load");
                GD.Print($"OPENING faction={faction} target={target} OK");
                if (target == 0) await TestAnnualCouncil(repo, path, _main.GetNode<HudController>("HUD"));
                if (target == 16)
                {
                    var hud = _main.GetNode<HudController>("HUD");
                    Check(Find<Button>("QuestButton").TooltipText.Contains("4") && Find<Control>("QuestAlertDot").IsVisibleInTree(), "four new quests");
                    await Press("QuestButton");
                    Check(!Find<Button>("Quest_farm").Text.Contains("quest."), "localized quest journal");
                    await Press("Filter_realm");
                    await Press("Quest_farm");
                    await Press("QuestAccept");
                    Check(Find<ProgressBar>("QuestProgressBar").Value == 0 &&
                        Find<ProgressBar>("QuestProgressBar").MaxValue == 5, "only new progress counts");
                    await Press("QuestTrack");
                    await Press("QuestClose");
                    await Press("QuestFold");
                    Check(state.QuestTrackerCollapsed && repo.SaveGame(path, state), "save collapsed tracker");
                    var resumed = repo.LoadSavedGame(path)!;
                    hud.ApplyLoadedWorld(resumed);
                    await WaitFrames();
                    await Press("QuestFold");
                    await Press("Pin_farm");
                    await Press("QuestLocate");
                    var farm = resumed.Quests.Single(q => q.Id == "farm");
                    Check(hud.MainHudSelectedCity?.Id == farm.CityId && farm.Tracked, "tracked city focus");
                    var town = resumed.GetCity(farm.CityId)!;
                    var gold = town.Gold;
                    town.Farm = farm.Goal;
                    hud.MainHudTurnManager!.AdvanceMonth();
                    hud.RefreshMonth();
                    await WaitFrames();
                    Check(farm.Status == QuestStatus.Completed && !farm.Tracked && town.Gold == gold + farm.Reward,
                        "month awards quest");
                    await Press("QuestButton");
                    await Press("Filter_done");
                    await Press("Quest_farm");
                    Check(Find<ProgressBar>("QuestProgressBar").Ratio == 1, "completed progress full");
                    Check(Find<Label>("QuestReward").Text.Contains("+10") && repo.SaveGame(path, resumed), "quest payout logged");
                    var scored = repo.LoadSavedGame(path)!;
                    QuestRules.Update(scored, true);
                    Check(QuestAchievements.Score(scored, faction) == 10 && QuestAchievements.Prestige(scored, 66) == 1,
                        "score and prestige survive save and repeated settlement");
                    QuestPersonalBest.UseTestProfile(profile + "-best.txt");
                    QuestPersonalBest.Update(0);
                    Check(QuestPersonalBest.Value >= 10, "high score survives fresh profile read");
                    await Press("Filter_officer");
                    await Press("QuestAccept");
                    await Press("QuestAbandon");
                    await Press("ConfirmAbandon");
                    await Press("Filter_closed");
                    Check(resumed.Quests.Single(q => q.Id == "officers").Status == QuestStatus.Abandoned, "confirm abandon");
                    await Press("Filter_achievements");
                    Check(Find<Label>("HonorsScore").Text == "10" && Find<Label>("HonorsPrestige").Text == "1" &&
                        Find<Label>("HonorsCompleted").Text == "1" && Find<Label>("HonorsAbandoned").Text == "1" &&
                        Find<Label>("HonorsRank").Text.Contains("初出茅廬") && Find<ProgressBar>("HonorsProgress").Ratio == 0.1,
                        "honors breakdown");
                    await Press("QuestClose");
                    hud.MainHudLocalization!.SetLanguage(GameLanguage.English);
                    await WaitFrames();
                    foreach (bool down in new[] { true, false })
                        GetViewport().PushInput(new InputEventKey { Keycode = Key.Q, Pressed = down }, true);
                    await WaitFrames();
                    Check(Find<Button>("Quest_defense").Text.Contains("Fortify") &&
                        Find<Button>("QuestLocate").GetGlobalRect().End.X <= GetViewport().GetVisibleRect().End.X,
                        "English journal and Q shortcut");
                    await Press("Filter_requests");
                    Check(Find<Button>("RequestRate_Frequent").GetGlobalRect().End.X <= GetViewport().GetVisibleRect().End.X &&
                        Find<Button>("RequestHistory").Text == "History", "English requests layout");
                    await Press("Filter_achievements");
                    Check(Find<Label>("HonorsRank").Text.Contains("Newcomer") &&
                        Find<Button>("Filter_achievements").GetGlobalRect().End.X <= GetViewport().GetVisibleRect().End.X &&
                        Find<Label>("HonorsCG").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y, "English honors layout");
                    GD.Print("QUEST ACHIEVEMENTS OK");
                    await Press("QuestClose");
                    hud.MainHudLocalization.SetLanguage(GameLanguage.TraditionalChinese);
                    GD.Print("QUEST journal, tracker, reload, focus, reward, abandon OK");
                }
                if (target is 15 or 9)
                {
                    var hud = _main.GetNode<HudController>("HUD");
                    var manager = hud.MainHudTurnManager!;
                    do
                    {
                        manager.AdvanceMonth();
                        manager.ApplyMonthlyEconomy();
                    } while (state.Month < (faction == 4 ? 2 : 3));
                    var pending = StoryEventRules.Pending(state, faction)!;
                    var city = state.GetCity(pending.CityId)!;
                    city.Food = 900;
                    city.Loyalty = 75;
                    city.Defense = 60;
                    city.Gold = 500;
                    hud.RefreshMonth();
                    hud.OnCitySelected(city);
                    var leader = state.GetOfficer(pending.RulerId)!;
                    var originalPortrait = leader.PortraitId;
                    if (!previewDialogue) leader.PortraitId = 500;
                    await WaitFrames();
                    Check(Find<TextureRect>("StoryBackground").Texture.ResourcePath == pictures[0], "chapter precedes event");
                    await Press("StorySkip");
                    if (faction == 2)
                    {
                        Check(Find<TextureRect>("StoryBackground").Texture.ResourcePath == pictures[2], "imperial campaign CG");
                        await Press("StorySkip");
                    }
                    Check(state.Stories.All(s => s.Seen) && pending.Status == StoryEventStatus.Pending &&
                        city.Gold == 500 && city.Food == 900, "chapter skip preserves pending choice");
                    var stage = Find<StoryStage>("StoryStage");
                    var backdrop = Find<TextureRect>("StoryBackground");
                    Check(backdrop.Texture.ResourcePath == (faction == 4 ? pictures[1] :
                        StoryDialogue.BackgroundPath(StoryDialogue.Background.Council)) &&
                        backdrop.StretchMode == TextureRect.StretchModeEnum.KeepAspectCentered, "uncropped opening scenery");
                    Check(stage.IsVisibleInTree() && !Find<Button>("StoryAccept").IsVisibleInTree() &&
                        !Find<Control>("StoryRuler").Visible && !Find<Label>("StoryLine").Text.StartsWith("dialogue."),
                        "narration before decision");
                    if (faction == 4)
                    {
                        stage._Process(12);
                        await Press("StoryNext");
                        Check(backdrop.Texture.ResourcePath == StoryDialogue.BackgroundPath(StoryDialogue.Background.Granary),
                            "return to Ye relief granary after CG");
                        var right = Find<PanelContainer>("StoryAdviser");
                        var left = Find<PanelContainer>("StoryRuler");
                        var rulerName = Find<Label>("StoryRulerName");
                        var adviserName = Find<Label>("StoryAdviserName");
                        Check(rulerName.Text == hud.MainHudLocalization!.GetOfficerName(leader) &&
                            adviserName.Text == Find<Label>("StorySpeaker").Text, "both portrait names");
                        foreach (var (label, frame) in new[] { (rulerName, left), (adviserName, right) })
                        {
                            var rect = label.GetGlobalRect();
                            Check(label.IsVisibleInTree() && backdrop.GetGlobalRect().Encloses(rect) &&
                                rect.End.Y <= frame.GlobalPosition.Y &&
                                Mathf.IsEqualApprox(rect.GetCenter().X, frame.GetGlobalRect().GetCenter().X),
                                $"name above portrait {label.Text} {rect} {frame.GetGlobalRect()}");
                        }
                        GD.Print("STORY PORTRAIT NAMES OK");
                        if (previewDialogue)
                        {
                            GD.Print("STORY PREVIEW");
                            await ToSignal(GetTree().CreateTimer(65), SceneTreeTimer.SignalName.Timeout);
                            GetTree().Quit();
                            return;
                        }
                        Check(right.Visible && right.Modulate == Colors.White && left.Modulate != Colors.White &&
                            left.GetChild<TextureRect>(0).Texture == hud.ViewBuildOfficerPortraitTexture(500),
                            "adviser speaking and custom portrait");
                        await Press("StoryLog");
                        Check(Find<Control>("StoryTranscript").Visible && Find<Button>("StoryNext").Disabled,
                            "transcript pauses dialogue");
                        await Press("StoryLog");
                        await Press("StoryNext");
                        if (left.Modulate != Colors.White) await Press("StoryNext");
                        Check(left.Modulate == Colors.White && right.Modulate != Colors.White &&
                            Find<Label>("StorySpeaker").Text == hud.MainHudLocalization!.GetOfficerName(leader),
                            "ruler reply");
                        await Press("StoryAuto");
                        stage._Process(12);
                        stage._Process(12);
                        await WaitFrames();
                    }
                    else await Press("StorySkip");
                    Check(StoryRules.Find(state, faction, pending.EventId)?.Seen == true && pending.Status == StoryEventStatus.Pending &&
                        city.Gold == 500 && city.Food == 900, "dialogue cannot settle a choice");
                    leader.PortraitId = originalPortrait;
                    await Press("StoryReplay");
                    await Press("StorySkip");
                    await Press("StoryLater");
                    if (faction == 2)
                    {
                        Check(state.Month == 3 && Find<Control>("AnnualCouncil") == null, "March story decision postponed");
                        await Press("CouncilButton");
                        Check(Find<Control>("AnnualCouncil")?.IsVisibleInTree() == true,
                            "March council opens after postponing a story decision");
                        await Press("CouncilLater");
                        Check(Find<Control>("AnnualCouncil") == null && Find<Button>("CouncilButton").IsVisibleInTree() &&
                            Find<Button>("StoryLater") == null && pending.Status == StoryEventStatus.Pending,
                            "council preserves the postponed decision");
                        GD.Print("MARCH COUNCIL AFTER STORY OK");
                    }
                    Check(pending.Status == StoryEventStatus.Pending && repo.SaveGame(path, state), "defer and save");
                    var resumed = repo.LoadSavedGame(path)!;
                    Check(repo.SaveGame(path, resumed, isCampaignBattleSave: true, battleCampaignId: 42) &&
                        repo.LoadSaveDocument(path) is { IsCampaignBattleSave: true, World: { } battleWorld } &&
                        battleWorld.StoryEvents.SequenceEqual(resumed.StoryEvents), "battle save preserves pending decision");
                    var originalEvents = StoryEventRules.Events;
                    if (faction == 4)
                        StoryEventRules.Events = originalEvents.Select(d => d.Key.EventId != pending.EventId ? d :
                            d with { Choices = [new("limited", "屯糧", new(0, 501, 2, 0)),
                                new("aid", "救濟", new(0, 30, 3, 0))] }).ToArray();
                    if (faction == 2) resumed.GetCity(9)!.Gold = 100;
                    hud.ApplyLoadedWorld(resumed);
                    await WaitFrames();
                    if (faction == 2)
                    {
                        Check(Find<Button>("StoryAccept").Disabled && !Find<Button>("StoryLimited").Disabled &&
                            Find<Button>("StoryLimited").Text.Contains("75"), "limited choice visible after loading");
                        resumed.GetCity(9)!.Gold = 500;
                    }
                    if (faction == 4)
                    {
                        Check(Find<Button>("StoryChoice_limited").Disabled && !Find<Button>("StoryChoice_aid").Disabled,
                            "choice affordability in decision dialog");
                        StoryEventRules.Events = originalEvents;
                    }
                    await Press("StoryLater");
                    if (faction == 4)
                    {
                        await Press("QuestButton");
                        await Press("Filter_history");
                        await Press("QuestDecide");
                    }
                    else await Press("EndTurnButton");
                    await Press(faction == 4 ? "StoryAccept" : "StoryDecline");
                    var result = resumed.StoryEvents.Single(e => e.FactionId == faction);
                    var after = resumed.GetCity(result.CityId)!;
                    Check(faction == 4 ? result.Status == StoryEventStatus.Accepted && after.Food == 700 && after.Loyalty == 83 :
                        result.Status == StoryEventStatus.Declined && after.Gold == 500 && after.Defense == 60,
                        "player story settlement");
                    Check(repo.SaveGame(path, resumed), "save resolved story");
                    var finished = repo.LoadSavedGame(path)!;
                    StoryEventRules.Collect(finished);
                    Check(finished.StoryEvents.SequenceEqual(resumed.StoryEvents) &&
                        StoryEventRules.Pending(finished, faction) == null && finished.GetCity(result.CityId)!.Food == after.Food,
                        "no repeated event after load");
                    GD.Print($"STORY {result.EventId} {result.Status} OK");
                    if (faction == 2)
                    {
                        Check(EdictRules.PendingCount(resumed, faction) == 2 &&
                            EdictRules.Find(resumed, faction, "order_relief")?.CityId == 9, "guard branch edict");
                        await Press("QuestButton");
                        await Press("Filter_court");
                        await Press("Quest_order_relief");
                        Check(Find<Label>("EdictText").Text.Contains("三軍") &&
                            Find<Button>("EdictAccept").GetGlobalRect().End.Y <= GetViewport().GetVisibleRect().End.Y,
                            "expedition edict preview");
                        await Press("EdictAccept");
                        Check(EdictRules.PendingCount(resumed, faction) == 1 &&
                            EdictRules.Find(resumed, faction)?.Status == EdictStatus.Pending &&
                            resumed.StoryRecordings.Single(r => r.Scene == StoryRules.Expedition).Quests.Single().Id == "order_relief",
                            "independent decisions and archive");
                        await Press("QuestClose");
                        GD.Print("EXPEDITION EDICT UI OK");
                    }
                    if (faction == 4)
                    {
                        StoryArchive.UseTestProfile(profile + "-import");
                        Check(StoryArchive.Load().Count == 0, "empty gallery on a new profile");
                        StoryArchive.Restore(finished, faction);
                        System.IO.File.WriteAllText(ProjectSettings.GlobalizePath(profile + "-import/invalid.json"), "{}");
                        Check(StoryArchive.Load().Count == 2, "restore only valid recordings from save");
                        Check(StoryArchive.Load().All(r => !string.IsNullOrEmpty(r.AudioKey) &&
                            r.Lines.All(l => !string.IsNullOrWhiteSpace(l.Alternate))), "BB1 archive keeps bilingual cues");
                        GD.Print("BB1 ARCHIVE AUDIO OK");
                        StoryArchive.UseTestProfile(profile);
                        GD.Print("STORY ARCHIVE IMPORT OK");
                    }
                    hud.ApplyLoadedWorld(finished);
                    await WaitFrames();
                    var linked = finished.Quests.SingleOrDefault(q => q.FactionId == faction && q.Id == "ye_fields");
                    if (faction == 4)
                    {
                        Check(linked is { Status: QuestStatus.Active, CityId: 5 }, "linked task after reload");
                        await Press("QuestButton");
                        await Press("QuestGallery");
                        Check(Find<Label>("GalleryProgress").Text.Contains($"2 / {pictures.Length}"), "local CG collection");
                        await Press("Recording_ye_relief");
                        var recording = finished.StoryRecordings.Single(r => r.Event == "ye_relief");
                        Check(recording.RulerPortrait == 500 && recording.Decision == StoryEventStatus.Accepted &&
                            Find<Label>("ArchiveResult").Text.Contains(recording.Accept), "archived choice and portrait");
                        var snapshot = System.Text.Json.JsonSerializer.Serialize(finished);
                        await Press("ArchivePlay");
                        await Press("StoryLog");
                        Check(Find<Control>("StoryTranscript").Visible && Find<Button>("StoryPrevious").Disabled &&
                            Find<Button>("StoryRestart").Disabled, "archive log");
                        await Press("StoryLog");
                        Find<StoryStage>("StoryStage")._Process(20);
                        await Press("StoryNext");
                        Check(Find<PanelContainer>("StoryRuler").GetChild<TextureRect>(0).Texture ==
                            hud.ViewBuildOfficerPortraitTexture(500), "recorded portrait after change");
                        await Press("StoryPrevious");
                        Check(Find<TextureRect>("StoryBackground").Texture.ResourcePath == pictures[1] &&
                            !Find<Label>("StoryRulerName").IsVisibleInTree() && !Find<Label>("StoryAdviserName").IsVisibleInTree(),
                            "restore opening CG without portrait names");
                        await Press("StorySkip");
                        await Press("GalleryCG");
                        Check(Find<Button>("CG_3").Disabled, "locked illustration");
                        await Press("CG_2");
                        await Press("ArchiveExpand");
                        Check(Find<TextureRect>("GalleryFull").Texture.ResourcePath == pictures[1], "full CG");
                        await Press("ImageBack");
                        await Press("ArchiveClose");
                        Check(snapshot == System.Text.Json.JsonSerializer.Serialize(finished), "read-only replay");
                        GD.Print("LOCAL STORY GALLERY OK");
                        await Press("Filter_history");
                        await Press("Chain_ye_relief");
                        await Press("Chain_ye_fields");
                        await Press("QuestTrack");
                        await Press("QuestClose");
                        finished.GetCity(5)!.Farm = linked!.Goal;
                    }
                    else Check(!finished.Quests.Any(q => q.FactionId == faction && q.Id == "luoyang_walls"),
                        "declined event skips task");
                    while (finished.Month < (faction == 4 ? 5 : 4))
                    {
                        manager.AdvanceMonth();
                        manager.ApplyMonthlyEconomy();
                    }
                    var follow = StoryEventRules.Pending(finished, faction);
                    hud.RefreshMonth();
                    Check(follow?.EventId == (faction == 4 ? "ye_settlement" : "luoyang_patrol"),
                        "only chosen branch appears");
                    await WaitFrames();
                    if (faction == 4)
                    {
                        Check(Find<TextureRect>("StoryBackground").Texture.ResourcePath == pictures[2], "shared imperial orders");
                        await Press("StorySkip");
                    }
                    Check(finished.StoryRecordings.Count(r => r.Scene == "volunteers") == 1, "April report archived automatically");
                    foreach (string id in faction == 4 ? new[] { "changshe" } : System.Array.Empty<string>())
                    {
                        Check(StoryRules.Pending(finished, faction)?.Id == id, "BB2 chapter before event " + id);
                        await Press("StorySkip");
                    }
                    await Press("StorySkip");
                    await Press("StoryLater");
                    await Press("QuestButton");
                    await Press("Filter_history");
                    await Press("Chain_" + result.EventId);
                    await Press("Chain_" + follow!.EventId);
                    await Press("QuestDecide");
                    await Press("StoryDecline");
                    Check(repo.SaveGame(path, finished), "save chain history");
                    var final = repo.LoadSavedGame(path)!;
                    StoryEventRules.Collect(final);
                    Check(final.StoryEvents.Count(e => e.FactionId == faction) == 2 &&
                        StoryEventRules.Pending(final, faction) == null, "branch settled once");
                    GD.Print($"CHAIN {result.EventId} to {follow.EventId} OK");
                    if (faction == 4) await TestStabilityWarning(repo, hud);
                }
                _main.ReturnToMainMenu();
                await WaitFrames();
            }
            await Press("StoryGalleryButton");
            Check(Find<Label>("GalleryProgress").Text.Contains($"5 / {pictures.Length}") &&
                StoryArchive.Load().Any(r => r.Event == "ye_relief" && r.Quests.Single().Status == QuestStatus.Completed) &&
                StoryArchive.Load().Any(r => r.Event == "luoyang_guard" && r.Decision == StoryEventStatus.Declined),
                "profile results across campaigns");
            await Press("Recording_ye_relief");
            await Press("ArchivePlay");
            Check(Find<TextureRect>("StoryBackground").Texture.ResourcePath == pictures[1], "main menu replay");
            await Press("StorySkip");
            await Press("ArchiveClose");
            GD.Print("GLOBAL STORY GALLERY OK");
            if (OS.GetCmdlineUserArgs().Contains("--test-story-audio"))
                await ReleaseTestAudio();
            GD.Print("CUSTOM PASS");
            GetTree().Quit();
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
        finally { System.IO.File.Delete(path); }
    }
}
#endif
