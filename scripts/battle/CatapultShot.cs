using Godot;

namespace ThreeKingdom.Battle;

// A single clock drives release, flight and debris. No battle RNG or damage callbacks.
internal partial class CatapultShot : Node2D
{
    private Vector2 _start, _hit, _groundStart, _groundEnd;
    private double _elapsed, _release, _impact;
    private float _rise, _spin;
    private const float Settle = 0.54f;
    private static readonly Vector2[] Stone =
    [
        new(-12, -4), new(-7, -11), new(2, -12), new(10, -7), new(13, 2),
        new(7, 10), new(-3, 12), new(-11, 7)
    ];
    private static readonly Color Ink = new("251e19");
    private static readonly Color Dust = new("d1ad78");

    internal void Setup(Vector2 start, Vector2 hit, Vector2 groundStart, Vector2 groundEnd,
        double release, double impact)
    {
        _start = start;
        _hit = hit;
        _groundStart = groundStart;
        _groundEnd = groundEnd;
        _release = release;
        _impact = impact;
        _rise = Mathf.Clamp(70 + start.DistanceTo(hit) * 0.26f, 95, 205);
        _spin = hit.X >= start.X ? 1 : -1;
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        if (_elapsed >= _impact + Settle) QueueFree();
        else if (_elapsed >= _release) QueueRedraw();
    }

    private Vector2 Flight(float t) =>
        _start.Lerp(_hit, t) + Vector2.Up * (4 * _rise * t * (1 - t));

    public override void _Draw()
    {
        if (_elapsed < _release) return;
        if (_elapsed >= _impact)
        {
            DrawImpact((float)(_elapsed - _impact));
            return;
        }

        var t = (float)((_elapsed - _release) / (_impact - _release));
        var position = Flight(t);
        var ground = _groundStart.Lerp(_groundEnd, t);
        var height = Mathf.Clamp((ground.Y - position.Y) / 200, 0, 1);
        DrawSetTransform(ground, 0, new Vector2(1, 0.42f));
        DrawCircle(Vector2.Zero, 15 - 6 * height, new Color(Ink, 0.43f - 0.29f * height), true, -1, true);
        DrawSetTransform(Vector2.Zero);

        // Small grains shear off along the path. Keep the silhouette clear at the apex.
        for (int i = 1; i <= 7; i++)
        {
            float lag = i * 0.014f;
            if (t < lag) break;
            var grain = Flight(t - lag) + new Vector2(Mathf.Sin(i * 4) * i, i * i * 0.24f);
            DrawCircle(grain, 2.7f - i * 0.25f, new Color(Dust, 0.7f - i * 0.08f));
        }

        var scale = 0.72f + 0.26f * Mathf.Sin(Mathf.Pi * t);
        DrawSetTransform(position, _spin * (0.3f + 4.8f * t), Vector2.One * scale);
        DrawColoredPolygon(Stone, new Color("57493e"));
        DrawColoredPolygon([Stone[0], Stone[1], Stone[2], Stone[3], new(4, -3), new(-5, 0)], new Color("b9a487"));
        DrawColoredPolygon([Stone[0], new(-5, 0), new(-3, 6), Stone[7]], new Color("887561"));
        DrawColoredPolygon([Stone[3], Stone[4], Stone[5], new(4, -3)], new Color("756451"));
        DrawColoredPolygon([Stone[7], new(-3, 6), Stone[5], Stone[6]], new Color("392f28"));
        DrawColoredPolygon([Stone[1], Stone[2], new(2, -9), new(-8, -6)], new Color("dfceb1"));
        DrawColoredPolygon([new(-5, 0), new(4, -3), new(2, 3), new(-3, 6)], new Color("796958"));
        DrawLine(new(-5, 0), new(-1, -4), new Color("514334"), 1.4f, true);
        DrawLine(new(-1, -4), new(-2, -7), new Color("514334"), 1.1f, true);
        DrawLine(Stone[1], Stone[2], new Color("eddbb4"), 3, true);
        for (int i = 0; i < Stone.Length; i++)
            DrawLine(Stone[i], Stone[(i + 1) % Stone.Length], Ink, 1.8f, true);
    }

    private void DrawImpact(float seconds)
    {
        var t = seconds / Settle;
        var spread = 1 - (1 - t) * (1 - t);
        var fade = 1 - t;
        DrawSetTransform(_groundEnd, 0, new Vector2(1, 0.48f));
        DrawCircle(Vector2.Zero, 16 + 22 * spread, new Color(Ink, 0.38f * fade));
        DrawArc(Vector2.Zero, 10 + 65 * spread, 0, Mathf.Tau, 48,
            new Color(Dust, 0.65f * fade * fade), 1 + 5 * fade, true);
        DrawSetTransform(Vector2.Zero);

        for (int i = 0; i < 12; i++)
        {
            var dir = Vector2.FromAngle(i * 2.4f) * new Vector2(1, 0.45f);
            var puff = _groundEnd + dir * (6 + spread * (30 + i % 4 * 8)) + Vector2.Up * (8 + t * (18 + i % 5 * 9));
            var radius = (6 + i % 3 * 3) * (1 + spread);
            DrawCircle(puff, radius, new Color(new Color("896848"), 0.46f * fade), true, -1, true);
            DrawCircle(puff + Vector2.Up * 4, radius * 0.87f, new Color(Dust, 0.55f * fade), true, -1, true);
        }

        // Fragments follow shorter ballistic arcs, landing around the target's feet.
        for (int i = 0; i < 15; i++)
        {
            var u = t * (1.1f + i % 5 * 0.18f);
            if (u >= 1) continue;
            var end = _groundEnd + Vector2.FromAngle(i * 2.4f) * new Vector2(1, 0.46f) * (29 + i % 7 * 9);
            var chip = _hit.Lerp(end, u) + Vector2.Up * (4 * u * (1 - u) * (12 + i % 4 * 11));
            DrawSetTransform(chip, i + u * 8, Vector2.One * (1 - u * u) * (0.6f + i % 3 * 0.26f));
            DrawColoredPolygon([new(-5, 0), new(0, -4), new(4, 1), new(2, 4)], Ink);
            DrawColoredPolygon([new(-5, 0), new(0, -4), new(4, 1)], new Color("b79f80"));
        }
    }
}
