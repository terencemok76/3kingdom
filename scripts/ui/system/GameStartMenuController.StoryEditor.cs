using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void AddStoryCatalog(WorldState world, LocalizationService t, List<ScenarioWorkshop.Entry> entries,
        Dictionary<string, (string Text, string? Event)> summaries)
    {
        var p = StoryContent.Current;
        string L(string zh, string en) => t.IsTraditionalChinese ? zh : en;
        string Faction(int id) => t.GetFactionName(world, id);
        string City(int id) => world.GetCity(id) is { } city ? t.GetCityName(city) : $"#{id}";
        string Officer(int id) => world.GetOfficer(id) is { } officer ? t.GetOfficerName(officer) : $"#{id}";
        string EventName(string id) => t.T("story." + id);
        string TaskName(string id) => t.T("quest." + id);
        var known = entries.Select(e => e.Id).ToHashSet();
        void Add(string page, string id, string title, string text, string? link = null)
        {
            string key = page.ToLowerInvariant() + "/" + id;
            if (known.Add(key)) entries.Add(new(page, key, title));
            summaries[key] = ($"{id}\n\n{text}", link);
        }
        foreach (var c in StoryRules.Chapters.OrderBy(c => c.Year).ThenBy(c => c.Month))
        {
            string key = "chapter." + c.Id;
            var events = StoryEventRules.Events.Where(e => StoryLinks.Chapter(e.Key.EventId) == c.Id)
                .Select(e => EventName(e.Key.EventId));
            string category = StoryRules.IsHistoricalEvent(c.Id) ? L("歷史事件　", "History   ") : "";
            Add("Chapter", c.Id, $"{c.Year}.{c.Month:00}   {category}{t.T(key)}",
                $"{c.Year}.{c.Month:00}    ·    {Faction(c.Faction)}    ·    {Officer(c.Speaker)}\n\n" +
                $"{t.T(key + ".intro")}\n\n「{t.T(key + ".speech")}」\n\n" +
                L("關聯事件　", "Events    ") + string.Join("   /   ", events.DefaultIfEmpty("—")));
        }
        foreach (var e in StoryEventRules.Events.OrderBy(e => e.Key.Year).ThenBy(e => e.Key.Month))
        {
            var k = e.Key;
            string id = k.EventId;
            string policySummary = L("城市條件　", "City conditions    ") + StoryEventPolicy.Describe(e.Conditions, t.IsTraditionalChinese)
                + "\n" + L("接受效果　", "On acceptance    ") + StoryEventPolicy.Describe(e.Effect, t.IsTraditionalChinese);
            if (e.Odds != null) policySummary += "\n" + e.Odds.Summary(t.IsTraditionalChinese);
            if (e.State != null) policySummary += "\n" + e.State.Describe(t.IsTraditionalChinese);
            if (e.Schedule != null) policySummary += "\n" + e.Schedule.Describe(t.IsTraditionalChinese);
            if (e.Group != null) policySummary += "\n" + e.Group.Describe(t.IsTraditionalChinese);
            if (e.Targets != null) policySummary += "\n" + e.Targets.Describe(t.IsTraditionalChinese);
            foreach (var option in e.Choices ?? [])
                policySummary += "\n" + option.Title(t.IsTraditionalChinese) + "    " +
                    StoryEventPolicy.Describe(option.Conditions, t.IsTraditionalChinese) + " → " +
                    StoryEventPolicy.Describe(option.Effect, t.IsTraditionalChinese) +
                    (option.Task == null ? "" : "    " + TaskName(option.Task) + " +" + option.Target) +
                    (option.Odds == null ? "" : "\n" + option.Odds.Summary(t.IsTraditionalChinese)) +
                    (option.State == null ? "" : "\n" + option.State.Describe(t.IsTraditionalChinese));
            string path = StoryDiagnostics.Branch(e, t.IsTraditionalChinese);
            string parent = e.Parent == null ? path : EventName(e.Parent) + "  →  " + path;
            if (e.RequiredQuest != null) parent += "  ·  " + TaskName(e.RequiredQuest);
            var children = StoryEventRules.Events.Where(x => x.Parent == id).Select(x => EventName(x.Key.EventId));
            string tasks = string.Join("、", StoryLinks.Tasks(id).Select(q => TaskName(q.Id)));
            Add("Event", id, $"{k.Year}.{k.Month:00}   {EventName(id)}",
                L("勢力　", "Faction    ") + Faction(k.FactionId) + L("　　君主　", "    Ruler    ") + Officer(k.RulerId) +
                L("　　城市　", "    City    ") + City(k.CityId) + "\n\n" +
                L("所屬章節　", "Chapter    ") + (StoryLinks.Chapter(id) is { } ch ? t.T("chapter." + ch) : "—") +
                "\n" + L("觸發分支　", "Branch    ") + parent +
                "\n" + L("後續任務　", "Quest    ") + (tasks.Length == 0 ? "—" : tasks) +
                "\n" + L("後續事件　", "Next    ") + string.Join("、", children.DefaultIfEmpty("—")) +
                "\n\n" + policySummary, id);
            Add("Rules", "event/" + id, $"{k.Year}.{k.Month:00}   {EventName(id)}",
                $"{City(k.CityId)}    ·    {parent}\n\n{policySummary}", id);
        }
        var r = p.Rules;
        Add("Rules", "rules", L("劇情觸發與 AI", "Story triggers & AI"),
            L($"開場　{t.T("chapter." + r.OpeningChapter)}\n出征　{t.T("chapter." + r.ExpeditionChapter)}\n關聯決策　{EventName(r.ExpeditionDecision)}\n副本最早年月　{r.FirstCopyYear}.{r.FirstCopyMonth:00}\n\nAI 門檻　民忠 < {r.AiLoyaltyBelow}　城防 < {r.AiDefenseBelow}\n保留糧食　{r.AiFoodReserve}　保留金　{r.AiGoldReserve}",
              $"Opening    {t.T("chapter." + r.OpeningChapter)}\nExpedition    {t.T("chapter." + r.ExpeditionChapter)}\nDecision    {EventName(r.ExpeditionDecision)}\nEarliest copy    {r.FirstCopyYear}.{r.FirstCopyMonth:00}\n\nAI    Loyalty < {r.AiLoyaltyBelow}    Defense < {r.AiDefenseBelow}\nReserves    Food {r.AiFoodReserve}    Gold {r.AiGoldReserve}"), r.ExpeditionDecision);
        Add("Rules", "rewards", L("任務獎勵與評級", "Quest rewards & ranks"),
            L("難度     積分     聲望", "Difficulty    Score    Prestige") + "\n" +
            string.Join("\n", p.Rewards.Select((a, i) => $"{i + 1}           {a.Score}           {a.Prestige}")) +
            "\n\n" + string.Join("     ", p.Ranks.Select(a => $"{a.Grade} ≥ {a.Minimum}")));
        foreach (var o in p.Openings)
            Add("Rules", "openings/" + o.Id, L("開局調兵　", "Deployment    ") + Faction(o.Faction),
                $"{o.Year}.{o.Month:00}    {Officer(o.Ruler)}\n\n{City(o.Seat)}  →  {City(o.First)}  /  {City(o.Second)}\n\n" +
                L($"步兵　{o.Infantry}　耗糧　{o.FoodCost}", $"Infantry    {o.Infantry}    Food cost    {o.FoodCost}"));
        var ed = p.Edicts;
        foreach (var d in EdictWorkshop.Decrees)
        {
            var words = EdictWorkshop.Words(d, t.IsTraditionalChinese)!;
            string recipient = d.Faction == 0 ? L("合資格玩家勢力", "Eligible player") : Faction(d.Faction);
            Add("Edict", d.Id, words.Title, $"{d.Year}.{d.Month:00}    ·    {recipient}    ·    " +
                EdictWorkshop.TriggerLabel(d.Trigger, t.IsTraditionalChinese) + "\n\n" + words.Body + "\n\n" +
                QuestWorkshop.Objective(d.Metric, d.Target, t.IsTraditionalChinese) +
                L($"　回覆 {d.ReplyMonths} 月　執行 {d.Months} 月", $"    Reply {d.ReplyMonths} months    Execute {d.Months} months") +
                "\n" + EdictWorkshop.Effects(d, t.IsTraditionalChinese));
        }
        string Trigger(StoryContent.Trigger trigger)
        {
            string recipient = trigger.Recipient switch
            {
                StoryContent.Recipient.Protector => L("護駕勢力", "Protector"),
                StoryContent.Recipient.Neighbor => L("相鄰勢力", "Neighbor"),
                _ => L("其他勢力", "Other factions")
            };
            string Condition(StoryContent.Condition c) => c switch
            {
                StoryContent.Condition.Unclaimed => L("朝廷無主", "Unclaimed court"),
                StoryContent.Condition.Besieged => L("遭圍城", "Under siege"),
                StoryContent.Condition.LowGrain => L("存糧不足一個月", "Less than a month of grain"),
                StoryContent.Condition.BelowTarget => L("存糧低於任務目標", "Grain below target"),
                _ => c.ToString()
            };
            var parts = new List<string> { recipient };
            if (trigger.All is { Length: > 0 }) parts.AddRange(trigger.All.Select(Condition));
            if (trigger.Any is { Length: > 0 }) parts.Add("(" + string.Join(L(" 或 ", " or "), trigger.Any.Select(Condition)) + ")");
            return string.Join(L(" 且 ", " and "), parts);
        }
        Add("Edict", "triggers", L("頒詔條件與優先順序", "Issuance priority"),
            L($"首次徵糧　{ed.GrainYear}.{ed.GrainMonth:00}　預設回覆期限　{ed.ReplyMonths} 月　冷卻　{ed.Cooldown} 月",
              $"First levy    {ed.GrainYear}.{ed.GrainMonth:00}    Default reply    {ed.ReplyMonths} months    Cooldown    {ed.Cooldown} months") +
            "\n\n" + string.Join("\n", ed.Triggers.Select((a, i) =>
                $"{i + 1}.  {TaskName(a.Id)}   ·   {Trigger(a)}")));
        foreach (var q in QuestRules.Catalog.Concat(ed.Emergencies))
        {
            string? link = StoryLinks.Source(q.Id);
            string page = known.Contains("edict/" + q.Id) ? "Edict" : "Quest";
            if (page == "Edict" && EdictWorkshop.Find(q.Id) is { } overrideOrder)
            {
                Add(page, q.Id, TaskName(q.Id), L($"回覆 {overrideOrder.ReplyMonths} 月　執行 {overrideOrder.Months} 月",
                    $"Reply {overrideOrder.ReplyMonths} months    Execute {overrideOrder.Months} months") +
                    "\n\n" + EdictWorkshop.Goal(t, overrideOrder) + "\n\n" + EdictWorkshop.Effects(overrideOrder, t.IsTraditionalChinese));
                continue;
            }
            if (page == "Quest" && QuestWorkshop.General(q))
            {
                var bonus = p.Rewards[q.Difficulty - 1];
                int reward = QuestWorkshop.Find(q.Id) == null ? world.TaskRewards.GetValueOrDefault(q.Id, q.Reward) : q.Reward;
                var next = QuestRules.Catalog.Where(x => x.Requires == q.Id).Select(x => TaskName(x.Id));
                Add(page, q.Id, TaskName(q.Id),
                    t.T("quest." + q.Category) + "    ·    " + new string('★', q.Difficulty) + "\n" +
                    t.T("quest.desc." + q.Id) + "\n\n" + QuestWorkshop.Objective(q.Metric ?? q.Id, q.Target, t.IsTraditionalChinese) +
                    "\n" + t.Format("quest.duration", QuestRules.Duration(world, q)) +
                    "    ·    " + t.Format("ach.reward", reward, bonus.Score, bonus.Prestige) +
                    "\n\n" + L("前置任務　", "Requires    ") + (q.Requires == null ? "—" : TaskName(q.Requires)) +
                    "\n" + L("後續任務　", "Unlocks    ") + string.Join("、", next.DefaultIfEmpty("—")));
                continue;
            }
            Add(page, q.Id, TaskName(q.Id),
                L($"資料包設定　期限 {q.Months} 月　獎金 {q.Reward}　難度 {q.Difficulty}",
                  $"Pack defaults    {q.Months} months    Gold {q.Reward}    Difficulty {q.Difficulty}") +
                (q.Metric == null ? "" : "\n" + L("目標　", "Target    ") + $"{q.Metric}    {q.Target}") +
                (q.Requires == null ? "" : "\n" + L("前置任務　", "Requires    ") + TaskName(q.Requires)) +
                (link == null ? "" : "\n" + L("來源事件　", "Event    ") + EventName(link)), link);
        }
    }

    private static T Add<T>(Control parent, T widget) where T : Control
    {
        parent.AddChild(widget);
        return widget;
    }
    private static HBoxContainer Row(Control parent)
    {
        var row = Add(parent, new HBoxContainer());
        row.AddThemeConstantOverride("separation", 12);
        return row;
    }
    private static Label LabelOf(Control parent, string value, int size = 18)
    {
        var label = Add(parent, new Label { Text = value });
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color("e7cb93"));
        return label;
    }
    private static Button Action(Control parent, string name, string caption)
    {
        var button = Add(parent, new Button { Name = name, Text = caption, CustomMinimumSize = new(145, 46) });
        ApplyButtonTheme(button);
        return button;
    }
    private static OptionButton Picker(Control parent, string name) => Add(parent, new OptionButton
    {
        Name = name, FitToLongestItem = false, ClipText = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        CustomMinimumSize = new(140, 40)
    });
    private static SpinBox Number(Control parent, string name, int min, int max) =>
        Add(parent, new SpinBox { Name = name, MinValue = min, MaxValue = max, CustomMinimumSize = new(103, 40) });

    private int _editorScenario;
    private string EditorPath => _scenarioEntries[_editorScenario].Path;
    private void OpenStoryEditor()
    {
        if (_localization is not { } t || _root == null || _scenarioEntries.Count == 0 ||
            LoadScenarioPreview(EditorPath) is not { } world) return;
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var menu = GetNode<Control>("Root/CenterContainer");
        menu.Hide();
        var panel = new PanelContainer { Name = "StoryWorkshop" };
        _root.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, margin: 30);
        var frame = new StyleBoxFlat { BgColor = new Color("19191d"), BorderColor = new Color("ab8954") };
        frame.SetBorderWidthAll(2);
        frame.SetContentMarginAll(24);
        panel.AddThemeStyleboxOverride("panel", frame);
        var shell = Add(panel, new VBoxContainer());
        shell.AddThemeConstantOverride("separation", 14);
        var nav = Row(shell);
        LabelOf(nav, L("遊戲編輯器", "Game Editor"), 25);
        var switchStory = Action(nav, "EditorScenarioSwitch", L("切換劇本", "Switch story"));
        switchStory.Visible = _scenarioEntries.Count > 1;
        var pack = StoryContent.Current;
        var source = LabelOf(nav, $"{GetStoryDisplayName(world)}    ·    {(StoryContent.Source.StartsWith("user://") ? "MOD" : L("原版", "Base"))}  v{pack.Version}    {StoryContent.Source}", 16);
        source.Name = "EditorSource";
        source.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        source.ClipText = true;
        var pending = LabelOf(nav, "", 16);
        pending.Name = "EditorPending";
        var graph = Action(nav, "EditorGraph", L("分支流程圖", "Story graph"));
        var simulate = Action(nav, "EditorSimulate", L("流程模擬", "Simulation"));
        var mods = Action(nav, "EditorMods", L("MOD 管理", "Mods"));
        var ruler = Action(nav, "EditorRuler", L("君主與家族", "Ruler & family"));
        var close = Action(nav, "EditorClose", L("返回主選單", "Back to menu"));
        var tabs = Add(shell, new TabBar { Name = "EditorTabs" });
        string[] pages = { "Story", "Chapter", "Event", "Rules", "Quest", "Edict", "Scenario", "City", "Faction", "Officer" };
        foreach (string caption in zh ? new[] { "劇情與對話", "章節", "事件與分支", "規則", "任務", "皇帝詔書", "劇本", "城池", "勢力", "武將" }
                 : new[] { "Dialogue", "Chapters", "Events", "Rules", "Quests", "Edicts", "Scenario", "Cities", "Factions", "Officers" })
            tabs.AddTab(caption);
        tabs.AddThemeFontSizeOverride("font_size", 20);
        tabs.AddThemeColorOverride("font_selected_color", new Color("ffda8c"));
        var box = Add(shell, new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        box.AddThemeConstantOverride("separation", 14);
        var top = Row(box);
        LabelOf(top, L("選擇事件", "Event"), 20);
        var filter = Add(top, new LineEdit { Name = "StorySearch", ClearButtonEnabled = true,
            PlaceholderText = L("搜尋事件或城市", "Find event or city"), CustomMinimumSize = new(220, 40) });
        var list = Picker(top, "EditEvent");
        var direct = Action(top, "EventPerformance", L("段落演出", "Script"));
        var play = Action(top, "EditorPreview", L("預覽對話", "Preview"));
        var duplicate = Action(top, "StoryCopy", L("複製為新事件", "Copy as new"));
        var columns = Row(box);
        columns.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        VBoxContainer Column()
        {
            var col = Add(columns, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            col.AddThemeConstantOverride("separation", 10);
            return col;
        }
        var left = Column();
        var right = Column();
        static string Track(OptionButton picker) => picker.GetItemMetadata(picker.Selected).AsString();
        void FillTracks(OptionButton picker, string value)
        {
            picker.Clear();
            void Option(string caption, string track)
            {
                picker.AddItem(caption);
                picker.SetItemMetadata(picker.ItemCount - 1, track);
                if (track == value) picker.Select(picker.ItemCount - 1);
            }
            Option(L("沿用目前音樂", "Keep current music"), "");
            Option(L("靜音", "Silence"), "silent");
            foreach (var track in StoryMusic.Tracks())
                Option((FileAccess.FileExists(StoryMusic.Folder + track) ? "MOD  ·  " : "") + track, track);
            if (Track(picker) != value) Option(L("找不到　", "Missing   ") + value, value);
        }
        OptionButton Music(Control parent, string control)
        {
            var line = Row(parent);
            LabelOf(line, L("劇情配樂", "Story BGM"));
            var picker = Picker(line, control);
            picker.TooltipText = L("預覽時試聽。可加入 OGG Vorbis 或 MP3，再按重新整理。", "Listen in preview. Add Ogg Vorbis or MP3 files, then refresh.");
            var folder = Action(line, control + "Folder", L("音樂資料夾", "Music folder"));
            var refresh = Action(line, control + "Refresh", L("重新整理", "Refresh"));
            folder.CustomMinimumSize = refresh.CustomMinimumSize = new(100, 38);
            folder.Pressed += () =>
            {
                var path = ProjectSettings.GlobalizePath(StoryMusic.Folder);
                if (DirAccess.MakeDirRecursiveAbsolute(path) == Error.Ok) OS.ShellOpen(path);
            };
            refresh.Pressed += () => FillTracks(picker, Track(picker));
            return picker;
        }
        var image = Add(left, new TextureRect { Name = "StoryPreview", CustomMinimumSize = new(0, 184),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
        var artwork = Row(left);
        LabelOf(artwork, L("旁白插畫", "Opening CG"));
        var cg = Picker(artwork, "EditCG");
        cg.AddItem(L("沿用背景", "Use background"));
        foreach (string name in StoryGallery.Titles(zh))
            cg.AddItem(name);
        var scenery = Row(left);
        LabelOf(scenery, L("對話背景", "Backdrop"));
        var bg = Picker(scenery, "EditBackground");
        foreach (string name in (zh ? "漢朝宮廷|議事廳|軍營大帳|城池街道|城牆城門|鄉村農田|山林道路|戰場平原|夜間軍營|黃巾軍祭壇|監獄|寢室病榻|" +
            "水軍戰船|長江江面|港口碼頭|山中草廬|雪地山路|森林伏擊|城牆攻防|糧倉|火燒軍營|南中山寨|皇帝登基大殿|祭壇及陵墓" :
            "Palace|Council|Tent|Street|Gate|Farmland|Mountain road|Battlefield|Camp|Altar|Prison|Bedchamber|" +
            "Warships|Yangtze|Harbor|Thatched cottage|Snow pass|Forest ambush|Siege wall|Granary|Burning camp|Southern stockade|Throne hall|Mausoleum").Split('|'))
            bg.AddItem(name);
        void Preview(bool intro) => image.Texture = GD.Load<Texture2D>(intro && cg.Selected > 0 ?
            StoryDialogue.Illustrations[cg.Selected - 1] : StoryDialogue.BackgroundPath((StoryDialogue.Background)bg.Selected));
        cg.ItemSelected += _ => Preview(true);
        bg.ItemSelected += _ => Preview(false);
        var music = Music(left, "EventBgm");
        FillTracks(music, "");
        var date = Row(left);
        LabelOf(date, L("觸發年份", "Year"));
        var year = Number(date, "EditYear", 1, 999);
        LabelOf(date, L("月份", "Month"));
        var month = Number(date, "EditMonth", 1, 12);
        var owner = Row(left);
        LabelOf(owner, L("勢力", "Faction"));
        var faction = Picker(owner, "EditFaction");
        foreach (var f in world.Factions.Where(f => f.RulerOfficerId > 0))
            faction.AddItem(t.GetFactionName(world, f.Id), f.Id);
        LabelOf(owner, L("城市", "City"));
        var city = Picker(owner, "EditCity");
        foreach (var c in world.Cities) city.AddItem(t.GetCityName(c), c.Id);
        var goal = Row(left);
        var metric = LabelOf(goal, "");
        var target = Number(goal, "EditTarget", 1, 100);
        var hint = LabelOf(left, "");
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var titleRow = Row(right);
        LabelOf(titleRow, L("標題", "Title"));
        var title = Add(titleRow, new LineEdit { Name = "EditTitle", MaxLength = 50, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        LabelOf(titleRow, L("接受按鈕", "Accept"));
        var accept = Add(titleRow, new LineEdit { MaxLength = 32, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        TextEdit Field(string caption, int limit = 220)
        {
            var heading = Row(right);
            LabelOf(heading, caption).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var count = LabelOf(heading, "", 16);
            var field = Add(right, new TextEdit { WrapMode = TextEdit.LineWrappingMode.Boundary,
                CustomMinimumSize = new(0, 80), SizeFlagsVertical = Control.SizeFlags.ExpandFill });
            void UpdateCount()
            {
                int length = field.Text.Trim().ReplaceLineEndings(" ").Length;
                count.Text = $"{length} / {limit}";
                count.AddThemeColorOverride("font_color", new Color(length > limit ? "ff907a" : "c6bea9"));
            }
            field.TextChanged += UpdateCount;
            field.TextSet += UpdateCount;
            return field;
        }
        var intro = Field(L("旁白", "Narration"));
        intro.Name = "EditIntro";
        var report = Field(L("武將稟報", "Adviser"));
        var reply = Field(L("君主回應", "Ruler"));
        var body = Field(L("決策說明  {0} 君主  {1} 城市  {2} 範本庫存  {3} 糧食  {4} 金錢",
            "Decision   {0} ruler   {1} city   {2} stock   {3} food   {4} gold"), 300);
        body.Name = "EditBody";
        var bottom = Row(box);
        var branchButton = Action(bottom, "StoryBranch", L("事件與分支", "Edit branches"));
        var policyButton = Action(bottom, "StoryPolicy", L("條件與效果", "Event rules"));
        var choicesButton = Action(bottom, "StoryChoices", L("多選項", "Choices"));
        var status = LabelOf(bottom, "");
        status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        status.ClipText = true;
        var reset = Action(bottom, "EditorReset", "");
        var save = Action(bottom, "EditorSave", L("儲存並套用", "Save & apply"));
        var current = StoryWorkshop.Default(StoryEventRules.Originals[0].Key);
        bool confirm = false;
        object Snapshot() => (current.Id, current.Branch, current.Policy, current.Choices, current.Schedule, current.Group, current.Targets, current.Performance, title.Text, intro.Text, report.Text, reply.Text, body.Text, accept.Text,
            year.Value, month.Value, faction.Selected, city.Selected, target.Value, cg.Selected, bg.Selected, Track(music));
        object savedStory = Snapshot();
        var discard = new ConfirmationDialog
        {
            Name = "DiscardStory", Title = L("尚未儲存的劇情", "Unsaved story"),
            DialogText = L("要放棄目前劇情的修改嗎？", "Discard changes to the current story?"),
            OkButtonText = L("放棄修改", "Discard"), CancelButtonText = L("繼續編輯", "Keep editing")
        };
        panel.AddChild(discard);
        System.Action? afterDiscard = null;
        discard.Confirmed += () => { var next = afterDiscard; afterDiscard = null; next?.Invoke(); };
        discard.Canceled += () => afterDiscard = null;
        bool dataDirty = false;
        simulate.Pressed += () =>
        {
            if (_worldRepository == null) return;
            shell.Hide();
            ShowSimulation(panel, world, t, _worldRepository, EditorPath, current.Faction,
                dataDirty || !savedStory.Equals(Snapshot()), shell.Show);
        };
        mods.Pressed += () =>
        {
            shell.Hide();
            ShowMods(panel, world, t, dataDirty || !savedStory.Equals(Snapshot()), shell.Show);
        };
        void LeaveStory(System.Action next, bool closing = false)
        {
            if (savedStory.Equals(Snapshot()) && !(closing && dataDirty)) { next(); return; }
            discard.Title = L("尚未儲存", "Unsaved changes");
            discard.OkButtonText = L("放棄修改", "Discard");
            discard.DialogText = closing ? L("放棄所有分頁的未儲存修改並離開？", "Discard unsaved changes across all tabs and exit?")
                : L("放棄目前對話的修改並切換事件？", "Discard dialogue edits and switch events?");
            afterDiscard = next;
            discard.PopupCentered();
        }
        close.Pressed += () => LeaveStory(() => { panel.QueueFree(); menu.Show(); }, closing: true);
        switchStory.Pressed += () => LeaveStory(() =>
        {
            _editorScenario = (_editorScenario + 1) % _scenarioEntries.Count;
            panel.QueueFree();
            Callable.From(OpenStoryEditor).CallDeferred();
        }, closing: true);
        void RefreshList()
        {
            list.Clear();
            string query = filter.Text.Trim();
            int selected = -1;
            foreach (var d in StoryEventRules.Events)
            {
                string id = d.Key.EventId;
                string name = t.T("story." + id);
                string place = world.GetCity(d.Key.CityId) is { } c ? t.GetCityName(c) : "";
                string label = $"{d.Key.Year}.{d.Key.Month:00}  {name}  ·  {place}";
                if (!label.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !id.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
                list.AddItem((id.StartsWith("custom_") ? "＋ " : "") + label);
                list.SetItemMetadata(list.ItemCount - 1, id);
                if (id == current.Id) selected = list.ItemCount - 1;
            }
            list.Disabled = list.ItemCount == 0;
            list.Select(selected);
            if (selected < 0) list.Text = list.Disabled ? L("無符合事件", "No matches") : L("選擇事件", "Choose event");
        }
        filter.TextChanged += _ => RefreshList();
        void ShowTask()
        {
            var route = StoryWorkshop.Routing(current);
            var task = QuestRules.Originals.FirstOrDefault(q => q.Id == route.Task);
            target.Visible = task != null;
            metric.Text = task == null ? L("此事件沒有後續任務", "No attached task") :
                task.Metric == "farm" ? L("任務目標　農業增加", "Target   Agriculture +") :
                L("任務目標　城防增加", "Target   Defense +");
        }
        void UpdateScript()
        {
            int count = current.Performance?.Lines.Length ?? 0;
            direct.Text = L("段落演出", "Script") + (count == 0 ? "" : $" ({count})");
            foreach (var field in new[] { intro, report, reply })
            {
                field.Editable = count == 0;
                field.TooltipText = count == 0 ? "" : L("目前使用段落演出。這裡保留原有台詞。", "Script active. These are the fallback lines.");
            }
        }
        void Select(string id)
        {
            var key = StoryEventRules.Events.Single(d => d.Key.EventId == id).Key;
            current = StoryWorkshop.Find(id) ?? StoryWorkshop.Default(key);
            current = current with { Targets = current.Targets ?? StoryEventRules.TargetsFor(id),
                Performance = StoryDialogue.EventPerformance(current) };
            UpdateScript();
            bool custom = current.Id != current.Template;
            filter.Clear();
            RefreshList();
            var copy = StoryWorkshop.Read(current, t, t.CurrentLanguage);
            title.Text = copy.Title;
            intro.Text = copy.Intro;
            report.Text = copy.Report;
            reply.Text = copy.Reply;
            body.Text = copy.Body;
            accept.Text = copy.Accept;
            cg.Select(current.Illustration);
            bg.Select((int)current.Background);
            FillTracks(music, StoryDialogue.EventBgm(current));
            Preview(true);
            year.Value = key.Year;
            month.Value = key.Month;
            faction.Select(faction.GetItemIndex(key.FactionId));
            city.Select(city.GetItemIndex(key.CityId));
            year.Editable = month.Editable = custom;
            faction.Disabled = city.Disabled = !custom;
            target.Value = current.Target;
            ShowTask();
            var effect = StoryEventRules.Events.Single(d => d.Key.EventId == id).Effect;
            hint.Text = StoryEventPolicy.Describe(effect, zh)
                + "\n" + (custom ? L("指定君主須在位並控制該城。", "The ruler must control this city.") :
                L("複製後可改時間、勢力、城市及後續任務。", "Copy to change timing, faction, city or quest."));
            reset.Text = custom ? L("刪除副本", "Delete copy") : L("還原原版", "Restore");
            confirm = false;
            reset.Disabled = StoryWorkshop.Find(id) == null || StoryWorkshop.LoadFailed;
            choicesButton.Disabled = policyButton.Disabled = branchButton.Disabled = duplicate.Disabled = save.Disabled = StoryWorkshop.LoadFailed;
            savedStory = Snapshot();
            status.Text = StoryWorkshop.LoadFailed ? L("自訂檔損壞，請檢查 story-workshop-v1.json", "Check story-workshop-v1.json") :
                L("只限史實模式。切換事件或離開前請先儲存。", "Historical only. Save before switching or leaving.");
        }
        void Store(bool remove)
        {
            try
            {
                static string Paragraph(TextEdit field) => field.Text.Trim().ReplaceLineEndings(" ");
                var copy = new StoryWorkshop.Copy(title.Text.Trim(), Paragraph(intro), Paragraph(report),
                    Paragraph(reply), Paragraph(body), accept.Text.Trim());
                int f = faction.GetSelectedId();
                var edit = current with { Year = (int)year.Value, Month = (int)month.Value, City = city.GetSelectedId(),
                    Faction = f, Ruler = world.GetFaction(f)!.RulerOfficerId, Background = (StoryDialogue.Background)bg.Selected,
                    Illustration = cg.Selected, Bgm = Track(music), Target = (int)target.Value, Zh = zh ? copy : current.Zh, En = zh ? current.En : copy };
                StoryWorkshop.Save(current.Id, remove ? null : edit, t);
                Select(remove ? current.Template : current.Id);
                status.Text = L("已儲存。建議以新遊戲體驗修改後的劇情。", "Saved. Start a new game for consistent results.");
            }
            catch (InvalidOperationException)
            {
                status.Text = L("未儲存。請檢查章節、前置年月、勢力及任務。刪除前請先解除後續分支。",
                    "Not saved. Check chapter, parent date, faction and quest. Unlink children before deleting.");
            }
            catch (System.IO.InvalidDataException ex) when (ex.Message.EndsWith(" / performance", StringComparison.Ordinal))
            {
                status.Text = L("請檢查段落演出的角色、對象及跳轉。", "Check script speakers, targets and jumps.");
            }
            catch (System.IO.InvalidDataException ex) when (ex.Message.EndsWith(" / targets", StringComparison.Ordinal))
            {
                status.Text = L("未儲存。請檢查先前事件的對象組別、選項及進階效果。", "Check earlier slots, choices and advanced effects.");
                status.TooltipText = ex.Message;
            }
            catch (System.IO.InvalidDataException ex) when (ex.Message.EndsWith(" / state", StringComparison.Ordinal))
            {
                status.Text = L("未儲存。請檢查劇情條件、前置事件及結果。", "Check story conditions, earlier events and results.");
                status.TooltipText = ex.Message;
            }
            catch (System.IO.InvalidDataException ex) when (ex.Message.EndsWith(" / odds", StringComparison.Ordinal))
            {
                status.Text = L("未儲存。請先解除後續事件的結果分支。", "Unlink dependent outcomes first.");
                status.TooltipText = ex.Message;
            }
            catch (Exception ex)
            {
                GD.PushWarning(ex.Message);
                status.Text = L("儲存失敗。請檢查空欄、年月、佔位符或字數（對白 220，說明 300）。",
                    "Save failed. Check fields, date, placeholders and length (lines 220, body 300).");
            }
        }
        list.ItemSelected += i =>
        {
            string id = list.GetItemMetadata((int)i).AsString();
            RefreshList();
            if (id != current.Id) LeaveStory(() => Select(id));
        };
        StoryEventRecord PreviewKey(int actor, int place) =>
            StoryEventRules.Originals.Single(d => d.Key.EventId == current.Template).Key with
            { FactionId = actor, RulerId = world.GetFaction(actor)?.RulerOfficerId ?? 0, CityId = place };
        void PlayEvent(StoryPerformance? performance)
        {
            var template = PreviewKey(faction.GetSelectedId(), city.GetSelectedId());
            var bound = current.Targets == null ? template : current.Targets.Bind(world, template, StoryWorkshop.PolicyFor(current).Conditions);
            if (bound == null || StoryDialogue.Build(world, bound, t, false) is not { } scene)
            {
                status.Text = L("開局找不到符合條件的事件對象。", "No matching target at scenario start.");
                return;
            }
            string[] lines = { intro.Text, report.Text, reply.Text };
            string Expand(string s) => StoryDialogue.Expand(s.Trim().ReplaceLineEndings(" "), t, current.Template,
                t.GetOfficerName(world.GetOfficer(bound.RulerId)!), world.GetCity(bound.CityId)!, world, bound);
            var preview = scene with { Picture = (StoryDialogue.Background)bg.Selected, Illustration = cg.Selected, Bgm = Track(music),
                AudioKey = "event." + current.Id,
                Lines = scene.Lines.Select((line, i) =>
                {
                    var value = Expand(lines[i]);
                    return line with { Text = value, Alternate = current.Id == current.Template && line.Text == value
                        ? line.Alternate : null };
                }).ToArray() };
            preview = performance?.Render(preview, world, t, bound, current) ?? preview;
            panel.Hide();
            var stage = Add(_root, new StoryStage());
            stage.Present(preview, t, title.Text, BuildOfficerPortraitTexture, panel.Show, decision: false, replay: true);
        }
        play.Pressed += () => PlayEvent(current.Performance);
        direct.Pressed += () =>
        {
            shell.Hide();
            var fallback = new[] { new StoryCue(intro.Text), new StoryCue(report.Text, StoryRole.Adviser, Right: true),
                new StoryCue(reply.Text, StoryRole.Ruler) };
            ShowPerformance(panel, world, t, false, bg, cg, current.Targets, current.Performance, fallback,
                current.Id, (int)year.Value * 12 + (int)month.Value, current.Choices ?? StoryEventRules.Options(current.Id),
                p => { current = current with { Performance = p }; UpdateScript(); }, shell.Show, PlayEvent);
        };
        void CopyEvent(bool follow)
        {
            var route = StoryWorkshop.Routing(current);
            var branch = follow ? new StoryWorkshop.Route(route.Chapter, current.Id, StoryEventRules.Branch.Accepted, null)
                : new StoryWorkshop.Route(null, null, StoryEventRules.Branch.Start, route.Task);
            current = current with { Id = "custom_" + Guid.NewGuid().ToString("N"), Zh = null, En = null, Branch = branch };
            ShowTask();
            if (follow)
            {
                if (month.Value < 12) month.Value++;
                else { month.Value = 1; year.Value++; }
            }
            year.Editable = month.Editable = true;
            faction.Disabled = city.Disabled = false;
            duplicate.Disabled = reset.Disabled = true;
            list.Select(-1);
            title.Text = (follow ? L("後續 · ", "Next · ") : L("副本 · ", "Copy · ")) + title.Text;
            var rules = StoryContent.Current.Rules;
            hint.Text = StoryEventPolicy.Describe(StoryWorkshop.PolicyFor(current).Effect, zh) + "\n" +
                L($"最早 {rules.FirstCopyYear}.{rules.FirstCopyMonth:00}。指定君主須在位並控制該城。",
                $"From {rules.FirstCopyYear}.{rules.FirstCopyMonth:00}. The ruler must control the city.");
            status.Text = L("新事件尚未儲存。", "Unsaved new event.");
        }
        duplicate.Pressed += () => CopyEvent(false);
        void EditBranch(System.Action? onCancel = null)
        {
            var route = StoryWorkshop.Routing(current);
            bool custom = current.Id != current.Template;
            shell.Hide();
            var form = Add(panel, new VBoxContainer { Name = "BranchForm" });
            form.AddThemeConstantOverride("separation", 18);
            var header = Row(form);
            LabelOf(header, L("事件與分支", "Event branches"), 26);
            var caption = LabelOf(header, title.Text, 22);
            caption.ClipText = true;
            caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var cancel = Action(header, "BranchCancel", L("取消", "Cancel"));
            var apply = Action(header, "BranchApply", L("套用至草稿", "Apply to draft"));
            var schedule = current.Schedule ?? (current.Id == current.Template ?
                StoryEventRules.Events.FirstOrDefault(d => d.Key.EventId == current.Id)?.Schedule : null);
            var timing = Action(header, "BranchSchedule", L("觸發排程", "Schedule"));
            timing.TooltipText = schedule?.Describe(zh) ?? L("固定單次", "Fixed once");
            LabelOf(form, L("先設定觸發年月及勢力，再選擇同勢力、較早發生的前置事件。", "Set timing and faction first. Only earlier events in this faction can be parents."));
            var time = Row(form);
            LabelOf(time, L("觸發年月", "Date"));
            var y = Number(time, "BranchYear", 1, 999);
            var m = Number(time, "BranchMonth", 1, 12);
            y.Value = year.Value;
            m.Value = month.Value;
            y.Editable = m.Editable = custom;
            timing.Pressed += () =>
            {
                form.Hide();
                ShowEventSchedule(panel, zh, (int)y.Value * 12 + (int)m.Value - 1, schedule, value =>
                {
                    schedule = value;
                    timing.TooltipText = value.Describe(zh);
                    timing.Text = L("觸發排程 ✓", "Schedule ✓");
                }, form.Show);
            };
            OptionButton Clone(OptionButton sourcePicker, string control)
            {
                var field = Picker(time, control);
                for (int i = 0; i < sourcePicker.ItemCount; i++)
                    field.AddItem(sourcePicker.GetItemText(i), sourcePicker.GetItemId(i));
                field.Select(sourcePicker.Selected);
                field.Disabled = !custom;
                return field;
            }
            LabelOf(time, L("勢力", "Faction"));
            var owner = Clone(faction, "BranchFaction");
            var group = current.Group ?? StoryEventRules.Events.FirstOrDefault(d => d.Key.EventId == current.Id)?.Group;
            var grouping = Action(header, "BranchGroup", L("事件群組", "Group"));
            grouping.TooltipText = group?.Describe(zh) ?? "";
            grouping.Pressed += () =>
            {
                form.Hide();
                ShowEventGroup(panel, zh, current.Id, owner.GetSelectedId(), group, value =>
                {
                    group = value;
                    grouping.TooltipText = value.Describe(zh);
                    grouping.Text = L("事件群組 ✓", "Group ✓");
                }, form.Show);
            };
            LabelOf(time, L("城市", "City"));
            var place = Clone(city, "BranchCity");
            var targets = current.Targets;
            var selectTargets = Action(header, "BranchTargets", L("動態對象", "Targets"));
            selectTargets.TooltipText = targets?.Describe(zh) ?? "";
            selectTargets.Pressed += () =>
            {
                form.Hide();
                ShowEventTargets(panel, t, world, PreviewKey(owner.GetSelectedId(), place.GetSelectedId()) with
                    { Year = (int)y.Value, Month = (int)m.Value, EventId = current.Id },
                    StoryWorkshop.PolicyFor(current), current.Choices ?? StoryEventRules.Options(current.Id), targets, value =>
                    {
                        targets = value;
                        selectTargets.Text = L("動態對象 ✓", "Targets ✓");
                        selectTargets.TooltipText = value.Describe(zh);
                    }, form.Show);
            };
            OptionButton Choice(string label, string control)
            {
                var line = Row(form);
                LabelOf(line, label, 20).CustomMinimumSize = new(210, 0);
                return Picker(line, control);
            }
            void Option(OptionButton field, string label, string? id)
            {
                field.AddItem(label);
                field.SetItemMetadata(field.ItemCount - 1, id ?? "");
            }
            string? Value(OptionButton field) => field.Selected >= 0 && field.GetItemMetadata(field.Selected).AsString() is { Length: > 0 } s ? s : null;
            var chapter = Choice(L("所屬章節", "Chapter"), "BranchChapter");
            Option(chapter, L("無章節", "No chapter"), null);
            foreach (var c in StoryRules.Chapters)
            {
                Option(chapter, $"{c.Year}.{c.Month:00}    {t.T("chapter." + c.Id)}", c.Id);
                if (route.Chapter == c.Id) chapter.Select(chapter.ItemCount - 1);
            }
            var parent = Choice(L("前置事件", "Parent event"), "BranchParent");
            var path = Choice(L("觸發條件", "Condition"), "BranchPath");
            var explanation = LabelOf(form, "", 18);
            explanation.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            var task = Choice(L("接受後啟動任務", "Quest on acceptance"), "BranchTask");
            Option(task, L("無後續任務", "No follow-up quest"), null);
            foreach (var link in StoryLinks.OriginalQuests)
            {
                var q = QuestRules.Originals.Single(x => x.Id == link.Quest);
                string stat = q.Metric == "farm" ? L("農業", "Agriculture") : L("城防", "Defense");
                Option(task, $"{t.T("quest." + q.Id)}    ·    {stat} +{q.Target}    ·    {q.Months} {L("月", "months")}", q.Id);
                if (route.Task == q.Id) task.Select(task.ItemCount - 1);
            }
            task.Disabled = !custom;
            var goalRow = Row(form);
            LabelOf(goalRow, L("任務目標增量", "Target increase"));
            var amount = Number(goalRow, "BranchTarget", 1, 100);
            amount.Value = target.Value;
            goalRow.Visible = route.Task != null;
            task.ItemSelected += _ =>
            {
                var q = QuestRules.Originals.FirstOrDefault(x => x.Id == Value(task));
                goalRow.Visible = q != null;
                if (q != null) amount.Value = q.Target;
            };
            var help = LabelOf(form, custom ?
                L("每個自創事件使用獨立任務。章節只用於分類，無須先觀看。", "Custom quests are independent. Chapter links do not require viewing.") :
                L("資料包事件保留日期、勢力、城市及任務種類。章節只用於分類。", "Pack events retain timing, faction, city and quest type. Chapters group events."));
            help.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            var warning = LabelOf(form, "");
            warning.AddThemeColorOverride("font_color", new Color("ffab87"));
            void Explain()
            {
                if (Value(parent) is not { } id) { explanation.Text = L("不依賴前置事件。", "No prerequisite event."); return; }
                var q = StoryLinks.Tasks(id, Value(path)).FirstOrDefault();
                explanation.Text = (StoryEventRules.Branch)(path.GetSelectedId() % 10) switch
                {
                    StoryEventRules.Branch.Success => L("指定月份前置任務須已完成　", "Must be completed by this month    ") + t.T("quest." + q?.Id),
                    StoryEventRules.Branch.Setback => L("指定月份前置任務須已失敗或放棄，失效不算　", "Failed or abandoned by this month, excluding expired    ") + t.T("quest." + q?.Id),
                    StoryEventRules.Branch.Declined => L("須明確拒絕前置事件。事件失效不算拒絕。", "Requires a refusal. Expired events do not count."),
                    StoryEventRules.Branch.RollSuccess => L("前置決策的隨機判定成功。", "The decision roll succeeded."),
                    StoryEventRules.Branch.RollFailure => L("前置決策的隨機判定失敗。", "The decision roll failed."),
                    _ => L("接受前置事件即可，不等待任務結果。", "Requires acceptance, regardless of quest outcome.")
                };
            }
            path.ItemSelected += _ => Explain();
            void Paths(StoryEventRules.Branch preferred, string? token = null)
            {
                FillPaths(path, Value(parent), preferred, token, zh);
                Explain();
            }
            void Parents(string? preferred, StoryEventRules.Branch condition, string? token)
            {
                parent.Clear();
                Option(parent, L("無前置事件", "No parent"), null);
                foreach (var e in StoryEventRules.Events.Select(d => d.Key).OrderBy(e => e.Year).ThenBy(e => e.Month))
                {
                    if (e.EventId == current.Id || e.FactionId != owner.GetSelectedId() || e.Year * 12 + e.Month >= y.Value * 12 + m.Value) continue;
                    Option(parent, $"{e.Year}.{e.Month:00}    {t.T("story." + e.EventId)}    ·    {e.EventId}", e.EventId);
                    if (e.EventId == preferred) parent.Select(parent.ItemCount - 1);
                }
                if (preferred != null && Value(parent) == null)
                {
                    Option(parent, L("不符合條件，請重選", "Invalid parent, reselect"), preferred);
                    parent.Select(parent.ItemCount - 1);
                    parent.SetItemDisabled(parent.Selected, true);
                }
                Paths(condition, token);
            }
            Parents(route.Parent, route.Path, PathKey(route.ParentChoice, route.ParentResult));
            void RefreshParents() => Parents(Value(parent), (StoryEventRules.Branch)(path.GetSelectedId() % 10), Value(path));
            owner.ItemSelected += _ => RefreshParents();
            y.ValueChanged += _ => RefreshParents();
            m.ValueChanged += _ => RefreshParents();
            parent.ItemSelected += _ => Paths(StoryEventRules.Branch.Accepted);
            void CloseBranch() { form.Hide(); form.QueueFree(); shell.Show(); }
            cancel.Pressed += () => { CloseBranch(); onCancel?.Invoke(); };
            apply.Pressed += () =>
            {
                if (parent.IsItemDisabled(parent.Selected) || custom && y.Value * 12 + m.Value <
                    pack.Rules.FirstCopyYear * 12 + pack.Rules.FirstCopyMonth)
                {
                    warning.Text = L("請確認事件最早年月及前置事件。", "Check the earliest event date and parent.");
                    return;
                }
                current = current with { Schedule = schedule, Group = group, Targets = targets, Branch = new(Value(chapter), Value(parent), (StoryEventRules.Branch)(path.GetSelectedId() % 10),
                    Value(task), PathChoice(Value(path)), PathResult(Value(path))) };
                year.Value = y.Value;
                month.Value = m.Value;
                faction.Select(owner.Selected);
                city.Select(place.Selected);
                target.Value = amount.Value;
                ShowTask();
                confirm = false;
                reset.Text = custom ? L("刪除副本", "Delete copy") : L("還原原版", "Restore");
                status.Text = L("已套用至草稿。請按「儲存並套用」儲存事件及對話。", "Draft updated. Save & apply to persist the event and dialogue.");
                CloseBranch();
            };
        }
        branchButton.Pressed += () => EditBranch();
        void EditPolicy(System.Action? onCancel = null, StoryEventPolicy.Settings? choice = null,
            System.Action<StoryEventPolicy.Settings>? onChoice = null, string? choiceId = null)
        {
            if (world.GetCity(city.GetSelectedId()) is not { } selectedCity) return;
            shell.Hide();
            var form = Add(panel, new VBoxContainer { Name = "PolicyForm" });
            form.AddThemeConstantOverride("separation", 14);
            var header = Row(form);
            LabelOf(header, L("事件條件與效果", "Event rules"), 26);
            var caption = LabelOf(header, title.Text, 22);
            caption.ClipText = true;
            caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var defaults = Action(header, "PolicyReset", L("沿用範本", "Use template"));
            var cancel = Action(header, "PolicyCancel", L("取消", "Cancel"));
            var apply = Action(header, "PolicyApply", L("套用至草稿", "Apply to draft"));
            LabelOf(form, L("兩組條件須同時符合。空白群組不設限。年月、君主、城市歸屬及分支條件仍然有效。",
                "Both groups must pass. Empty groups are ignored. Date, ruler, city ownership and branch still apply."));
            var groups = Row(form);
            groups.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            var initial = choice ?? StoryWorkshop.PolicyFor(current);
            var odds = initial.Odds;
            var state = initial.State;
            var stateButton = Action(header, "PolicyState", L("變數與關係", "State & bonds"));
            var chance = Action(header, "PolicyOdds", L("成功率與結果", "Outcomes"));
            var all = initial.Conditions?.All?.ToList() ?? new List<StoryEventPolicy.Test>();
            var any = initial.Conditions?.Any?.ToList() ?? new List<StoryEventPolicy.Test>();
            var effects = Row(form);
            LabelOf(effects, L("接受後變化", "On acceptance"), 21);
            SpinBox Delta(StoryEventPolicy.Stat stat, int max, int value)
            {
                LabelOf(effects, StoryEventPolicy.Label(stat, zh));
                var spin = Number(effects, "Policy" + stat, -max, max);
                spin.CustomMinimumSize = new(150, 42);
                spin.Value = value;
                return spin;
            }
            var food = Delta(StoryEventPolicy.Stat.Food, 10000000, -initial.Effect.Food);
            var gold = Delta(StoryEventPolicy.Stat.Gold, 10000000, -initial.Effect.Gold);
            var loyalty = Delta(StoryEventPolicy.Stat.Loyalty, 100, initial.Effect.Loyalty);
            var defense = Delta(StoryEventPolicy.Stat.Defense, 100, initial.Effect.Defense);
            LabelOf(form, L("正數增加，負數扣除。接受時至少要有一項收益或劇情狀態變更。", "Positive adds, negative deducts. Include a gain or a story state change."), 16);
            var previewText = LabelOf(form, "", 19);
            previewText.Name = "PolicyPreview";
            previewText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            StoryEventPolicy.Settings Read() => new(new(-(int)food.Value, -(int)gold.Value, (int)loyalty.Value, (int)defense.Value),
                new(all.ToArray(), any.ToArray()), odds, state);
            void Update()
            {
                var policy = Read();
                var targets = current.Targets;
                var binding = current.Targets?.Bind(world, PreviewKey(faction.GetSelectedId(), city.GetSelectedId()),
                    choice == null ? policy.Conditions : StoryWorkshop.PolicyFor(current).Conditions);
                selectedCity = world.GetCity(binding?.CityId ?? city.GetSelectedId())!;
                var terms = StoryEventPolicy.Offer(selectedCity, policy.Effect);
                bool matched = (current.Targets == null || binding != null) && policy.Conditions!.Matches(selectedCity) && state?.Matches(world, binding) != false;
                bool payable = StoryEventRules.CanPay(selectedCity, terms, odds, state, targets, choiceId);
                stateButton.Text = L("變數與關係", "State & bonds") + (state == null ? "" : " ✓");
                stateButton.TooltipText = state?.Describe(zh) ?? "";
                chance.Text = odds == null ? L("成功率與結果", "Outcomes") :
                    L($"成功率 {odds.Chance(selectedCity)}%", $"Success {odds.Chance(selectedCity)}%");
                chance.TooltipText = odds?.Summary(zh) ?? "";
                apply.Disabled = !StoryEventPolicy.Valid(policy.Effect, policy.Conditions, state?.HasAction != true && targets?.HasEffectFor(choiceId) != true) ||
                    state?.Valid(odds, choice != null, _ => true, targets) == false;
                apply.TooltipText = apply.Disabled ? L("檢查收益、變數及結果引用。", "Check gains, state and outcomes.") : "";
                string resultText = matched ? L("城市條件符合", "City conditions met") : L("城市條件未符合", "City conditions unmet");
                string available = payable ? L("資源足夠", "Affordable") : L("資源不足或無實際收益", "Insufficient stock or no gain");
                previewText.Text = L("開局資料試算　", "Starting city preview    ") + t.GetCityName(selectedCity) +
                    $"    ·    {resultText}    ·    {available}\n" + L("考慮上限後　", "After caps    ") + StoryEventPolicy.Describe(terms, zh);
                previewText.AddThemeColorOverride("font_color", new Color(matched && payable ? "aedbb5" : "ffbd88"));
            }
            foreach (var spin in new[] { food, gold, loyalty, defense }) spin.ValueChanged += _ => Update();
            stateButton.Pressed += () =>
            {
                form.Hide();
                ShowStoryState(panel, world, t, current.Id, (int)year.Value * 12 + (int)month.Value, choice != null, odds, state,
                    value => { state = value; Update(); }, form.Show, targets: current.Targets);
            };
            chance.Pressed += () =>
            {
                form.Hide();
                ShowOdds(panel, selectedCity, zh, odds, Read().Effect, value => { odds = value; Update(); }, form.Show);
            };
            System.Action Group(string prefix, string headingText, List<StoryEventPolicy.Test> tests)
            {
                var section = Add(groups, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
                var bar = Row(section);
                LabelOf(bar, headingText, 21).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                var plus = Action(bar, prefix + "Add", L("＋ 新增條件", "+ Add condition"));
                var scroll = Add(section, new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                    HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled });
                var rows = Add(scroll, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
                void Draw()
                {
                    foreach (Node child in rows.GetChildren()) { rows.RemoveChild(child); child.QueueFree(); }
                    plus.Disabled = tests.Count >= StoryEventPolicy.Limit;
                    if (tests.Count == 0) LabelOf(rows, L("未設定條件", "No conditions"), 16);
                    for (int i = 0; i < tests.Count; i++)
                    {
                        int n = i;
                        var row = Row(rows);
                        var field = Picker(row, prefix + "Field" + i);
                        foreach (var stat in Enum.GetValues<StoryEventPolicy.Stat>())
                            field.AddItem(StoryEventPolicy.Label(stat, zh), (int)stat);
                        field.Select((int)tests[i].Field);
                        var op = Picker(row, prefix + "Op" + i);
                        op.CustomMinimumSize = new(72, 40);
                        foreach (var comparison in Enum.GetValues<StoryEventPolicy.Comparison>())
                            op.AddItem(StoryEventPolicy.Symbol(comparison), (int)comparison);
                        op.Select((int)tests[i].Op);
                        var value = Number(row, prefix + "Value" + i, 0, StoryEventPolicy.Maximum(tests[i].Field));
                        value.CustomMinimumSize = new(164, 40);
                        value.Value = tests[i].Value;
                        var actual = LabelOf(row, "", 16);
                        actual.CustomMinimumSize = new(112, 0);
                        var remove = Action(row, prefix + "Remove" + i, L("移除", "Remove"));
                        remove.CustomMinimumSize = new(85, 40);
                        void Change()
                        {
                            var stat = (StoryEventPolicy.Stat)field.GetSelectedId();
                            value.MaxValue = StoryEventPolicy.Maximum(stat);
                            tests[n] = new(stat, (StoryEventPolicy.Comparison)op.GetSelectedId(), (int)value.Value);
                            actual.Text = L("現值 ", "Now ") + StoryEventPolicy.Read(selectedCity, stat);
                            actual.AddThemeColorOverride("font_color", new Color(tests[n].Matches(selectedCity) ? "aedbb5" : "ffbd88"));
                            Update();
                        }
                        field.ItemSelected += _ => Change();
                        op.ItemSelected += _ => Change();
                        value.ValueChanged += _ => Change();
                        remove.Pressed += () => { tests.RemoveAt(n); Draw(); };
                        Change();
                    }
                    Update();
                }
                plus.Pressed += () =>
                {
                    tests.Add(new(StoryEventPolicy.Stat.Food, StoryEventPolicy.Comparison.AtLeast, 0));
                    Draw();
                    scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, 10000);
                };
                Draw();
                return Draw;
            }
            var drawAll = Group("PolicyAll", L("全部成立　AND", "All conditions · AND"), all);
            var drawAny = Group("PolicyAny", L("任一成立　OR", "Any condition · OR"), any);
            var template = StoryWorkshop.PolicyFor(current with { Policy = null });
            defaults.Pressed += () =>
            {
                all.Clear();
                any.Clear();
                if (template.Conditions?.All != null) all.AddRange(template.Conditions.All);
                if (template.Conditions?.Any != null) any.AddRange(template.Conditions.Any);
                odds = template.Odds;
                state = template.State;
                food.Value = -template.Effect.Food;
                gold.Value = -template.Effect.Gold;
                loyalty.Value = template.Effect.Loyalty;
                defense.Value = template.Effect.Defense;
                drawAll();
                drawAny();
            };
            void ClosePolicy() { form.Hide(); form.QueueFree(); if (choice == null) shell.Show(); }
            cancel.Pressed += () => { ClosePolicy(); onCancel?.Invoke(); };
            apply.Pressed += () =>
            {
                var policy = Read();
                if (onChoice != null) { ClosePolicy(); onChoice(policy); return; }
                bool inherit = policy.Effect == template.Effect && policy.Odds == template.Odds && policy.State == template.State &&
                    all.SequenceEqual(template.Conditions?.All ?? Array.Empty<StoryEventPolicy.Test>()) &&
                    any.SequenceEqual(template.Conditions?.Any ?? Array.Empty<StoryEventPolicy.Test>());
                current = current with { Policy = inherit ? null : policy };
                hint.Text = StoryEventPolicy.Describe(policy.Effect, zh);
                status.Text = L("規則已套用至草稿。請確認決策說明後儲存。", "Draft updated. Review decision text and save.");
                confirm = false;
                reset.Text = current.Id != current.Template ? L("刪除副本", "Delete copy") : L("還原原版", "Restore");
                ClosePolicy();
            };
        }
        policyButton.Pressed += () => EditPolicy();
        void EditChoices(System.Action? onCancel = null)
        {
            shell.Hide();
            ShowChoices(panel, t, current, result =>
            {
                shell.Show();
                if (result == null) { onCancel?.Invoke(); return; }
                current = current with { Choices = result };
                confirm = false;
                status.Text = L("選項已套用至草稿，請儲存事件。", "Choices applied. Save the event.");
            }, EditPolicy);
        }
        choicesButton.Pressed += () => EditChoices();
        save.Pressed += () => Store(false);
        reset.Pressed += () =>
        {
            if (confirm) Store(true);
            else { confirm = true; reset.Text = L("再次點擊確認", "Confirm"); }
        };
        Select(StoryEventRules.Originals[0].Key.EventId);

        var raw = _worldRepository!.LoadScenario(EditorPath, SelectedMode, applyWorkshop: false);
        var profile = ScenarioWorkshop.Read();
        if (raw == null || profile == null)
        {
            graph.Disabled = true;
            ruler.Disabled = true;
            for (int i = 1; i < pages.Length; i++) tabs.SetTabDisabled(i, true);
            LabelOf(shell, L("資料檔無法讀取，請檢查 yellow-turban-workshop-v1.json。", "Cannot read yellow-turban-workshop-v1.json."));
            return;
        }
        // Keep loading legacy duration/reward overrides, but use one editor for general quests.
        var baseEntries = ScenarioWorkshop.Entries(raw, t).Where(e => e.Page != "Quest").ToArray();
        var entries = new List<ScenarioWorkshop.Entry>();
        var summaries = new Dictionary<string, (string Text, string? Event)>();
        void RefreshCatalog()
        {
            entries.Clear();
            entries.AddRange(baseEntries.Where(e => e.Page != "Rules"));
            summaries.Clear();
            AddStoryCatalog(world, t, entries, summaries);
            entries.AddRange(baseEntries.Where(e => e.Page == "Rules"));
        }
        RefreshCatalog();
        var data = Row(shell);
        data.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        data.Hide();
        var sidebar = Add(data, new VBoxContainer { CustomMinimumSize = new(340, 0) });
        var search = Add(sidebar, new LineEdit { Name = "EditorSearch", ClearButtonEnabled = true, PlaceholderText = L("搜尋名稱或編號", "Search name or ID") });
        var countLabel = LabelOf(sidebar, "", 16);
        var items = Add(sidebar, new ItemList { Name = "EditorRecords", SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        items.AddThemeFontSizeOverride("font_size", 19);
        var details = Add(data, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        details.AddThemeConstantOverride("separation", 20);
        var heading = LabelOf(details, "", 26);
        heading.ClipText = true;
        var note = LabelOf(details, L("編輯本劇本的開局資料。儲存後只套用至新遊戲。", "Starting data for this scenario. Changes apply to new campaigns only."));
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var summary = Add(details, new RichTextLabel { Name = "EditorSummary", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SelectionEnabled = true });
        summary.AddThemeFontSizeOverride("normal_font_size", 21);
        summary.AddThemeConstantOverride("line_separation", 9);
        var grid = Add(details, new GridContainer { Columns = 2 });
        grid.AddThemeConstantOverride("h_separation", 24);
        grid.AddThemeConstantOverride("v_separation", 10);
        var footer = Row(details);
        var editEdict = Action(footer, "EdictEdit", L("編輯詔書", "Edit edict"));
        var newEdict = Action(footer, "EdictNew", L("新增詔書", "New edict"));
        string? selectedEdict = null;
        var editQuest = Action(footer, "QuestEdit", L("編輯任務", "Edit quest"));
        var createQuest = Action(footer, "QuestNew", L("新增任務", "New quest"));
        var nextQuest = Action(footer, "QuestNext", L("新增後續任務", "New follow-up"));
        QuestRules.Task? selectedQuest = null;
        var editChapter = Action(footer, "ChapterEdit", L("編輯章節", "Edit chapter"));
        var copyChapter = Action(footer, "ChapterCopy", L("複製為新章節", "Copy chapter"));
        var jump = Action(footer, "EditorDialogue", L("編輯事件對話", "Edit dialogue"));
        var editEvent = Action(footer, "EventEdit", L("編輯分支", "Edit branch"));
        var editPolicy = Action(footer, "EventPolicy", L("條件與效果", "Event rules"));
        var editChoices = Action(footer, "EventChoices", L("多選項", "Choices"));
        var newEvent = Action(footer, "EventNew", L("新增後續事件", "New follow-up"));
        var standalone = Action(footer, "EventStandalone", L("新增獨立事件", "New standalone"));
        string? linkedEvent = null;
        var commit = Action(footer, "DataSave", L("儲存所有變更", "Save changes"));
        var restore = Action(footer, "DataRestore", L("還原此項", "Reset record"));
        var result = LabelOf(details, "");
        var draft = new Dictionary<string, int>(profile.Values);
        ScenarioWorkshop.Entry[] matches = Array.Empty<ScenarioWorkshop.Entry>();
        void OpenEvent(bool create, bool follow = false)
        {
            if (linkedEvent is not { } id) return;
            void Open()
            {
                if (current.Id != id || create) Select(id);
                tabs.CurrentTab = 0;
                if (create) CopyEvent(follow);
                EditBranch(() =>
                {
                    if (create) Select(id);
                    tabs.CurrentTab = Array.IndexOf(pages, "Event");
                    int i = Array.FindIndex(matches, item => item.Id == "event/" + id);
                    if (i >= 0) { items.Select(i); items.EnsureCurrentIsVisible(); ShowRecord(i); }
                });
            }
            if (id == current.Id && !create) Open();
            else LeaveStory(Open);
        }
        editEvent.Pressed += () => OpenEvent(false);
        void OpenRules(bool choices)
        {
            if (linkedEvent is not { } id) return;
            int page = tabs.CurrentTab;
            void Open()
            {
                if (current.Id != id) Select(id);
                tabs.CurrentTab = 0;
                void Cancel()
                {
                    tabs.CurrentTab = page;
                    int i = Array.FindIndex(matches, e => e.Id.EndsWith("event/" + id, StringComparison.Ordinal));
                    if (i >= 0) { items.Select(i); items.EnsureCurrentIsVisible(); ShowRecord(i); }
                }
                if (choices) EditChoices(Cancel); else EditPolicy(Cancel);
            }
            if (current.Id == id) Open(); else LeaveStory(Open);
        }
        editPolicy.Pressed += () => OpenRules(false);
        editChoices.Pressed += () => OpenRules(true);
        newEvent.Pressed += () => OpenEvent(true, true);
        standalone.Pressed += () => OpenEvent(true);
        jump.Pressed += () =>
        {
            if (linkedEvent is not { } id) return;
            if (id == current.Id) tabs.CurrentTab = 0;
            else LeaveStory(() => { Select(id); tabs.CurrentTab = 0; });
        };
        void Changed()
        {
            bool dirty = dataDirty = draft.Count != profile.Values.Count || draft.Any(p => !profile.Values.TryGetValue(p.Key, out int v) || v != p.Value);
            pending.Text = dirty ? L("● 資料未儲存", "● Unsaved data") : "";
            commit.Disabled = !dirty;
            result.Text = dirty ? L("尚未儲存。可切換分類，返回主選單前請儲存。", "Unsaved changes. Save before returning to the menu.") : "";
        }
        void ShowRecord(int index)
        {
            foreach (Node child in grid.GetChildren()) { grid.RemoveChild(child); child.QueueFree(); }
            linkedEvent = null;
            selectedQuest = null;
            selectedEdict = null;
            editEdict.Visible = false;
            newEdict.Visible = pages[tabs.CurrentTab] == "Edict";
            editEdict.Disabled = newEdict.Disabled = EdictWorkshop.LoadFailed;
            editQuest.Visible = nextQuest.Visible = false;
            createQuest.Visible = pages[tabs.CurrentTab] == "Quest";
            createQuest.Disabled = editQuest.Disabled = nextQuest.Disabled = QuestWorkshop.LoadFailed;
            editChapter.Visible = copyChapter.Visible = false;
            editChoices.Visible = editPolicy.Visible = standalone.Visible = editEvent.Visible = newEvent.Visible = false;
            summary.Visible = jump.Visible = restore.Visible = commit.Visible = note.Visible = false;
            heading.Text = index < 0 ? L("沒有符合的資料", "No matching records") : matches[index].Label;
            if (index < 0) return;
            var record = matches[index];
            editChapter.Visible = copyChapter.Visible = record.Page == "Chapter";
            editChoices.Visible = standalone.Visible = editEvent.Visible = newEvent.Visible = record.Page == "Event";
            editPolicy.Visible = editEvent.Visible || record.Id.StartsWith("rules/event/", StringComparison.Ordinal);
            editChoices.Disabled = editPolicy.Disabled = StoryWorkshop.LoadFailed;
            standalone.Disabled = editEvent.Disabled = newEvent.Disabled = StoryWorkshop.LoadFailed;
            if (record.Page == "Edict" && record.Id != "edict/triggers")
            {
                selectedEdict = record.Id[6..];
                editEdict.Visible = true;
            }
            bool editable = record.Fields.Length > 0 && (selectedEdict == null || !EdictWorkshop.Edited(selectedEdict));
            note.Visible = true;
            note.Text = editable ? L("儲存資料分頁的變更，下次開局生效。對話請另行儲存。", "Save data tabs for new campaigns. Save dialogue separately.")
                : L("唯讀預覽　·　此頁顯示目前已載入的資料。", "Read-only preview of loaded data.");
            if (editChapter.Visible)
            {
                editChapter.Disabled = copyChapter.Disabled = ChapterWorkshop.LoadFailed;
                note.Text = ChapterWorkshop.LoadFailed ? L("無法讀取 chapter-workshop-v1.json，已停用寫入。", "Cannot load chapter-workshop-v1.json. Editing disabled.")
                    : L("可編輯文字與畫面。複製為獨立章節後可改年月及發言君主。", "Edit text and art. Copy for a separate date and speaker.");
            }
            if (editEdict.Visible)
                note.Text = EdictWorkshop.LoadFailed ? L("請檢查 edict-workshop-v1.json。", "Check edict-workshop-v1.json.") :
                    L("修改只套用至日後頒發的詔書。", "Changes apply to future edicts.");
            else if (editEvent.Visible) note.Text = L("新增事件沿用所選事件的對話及效果。分支與對話一併儲存。", "New events copy the selected dialogue and effects. Save dialogue and branch together.");
            else if (record.Page == "Quest")
            {
                selectedQuest = QuestRules.Catalog.FirstOrDefault(q => "quest/" + q.Id == record.Id && QuestWorkshop.General(q));
                editQuest.Visible = nextQuest.Visible = selectedQuest != null;
                if (QuestWorkshop.LoadFailed) note.Text = L("無法讀取 quest-workshop-v1.json，已停用任務寫入。", "Cannot load quest-workshop-v1.json. Editing disabled.");
                else if (selectedQuest != null) note.Text = L("一般任務可自行接取，完成前置任務後解鎖。", "General quests unlock after their prerequisite is completed.");
            }
            else if (editPolicy.Visible) note.Text = L("城市條件與分支須同時成立。修改後請在對話頁儲存。", "City and branch conditions must both pass. Save changes on the dialogue tab.");
            restore.Visible = commit.Visible = editable;
            if (summaries.TryGetValue(record.Id, out var info))
            {
                summary.Visible = true;
                summary.Text = info.Text;
                summary.ScrollToLine(0);
                linkedEvent = info.Event;
                jump.Visible = linkedEvent != null;
            }
            if (!editable) return;
            foreach (var field in record.Fields)
            {
                string key = record.Id + "/" + field.Key;
                int initial = draft.GetValueOrDefault(key, field.Initial);
                LabelOf(grid, zh ? field.Zh : field.En);
                void Edit(int n)
                {
                    if (n == field.Initial) draft.Remove(key);
                    else draft[key] = n;
                    Changed();
                }
                if (field.Policy is { } policy)
                {
                    var picker = Picker(grid, "Data" + field.Key);
                    if (policy == typeof(OfficerTemperament))
                        foreach (var value in Enum.GetValues<OfficerTemperament>()) picker.AddItem(OfficerDecisions.Label(value, zh));
                    else if (policy == typeof(OfficerActionPersonality))
                        foreach (var value in Enum.GetValues<OfficerActionPersonality>()) picker.AddItem(OfficerDecisions.Label(value, zh));
                    else foreach (var value in Enum.GetNames(policy)) picker.AddItem(t.T("policy." + value));
                    picker.Select(Math.Clamp(initial, field.Min, field.Max));
                    picker.ItemSelected += n => Edit((int)n);
                }
                else
                {
                    var spin = Number(grid, "Data" + field.Key, field.Min, field.Max);
                    spin.CustomMinimumSize = new(260, 44);
                    spin.Value = initial;
                    spin.ValueChanged += n => Edit((int)n);
                }
            }
        }
        void Filter()
        {
            string query = search.Text.Trim();
            matches = entries.Where(e => e.Page == pages[tabs.CurrentTab] &&
                (e.Label.Contains(query, StringComparison.OrdinalIgnoreCase) || e.Id.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
            items.Clear();
            countLabel.Text = L($"共 {matches.Length} 項", $"{matches.Length} records");
            foreach (var record in matches)
                items.AddItem((int.TryParse(record.Id.Split('/')[^1], out int id) ? $"{id:000}   " : "") + record.Label);
            if (matches.Length > 0) items.Select(0);
            ShowRecord(matches.Length > 0 ? 0 : -1);
        }
        void OpenEdict(string? id)
        {
            if (id != null)
            {
                string key = "edict/" + id + "/Reply";
                if (draft.GetValueOrDefault(key) != profile.Values.GetValueOrDefault(key))
                {
                    result.Text = L("請先儲存或還原本項回覆期限。", "Save or reset the reply window first.");
                    return;
                }
            }
            shell.Hide();
            ShowEdictForm(panel, world, t, id, profile.Values, saved =>
            {
                shell.Show();
                if (saved == null) return;
                _scenarioPreviewCache.Clear();
                RefreshCatalog();
                search.Clear();
                Filter();
                int i = Array.FindIndex(matches, e => e.Id == "edict/" + saved);
                if (i >= 0) { items.Select(i); items.EnsureCurrentIsVisible(); ShowRecord(i); }
                result.Text = L("詔書設定已儲存。", "Edict settings saved.");
            });
        }
        editEdict.Pressed += () => OpenEdict(selectedEdict);
        newEdict.Pressed += () => OpenEdict(null);
        void OpenQuest(bool create, bool follow)
        {
            shell.Hide();
            ShowQuestForm(panel, world, t, create ? null : selectedQuest, follow ? selectedQuest?.Id : null, id =>
            {
                shell.Show();
                if (id == null) return;
                _scenarioPreviewCache.Clear();
                RefreshCatalog();
                search.Clear();
                Filter();
                int i = Array.FindIndex(matches, e => e.Id == "quest/" + id);
                if (i >= 0) { items.Select(i); items.EnsureCurrentIsVisible(); ShowRecord(i); }
                result.Text = L("任務設定已儲存。", "Quest settings saved.");
            });
        }
        editQuest.Pressed += () => OpenQuest(false, false);
        createQuest.Pressed += () => OpenQuest(true, false);
        nextQuest.Pressed += () => OpenQuest(true, true);
        void OpenChapter(bool asCopy)
        {
            int selected = items.GetSelectedItems().FirstOrDefault(-1);
            if (selected < 0) return;
            var original = StoryRules.Chapters.Single(c => "chapter/" + c.Id == matches[selected].Id);
            string id = asCopy ? "chapter_" + Guid.NewGuid().ToString("N") : original.Id;
            string key = "chapter." + original.Id;
            bool custom = !StoryRules.Originals.Any(c => c.Id == id);
            var prior = ChapterWorkshop.Find(id);
            shell.Hide();
            var form = Add(panel, new VBoxContainer { Name = "ChapterForm" });
            form.AddThemeConstantOverride("separation", 16);
            var bar = Row(form);
            LabelOf(bar, asCopy ? L("新增獨立章節", "New chapter") : L("編輯章節", "Edit chapter"), 25);
            var name = Add(bar, new LineEdit { Name = "ChapterTitle", MaxLength = 50,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Text = (asCopy ? L("副本 · ", "Copy · ") : "") + t.T(key) });
            var preview = Action(bar, "ChapterPreview", L("預覽章節", "Preview"));
            var directChapter = Action(bar, "ChapterPerformance", L("段落演出", "Script"));
            var back = Action(bar, "ChapterBack", L("返回章節", "Back"));
            var bodyRow = Row(form);
            bodyRow.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            VBoxContainer Pane()
            {
                var pane = Add(bodyRow, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
                pane.AddThemeConstantOverride("separation", 12);
                return pane;
            }
            var art = Pane();
            var script = Pane();
            var picture = Add(art, new TextureRect { Name = "ChapterPicture", CustomMinimumSize = new(0, 240),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill });
            OptionButton ArtChoice(string caption, string control, OptionButton sourcePicker, int index)
            {
                var line = Row(art);
                LabelOf(line, caption);
                var picker = Picker(line, control);
                for (int n = 0; n < sourcePicker.ItemCount; n++) picker.AddItem(sourcePicker.GetItemText(n));
                picker.Select(index);
                return picker;
            }
            var illustration = ArtChoice(L("旁白插畫", "Opening CG"), "ChapterCG", cg, original.Illustration);
            var backdrop = ArtChoice(L("對話背景", "Backdrop"), "ChapterBackground", bg, (int)original.Background);
            void ShowArt(bool opening) => picture.Texture = GD.Load<Texture2D>(opening && illustration.Selected > 0
                ? StoryDialogue.Illustrations[illustration.Selected - 1] : StoryDialogue.BackgroundPath((StoryDialogue.Background)backdrop.Selected));
            illustration.ItemSelected += _ => ShowArt(true);
            backdrop.ItemSelected += _ => ShowArt(false);
            ShowArt(true);
            var chapterMusic = Music(art, "ChapterBgm");
            FillTracks(chapterMusic, StoryDialogue.ChapterBgm(original.Id));
            var timing = Row(art);
            LabelOf(timing, L("觸發年份", "Year"));
            var y = Number(timing, "ChapterYear", 1, 999);
            LabelOf(timing, L("月份", "Month"));
            var m = Number(timing, "ChapterMonth", 1, 12);
            y.Value = original.Year;
            m.Value = original.Month;
            y.Editable = m.Editable = custom;
            var who = Row(art);
            LabelOf(who, L("發言君主", "Speaker"));
            var speaker = Picker(who, "ChapterSpeaker");
            foreach (var f in raw.Factions)
                if (raw.GetOfficer(f.RulerOfficerId) is { } officer)
                    speaker.AddItem(t.GetOfficerName(officer), f.Id);
            speaker.Select(speaker.GetItemIndex(original.Faction));
            speaker.Disabled = !custom;
            if (!custom && raw.GetOfficer(original.Speaker) is { } fixedSpeaker) speaker.Text = t.GetOfficerName(fixedSpeaker);
            var rules = pack.Rules;
            var info = LabelOf(art, custom
                ? L($"最早 {rules.FirstCopyYear}.{rules.FirstCopyMonth:00}。君主須在位且持有城池。獨立章節不繼承事件或任務。",
                    $"From {rules.FirstCopyYear}.{rules.FirstCopyMonth:00}. Ruler must reign and hold land. No events or missions are copied.")
                : L("保留資料包的日期、君主、事件及任務關聯。", "Pack timing, ruler and links are preserved."));
            info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            LabelOf(script, L("每行一幕，依序播放。每欄最多 8 行，每行 220 字。", "One line per slide. Up to 8 lines per field, 220 characters each."), 16);
            TextEdit Lines(string caption, string control, string suffix)
            {
                var row = Row(script);
                LabelOf(row, caption, 21).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                var counter = LabelOf(row, "", 16);
                var field = Add(script, new TextEdit { Name = control, Text = t.T(key + suffix),
                    WrapMode = TextEdit.LineWrappingMode.Boundary, SizeFlagsVertical = Control.SizeFlags.ExpandFill });
                void Count()
                {
                    var lines = field.Text.Split('\n');
                    counter.Text = L($"{lines.Length} 行　最長 {lines.Max(s => s.Length)} 字", $"{lines.Length} lines    longest {lines.Max(s => s.Length)}");
                    counter.AddThemeColorOverride("font_color", new Color(ChapterWorkshop.ValidLines(field.Text) ? "c6bea9" : "ff907a"));
                }
                field.TextChanged += Count;
                field.TextSet += Count;
                Count();
                return field;
            }
            var narration = Lines(L("旁白", "Narration"), "ChapterIntro", ".intro");
            var speech = Lines(L("君主台詞", "Ruler dialogue"), "ChapterSpeech", ".speech");
            var performance = StoryDialogue.ChapterPerformance(original.Id);
            void UpdateChapterScript()
            {
                int count = performance?.Lines.Length ?? 0;
                directChapter.Text = L("段落演出", "Script") + (count == 0 ? "" : $" ({count})");
                narration.Editable = speech.Editable = count == 0;
            }
            UpdateChapterScript();
            var controls = Row(form);
            var message = LabelOf(controls, L("預覽不會寫入檔案。", "Preview does not save."));
            directChapter.Pressed += () =>
            {
                form.Hide();
                var fallback = narration.Text.Split('\n').Select(s => new StoryCue(s))
                    .Concat(speech.Text.Split('\n').Select(s => new StoryCue(s, StoryRole.Ruler))).ToArray();
                ShowPerformance(panel, raw, t, true, backdrop, illustration, null, performance, fallback,
                    id, (int)y.Value * 12 + (int)m.Value, [],
                    p => { performance = p; UpdateChapterScript(); }, form.Show, p => Submit(false, p));
            };
            message.Name = "ChapterStatus";
            message.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            message.ClipText = true;
            var remove = Action(controls, "ChapterReset", custom ? L("刪除章節", "Delete chapter") : L("還原資料包", "Restore"));
            remove.Visible = prior != null;
            if (custom && (StoryWorkshop.LoadFailed || StoryEventRules.Events.Any(e => StoryLinks.Chapter(e.Key.EventId) == id)))
            {
                remove.Disabled = true;
                remove.TooltipText = L("請先解除關聯事件。", "Unlink events before deleting.");
            }
            var write = Action(controls, "ChapterSave", L("儲存章節", "Save chapter"));
            object State() => (name.Text, narration.Text, speech.Text, y.Value, m.Value, speaker.Selected, illustration.Selected, backdrop.Selected, Track(chapterMusic), performance);
            object initial = State();
            void Finish(bool refresh)
            {
                form.Hide();
                form.QueueFree();
                shell.Show();
                if (!refresh) return;
                RefreshCatalog();
                search.Clear();
                Filter();
                int next = Array.FindIndex(matches, entry => entry.Id == "chapter/" + id);
                if (next >= 0) { items.Select(next); items.EnsureCurrentIsVisible(); ShowRecord(next); }
                result.Text = L("已更新章節。", "Chapter updated.");
            }
            void Confirm(string question, System.Action action)
            {
                discard.Title = L("章節編輯", "Chapter editor");
                discard.OkButtonText = L("確認", "Confirm");
                discard.DialogText = question;
                afterDiscard = action;
                discard.PopupCentered();
            }
            back.Pressed += () =>
            {
                if (!asCopy && initial.Equals(State())) Finish(false);
                else Confirm(L("放棄未儲存的章節修改？", "Discard unsaved chapter edits?"), () => Finish(false));
            };
            void Persist(ChapterWorkshop.Edit? value)
            {
                try { ChapterWorkshop.Save(id, value); }
                catch (Exception ex)
                {
                    GD.PushWarning(ex.Message);
                    message.Text = L("無法儲存，請檢查章節資料或檔案權限。", "Save failed. Check chapter data and file access.");
                    return;
                }
                Finish(true);
            }
            remove.Pressed += () => Confirm(custom ? L("刪除此獨立章節？", "Delete this chapter?") :
                L("還原此章節的所有語言及畫面？", "Restore art and all languages?"), () => Persist(null));
            void Submit(bool persist, StoryPerformance? draft = null)
            {
                var words = new ChapterWorkshop.Words(name.Text.Trim(), narration.Text.Trim(), speech.Text.Trim());
                if (words.Title.Length == 0 || !ChapterWorkshop.ValidLines(words.Intro) || !ChapterWorkshop.ValidLines(words.Speech))
                {
                    message.Text = L("請填寫標題及台詞，勿留空行或超過字數。", "Check title, empty lines and length.");
                    return;
                }
                var chapter = original with { Id = id, Illustration = illustration.Selected, Background = (StoryDialogue.Background)backdrop.Selected };
                if (custom)
                {
                    if (raw.GetFaction(speaker.GetSelectedId()) is not { } owner ||
                        y.Value * 12 + m.Value < rules.FirstCopyYear * 12 + rules.FirstCopyMonth)
                    {
                        message.Text = L("請確認最早年月及發言君主。", "Check earliest date and speaker.");
                        return;
                    }
                    chapter = chapter with { Year = (int)y.Value, Month = (int)m.Value, Faction = owner.Id,
                        Speaker = owner.RulerOfficerId, RequireLandOf = 0 };
                }
                if (raw.GetOfficer(chapter.Speaker) == null) { message.Text = L("找不到君主。", "Unknown ruler."); return; }
                if (persist)
                    Persist(new(chapter, zh ? words : prior?.Zh, zh ? prior?.En : words, Track(chapterMusic), performance));
                else
                {
                    var scene = StoryDialogue.ChapterScene(raw, chapter, t, words.Intro, words.Speech) with { Bgm = Track(chapterMusic) };
                    scene = (draft ?? performance)?.Render(scene, raw, t) ?? scene;
                    panel.Hide();
                    Add(_root, new StoryStage()).Present(scene, t, words.Title, BuildOfficerPortraitTexture, panel.Show, decision: false, replay: true);
                }
            }
            preview.Pressed += () => Submit(false);
            write.Pressed += () => Submit(true);
        }
        editChapter.Pressed += () => OpenChapter(false);
        graph.Pressed += () =>
        {
            string start = "event/" + current.Id;
            if (tabs.CurrentTab != 0 && items.GetSelectedItems() is [var index] && index < matches.Length)
            {
                var key = matches[index].Id;
                if (key.StartsWith("rules/event/", StringComparison.Ordinal)) start = key[6..];
                else if (matches[index].Page is "Event" or "Chapter" or "Quest" or "Edict") start = key;
            }
            shell.Hide();
            void ReturnFromGraph(bool changed)
            {
                shell.Show();
                if (!changed) return;
                // The previous selection can refer to a workshop event removed during a reload.
                Select(StoryEventRules.Events.Any(e => e.Key.EventId == current.Id) ? current.Id : current.Template);
                RefreshCatalog();
                if (tabs.CurrentTab == 0) return;
                Filter();
                int index = Array.FindIndex(matches, item => item.Id == start || item.Id == "rules/" + start);
                if (index >= 0) { items.Select(index); items.EnsureCurrentIsVisible(); ShowRecord(index); }
            }
            ShowStoryGraph(panel, world, t, start, dataDirty || !savedStory.Equals(Snapshot()), ReturnFromGraph, key =>
            {
                if (key.StartsWith("story/", StringComparison.Ordinal))
                {
                    string id = key[6..];
                    if (current.Id == id) tabs.CurrentTab = 0;
                    else LeaveStory(() => { Select(id); tabs.CurrentTab = 0; });
                    return;
                }
                RefreshCatalog();
                var entry = entries.FirstOrDefault(e => e.Id == key);
                if (entry == null) return;
                int page = Array.IndexOf(pages, entry.Page);
                if (tabs.CurrentTab != page) tabs.CurrentTab = page;
                else { search.Clear(); Filter(); }
                int i = Array.FindIndex(matches, item => item.Id == key);
                if (i < 0) return;
                items.Select(i);
                items.EnsureCurrentIsVisible();
                ShowRecord(i);
            });
        };
        copyChapter.Pressed += () => OpenChapter(true);
        items.ItemSelected += i => ShowRecord((int)i);
        search.TextChanged += _ => Filter();
        tabs.TabChanged += tab =>
        {
            tabs.SetTabTitle(0, L("劇情與對話", "Dialogue") +
                (tab != 0 && !savedStory.Equals(Snapshot()) ? " *" : ""));
            box.Visible = tab == 0;
            data.Visible = tab != 0;
            if (tab == 0) return;
            RefreshCatalog();
            search.Clear();
            Filter();
        };
        restore.Pressed += () =>
        {
            int i = items.GetSelectedItems().FirstOrDefault(-1);
            if (i < 0) return;
            foreach (var field in matches[i].Fields) draft.Remove(matches[i].Id + "/" + field.Key);
            ShowRecord(i);
            Changed();
        };
        commit.Pressed += () =>
        {
            var previous = profile.Values;
            profile.Values = new(draft);
            if (!profile.Save())
            {
                profile.Values = previous;
                result.Text = L("儲存失敗，請檢查資料夾權限。", "Save failed. Check folder permissions.");
                return;
            }
            _scenarioPreviewCache.Clear();
            Changed();
            result.Text = L("已儲存。下次開局生效。", "Saved for new campaigns.");
        };
        Changed();
        ruler.Pressed += () =>
        {
            _selectedScenarioPath = EditorPath;
            PopulateLordList(_selectedScenarioPath);
            SetVisibleScreen(MenuScreen.Lord);
            panel.Hide();
            menu.Show();
            _returnToWorkshop = () => { menu.Hide(); panel.Show(); };
            _rulerWorkshop = profile;
            OpenCustomRuler();
            _lordConfirmButton!.Text = L("儲存範本", "Save preset");
            _lordBackButton!.Text = L("返回編輯器", "Back to editor");
        };
    }
}
