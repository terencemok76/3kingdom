using Godot;
using System.Linq;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private static void CouncilBadge(Label label, string subject, CouncilPosition? stance, bool zh)
    {
        var (fill, ink) = stance switch
        {
            CouncilPosition.Support => ("264731", "c3ecab"),
            CouncilPosition.Oppose => ("60271e", "ffbea4"),
            CouncilPosition.Undecided => ("543b1d", "f3cd8a"),
            CouncilPosition.Proposer => ("62461e", "ffe194"),
            _ => ("302e31", "bbb5ac")
        };
        label.Text = subject + " " + (stance.HasValue ? CouncilPositionName(stance.Value, zh) : "—");
        var style = new StyleBoxFlat { BgColor = new Color(fill), BorderColor = new Color(new Color(ink), 0.42f) };
        style.SetCornerRadiusAll(5);
        style.SetBorderWidthAll(1);
        style.SetContentMarginAll(4);
        label.AddThemeStyleboxOverride("normal", style);
        label.AddThemeColorOverride("font_color", new Color(ink));
    }

    private static Label CouncilRibbon(Control parent, string text)
    {
        var ribbon = CouncilFrame(parent, "481d15f5", 4);
        var label = QuestLabel(ribbon, "  ◆   " + text, 17, "ffdc95");
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.ClipText = true;
        return label;
    }

    private sealed partial class CouncilDais : Control
    {
        private int _host;
        private int _speaking;
        private readonly System.Collections.Generic.List<(int Id, TextureRect Portrait, Label Caption)> _faces = new();

        public override void _Ready() => Resized += Arrange;

        internal void Seat(WorldState world, AnnualCouncil.Session meeting, LocalizationService text,
            System.Func<int, Texture2D?> portrait)
        {
            foreach (var child in GetChildren()) { RemoveChild(child); child.QueueFree(); }
            _faces.Clear();
            _host = meeting.RulerId;
            foreach (int id in meeting.Proposals.Select(x => x.OfficerId).Prepend(_host))
            {
                var art = CouncilArt(this, portrait(id), 0);
                art.Name = "CouncilSeat_" + id;
                art.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                var caption = QuestLabel(this, text.GetOfficerName(world.GetOfficer(id)!), 14, "ffdc95");
                caption.HorizontalAlignment = HorizontalAlignment.Center;
                caption.AutowrapMode = TextServer.AutowrapMode.Off;
                caption.ClipText = true;
                caption.MouseFilter = MouseFilterEnum.Ignore;
                caption.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new Color("1a100bef") });
                _faces.Add((id, art, caption));
            }
            Arrange();
        }

        internal void Speak(int id)
        {
            _speaking = id;
            foreach (var face in _faces)
                face.Portrait.SelfModulate = face.Id == _host || face.Id == id ? Colors.White : new Color("c1aa91");
            QueueRedraw();
        }

        private void Arrange()
        {
            if (Size.Y < 30 || Size.X < 80) return;
            int sides = _faces.Count / 2;
            float width = Mathf.Min(96, (Size.X - 12) / (sides * 2 + 1));
            for (int i = 0; i < _faces.Count; i++)
            {
                var (_, image, name) = _faces[i];
                float side = (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2);
                float x = Size.X / 2 + side * width;
                float length = Mathf.Min(width - 6, Size.Y - 27) * (i == 0 ? 1 : 0.84f);
                image.Size = Vector2.One * length;
                image.Position = new(x - length / 2, Size.Y - length - 22);
                name.Position = new(x - width / 2 + 2, Size.Y - 22);
                name.Size = new(width - 4, 22);
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            foreach (var (id, image, _) in _faces)
            {
                var frame = image.GetRect().Grow(1);
                DrawRect(frame, new Color("241512"));
                DrawRect(frame, new Color(id == _speaking ? "ffe28e" : id == _host ? "e6af4a" : "886944"),
                    false, id == _speaking ? 3 : 1);
            }
        }
    }

    private static PanelContainer CouncilFrame(Control parent, string color, int padding)
    {
        var panel = new PanelContainer();
        var style = new StyleBoxFlat { BgColor = new Color(color), BorderColor = new Color("957342") };
        style.SetBorderWidthAll(1);
        style.SetCornerRadiusAll(4);
        style.SetContentMarginAll(padding);
        panel.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(panel);
        return panel;
    }

    private static TextureRect CouncilArt(Control parent, Texture2D? texture, int size)
    {
        var art = new TextureRect { Texture = texture, CustomMinimumSize = new Vector2(size, size),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore,
            StretchMode = size > 0 ? TextureRect.StretchModeEnum.KeepAspectCentered : TextureRect.StretchModeEnum.KeepAspectCovered };
        parent.AddChild(art);
        return art;
    }

    private static string CouncilView(CouncilStrategy.Horizon view, bool zh) => view switch
    {
        CouncilStrategy.Horizon.National => zh ? "全國" : "National",
        CouncilStrategy.Horizon.Regional => zh ? "戰區" : "Regional",
        _ => zh ? "地方" : "Local"
    };

    private static string DivisionText(WorldState w, LocalizationService t, CouncilDivision pair)
    {
        if (w.GetCity(pair.LeadId) is not { } lead || w.GetCity(pair.PartnerId) is not { } partner) return "";
        return t.IsTraditionalChinese
            ? $"主責　{t.GetCityName(lead)}　·　協力　{t.GetCityName(partner)}（{t.GetDirectionName(pair.Support)}）"
            : $"Lead · {t.GetCityName(lead)}   Support · {t.GetCityName(partner)} ({t.GetDirectionName(pair.Support)})";
    }

    private static string CouncilEvidence(CouncilStrategy.Advice a, bool zh)
    {
        var parts = new System.Collections.Generic.List<string>();
        if (a.FoodGap > 0) parts.Add(zh ? $"缺糧 {a.FoodGap}" : $"Grain short {a.FoodGap}");
        if (a.GoldGap > 0) parts.Add(zh ? $"缺金 {a.GoldGap}" : $"Gold short {a.GoldGap}");
        if (a.GarrisonGap > 0) parts.Add(zh ? $"駐軍缺口 {a.GarrisonGap}" : $"Garrison gap {a.GarrisonGap}");
        if (a.Borders > 0) parts.Add(zh ? $"鄰境 {a.Borders} 城" : $"{a.Borders} border contacts");
        if (a.KnownTroops > 0) parts.Add(zh ? $"已知最大鄰軍 {a.KnownTroops}" : $"Largest known force {a.KnownTroops}");
        if (a.Unscouted > 0) parts.Add(zh ? $"待偵察 {a.Unscouted} 城" : $"{a.Unscouted} unscouted");
        if (parts.Count == 0) parts.Add(zh ? "基本留備充足，宜發展地方產業" : "Reserves secure. Develop local industries.");
        return string.Join(" · ", parts);
    }

    private static void ShowCouncilSurvey(PanelContainer panel, Control layout, WorldState w,
        AnnualCouncil.Session session, LocalizationService t)
    {
        bool zh = t.IsTraditionalChinese;
        layout.Hide();
        var page = new VBoxContainer { Name = "CouncilSurvey" };
        panel.AddChild(page);
        page.AddThemeConstantOverride("separation", 10);
        QuestLabel(page, t.FormatYearMonth(w.Year, w.Month) + (zh ? "　天下形勢　·　諸城軍情" : "   Realm · City intelligence"), 25, "ffda86");
        var all = session.Survey;
        QuestLabel(page, zh
            ? $"治下 {all.Length} 城　接壤前線 {all.Count(x => x.Borders > 0)} 城　缺糧 {all.Count(x => x.FoodGap > 0)} 城　缺金 {all.Count(x => x.GoldGap > 0)} 城"
            : $"{all.Length} cities   ·   {all.Count(x => x.Borders > 0)} frontier   ·   {all.Count(x => x.FoodGap > 0)} short on grain   ·   {all.Count(x => x.GoldGap > 0)} short on gold",
            18, "abdac4");
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        page.AddChild(scroll);
        var body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(body);
        foreach (var x in all.OrderByDescending(x => x.Pressure).ThenBy(x => x.City.Id))
        {
            var c = x.City;
            var card = new VBoxContainer { Name = "District_" + c.Id };
            CouncilFrame(body, "211f1cf5", 12).AddChild(card);
            string heading = t.GetCityName(c) + (zh ? $"　駐軍 {c.Troops:N0}　城防 {c.Defense}　民忠 {c.Loyalty}　農業 {c.Farm}　商業 {c.Commercial}　金 {c.Gold:N0}　糧 {c.Food:N0}"
                : $"   Troops {c.Troops:N0}   Defense {c.Defense}   Loyalty {c.Loyalty}   Farm {c.Farm}   Trade {c.Commercial}   Gold {c.Gold:N0}   Grain {c.Food:N0}");
            QuestLabel(card, heading, 18, "ffda86");
            var facts = new CouncilStrategy.Advice(CouncilStrategy.Horizon.Local, 1, x.Borders, x.Unscouted, x.KnownTroops,
                x.FoodGap, x.GoldGap, x.GarrisonGap, 0, null);
            QuestLabel(card, CouncilEvidence(facts, zh), 16);
            foreach (var p in session.Proposals.Where(p => p.CityId == c.Id || p.Strategy?.Division?.PartnerId == c.Id))
            {
                string task = p.CityId == c.Id ? t.T("policy." + p.Domestic) :
                    (zh ? "協力 · " : "Support · ") + t.GetDirectionName(p.Strategy!.Division!.Support);
                QuestLabel(card, t.GetOfficerName(w.GetOfficer(p.OfficerId)!) + "　" + task, 16, "abdac4");
            }
        }
        QuestLabel(page, zh ? "按現行方針及可用金糧估算缺口。結盟、停戰城池不計入前線。兵力比較僅採已偵察情報。"
            : "Gaps reflect current reserves. Allies and truces are excluded. Troop comparisons use scouted cities only.", 16, "c5bda9");
        QuestButton(page, "CouncilBack", zh ? "返回議事廳" : "Back to council", () =>
        {
            page.QueueFree();
            layout.Show();
        }, true);
    }
}
