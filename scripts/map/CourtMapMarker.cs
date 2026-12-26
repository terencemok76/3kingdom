using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;

namespace ThreeKingdom.Map;

internal partial class CourtMapMarker : Button
{
    private WorldState _world = null!;
    private LocalizationService _text = null!;
    private Color _ink;
    private Vector2 _seat;
    private PopupPanel? _popup;

    public override void _Ready()
    {
        Flat = true;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        Pressed += ShowDetails;
        MouseEntered += QueueRedraw;
        MouseExited += QueueRedraw;
    }

    internal void Bind(WorldState world, LocalizationService text, Vector2 seat, Vector2 center, float side)
    {
        _world = world;
        _text = text;
        Size = Vector2.One * side;
        Position = center - Size / 2;
        _seat = seat - Position;
        var court = world.ImperialCourt!;
        var (status, color) = Status(world, world.GetCity(court.SeatCityId)!);
        _ink = new Color(color);
        TooltipText = $"{text.T("court.button")} · {text.GetCityName(world.GetCity(court.SeatCityId)!)}\n{text.T(status)}";
        QueueRedraw();
    }

    internal static (string Key, string Color) Status(WorldState world, CityData seat)
    {
        if (world.ImperialCourt?.Emperor == null) return ("courtMap.vacant", "a9adb4");
        if (CityDisruption.Get(world, seat).Besieged) return ("courtMap.siege", "ff7971");
        if (CourtProtection.Preview(world) is not { } payment) return ("court.unprotected", "ff7971");
        var security = CourtSecurity.Assess(world);
        if (security is { Security: < 30 }) return ("palace.critical", "ff7971");
        if (seat.Raided) return ("courtMap.raid", "ffac52");
        if (CourtProtection.Warning(world, payment) != null) return ("courtMap.low", "ffac52");
        if (security is { Security: < 70 }) return ("palace.alert", "ffac52");
        return ("courtMap.stable", "ffdb86");
    }

    public override void _Draw()
    {
        var middle = Size / 2;
        var direction = (_seat - middle).Normalized();
        var end = _seat - direction * (Size.X > 30 ? 26 : 14);
        DrawLine(middle, end, new Color("211914"), 4, true);
        DrawLine(middle, end, _ink, 2, true);
        DrawSetTransform(Vector2.Zero, 0, Size / 32);
        DrawCircle(new(16,16), 15, new Color(IsHovered() ? "583b22" : "211d1b"));
        DrawArc(new(16,16), 14, 0, Mathf.Tau, 48, _ink, IsHovered() ? 3 : 1.5f, true);
        DrawColoredPolygon(new Vector2[] { new(4,11), new(9,11), new(16,5), new(23,11),
            new(28,11), new(24,14), new(8,14) }, _ink);
        for (int x = 9; x <= 21; x += 4) DrawRect(new Rect2(x,15,2,7), _ink);
        DrawRect(new Rect2(7,22,18,2), _ink);
    }

    private void ShowDetails()
    {
        if (_popup != null || _world.ImperialCourt is not { } court ||
            _world.GetCity(court.SeatCityId) is not { } seat) return;
        var t = _text;
        var popup = new PopupPanel { Name = "CourtMapInfo" };
        _popup = popup;
        AddChild(popup);
        popup.PopupHide += () => { _popup = null; popup.QueueFree(); };
        var panel = new StyleBoxFlat { BgColor = new Color("201e1c"), BorderColor = new Color("b48a51") };
        panel.SetBorderWidthAll(2);
        panel.SetCornerRadiusAll(8);
        panel.SetContentMarginAll(20);
        popup.AddThemeStyleboxOverride("panel", panel);
        var rows = new VBoxContainer { CustomMinimumSize = new(420, 0) };
        rows.AddThemeConstantOverride("separation", 8);
        popup.AddChild(rows);
        void Row(string value, int size = 18, string color = "f3e7d3")
        {
            var label = new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color(color));
            rows.AddChild(label);
        }
        rows.AddChild(new TextureRect {
            Texture = GD.Load<Texture2D>(StoryDialogue.BackgroundPath(StoryDialogue.Background.Palace)),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new(0, 84)
        });
        var (status, color) = Status(_world, seat);
        Row((t.IsTraditionalChinese ? court.DynastyZhHant : court.DynastyEn) + "  ·  " + t.T(status), 23, color);
        if (court.Emperor is { } emperor)
            Row(t.T("court.emperor") + "    " + (t.IsTraditionalChinese ? emperor.NameZhHant : emperor.NameEn));
        Row(t.T("court.seat") + "    " + t.GetCityName(seat));
        var payment = CourtProtection.Preview(_world);
        Row(t.T("court.protector") + "    " + (payment == null ? t.T("court.unprotected") : t.GetFactionName(_world, payment.FactionId)));
        Row(t.T("court.authority") + $"    {court.Authority} / 100");
        if (CourtSecurity.Assess(_world) is { } palace)
        {
            Row(t.Format("palace.score", palace.Security, t.T(CourtSecurity.Level(palace.Security))), 19, color);
            Row(t.Format("palace.forces", palace.Guards, palace.Defense));
        }
        rows.AddChild(new HSeparator());
        Row(t.Format("finance.balance", court.Treasury, court.Granary), 19, "ffdb93");
        Row(t.Format("finance.upkeep", court.MonthlyGoldCost, court.MonthlyFoodCost));
        if (payment != null)
            Row(t.Format("courtMap.preview", t.T("support." + payment.Paid), payment.Gold, payment.Food));
        var close = new Button { Text = t.T("ui.close"), CustomMinimumSize = new(0, 38) };
        close.Pressed += popup.Hide;
        rows.AddChild(close);
        popup.PopupCentered();
    }
}
