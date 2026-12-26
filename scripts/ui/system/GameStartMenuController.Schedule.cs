using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowEventSchedule(Control panel, bool zh, int start, StorySchedule? initial,
        System.Action<StorySchedule> save, System.Action back)
    {
        string L(string a, string b) => zh ? a : b;
        var seed = initial ?? new StorySchedule();
        var form = Add(panel, new VBoxContainer { Name = "ScheduleForm" });
        form.AddThemeConstantOverride("separation", 18);
        var header = Row(form);
        LabelOf(header, L("動態觸發、延遲及重複", "Event scheduling"), 25).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var reset = Action(header, "ScheduleReset", L("固定單次", "Fixed once"));
        var cancel = Action(header, "ScheduleCancel", L("取消", "Cancel"));
        var apply = Action(header, "ScheduleApply", L("套用至分支", "Apply to branch"));
        var mode = Row(form);
        LabelOf(mode, L("起始年月　", "Start    ") + StorySchedule.Stamp(start), 20);
        var trigger = Picker(mode, "ScheduleMode");
        trigger.AddItem(L("固定年月　只在起始月檢查首次條件", "Fixed    Check first trigger in the start month only"));
        trigger.AddItem(L("動態觸發　從起始月起等待條件成立", "Dynamic    Wait for conditions from the start month"));
        trigger.Select(seed.Dynamic ? 1 : 0);
        SpinBox Field(string name, string title, int current, int max, string hint)
        {
            var row = Row(form);
            LabelOf(row, title, 20).CustomMinimumSize = new(245, 0);
            var n = Number(row, name, 0, max);
            n.Value = current;
            n.CustomMinimumSize = new(140, 42);
            LabelOf(row, hint, 17);
            return n;
        }
        var delay = Field("ScheduleDelay", L("首次延遲（月）", "Initial delay (mo)"), seed.Delay, 1200,
            L("0 表示即時。等待期間條件須持續符合。", "0 is immediate. Conditions must stay true during the delay."));
        var interval = Field("ScheduleInterval", L("重複間隔（月）", "Interval (mo)"), seed.Interval, 1200,
            L("0 表示只觸發一次。從上次實際出現的月份起算。", "0 means once. Count from the previous occurrence."));
        var limit = Field("ScheduleLimit", L("最多觸發次數", "Maximum occurrences"), seed.Limit, 1000,
            L("包含首次。啟用重複時，0 表示不限次數。", "Includes the first event. 0 means unlimited when repeating."));
        var window = Field("ScheduleWindow", L("有效期（月）", "Window (mo)"), seed.Window, 1200,
            L("包含起始月。0 表示沒有截止月份。", "Includes the start month. 0 means no end date."));
        Add(form, new HSeparator());
        var preview = LabelOf(form, "", 20);
        preview.Name = "SchedulePreview";
        preview.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var note = LabelOf(form, L("每次出現均獨立結算，包含拒絕及逾期。已啟動的同一任務不會重發。前置事件採用最近一次已作出的決策。",
            "Each occurrence counts, including refusals and expiry. A quest starts only once. Parent checks use the latest settled decision."), 17);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        StorySchedule Read() => new(trigger.Selected == 1, (int)delay.Value, (int)interval.Value,
            interval.Value == 0 ? 0 : (int)limit.Value, (int)window.Value);
        void Update()
        {
            var s = Read();
            limit.Editable = s.Interval != 0;
            apply.Disabled = !s.Valid();
            if (apply.Disabled)
            {
                preview.Text = L("首次延遲必須短於有效期。", "The initial delay must be shorter than the window.");
                return;
            }
            int first = start + s.Delay;
            string dates = StorySchedule.Stamp(first);
            for (int i = 1; i < 5 && s.Interval > 0 && (s.Limit == 0 || i < s.Limit); i++)
            {
                int n = first + i * s.Interval;
                if (s.Window > 0 && n >= start + s.Window) break;
                dates += "    →    " + StorySchedule.Stamp(n);
            }
            preview.Text = s.Describe(zh) + "\n" + L("條件一直符合時，最早五次　", "Earliest dates if eligible (up to five)    ") + dates;
        }
        foreach (var spin in new[] { delay, interval, limit, window }) spin.ValueChanged += _ => Update();
        trigger.ItemSelected += _ => Update();
        reset.Pressed += () => { trigger.Select(0); delay.Value = interval.Value = limit.Value = window.Value = 0; Update(); };
        void Close() { form.Hide(); form.QueueFree(); back(); }
        cancel.Pressed += Close;
        apply.Pressed += () => { save(Read()); Close(); };
        Update();
    }
}
