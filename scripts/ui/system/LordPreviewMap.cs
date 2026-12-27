using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using ThreeKingdom.Map;

namespace ThreeKingdom.UI;

internal sealed partial class LordPreviewMap : Control
{
    public event Action<int>? FactionSelected;
    public event Action<int>? VacantCitySelected;
    public bool ChoosingVacantCity { get; set; }
    private static readonly Color Gold = new("ffda76");
    private static readonly Color Ink = new("17191e");
    private readonly Dictionary<int, Vector2> _points = new();
    private readonly Dictionary<int, Rect2> _labels = new();
    private Texture2D? _background;
    private WorldState? _world;
    private LocalizationService? _text;
    private int _selected;
    private int _main;
    private bool _council;
    private int _objective;
    private int _focus;

    internal void ShowCouncil(WorldState world, LocalizationService text, int faction, int seat)
    {
        _council = true;
        MouseForcePassScrollEvents = false;
        ShowSelection(world, text, faction, seat);
        Resized += ResetAtlas;
        ResetAtlas();
    }

    internal void Highlight(int focus, int objective, int secondary, int scope)
    {
        if (_focus == focus && _objective == objective && _secondary == secondary && _scope == scope) return;
        _focus = focus;
        _objective = objective;
        _secondary = secondary;
        _scope = scope;
        if (Zoom > 1 && new[] { focus, objective, secondary, scope }.Any(id =>
            _points.TryGetValue(id, out var p) && !new Rect2(Vector2.Zero, Size).Grow(-12).HasPoint(p)))
            FramePlan();
        QueueRedraw();
    }

    public void ShowSelection(WorldState? world, LocalizationService text, int selected, int main)
    {
        _world = world;
        _text = text;
        _selected = selected;
        _main = main;
        if (world != null) _background ??= GD.Load<Texture2D>("res://assets/map/china_map_v2.png");
        QueueRedraw();
    }

    private CityData? Hit(Vector2 point)
    {
        if (_council)
            foreach (var (city, rect) in _labels)
                if (rect.HasPoint(point)) return _world?.GetCity(city);
        int id = -1;
        float nearest = 15 * 15;
        foreach (var (city, center) in _points)
        {
            float distance = point.DistanceSquaredTo(center);
            if (distance > nearest) continue;
            nearest = distance;
            id = city;
        }
        if (id >= 0) return _world?.GetCity(id);
        foreach (var (city, rect) in _labels)
            if (rect.HasPoint(point)) return _world?.GetCity(city);
        return null;
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        if (_world == null || _text == null || Hit(atPosition) is not { } city) return "";
        return CityHint(city);
    }

    internal string CityHint(CityData city)
    {
        if (_world == null || _text == null) return "";
        var owner = city.OwnerFactionId > 0 ? _text.GetFactionName(_world, city.OwnerFactionId) : _text.T("ui.preview_vacant");
        if (_council && _marks.TryGetValue(city.Id, out var mark))
            return _text.GetCityName(city) + " · " + owner + "\n" + mark.Detail;
        if (_council && city.OwnerFactionId != _selected && !_world.CanFactionViewCity(_selected, city.Id))
            return _text.GetCityName(city) + " · " + owner + (_text.IsTraditionalChinese ? "　兵力？　城防？" : " · Troops ? · Defense ?");
        return _text.Format("fmt.preview_city", _text.GetCityName(city), owner, city.Troops, city.Defense);
    }

