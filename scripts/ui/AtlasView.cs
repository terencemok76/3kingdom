using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Map;

namespace ThreeKingdom.UI;

internal sealed partial class AtlasView : VBoxContainer
{
    private static readonly int[] Speeds = [1, 2, 5, 10];
    private static readonly Color Gold = new("ffda86"), Ink = new("11131b"), Pale = new("e6dcc9");
    private readonly Dictionary<int, Color> _colors = new() { [0] = new("898d98") };
    private readonly Dictionary<int, Vector2> _points = new();
    private AtlasPlayback _clock = null!;
    private BookAtlas? _atlas;
    private AtlasCity[] _cities = [];
    private AtlasCity? _hover;
    private Texture2D _texture = null!;
    private LocalizationService _text = null!;
    private Control _map = null!, _chart = null!;
    private OptionButton _side = null!, _speed = null!;
    private Label _date = null!, _count = null!, _realms = null!, _neutral = null!, _step = null!;
    private Button _previous = null!, _next = null!, _play = null!;
    private HSlider _slider = null!;
    private int[] _visibleSides = [];
    private AtlasFrame Frame => _clock.Frames[_clock.Index];
    private int Selected => _side.Selected < 0 ? 0 : _clock.Sides[_side.Selected];
    private string T(string key) => _text.T("atlas." + key);

