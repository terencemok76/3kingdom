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
        var owner = city.OwnerFactionId > 0 ? _text.GetFactionName(_world, city.OwnerFactionId) : _text.T("ui.preview_vacant");
        return _text.Format("fmt.preview_city", _text.GetCityName(city), owner, city.Troops, city.Defense);
    }

    public override void _GuiInput(InputEvent input)
    {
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
            var line = RouteRenderer.GetRoutePoints(c.Id, id, new(c.MapX, c.MapY), new(to.MapX, to.MapY));
            var points = Array.ConvertAll(line, Project);
            DrawPolyline(points, new Color("241909cc"), active ? 6 : 3, true);
            DrawPolyline(points, active ? Gold : new Color("efdeae99"), active ? 3 : 1.5f, true);
        }
        bool Selected(CityData city) => ChoosingVacantCity ? city.Id == _main : city.OwnerFactionId == _selected;
        foreach (var c in _world.Cities.OrderBy(Selected))
        {
            var p = _points[c.Id];
            bool selected = Selected(c);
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
                     .OrderByDescending(c => c.Id == _main).ThenByDescending(Selected))
        {
            bool selected = Selected(c);
            int size = selected ? 19 : 16;
            var name = _text.GetCityName(c);
            var box = font.GetStringSize(name, fontSize: size) + new Vector2(12, 4);
            var center = _points[c.Id];
            foreach (var offset in LabelOffsets(box, selected))
            {
                var rect = new Rect2(center + offset - box / 2, box);
                if (!bounds.Encloses(rect) || rect.Position.Y < bounds.Position.Y + 40 ||
                    _labels.Values.Any(r => r.Grow(3).Intersects(rect)) ||
                    _world.Cities.Any(other => rect.Grow(Selected(other) ? 19 :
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
