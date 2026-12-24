using Godot;

namespace ThreeKingdom.Battle;

// Local to the struck tile. Cosmetic variation never consumes the combat RNG.
internal partial class BattleHitFlash : Node2D
{
    public bool Arrow { get; init; }
    public bool Heavy { get; init; }
    public bool Counter { get; init; }
    private float _age;

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= 0.36f) QueueFree();
        else QueueRedraw();
    }

    public override void _Draw()
    {
        var t = _age / 0.36f;
        var extent = Arrow ? 24f : Heavy ? 52f : 37f;
        var gold = Counter ? new Color("80dcff") : new Color("ffb23e");
        var core = new Color("fff7d6");
        var fade = 1f - t;
        if (t < 0.52f)
        {
            var pulse = 1f - t / 0.52f;
            DrawCircle(Vector2.Zero, extent * 0.55f * pulse, new Color(gold, pulse * 0.34f));
            DrawCircle(Vector2.Zero, extent * 0.28f * pulse, new Color(core, pulse));
            if (!Arrow)
            {
                var radius = extent * 1.45f;
                var start = -1.04f + t * 1.8f;
                var end = Mathf.Min(0.98f, 0.10f + t * 4f);
                var center = Vector2.Left * radius;
                DrawArc(center, radius, start, end, 24, new Color(gold, pulse), 10 * pulse, true);
                DrawArc(center, radius, start, end, 24, new Color(core, pulse), 4 * pulse, true);
            }
        }
        for (var i = 0; i < (Heavy ? 14 : Arrow ? 6 : 9); i++)
        {
            var axis = Vector2.Right.Rotated(i * 2.4f);
            var reach = extent * (0.72f + i % 4 * 0.15f);
            var tip = axis * reach * (1f - fade * fade * 0.84f);
            var tail = tip - axis * reach * 0.42f * fade;
            DrawLine(tail, tip, new Color(gold, fade), 4 * fade, true);
            DrawLine(tail.Lerp(tip, 0.35f), tip, new Color(core, fade), 2 * fade, true);
        }
    }
}