    internal void Open(CampaignBook book, LocalizationService text)
    {
        if (_clock != null) return;
        _clock = new AtlasPlayback(book.Timeline);
        _text = text;
        _atlas = book.Atlas;
        SetProcess(false);
        AddThemeConstantOverride("separation", 12);
        Label Caption(Control parent, string name, string value, int size, Color color)
        {
            var label = new Label { Name = name, Text = value, VerticalAlignment = VerticalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", color);
            parent.AddChild(label);
            return label;
        }
        if (_clock.Frames.Length == 0)
        {
            Caption(this, "AtlasEmpty", T("empty"), 22, Pale).HorizontalAlignment = HorizontalAlignment.Center;
            return;
        }
        _cities = _atlas?.Cities ?? WorldRepository.HistoricalLocations();
        _texture = GD.Load<Texture2D>("res://assets/map/china_map_v2.png");
        foreach (int id in _clock.Sides)
        {
            string? hex = _atlas?.Colors?.GetValueOrDefault(id);
            var c = Color.FromString(hex ?? "", new Color(MapController.DefaultFactionColor(id)));
            _colors[id] = c.Lightened(.23f);
        }
        var main = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation", 26);
        AddChild(main);
        _map = new Control { Name = "AtlasMap", CustomMinimumSize = new(480, 475) };
        main.AddChild(_map);
        _map.Draw += DrawMap;
        _map.Resized += _map.QueueRedraw;
        _map.GuiInput += MapInput;
        _map.MouseExited += () => { _hover = null; _map.TooltipText = ""; };
        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        info.AddThemeConstantOverride("separation", 12);
        main.AddChild(info);
        var top = new HBoxContainer();
        info.AddChild(top);
        _date = Caption(top, "AtlasDate", "", 26, Gold);
        _date.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _side = new OptionButton { Name = "AtlasSide", CustomMinimumSize = new(330, 44), FitToLongestItem = false };
        foreach (int id in _clock.Sides) _side.AddItem("#" + id);
        _side.ItemSelected += _ => Refresh();
        top.AddChild(_side);
        var stats = new HBoxContainer();
        info.AddChild(stats);
        Label Stat(string name, string key)
        {
            var group = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            stats.AddChild(group);
            Caption(group, name + "Caption", T(key), 17, Pale);
            return Caption(group, name, "", 30, new Color("90ded0"));
        }
        _count = Stat("AtlasCount", "cities");
        _realms = Stat("AtlasRealms", "realms");
        _neutral = Stat("AtlasNeutral", "neutral");
        info.AddChild(new HSeparator());
        Caption(info, "AtlasHeading", T("chart"), 19, Gold);
        _chart = new Control { Name = "AtlasChart", SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new(0, 214) };
        _chart.Draw += DrawChart;
        _chart.Resized += _chart.QueueRedraw;
        info.AddChild(_chart);
        bool gap = _clock.Frames.Zip(_clock.Frames.Skip(1), (a, b) => b.Snapshot.Month - a.Snapshot.Month).Any(n => n > 1);
        Caption(info, "AtlasHint", T(gap ? "gap" : book.Timeline?.Opening == null ? "partial" : "hint"), 16, Pale);
        var controls = new HBoxContainer();
        controls.AddThemeConstantOverride("separation", 14);
        AddChild(controls);
        Button Command(string name, string key, Action click)
        {
            var b = new Button { Name = name, Text = T(key), CustomMinimumSize = new(112, 44) };
            b.Pressed += click;
            controls.AddChild(b);
            return b;
        }
        _previous = Command("AtlasPrevious", "previous", () => Seek(_clock.Index - 1));
        _play = Command("AtlasPlay", "play", () => { _clock.Toggle(); Refresh(); });
        _next = Command("AtlasNext", "next", () => Seek(_clock.Index + 1));
        _slider = new HSlider { Name = "AtlasSlider", MinValue = 0, MaxValue = _clock.Frames.Length - 1,
            Step = 1, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        controls.AddChild(_slider);
        _slider.ValueChanged += value => Seek((int)value);
        _slider.DragStarted += () => Seek(_clock.Index);
        _step = Caption(controls, "AtlasStep", "", 17, Pale);
        _step.CustomMinimumSize = new(100, 0);
        _speed = new OptionButton { Name = "AtlasSpeed", CustomMinimumSize = new(105, 44) };
        foreach (int speed in Speeds) _speed.AddItem(speed + "×");
        controls.AddChild(_speed);
        VisibilityChanged += () => { if (!IsVisibleInTree() && _clock.Playing) Seek(_clock.Index); };
        Refresh();
    }

    private void Seek(int index) { _clock.Seek(index); Refresh(); }

    public override void _Process(double delta)
    {
        if (_clock is { Playing: true } && IsVisibleInTree() && _clock.Tick(delta, Speeds[_speed.Selected])) Refresh();
    }

    private string Realm(int id)
    {
        if (id <= 0) return _text.T("ui.neutral");
        var m = Frame.Snapshot;
        int ruler = id == m.PlayerId && m.RulerId > 0 ? m.RulerId : m.Rulers?.GetValueOrDefault(id) ?? 0;
        if (_atlas?.Rulers?.GetValueOrDefault(ruler) is { } name)
            return _text.IsTraditionalChinese ? name.Zh : name.En;
        return _text.Format("book.side", id);
    }

    private void Refresh()
    {
        int month = Frame.Snapshot.Month;
        _date.Text = _text.FormatYearMonth((month - 1) / 12, (month - 1) % 12 + 1) +
            (Frame.Opening ? " · " + T("opening") : "");
        for (int i = 0; i < _clock.Sides.Length; i++)
        {
            int id = _clock.Sides[i];
            _side.SetItemText(i, (id == Frame.Snapshot.PlayerId ? T("player") + " · " : "") +
                Realm(id) + "   (" + Frame.Count(id) + ")");
        }
        _count.Text = Frame.Count(Selected).ToString();
        _realms.Text = Frame.Realms.ToString();
        _neutral.Text = Frame.Count(0).ToString();
        _step.Text = $"{_clock.Index + 1} / {_clock.Frames.Length}";
        _previous.Disabled = _clock.Index == 0;
        _next.Disabled = _clock.Index == _clock.Frames.Length - 1;
        _play.Disabled = _clock.Frames.Length < 2;
        _play.Text = T(_clock.Playing ? "pause" : _next.Disabled ? "replay" : "play");
        _slider.SetValueNoSignal(_clock.Index);
        _visibleSides = _clock.Sides.Prepend(Selected).Where(id => id > 0).Distinct().Take(4).ToArray();
        UpdateHint();
        _map.QueueRedraw();
        _chart.QueueRedraw();
        SetProcess(_clock.Playing);
    }

    private void UpdateHint()
    {
        if (_hover == null) { _map.TooltipText = ""; return; }
        string name = _text.IsTraditionalChinese ? _hover.Zh : _hover.En;
        _map.TooltipText = name + " · " + Realm(Frame.Snapshot.CityOwners.GetValueOrDefault(_hover.Id));
    }

    private void MapInput(InputEvent input)
    {
        if (input is not InputEventMouse mouse || _points.Count == 0) return;
        var p = _points.MinBy(p => p.Value.DistanceSquaredTo(mouse.Position));
        _hover = p.Value.DistanceTo(mouse.Position) > 14 ? null : _cities.First(c => c.Id == p.Key);
        UpdateHint();
        if (_hover == null) return;
        int id = Math.Max(0, Frame.Snapshot.CityOwners.GetValueOrDefault(p.Key));
        if (id > 0 && input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            _side.Select(Array.IndexOf(_clock.Sides, id));
            Refresh();
        }
    }

    private void DrawMap()
    {
        var dim = _texture.GetSize();
        float scale = Math.Min(_map.Size.X / dim.X, _map.Size.Y / dim.Y);
        var box = new Rect2((_map.Size - dim * scale) / 2, dim * scale);
        _map.DrawTextureRect(_texture, box, false, new Color(.65f, .65f, .65f));
        _map.DrawRect(box, new Color("bc9759"), false, 2);
        _points.Clear();
        foreach (var c in _cities)
        {
            if (!Frame.Snapshot.CityOwners.TryGetValue(c.Id, out int owner)) continue;
            var p = _points[c.Id] = box.Position + new Vector2(c.X, c.Y) * scale;
            bool selected = owner == Selected && owner > 0;
            float radius = selected ? 8 : 6;
            _map.DrawCircle(p, radius + 2, Ink, true, -1, true);
            _map.DrawCircle(p, radius, _colors[Math.Max(0, owner)], true, -1, true);
            if (selected) _map.DrawCircle(p, radius + 1, Gold, false, 2, true);
        }
    }

    private void DrawChart()
    {
        var font = _date.GetThemeFont("font");
        var frames = _clock.Frames;
        float width = _chart.Size.X, left = 42, right = width - 14, top = 48, bottom = _chart.Size.Y - 36;
        int ceiling = Math.Max(4, (frames.Max(f => f.Snapshot.CityOwners.Count) + 3) / 4 * 4);
        float X(int i) => left + (right - left) * i / Math.Max(1, frames.Length - 1);
        float Y(int count) => bottom - (bottom - top) * count / ceiling;
        for (int j = 0; j <= 4; j++)
        {
            int n = j * ceiling / 4;
            _chart.DrawLine(new(left, Y(n)), new(right, Y(n)), new Color("41414c"), 1);
            _chart.DrawString(font, new(0, Y(n) + 5), n.ToString(), HorizontalAlignment.Right, 30, 15, Pale);
        }
        foreach (int i in new[] { 0, (frames.Length - 1) / 2, frames.Length - 1 }.Distinct())
        {
            int m = frames[i].Snapshot.Month - 1;
            _chart.DrawString(font, new(Math.Clamp(X(i) - 37, 0, width - 74), bottom + 27),
                $"{m / 12}/{m % 12 + 1:00}", HorizontalAlignment.Center, 74, 15, Pale);
        }
        _chart.DrawLine(new(X(_clock.Index), top), new(X(_clock.Index), bottom), Gold, 1.5f);
        for (int k = _visibleSides.Length - 1; k >= 0; k--)
        {
            int id = _visibleSides[k];
            var color = _colors[id].Lightened(.18f);
            float x = width * k / 4;
            _chart.DrawCircle(new(x + 8, 13), 6, color);
            _chart.DrawString(font, new(x + 22, 19), Realm(id) + "  " + Frame.Count(id),
                HorizontalAlignment.Left, width / 4 - 23, 16, k == 0 ? Gold : Pale);
            Vector2 Point(int i) => new(X(i), Y(frames[i].Count(id)));
            for (int i = 1; i < frames.Length; i++)
                if (frames[i].Snapshot.Month - frames[i - 1].Snapshot.Month <= 1)
                    _chart.DrawLine(Point(i - 1), Point(i), color, k == 0 ? 4 : 2, true);
            var dot = Point(_clock.Index);
            _chart.DrawCircle(dot, k == 0 ? 8 : 6, k == 0 ? Gold : Ink);
            _chart.DrawCircle(dot, k == 0 ? 6 : 4, color);
        }
    }
}
