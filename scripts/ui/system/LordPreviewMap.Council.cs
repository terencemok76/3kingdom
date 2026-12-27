using System;
using System.Linq;
using Godot;
using ThreeKingdom.Data;
using ThreeKingdom.Map;

namespace ThreeKingdom.UI;

internal sealed partial class LordPreviewMap
{
    internal event Action<int>? CouncilCityPressed;
    internal int PendingSource { get; private set; }
    internal float Zoom { get; private set; } = 1;
    internal int PrimaryTarget => _objective;
    internal int SecondaryTarget => _secondary;
    private int _secondary, _scope;
    private float _baseScale = 1;
    private Vector2 _center, _pan, _down, _startPan;
    private bool _held, _dragged;
    private readonly System.Collections.Generic.Dictionary<(int, int), Vector2[]> _roads = new();

    private Vector2[] Road(CityData from, CityData to)
    {
        // A meeting holds a static world. Reuse baked curves across zoom and pan frames.
        var key = (from.Id, to.Id);
        if (_council && _roads.TryGetValue(key, out var cached)) return cached;
        var path = RouteRenderer.GetRoutePoints(from.Id, to.Id, new(from.MapX, from.MapY), new(to.MapX, to.MapY));
        if (_council) _roads[key] = path;
        return path;
    }

    internal void Stage(int city)
    {
        PendingSource = city;
        QueueRedraw();
    }

    internal Vector2 CityPoint(int city) => _points[city];
    private Vector2 AtlasPoint(Vector2 p) => Size / 2 + _pan + (p - _center) * (_baseScale * Zoom);

    internal void ResetAtlas()
    {
        if (_world == null || _background == null || _world.Cities.Count == 0) return;
        var cities = _world.Cities;
        var min = new Vector2(cities.Min(c => c.MapX), cities.Min(c => c.MapY));
        var max = new Vector2(cities.Max(c => c.MapX), cities.Max(c => c.MapY));
        var span = (max - min).Max(_background.GetSize() * 0.25f);
        _center = (min + max) / 2;
        _baseScale = Mathf.Max(0.01f, Mathf.Min((Size.X - 48) / span.X, (Size.Y - 40) / span.Y));
        _held = false;
        MoveView(1, Vector2.Zero);
    }

    private void MoveView(float zoom, Vector2 pan)
    {
        Zoom = Mathf.Clamp(zoom, 1, 8);
        var limit = Size * ((Zoom - 1) / 2);
        _pan = pan.Clamp(-limit, limit);
        _labels.Clear();
        foreach (var city in _world!.Cities) _points[city.Id] = AtlasPoint(new(city.MapX, city.MapY));
        QueueRedraw();
    }

    internal void ZoomAt(float amount, Vector2 mouse)
    {
        float next = Mathf.Clamp(Zoom * amount, 1, 8);
        var offset = mouse - Size / 2;
        MoveView(next, offset - (offset - _pan) * (next / Zoom));
    }

    internal void FramePlan()
    {
        var cities = new[] { PendingSource, _focus, _objective, _secondary, _scope }
            .Where(x => x > 0 && _points.ContainsKey(x)).ToArray();
        if (cities.Length == 0 && _points.ContainsKey(_main)) cities = [_main];
        if (cities.Length == 0) return;
        var area = new Rect2(CityPoint(cities[0]), Vector2.Zero);
        foreach (var city in cities) area = area.Expand(CityPoint(city));
        float zoom = Mathf.Clamp(Mathf.Min((Size.X - 72) / Math.Max(1, area.Size.X / Zoom),
            (Size.Y - 64) / Math.Max(1, area.Size.Y / Zoom)), 1, 4);
        MoveView(zoom, (Size / 2 + _pan - area.GetCenter()) * (zoom / Zoom));
    }

    private void AtlasInput(InputEvent input)
    {
        if (input is InputEventMouseMotion move)
        {
            if (_held && (_dragged || move.Position.DistanceSquaredTo(_down) > 25))
            {
                _dragged = true;
                MoveView(Zoom, _startPan + move.Position - _down);
            }
            MouseDefaultCursorShape = _held && _dragged ? CursorShape.Drag :
                Hit(move.Position) != null ? CursorShape.PointingHand : CursorShape.Arrow;
        }
        if (input is not InputEventMouseButton mouse) return;
        if (mouse.Pressed && mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            ZoomAt(mouse.ButtonIndex == MouseButton.WheelUp ? 1.25f : 0.8f, mouse.Position);
            AcceptEvent();
        }
        if (mouse.ButtonIndex != MouseButton.Left) return;
        AcceptEvent();
        if (mouse.Pressed)
        {
            _held = true;
            _dragged = false;
            _down = mouse.Position;
            _startPan = _pan;
            return;
        }
        bool click = _held && !_dragged && _down.DistanceSquaredTo(mouse.Position) <= 25;
        _held = false;
        MouseDefaultCursorShape = CursorShape.Arrow;
        if (click && Hit(mouse.Position) is { } city) CouncilCityPressed?.Invoke(city.Id);
    }

    internal Vector2[] AttackPath(int target)
    {
        if (target <= 0 || _world?.GetCity(_focus) is not { } from || _world.GetCity(target) is not { } to) return [];
        return Array.ConvertAll(Road(from, to), AtlasPoint);
    }

    private void DrawAttack(int target, bool secondary)
    {
        var line = AttackPath(target);
        DrawDirection(line, secondary, new Color(secondary ? "ffb33e" : "ff513a"));
    }

    private void DrawDirection(Vector2[] line, bool secondary, Color color)
    {
        if (line.Length < 2) return;
        DrawPolyline(line, Ink, secondary ? 4 : 6, true);
        if (!secondary) DrawPolyline(line, color, 3.5f, true);
        float distance = 0;
        for (int i = 1; i < line.Length; i++)
        {
            float length = line[i - 1].DistanceTo(line[i]);
            if (secondary && length > 0)
            {
                // Keep the same dash phase across the short segments of a baked road.
                var direction = (line[i] - line[i - 1]) / length;
                for (float dash = -(distance % 11); dash < length; dash += 11)
                {
                    float start = Math.Max(0, dash), end = Math.Min(length, dash + 7);
                    if (end > start) DrawLine(line[i - 1] + direction * start, line[i - 1] + direction * end, color, 2.5f, true);
                }
            }
            distance += length;
        }
        float remaining = distance * (distance < 60 ? 0.5f : 0.62f);
        for (int i = 1; i < line.Length; i++)
        {
            var delta = line[i] - line[i - 1];
            float length = delta.Length();
            if (length < 0.01f) continue;
            if (remaining > length) { remaining -= length; continue; }
            var direction = delta / length;
            var middle = line[i - 1] + direction * remaining;
            var wing = direction.Orthogonal() * 7;
            var rear = middle - direction * 7;
            DrawColoredPolygon([middle + direction * 9, rear + wing, rear - wing], color);
            break;
        }
    }
}
