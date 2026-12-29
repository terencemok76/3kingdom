using System;
using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static void BuildHonors(HBoxContainer body, CampaignHonors? honors, LocalizationService text,
        Func<int, Texture2D?> portrait)
    {
        string T(string key) => text.T("honor." + key);
        string F(string key, params object[] args) => text.Format("honor." + key, args);
        var top = honors?.Top?.Where(o => o is { Field: not null, Service: not null }).Take(10).ToArray();
        if (top == null || top.Length == 0)
        {
            var empty = QuestLabel(body, T(top == null ? "legacy" : "none"), 22);
            empty.Name = "HonorsEmpty";
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.VerticalAlignment = VerticalAlignment.Center;
            return;
        }
        string NameOf(Honoree o) => text.IsTraditionalChinese ? o.Zh : o.En;
        body.AddThemeConstantOverride("separation", 24);
        var left = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        body.AddChild(left);
        var table = new Tree { Name = "HonorTable", Columns = 6, HideRoot = true, ColumnTitlesVisible = true,
            SelectMode = Tree.SelectModeEnum.Row, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        left.AddChild(table);
        table.AddThemeFontSizeOverride("font_size", 19);
        table.AddThemeConstantOverride("v_separation", 9);
        string[] keys = ["rank", "name", "battle", "civil", "strategy", "total"];
        int[] widths = [74, 164, 107, 111, 121, 100];
        for (int i = 0; i < keys.Length; i++)
        {
            table.SetColumnTitle(i, T(keys[i]));
            table.SetColumnExpand(i, i == 1);
            table.SetColumnCustomMinimumWidth(i, widths[i]);
            table.SetColumnTitleAlignment(i, i == 1 ? HorizontalAlignment.Left : HorizontalAlignment.Center);
        }
        var root = table.CreateItem();
        for (int i = 0; i < top.Length; i++)
        {
            var row = table.CreateItem(root);
            var o = top[i];
            row.SetMetadata(0, i);
            string[] values = [(i + 1).ToString(), NameOf(o), o.BattleScore.ToString(), o.CivilScore.ToString(),
                o.StrategyScore.ToString(), o.Total.ToString()];
            for (int col = 0; col < values.Length; col++)
            {
                row.SetText(col, values[col]);
                if (col != 1) row.SetTextAlignment(col, HorizontalAlignment.Center);
                if (col == 5 || col == 0 && i < 3) row.SetCustomColor(col, new Color("ffda86"));
            }
        }
        QuestLabel(left, T("rule") + (honors!.Partial ? "  " + T("partial") : ""), 16, "c4b393");
        var right = new VBoxContainer { CustomMinimumSize = new(510, 0) };
        right.AddThemeConstantOverride("separation", 13);
        body.AddChild(right);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 20);
        right.AddChild(head);
        var image = new TextureRect { Name = "HonorPortrait", CustomMinimumSize = new(122, 142),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        head.AddChild(image);
        var title = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        head.AddChild(title);
        var name = QuestLabel(title, "", 29, "ffda86");
        name.Name = "HonorName";
        var score = QuestLabel(title, "", 20, "a3ded7");
        right.AddChild(new HSeparator());
        var field = QuestLabel(right, "", 19);
        field.Name = "HonorField";
        var feats = QuestLabel(right, "", 18);
        var quick = QuestLabel(right, "", 18);
        var affairs = QuestLabel(right, "", 18);
        var xp = QuestLabel(right, "", 18);
        right.AddChild(new HSeparator());
        QuestLabel(right, T("formula"), 16, "c4b393");
        void Select()
        {
            if (table.GetSelected() is not { } row) return;
            int index = row.GetMetadata(0).AsInt32();
            var o = top[index];
            image.Texture = portrait(o.Portrait);
            image.Visible = image.Texture != null;
            name.Text = NameOf(o);
            score.Text = F("head", index + 1, o.Total);
            field.Text = F("field", o.Field.Battles, o.Field.Losses);
            feats.Text = F("feats", o.Field.Routs, o.Field.Joint, o.Field.Duels, o.Field.Gate);
            quick.Text = F("quick", o.Service.Quick, o.Service.QuickWon);
            affairs.Text = F("affairs", o.Service.Affairs);
            xp.Text = F("xp", o.Service.Searches, o.Service.Diplomacy, o.Service.Spy);
        }
        table.ItemSelected += Select;
        root.GetFirstChild().Select(0);
        Select();
    }
}
