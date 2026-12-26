using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowEventGroup(Control panel, bool zh, string id, int faction, StoryGroup? initial,
        System.Action<StoryGroup> save, System.Action back)
    {
        string L(string a, string b) => zh ? a : b;
        var seed = initial ?? new StoryGroup();
        var form = Add(panel, new VBoxContainer { Name = "GroupForm" });
        form.AddThemeConstantOverride("separation", 18);
        var header = Row(form);
        LabelOf(header, L("事件群組與優先權", "Event groups and priority"), 25).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var reset = Action(header, "GroupReset", L("清除設定", "Clear"));
        var cancel = Action(header, "GroupCancel", L("取消", "Cancel"));
        var apply = Action(header, "GroupApply", L("套用至分支", "Apply to branch"));
        HBoxContainer Field(string label)
        {
            var row = Row(form);
            LabelOf(row, label, 20).CustomMinimumSize = new(220, 0);
            return row;
        }
        var line = Field(L("群組代號", "Group ID"));
        var name = Add(line, new LineEdit { Name = "GroupId", MaxLength = 32, Text = seed.Id,
            PlaceholderText = L("留空表示不分組", "Blank for no group"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var picker = Picker(line, "GroupPicker");
        picker.AddItem(L("選用現有群組", "Existing groups"));
        foreach (var key in StoryEventRules.Events.Where(d => d.Key.FactionId == faction && d.Group?.Named == true)
            .Select(d => d.Group!.Id).Distinct().OrderBy(k => k))
            picker.AddItem(key);
        SpinBox Setting(string key, string label, int max, int value, string hint)
        {
            var row = Field(label);
            var spin = Number(row, key, 0, max);
            spin.CustomMinimumSize = new(145, 42);
            spin.Value = value;
            LabelOf(row, hint, 17);
            return spin;
        }
        var priority = Setting("GroupPriority", L("優先權", "Priority"), 1000, seed.Priority,
            L("同批候選中數字較大者優先，可單獨設定。", "Higher values go first, even without a group."));
        var limit = Setting("GroupLimit", L("每月上限", "Monthly cap"), 100, seed.MonthlyLimit,
            L("同勢力同組採最小正數。1 表示每月互斥。", "Lowest positive cap per faction and group. 1 allows one per month."));
        var weight = Setting("GroupWeight", L("抽選權重", "Draw weight"), 1000, seed.Weight,
            L("同優先權全為 0 時依資料順序，啟用抽選時 0 視為 1。", "All zero keeps file order. In a weighted tie, zero counts as one."));
        var exclusive = Add(Field(L("整局互斥", "Exclusive")), new CheckBox { Name = "GroupExclusive",
            ButtonPressed = seed.Exclusive });
        Add(form, new HSeparator());
        var preview = LabelOf(form, "", 19);
        preview.Name = "GroupPreview";
        preview.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        StoryGroup Read() => new(name.Text.Trim(), (int)priority.Value, (int)limit.Value, exclusive.ButtonPressed, (int)weight.Value);
        void Update()
        {
            exclusive.Text = exclusive.ButtonPressed
                ? L("已啟用　首次出現後，整局只允許該事件重複。", "On    Only the first event may recur during this campaign.")
                : L("未啟用　點此啟用整局互斥。", "Off    Click to enable campaign exclusivity.");
            var rule = Read();
            apply.Disabled = !rule.Valid();
            if (apply.Disabled)
            {
                preview.Text = L("請填寫群組代號，限中英文字、數字、底線及連字號。", "Enter a group ID using letters, digits, _ or -.");
                return;
            }
            preview.Text = rule.Describe(zh);
            if (!rule.Named) return;
            var members = rule.Members(faction).Where(d => d.Key.EventId != id).Select(d => d.Group!).Append(rule).ToArray();
            int cap = members.Where(g => g.MonthlyLimit > 0).Select(g => g.MonthlyLimit).DefaultIfEmpty().Min();
            preview.Text += "\n" + L("同勢力成員 ", "Faction members ") + members.Length +
                L("    實際每月上限 ", "    Effective monthly cap ") + (cap == 0 ? "∞" : cap.ToString()) +
                (members.Any(g => g.Exclusive) ? L("    整局互斥", "    Exclusive") : "");
        }
        picker.ItemSelected += i => { name.Text = i == 0 ? "" : picker.GetItemText((int)i); Update(); };
        name.TextChanged += _ => Update();
        foreach (var n in new[] { priority, limit, weight }) n.ValueChanged += _ => Update();
        exclusive.Toggled += _ => Update();
        reset.Pressed += () =>
        {
            name.Text = "";
            picker.Select(0);
            priority.Value = limit.Value = weight.Value = 0;
            exclusive.ButtonPressed = false;
            Update();
        };
        void Close() { form.Hide(); form.QueueFree(); back(); }
        cancel.Pressed += Close;
        apply.Pressed += () => { save(Read()); Close(); };
        Update();
    }
}