    public override void _GuiInput(InputEvent input)
    {
        if (_council) { AtlasInput(input); return; }
        if (input is InputEventMouseMotion motion)
            MouseDefaultCursorShape = Hit(motion.Position) is { } hit && (hit.OwnerFactionId == 0) == ChoosingVacantCity
                ? CursorShape.PointingHand : CursorShape.Arrow;
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click &&
            Hit(click.Position) is { } city && (city.OwnerFactionId == 0) == ChoosingVacantCity)
        {
            if (ChoosingVacantCity) VacantCitySelected?.Invoke(city.Id);
            else FactionSelected?.Invoke(city.OwnerFactionId);
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        _points.Clear();
        _labels.Clear();
        if (_world == null || _background == null || _text == null) return;
        var textureSize = _background.GetSize();
        float scale = Mathf.Min(Size.X / textureSize.X, Size.Y / textureSize.Y);
        var bounds = new Rect2((Size - textureSize * scale) / 2, textureSize * scale);
        if (_council && _world.Cities.Count > 0)
        {
            scale = _baseScale * Zoom;
            bounds = new Rect2(AtlasPoint(Vector2.Zero), textureSize * scale);
        }
        Vector2 Project(Vector2 v) => bounds.Position + v * scale;
        DrawTextureRect(_background, bounds, false, new Color(0.78f, 0.78f, 0.78f));
        DrawRect(bounds, new Color("ac8846"), false, 2);
        foreach (var c in _world.Cities) _points[c.Id] = Project(new(c.MapX, c.MapY));
        var roads = new HashSet<(int, int)>();
        foreach (var c in _world.Cities)
        foreach (int id in c.ConnectedCityIds)
        {
            if (!roads.Add((Math.Min(c.Id, id), Math.Max(c.Id, id))) || _world.GetCity(id) is not { } to) continue;
            bool active = Selected(c) || Selected(to);
            var line = Road(c, to);
            if (line.Length < 2) continue;
            var points = Array.ConvertAll(line, Project);
            DrawPolyline(points, new Color("241909cc"), _council ? 2 : active ? 6 : 3, true);
            DrawPolyline(points, active ? Gold : new Color("efdeae99"), _council ? 1 : active ? 3 : 1.5f, true);
        }
        if (_council)
        {
            if (_defending != 0)
            {
                DrawSupport();
                DrawAttack(_defending, false);
            }
            else
            {
                DrawAttack(_secondary, true);
                DrawAttack(_objective, false);
            }
        }
        bool Selected(CityData city) => ChoosingVacantCity ? city.Id == _main : city.OwnerFactionId == _selected;
        foreach (var c in _world.Cities.OrderBy(Selected))
        {
            var p = _points[c.Id];
            bool selected = Selected(c);
            if (_council)
            {
                bool marked = c.Id == _focus || c.Id == _objective || c.Id == _main || c.Id == _secondary || c.Id == _scope;
                float r = marked ? 7 : selected ? 5 : 4;
                if (_marks.TryGetValue(c.Id, out var mark))
                {
                    DrawCircle(p, r + 5, new Color(mark.Color, 0.32f));
                    DrawCircle(p, r + 3, mark.Color);
                }
                if (marked) DrawArc(p, r + 5, 0, Mathf.Tau, 32, c.Id == _objective ? new Color("ff6749") :
                    c.Id == _secondary ? new Color("ffad42") : c.Id == _scope ? new Color("98ebd2") : Gold, 2, true);
                if (c.Id == PendingSource) DrawArc(p, 16, 0, Mathf.Tau, 32, Colors.White, 2, true);
                DrawCircle(p, r + 2, selected ? Gold : Ink);
                DrawCircle(p, r, mark?.Color ?? MapController.GetFactionColor(_world, c.OwnerFactionId));
                if (c.Id == _main) DrawCircle(p, 3, Gold);
                continue;
            }
            float radius = selected ? 11 : c.OwnerFactionId > 0 ? 8 : 5;
            if (selected) DrawCircle(p, 18, Ink);
            DrawCircle(p, radius + (selected ? 5 : 2), selected ? Gold : Ink);
            DrawCircle(p, radius, ChoosingVacantCity && c.OwnerFactionId == 0 ? Gold : MapController.GetFactionColor(_world, c.OwnerFactionId));
            if (c.Id == _main)
            {
                DrawCircle(p, 10, Ink);
                var star = Enumerable.Range(0, 10).Select(i => p + Vector2.Up.Rotated(i * Mathf.Pi / 5) * (i % 2 == 0 ? 11 : 5)).ToArray();
                DrawColoredPolygon(star, Gold);
            }
        }

        var font = GetThemeDefaultFont();
        foreach (var c in _world.Cities.Where(c => (c.OwnerFactionId == 0) == ChoosingVacantCity)
                     .OrderByDescending(c => _defending > 0 && c.Id == _defending)
                     .ThenByDescending(c => _council && c.Id == _objective).ThenByDescending(c => _council && c.Id == _focus)
                     .ThenByDescending(c => _defending > 0 && _marks.ContainsKey(c.Id))
                     .ThenByDescending(c => c.Id == _main).ThenByDescending(Selected))
        {
            bool selected = Selected(c);
            int size = _council ? (selected ? 15 : 13) : selected ? 19 : 16;
            var name = _text.GetCityName(c);
            if (_marks.TryGetValue(c.Id, out var intel)) name += " " + intel.Tag;
            var box = font.GetStringSize(name, fontSize: size) + new Vector2(12, 4);
            var center = _points[c.Id];
            if (_council && !new Rect2(Vector2.Zero, Size).HasPoint(center)) continue;
            foreach (var offset in LabelOffsets(box, selected || _council && c.Id == _objective))
            {
                var rect = new Rect2(center + offset - box / 2, box);
                if ((_council ? !new Rect2(Vector2.Zero, Size).Encloses(rect) :
                    !bounds.Encloses(rect) || rect.Position.Y < bounds.Position.Y + 40) ||
                    _labels.Values.Any(r => r.Grow(3).Intersects(rect)) ||
                    _world.Cities.Any(other => rect.Grow(_council ? 8 : Selected(other) ? 19 :
                        other.OwnerFactionId > 0 ? 12 : 9).HasPoint(_points[other.Id]))) continue;
                _labels[c.Id] = rect;
                if (selected)
                {
                    var start = center + offset.Normalized() * 15;
                    DrawLine(start, rect.GetCenter(), Ink, 5, true);
                    DrawLine(start, rect.GetCenter(), Gold, 2, true);
                }
                DrawRect(rect, selected ? Gold : new Color("14161bd9"));
                DrawString(font, rect.Position + new Vector2(6, 2 + font.GetAscent(size)), name, fontSize: size, modulate: selected ? Ink : Colors.White);
                break;
            }
        }
        if (_council) return;
        DrawRect(new Rect2(bounds.Position, new Vector2(bounds.Size.X, 38)), new Color("11141bea"));
        DrawString(font, bounds.Position + new Vector2(0, 26), _text.T(ChoosingVacantCity ? "custom.legend" : "ui.preview_legend"), HorizontalAlignment.Center, bounds.Size.X, 17, Gold);
    }

    private static IEnumerable<Vector2> LabelOffsets(Vector2 box, bool selected)
    {
        var gap = box / 2 + Vector2.One * (selected ? 21 : 13);
        yield return Vector2.Down * gap.Y;
        yield return Vector2.Up * gap.Y;
        yield return Vector2.Right * gap.X;
        yield return Vector2.Left * gap.X;
        if (!selected) yield break;
        // Dense central plains may need a callout beyond the nearest row of cities.
        for (int radius = 40; radius <= 200; radius += 10)
        for (int i = 0; i < 24; i++)
            yield return Vector2.Down.Rotated(i * Mathf.Tau / 24) * radius;
    }
}
