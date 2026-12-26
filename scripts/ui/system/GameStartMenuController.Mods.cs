using System;
using System.IO;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowMods(Control panel, WorldState world, LocalizationService t, bool dirty, System.Action back)
    {
        bool zh = t.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var form = Add(panel, new VBoxContainer { Name = "ModManager" });
        form.AddThemeConstantOverride("separation", 16);
        var header = Row(form);
        LabelOf(header, L("劇情 MOD 管理", "Story mods"), 26).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var close = Action(header, "ModsBack", L("返回編輯器", "Back to editor"));
        close.Pressed += () => { form.Hide(); form.QueueFree(); back(); };
        var current = LabelOf(form, "", 20);
        current.Name = "ModsCurrent";
        current.ClipText = true;
        LabelOf(form, L("一次啟用一個資料包，重新啟動遊戲後生效。停用後恢復本機設定，包括原有的 mods/story.json。",
            "One mod at a time. Restart to switch. Disabling restores local settings, including any legacy mods/story.json."))
            .AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Add(form, new HSeparator());
        var exportRow = Row(form);
        LabelOf(exportRow, L("匯出目前內容", "Export current settings"), 20);
        var name = Add(exportRow, new LineEdit { Name = "ModsName", MaxLength = 60, PlaceholderText = L("輸入資料包名稱", "Mod name"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var export = Action(exportRow, "ModsExport", L("匯出 JSON", "Export JSON"));
        var folder = Action(exportRow, "ModsFolder", L("匯出資料夾", "Open folder"));
        LabelOf(form, dirty ? L("有尚未儲存的修改，請先返回編輯器儲存再匯出。", "Save pending edits in the editor before exporting.") :
            L("包含已儲存的劇情、章節、事件、規則、任務、詔書和開局數值。配樂只保存檔名，不含自創君主、家族及存檔。",
              "Includes saved story, chapters, events, rules, quests, edicts and starting values. Music references only. No personal rulers, families or saves."), 17)
            .AutowrapMode = TextServer.AutowrapMode.WordSmart;
        name.TextChanged += value => export.Disabled = dirty || string.IsNullOrWhiteSpace(value);
        export.Disabled = true;
        Add(form, new HSeparator());
        var row = Row(form);
        LabelOf(row, L("已安裝", "Installed"), 20);
        var list = Picker(row, "ModsList");
        var import = Action(row, "ModsImport", L("匯入 JSON", "Import JSON"));
        var actions = Row(form);
        var verify = Action(actions, "ModsValidate", L("驗證資料", "Validate"));
        var enable = Action(actions, "ModsEnable", L("啟用", "Enable"));
        var disable = Action(actions, "ModsDisable", L("停用 MOD", "Disable mods"));
        var info = Add(form, new RichTextLabel { Name = "ModsInfo", SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        info.AddThemeFontSizeOverride("normal_font_size", 20);
        info.AddThemeConstantOverride("line_separation", 7);
        var items = Array.Empty<StoryMods.Item>();
        void Run(System.Action action)
        {
            try { action(); }
            catch (Exception ex) { info.Text = L("操作失敗，請檢查資料及檔案權限。", "Operation failed. Check file contents and access.") + "\n" + ex.Message; }
        }
        string Display(string id) => id == "" ? L("本機設定", "Local settings") :
            (items.FirstOrDefault(m => m.Id == id)?.Name ?? "?") + " · " + id[..6];
        void Refresh(string selected)
        {
            items = StoryMods.Items();
            list.Clear();
            foreach (var m in items) list.AddItem(Display(m.Id));
            if (items.Length == 0) list.AddItem(L("尚未安裝 MOD", "No mods installed"));
            list.Select(Math.Max(0, Array.FindIndex(items, m => m.Id == selected)));
            list.Disabled = enable.Disabled = verify.Disabled = items.Length == 0;
            disable.Disabled = StoryMods.Next == "" && StoryMods.Error == "";
            current.Text = L("目前使用　", "Active    ") + Display(StoryMods.Active) +
                L("　　　　下次啟動　", "          Next launch    ") + Display(StoryMods.Next);
        }
        void Describe()
        {
            var b = StoryMods.Check(items[list.Selected], t, world);
            info.Text = L("驗證通過　", "Validated    ") + b.Name + "\n" + b.Story.Scenario + "   v" + b.Story.Version +
                L($"\n基礎資料　章節 {b.Story.Chapters.Length}　事件 {b.Story.Events.Length}　任務 {b.Story.Quests.Length}",
                  $"\nBase    Chapters {b.Story.Chapters.Length}    Events {b.Story.Events.Length}    Quests {b.Story.Quests.Length}") +
                L($"\n編輯項目　章節 {b.Chapters.Length}　事件及規則 {b.Events.Length}　任務 {b.Quests.Length}　詔書 {b.Edicts.Length}　開局數值 {b.Settings.Count}",
                  $"\nEdits    Chapters {b.Chapters.Length}    Events and rules {b.Events.Length}    Quests {b.Quests.Length}    Edicts {b.Edicts.Length}    Settings {b.Settings.Count}");
        }
        list.ItemSelected += _ => Run(Describe);
        verify.Pressed += () => Run(Describe);
        void Switch(StoryMods.Item? item)
        {
            StoryMods.Select(item, t, world);
            Refresh(item?.Id ?? "");
            info.Text = L("已儲存選擇。下次啟動使用　", "Saved. Next launch    ") + Display(StoryMods.Next);
        }
        enable.Pressed += () => Run(() => Switch(items[list.Selected]));
        disable.Pressed += () => Run(() => Switch(null));
        export.Pressed += () => Run(() => info.Text = L("已匯出　", "Exported    ") + StoryMods.Export(name.Text, t, world));
        folder.Pressed += () => Run(() =>
        {
            Directory.CreateDirectory(StoryMods.Exports);
            if (OS.ShellOpen(StoryMods.Exports) != Godot.Error.Ok) info.Text = StoryMods.Exports;
        });
        var pick = new FileDialog { Name = "ModsFile", Title = L("選擇 MOD 或 story.json", "Choose a mod or story.json"),
            Access = FileDialog.AccessEnum.Filesystem, FileMode = FileDialog.FileModeEnum.OpenFile,
            Filters = new[] { "*.json ; JSON" } };
        form.AddChild(pick);
        import.Pressed += () => Run(() =>
        {
            Directory.CreateDirectory(StoryMods.Exports);
            pick.CurrentDir = StoryMods.Exports;
            pick.PopupCenteredRatio(0.8f);
        });
        pick.FileSelected += path => Run(() =>
        {
            var item = StoryMods.Import(path, t, world);
            Refresh(item.Id);
            Describe();
            info.Text = L("已匯入，尚未啟用。\n", "Imported, inactive.\n") + info.Text;
        });
        Run(() =>
        {
            Refresh(StoryMods.Next);
            if (StoryMods.Error != "") info.Text = L("載入失敗，已恢復本機設定。", "Using local settings after a load error.") + "\n" + StoryMods.Error;
            else if (items.Length > 0) Describe();
            else info.Text = L("可匯入編輯器匯出的 JSON 或完整 story.json，檔案上限 8 MiB。", "Import an exported JSON bundle or a full story.json, up to 8 MiB.");
        });
    }
}
