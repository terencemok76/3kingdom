using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class GameStartMenuController
{
    private static void ShowEventTargets(Control panel, LocalizationService text, WorldState world, StoryEventRecord key,
        StoryEventPolicy.Conditions? conditions, StoryTargets? initial, System.Action<StoryTargets> save, System.Action back)
    {
        bool zh = text.IsTraditionalChinese;
        string L(string a, string b) => zh ? a : b;
        var seed = initial ?? new StoryTargets();
        var form = Add(panel, new VBoxContainer { Name = "TargetForm" });
        form.AddThemeConstantOverride("separation", 16);
        var header = Row(form);
        LabelOf(header, L("動態事件對象", "Dynamic event targets"), 25).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var reset = Action(header, "TargetReset", L("固定城市", "Fixed city"));
        var cancel = Action(header, "TargetCancel", L("取消", "Cancel"));
        var apply = Action(header, "TargetApply", L("套用至分支", "Apply to branch"));
        LabelOf(form, L("先篩選符合條件的自有城市。指定武將會負責回報，外交對象不改變決策勢力。",
            "Filter owned cities first. The officer speaks. The selected foreign faction is the diplomatic target."), 18);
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
        var note = LabelOf(form, L("旁白、回報、君主回應及決策說明可使用下列參數",
            "Parameters for narration, reports, replies and decision text"), 18);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        LabelOf(form, L("{0} 君主　{1} 城市　{2} 範本庫存　{3} 糧食　{4} 金錢　{5} 武將　{6} 勢力　{7} 忠誠　{8} 關係",
            "{0} Ruler    {1} City    {2} Stock    {3} Food    {4} Gold    {5} Officer    {6} Faction    {7} Loyalty    {8} Relation"), 17);
        var preview = LabelOf(form, "", 20);
        preview.Name = "TargetPreview";
        preview.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        StoryTargets Read() => new((StoryCity)city.Selected, (StoryOfficer)officer.Selected, (StoryFaction)faction.Selected,
            officer.Selected == 0 ? 100 : (int)loyalty.Value, faction.Selected == 0 ? 100 : (int)relation.Value,
            officer.Selected == 0 ? 0 : (int)reward.Value, faction.Selected == 0 ? 0 : (int)diplomacy.Value);
        void Update()
        {
            var rule = Read();
            loyalty.Editable = reward.Editable = officer.Selected != 0;
            relation.Editable = diplomacy.Editable = faction.Selected != 0;
            apply.Disabled = !rule.Valid();
            preview.Text = apply.Disabled ? L("全勢力選將須先設定武將。", "Choose an officer for OfficerHome.") :
                rule.Bind(world, key, conditions) is { } e ?
                    L("開局試算　", "Starting preview    ") + StoryTargets.Summary(world, e, text, rule) :
                    L("開局沒有符合條件的對象。可搭配動態排程等待。", "No initial match. Dynamic scheduling can wait for eligibility.");
        }
        foreach (var picker in new[] { city, officer, faction }) picker.ItemSelected += _ => Update();
        foreach (var n in new[] { loyalty, relation, reward, diplomacy }) n.ValueChanged += _ => Update();
        reset.Pressed += () =>
        {
            city.Select(0); officer.Select(0); faction.Select(0);
            loyalty.Value = relation.Value = 100;
            reward.Value = diplomacy.Value = 0;
            Update();
        };
        void Close() { form.Hide(); form.QueueFree(); back(); }
        cancel.Pressed += Close;
        apply.Pressed += () => { save(Read()); Close(); };
        Update();
    }
}
