using System;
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
        var box = Add(panel, new VBoxContainer());
        box.AddThemeConstantOverride("separation", 14);
        var top = Row(box);
        LabelOf(top, L("劇情編輯器   ／   黃巾之亂", "Story Editor   /   Yellow Turbans"), 26);
        var list = Picker(top, "EditEvent");
        var duplicate = Action(top, "StoryCopy", L("複製為新事件", "Copy as new"));
        var close = Action(top, "EditorClose", L("返回主選單", "Back to menu"));
        close.Pressed += () => { panel.QueueFree(); menu.Show(); };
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
        var year = Number(date, "EditYear", 184, 999);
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
        TextEdit Field(string caption)
        {
            LabelOf(right, caption);
            return Add(right, new TextEdit { WrapMode = TextEdit.LineWrappingMode.Boundary,
                CustomMinimumSize = new(0, 80), SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        }
        var intro = Field(L("旁白", "Narration"));
        var report = Field(L("武將稟報", "Adviser"));
        var reply = Field(L("君主回應", "Ruler"));
        var body = Field(L("決策說明    {0} 君主   {1} 城市   {2} 庫存", "Decision    {0} ruler   {1} city   {2} stock"));
        body.Name = "EditBody";
        var bottom = Row(box);
        var status = LabelOf(bottom, "");
        status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        status.ClipText = true;
        var reset = Action(bottom, "EditorReset", "");
        var save = Action(bottom, "EditorSave", L("儲存並套用", "Save & apply"));
        var current = StoryWorkshop.Default(StoryEventRules.Originals[0].Key);
        bool confirm = false;
        void Select(string id)
        {
            var key = StoryEventRules.Events.Single(d => d.Key.EventId == id).Key;
            current = StoryWorkshop.Find(id) ?? StoryWorkshop.Default(key);
            bool custom = current.Id != current.Template;
            list.Clear();
            foreach (var d in StoryEventRules.Events)
                list.AddItem((d.Key.EventId.StartsWith("custom_") ? "＋ " : "") + t.T("story." + d.Key.EventId));
            list.Select(Array.FindIndex(StoryEventRules.Events, d => d.Key.EventId == id));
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
            var effect = StoryEventRules.Events[list.Selected].Effect;
            hint.Text = t.Format("story." + id + ".effect", effect.Food + effect.Gold, effect.Loyalty + effect.Defense)
                + "\n" + (custom ? L("獨立事件。指定君主須在位並控制該城。", "Standalone. The original ruler must control this city.") :
                L("原版事件保留觸發條件。複製後可改時間、勢力及城市。", "Copy to change date, faction and city."));
            reset.Text = custom ? L("刪除副本", "Delete copy") : L("還原原版", "Restore");
            confirm = false;
            reset.Disabled = StoryWorkshop.Find(id) == null || StoryWorkshop.LoadFailed;
            duplicate.Disabled = save.Disabled = StoryWorkshop.LoadFailed;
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
        list.ItemSelected += i => Select(StoryEventRules.Events[i].Key.EventId);
        duplicate.Pressed += () =>
        {
            current = current with { Id = "custom_" + Guid.NewGuid().ToString("N"), Zh = null, En = null };
            year.Editable = month.Editable = true;
            faction.Disabled = city.Disabled = false;
            duplicate.Disabled = reset.Disabled = true;
            list.Select(-1);
            title.Text = L("副本 · ", "Copy · ") + title.Text;
            hint.Text = L("新事件不繼承分支。自 184 年 2 月起，指定君主須在位並控制該城。", "Standalone from Feb 184. Ruler must control this city.");
            status.Text = L("新事件尚未儲存。", "Unsaved new event.");
        };
        save.Pressed += () => Store(false);
        reset.Pressed += () =>
        {
            if (confirm) Store(true);
            else { confirm = true; reset.Text = L("再次點擊確認", "Confirm"); }
        };
        Select(StoryEventRules.Originals[0].Key.EventId);
    }
}
