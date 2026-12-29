using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowEventTargets(Control panel, LocalizationService text, WorldState world, StoryEventRecord key,
        StoryEventPolicy.Settings policy, StoryEventRules.Choice[] choices, StoryTargets? initial,
        System.Action<StoryTargets> save, System.Action back)
    {
        bool zh = text.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var seed = initial ?? new StoryTargets();
        var form = Add(panel, new VBoxContainer { Name = "TargetForm" });
        form.AddThemeConstantOverride("separation", 10);
        var header = Row(form);
        LabelOf(header, L("動態事件對象", "Dynamic event targets"), 25).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var reset = Action(header, "TargetReset", L("重設本組", "Reset slot"));
        var cancel = Action(header, "TargetCancel", L("取消", "Cancel"));
        var apply = Action(header, "TargetApply", L("套用至分支", "Apply to branch"));
        var slots = seed.Slots.Select(s => s with { Extra = null, Effects = null }).ToList();
        var impacts = seed.Effects;
        int index = 0;
        bool loading = false;
        var bar = Row(form);
        var slot = Picker(bar, "TargetSlot");
        var add = Action(bar, "TargetAdd", L("新增對象", "Add slot"));
        var remove = Action(bar, "TargetRemove", L("移除末組", "Remove last"));
        var advanced = Action(bar, "TargetEffects", L("進階效果", "Effects"));
        var memory = Row(form);
        LabelOf(memory, L("先前事件", "Earlier event"), 20).CustomMinimumSize = new(200, 0);
        var source = Picker(memory, "TargetSource");
        source.AddItem(L("選擇較早事件及對象組別，再指定沿用欄位", "Select an earlier slot, then choose Remembered fields"));
        var sources = StoryEventRules.Events.Where(d => d.Key.EventId != key.EventId && d.Key.FactionId == key.FactionId &&
            StorySchedule.Date(d.Key) < StorySchedule.Date(key)).SelectMany(d => (d.Targets ?? new StoryTargets()).Slots
            .Select((s, n) => (Id: d.Key.EventId, Slot: n + 1, Rule: s))).ToList();
        foreach (var item in sources) source.AddItem(text.T("story." + item.Id) + "  #" + item.Slot + "    " + item.Rule.DescribeSlot(zh));
        source.Disabled = sources.Count == 0;
        if (source.Disabled) source.SetItemText(0, L("同勢力尚無較早事件", "No earlier events for this faction"));
        OptionButton Select<T>(string label, string name, T value) where T : struct, System.Enum
        {
            var row = Row(form);
            LabelOf(row, label, 20).CustomMinimumSize = new(200, 0);
            var picker = Picker(row, name);
            foreach (var item in System.Enum.GetValues<T>()) picker.AddItem(StoryTargets.Label(item, zh));
            picker.Select(System.Convert.ToInt32(value));
            return picker;
        }
        var city = Select(L("事件城市", "Event city"), "TargetCity", seed.City);
        var officer = Select(L("本方武將", "Officer"), "TargetOfficer", seed.Officer);
        var named = Picker(officer.GetParent<Control>(), "TargetNamedOfficer");
        named.AddItem(L("選擇武將", "Choose officer"), 0);
        foreach (var o in world.Officers.Where(o => o.Id > 0).OrderBy(o => text.GetOfficerName(o)))
            named.AddItem($"{text.GetOfficerName(o)}  #{o.Id}", o.Id);
        var personalityRow = Row(form);
        LabelOf(personalityRow, L("人際性格", "Temperament"), 20).CustomMinimumSize = new(200, 0);
        var personality = Picker(personalityRow, "TargetTemperament");
        foreach (var type in System.Enum.GetValues<OfficerTemperament>())
            personality.AddItem(type == OfficerTemperament.Auto ? L("不限性格", "Any temperament") : OfficerDecisions.Label(type, zh));
        LabelOf(personalityRow, L("行動性格", "Action personality"), 20);
        var action = Picker(personalityRow, "TargetActionPersonality");
        action.AddItem(L("不限", "Any"));
        foreach (var type in System.Enum.GetValues<OfficerActionPersonality>())
            action.AddItem(OfficerDecisions.Label(type, zh));
        var faction = Select(L("外交對象", "Foreign faction"), "TargetFaction", seed.Faction);
        SpinBox Field(Control row, string label, string name, int min, int value)
        {
            LabelOf(row, label, 18).CustomMinimumSize = new(200, 0);
            var n = Number(row, name, min, 100);
            n.Value = value;
            n.CustomMinimumSize = new(145, 42);
            return n;
        }
        var limits = Row(form);
        var loyalty = Field(limits, L("忠誠不高於", "Max loyalty"), "TargetMaxLoyalty", 0, seed.MaxLoyalty);
        var relation = Field(limits, L("關係不高於", "Max relation"), "TargetMaxRelation", -100, seed.MaxRelation);
        LabelOf(form, L("主選項成功時的額外效果　正數增加，負數扣除。", "Additional effects on main choice success. Negative values deduct."), 18);
        var changes = Row(form);
        var reward = Field(changes, L("武將忠誠變化", "Loyalty change"), "TargetLoyaltyDelta", -100, seed.LoyaltyDelta);
        var diplomacy = Field(changes, L("外交關係變化", "Relation change"), "TargetRelationDelta", -100, seed.RelationDelta);
        Add(form, new HSeparator());
        var note = LabelOf(form, L("第一組負責回報及任務。對話及決策可加組別，例如 {2.5} 第二組武將、{3.1} 第三組城市。",
            "Slot 1 speaks and starts quests. Use {2.5} for officer 2, {3.1} for city 3."), 18);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        LabelOf(form, L("{0} 君主　{1} 城市　{2} 範本庫存　{3} 糧食　{4} 金錢　{5} 武將　{6} 勢力　{7} 忠誠　{8} 關係",
            "{0} Ruler    {1} City    {2} Stock    {3} Food    {4} Gold    {5} Officer    {6} Faction    {7} Loyalty    {8} Relation"), 17);
        var preview = LabelOf(form, "", 20);
        preview.Name = "TargetPreview";
        preview.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        StoryTargets Read()
        {
            var current = new StoryTargets((StoryCity)city.Selected, (StoryOfficer)officer.Selected, (StoryFaction)faction.Selected,
                officer.Selected == 0 ? 100 : (int)loyalty.Value, faction.Selected == 0 ? 100 : (int)relation.Value,
                officer.Selected == 0 ? 0 : (int)reward.Value, faction.Selected == 0 ? 0 : (int)diplomacy.Value,
                Temperament: officer.Selected == 0 ? OfficerTemperament.Auto : (OfficerTemperament)personality.Selected,
                ActionPersonality: officer.Selected == 0 || action.Selected <= 0 ? null : (OfficerActionPersonality)(action.Selected - 1),
                NamedOfficerId: officer.Selected == (int)StoryOfficer.Named ? named.GetSelectedId() : 0);
            if (current.UsesMemory && source.Selected > 0)
            {
                var selected = sources[source.Selected - 1];
                current = current with { FromEvent = selected.Id, FromSlot = selected.Slot };
            }
            slots[index] = current;
            return slots[0] with { Extra = slots.Count == 1 ? null : slots.Skip(1).ToArray(), Effects = impacts };
        }
        void Update()
        {
            if (loading) return;
            var rule = Read();
            named.Visible = officer.Selected == (int)StoryOfficer.Named;
            loyalty.Editable = reward.Editable = officer.Selected != 0;
            action.Disabled = personality.Disabled = officer.Selected == 0;
            relation.Editable = diplomacy.Editable = faction.Selected != 0;
            add.Disabled = slots.Count >= StoryTargets.MaxSlots;
            remove.Disabled = slots.Count <= 1 || impacts?.Any(x => x.Slot == slots.Count) == true;
            remove.TooltipText = L("請先移除引用末組的進階效果。", "Remove effects on the last slot first.");
            advanced.Text = L("進階效果 ", "Effects ") + (impacts?.Length ?? 0);
            apply.Disabled = !rule.Valid() || choices.Any(c => c.Ai?.Valid(rule) == false ||
                c.State?.Valid(c.Odds, true, _ => true, rule) == false) ||
                policy.State?.Valid(policy.Odds, false, _ => true, rule) == false || !rule.ValidLinks(policy.Odds, choices,
                (id, n) => sources.FirstOrDefault(s => s.Id == id && s.Slot == n).Rule);
            bool missingField = source.Selected > 0 && !slots[index].UsesMemory;
            apply.Disabled |= missingField;
            preview.Text = missingField ? L("請在要引用的欄位選擇「沿用先前事件」。", "Select Remembered for the fields to reuse.") :
                apply.Disabled ? L("請檢查選將方式、先前事件及進階效果的對象或結果。", "Check officer, source slot and outcome references.") :
                rule.Slots.Any(s => s.UsesMemory) ? L("流程模擬時沿用指定事件最近一次已決策的對象。", "Simulation uses the last settled occurrence.") :
                rule.Bind(world, key, policy.Conditions) is { } e ?
                    L("開局試算　", "Starting preview    ") + StoryTargets.Summary(world, e, text, rule with { Effects = null }) :
                    L("開局沒有符合條件的對象。可搭配動態排程等待。", "No initial match. Dynamic scheduling can wait for eligibility.");
        }
        void LoadSlot(int i)
        {
            loading = true;
            index = i;
            slot.Clear();
            for (int j = 0; j < slots.Count; j++) slot.AddItem(L("對象組別 ", "Target slot ") + (j + 1));
            slot.Select(i);
            var s = slots[i];
            city.Select((int)s.City); officer.Select((int)s.Officer); faction.Select((int)s.Faction);
            named.Select(System.Math.Max(0, named.GetItemIndex(s.NamedOfficerId)));
            personality.Select((int)s.Temperament);
            action.Select(s.ActionPersonality is { } type ? (int)type + 1 : 0);
            loyalty.Value = s.MaxLoyalty; relation.Value = s.MaxRelation;
            reward.Value = s.LoyaltyDelta; diplomacy.Value = s.RelationDelta;
            source.Select(sources.FindIndex(p => p.Id == s.FromEvent && p.Slot == s.FromSlot) + 1);
            loading = false;
            Update();
        }
        source.ItemSelected += _ => Update();
        slot.ItemSelected += n => LoadSlot((int)n);
        add.Pressed += () => { slots.Add(new(StoryCity.LeastFood)); LoadSlot(slots.Count - 1); };
        remove.Pressed += () => { slots.RemoveAt(slots.Count - 1); LoadSlot(System.Math.Min(index, slots.Count - 1)); };
        advanced.Pressed += () =>
        {
            var draft = Read();
            form.Hide();
            ShowTargetEffects(panel, zh, draft, policy.Odds, choices, index + 1, result =>
            {
                impacts = result;
                form.Show();
                Update();
            });
        };
        foreach (var picker in new[] { city, officer, named, faction, personality, action }) picker.ItemSelected += _ => Update();
        foreach (var n in new[] { loyalty, relation, reward, diplomacy }) n.ValueChanged += _ => Update();
        reset.Pressed += () =>
        {
            slots[index] = new();
            LoadSlot(index);
        };
        void Close() { form.Hide(); form.QueueFree(); back(); }
        cancel.Pressed += Close;
        apply.Pressed += () => { save(Read()); Close(); };
        LoadSlot(0);
    }
}
