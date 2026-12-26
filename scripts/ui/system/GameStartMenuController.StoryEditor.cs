using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private void OpenStoryEditor()
    {
        if (_localization is not { } t || _root == null || _scenarioEntries.Count == 0 ||
            LoadScenarioPreview(_scenarioEntries[0].Path) is not { } world) return;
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
        static T Add<T>(Control parent, T widget) where T : Control
        {
            parent.AddChild(widget);
            return widget;
        }
        static HBoxContainer Row(Control parent)
        {
            var row = Add(parent, new HBoxContainer());
            row.AddThemeConstantOverride("separation", 12);
            return row;
        }
        static Label LabelOf(Control parent, string value, int size = 18)
        {
            var label = Add(parent, new Label { Text = value });
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color("e7cb93"));
            return label;
        }
        static Button Action(Control parent, string name, string caption)
        {
            var button = Add(parent, new Button { Name = name, Text = caption, CustomMinimumSize = new(145, 46) });
            ApplyButtonTheme(button);
            return button;
        }
        static OptionButton Picker(Control parent, string name) => Add(parent, new OptionButton
        {
            Name = name, FitToLongestItem = false, ClipText = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new(140, 40)
        });
        static SpinBox Number(Control parent, string name, int min, int max) =>
            Add(parent, new SpinBox { Name = name, MinValue = min, MaxValue = max, CustomMinimumSize = new(103, 40) });
        var shell = Add(panel, new VBoxContainer());
        shell.AddThemeConstantOverride("separation", 14);
        var nav = Row(shell);
        LabelOf(nav, L("遊戲編輯器", "Game Editor"), 25);
        var tabs = Add(nav, new TabBar { Name = "EditorTabs", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        string[] pages = { "Story", "Scenario", "City", "Faction", "Officer", "Quest", "Edict" };
        foreach (string caption in zh ? new[] { "劇情與對話", "劇本", "城池", "勢力", "武將", "任務", "詔書" }
                 : new[] { "Story & dialogue", "Scenario", "Cities", "Factions", "Officers", "Quests", "Edicts" })
            tabs.AddTab(caption);
        tabs.AddThemeFontSizeOverride("font_size", 20);
        var ruler = Action(nav, "EditorRuler", L("君主與家族", "Ruler & family"));
        var close = Action(nav, "EditorClose", L("返回主選單", "Back to menu"));
        var box = Add(shell, new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        box.AddThemeConstantOverride("separation", 14);
        var top = Row(box);
        LabelOf(top, GetStoryDisplayName(world), 22);
        var filter = Add(top, new LineEdit { Name = "StorySearch", ClearButtonEnabled = true,
            PlaceholderText = L("搜尋事件或城市", "Find event or city"), CustomMinimumSize = new(220, 40) });
        var list = Picker(top, "EditEvent");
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
        var image = Add(left, new TextureRect { Name = "StoryPreview", CustomMinimumSize = new(0, 225),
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
        foreach (string name in (zh ? "漢朝宮廷|議事廳|軍營大帳|城池街道|城牆城門|鄉村農田|山林道路|戰場平原|夜間軍營|黃巾軍祭壇|監獄|寢室病榻" :
            "Palace|Council|Tent|Street|Gate|Farmland|Mountain road|Battlefield|Camp|Altar|Prison|Bedchamber").Split('|'))
            bg.AddItem(name);
        void Preview(bool intro) => image.Texture = GD.Load<Texture2D>(intro && cg.Selected > 0 ?
            StoryDialogue.Illustrations[cg.Selected - 1] : StoryDialogue.BackgroundPath((StoryDialogue.Background)bg.Selected));
        cg.ItemSelected += _ => Preview(true);
        bg.ItemSelected += _ => Preview(false);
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
        var body = Field(L("決策說明    {0} 君主   {1} 城市   {2} 庫存", "Decision    {0} ruler   {1} city   {2} stock"), 300);
        body.Name = "EditBody";
        var bottom = Row(box);
        var status = LabelOf(bottom, "");
        status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        status.ClipText = true;
        var reset = Action(bottom, "EditorReset", "");
        var save = Action(bottom, "EditorSave", L("儲存並套用", "Save & apply"));
        var current = StoryWorkshop.Default(StoryEventRules.Originals[0].Key);
        bool confirm = false;
        object Snapshot() => (current.Id, title.Text, intro.Text, report.Text, reply.Text, body.Text, accept.Text,
            year.Value, month.Value, faction.Selected, city.Selected, target.Value, cg.Selected, bg.Selected);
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
        void LeaveStory(System.Action next)
        {
            if (savedStory.Equals(Snapshot())) { next(); return; }
            afterDiscard = next;
            discard.PopupCentered();
        }
        close.Pressed += () => LeaveStory(() => { panel.QueueFree(); menu.Show(); });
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
        void Select(string id)
        {
            var key = StoryEventRules.Events.Single(d => d.Key.EventId == id).Key;
            current = StoryWorkshop.Find(id) ?? StoryWorkshop.Default(key);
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
            Preview(true);
            year.Value = key.Year;
            month.Value = key.Month;
            faction.Select(faction.GetItemIndex(key.FactionId));
            city.Select(city.GetItemIndex(key.CityId));
            year.Editable = month.Editable = custom;
            faction.Disabled = city.Disabled = !custom;
            target.Value = current.Target;
            var task = StoryLinks.Tasks(id).FirstOrDefault();
            target.Visible = task != null;
            metric.Text = task == null ? L("此事件沒有後續任務", "No attached task") :
                task.Metric == "farm" ? L("任務目標　農業增加", "Target   Agriculture +") :
                L("任務目標　城防增加", "Target   Defense +");
            var effect = StoryEventRules.Events.Single(d => d.Key.EventId == id).Effect;
            hint.Text = t.Format("story." + id + ".effect", effect.Food + effect.Gold, effect.Loyalty + effect.Defense)
                + "\n" + (custom ? L("獨立事件。指定君主須在位並控制該城。", "Standalone. The original ruler must control this city.") :
                L("原版事件保留觸發條件。複製後可改時間、勢力及城市。", "Copy to change date, faction and city."));
            reset.Text = custom ? L("刪除副本", "Delete copy") : L("還原原版", "Restore");
            confirm = false;
            reset.Disabled = StoryWorkshop.Find(id) == null || StoryWorkshop.LoadFailed;
            duplicate.Disabled = save.Disabled = StoryWorkshop.LoadFailed;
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
                    Illustration = cg.Selected, Target = (int)target.Value, Zh = zh ? copy : current.Zh, En = zh ? current.En : copy };
                StoryWorkshop.Save(current.Id, remove ? null : edit, t);
                Select(remove ? current.Template : current.Id);
                status.Text = L("已儲存。建議以新遊戲體驗修改後的劇情。", "Saved. Start a new game for consistent results.");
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
        play.Pressed += () =>
        {
            var template = StoryEventRules.Originals.Single(d => d.Key.EventId == current.Template).Key;
            if (world.GetFaction(faction.GetSelectedId()) is not { } ownerFaction ||
                StoryDialogue.Build(world, template with { FactionId = ownerFaction.Id,
                    RulerId = ownerFaction.RulerOfficerId, CityId = city.GetSelectedId() }, t) is not { } scene)
            {
                status.Text = L("請確認勢力、君主和城市。", "Check the selected faction, ruler and city.");
                return;
            }
            string[] lines = { intro.Text, report.Text, reply.Text };
            var preview = scene with { Picture = (StoryDialogue.Background)bg.Selected, Illustration = cg.Selected,
                Lines = scene.Lines.Select((line, i) => line with { Text = lines[i].Trim().ReplaceLineEndings(" ") }).ToArray() };
            panel.Hide();
            var stage = Add(_root, new StoryStage());
            stage.Present(preview, t, title.Text, BuildOfficerPortraitTexture, panel.Show, decision: false, replay: true);
        };
        duplicate.Pressed += () =>
        {
            current = current with { Id = "custom_" + Guid.NewGuid().ToString("N"), Zh = null, En = null };
            year.Editable = month.Editable = true;
            faction.Disabled = city.Disabled = false;
            duplicate.Disabled = reset.Disabled = true;
            list.Select(-1);
            title.Text = L("副本 · ", "Copy · ") + title.Text;
            var rules = StoryContent.Current.Rules;
            hint.Text = L($"新事件不繼承分支。自 {rules.FirstCopyYear} 年 {rules.FirstCopyMonth} 月起，指定君主須在位並控制該城。",
                $"Standalone from {rules.FirstCopyYear}-{rules.FirstCopyMonth:00}. Ruler must control this city.");
            status.Text = L("新事件尚未儲存。", "Unsaved new event.");
        };
        save.Pressed += () => Store(false);
        reset.Pressed += () =>
        {
            if (confirm) Store(true);
            else { confirm = true; reset.Text = L("再次點擊確認", "Confirm"); }
        };
        Select(StoryEventRules.Originals[0].Key.EventId);

        var raw = _worldRepository!.LoadScenario(_scenarioEntries[0].Path, SelectedMode, applyWorkshop: false);
        var profile = ScenarioWorkshop.Read();
        if (raw == null || profile == null)
        {
            ruler.Disabled = true;
            for (int i = 1; i < pages.Length; i++) tabs.SetTabDisabled(i, true);
            LabelOf(shell, L("資料檔無法讀取，請檢查 yellow-turban-workshop-v1.json。", "Cannot read yellow-turban-workshop-v1.json."));
            return;
        }
        var entries = ScenarioWorkshop.Entries(raw, t).ToArray();
        var data = Row(shell);
        data.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        data.Hide();
        var sidebar = Add(data, new VBoxContainer { CustomMinimumSize = new(340, 0) });
        var search = Add(sidebar, new LineEdit { Name = "EditorSearch", PlaceholderText = L("搜尋名稱或編號", "Search name or ID") });
        var items = Add(sidebar, new ItemList { Name = "EditorRecords", SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        items.AddThemeFontSizeOverride("font_size", 19);
        var details = Add(data, new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        details.AddThemeConstantOverride("separation", 20);
        var heading = LabelOf(details, "", 26);
        var note = LabelOf(details, L("編輯黃巾之亂的開局資料。儲存後只套用至新遊戲。", "Starting data for Yellow Turbans. Changes apply to new campaigns only."));
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var grid = Add(details, new GridContainer { Columns = 2 });
        grid.AddThemeConstantOverride("h_separation", 24);
        grid.AddThemeConstantOverride("v_separation", 10);
        var footer = Row(details);
        var commit = Action(footer, "DataSave", L("儲存所有變更", "Save changes"));
        var restore = Action(footer, "DataRestore", L("還原此項", "Reset record"));
        var result = LabelOf(details, "");
        var draft = new Dictionary<string, int>(profile.Values);
        ScenarioWorkshop.Entry[] matches = Array.Empty<ScenarioWorkshop.Entry>();
        void Changed()
        {
            bool dirty = draft.Count != profile.Values.Count || draft.Any(p => !profile.Values.TryGetValue(p.Key, out int v) || v != p.Value);
            commit.Disabled = !dirty;
            result.Text = dirty ? L("尚未儲存。可切換分類，返回主選單前請儲存。", "Unsaved changes. Save before returning to the menu.") : "";
        }
        void ShowRecord(int index)
        {
            foreach (Node child in grid.GetChildren()) { grid.RemoveChild(child); child.QueueFree(); }
            restore.Disabled = index < 0;
            heading.Text = index < 0 ? L("沒有符合的資料", "No matching records") : matches[index].Label;
            if (index < 0) return;
            var record = matches[index];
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
                    foreach (var value in Enum.GetNames(policy)) picker.AddItem(t.T("policy." + value));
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
            foreach (var record in matches)
                items.AddItem((int.TryParse(record.Id.Split('/')[^1], out int id) ? $"{id:000}   " : "") + record.Label);
            if (matches.Length > 0) items.Select(0);
            ShowRecord(matches.Length > 0 ? 0 : -1);
        }
        items.ItemSelected += i => ShowRecord((int)i);
        search.TextChanged += _ => Filter();
        tabs.TabChanged += tab =>
        {
            box.Visible = tab == 0;
            data.Visible = tab != 0;
            if (tab == 0) return;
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
            _selectedScenarioPath = _scenarioEntries[0].Path;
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
