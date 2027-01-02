using Godot;

namespace ThreeKingdom.Map;

// Deterministic brush strokes anchored to the terrain, independent of campaign RNG.
public partial class MapWeather : Node2D
{
    private enum Kind { Snow, Petal, Leaf }
    private readonly record struct Patch(Kind Kind, Vector2 Center, Vector2 Radius, int Count);
    private static readonly Patch[] Patches =
    [
        new(Kind.Snow, new(396, 269), new(139, 84), 86),
        new(Kind.Snow, new(672, 246), new(128, 87), 78),
        new(Kind.Snow, new(840, 193), new(130, 81), 96),
        new(Kind.Snow, new(1022, 157), new(102, 57), 46),
        new(Kind.Petal, new(423, 521), new(92, 65), 5),
        new(Kind.Petal, new(740, 393), new(128, 59), 6),
        new(Kind.Petal, new(888, 505), new(121, 64), 6),
        new(Kind.Petal, new(844, 662), new(106, 59), 5),
        new(Kind.Leaf, new(576, 390), new(115, 64), 5),
        new(Kind.Leaf, new(741, 297), new(106, 61), 5),
        new(Kind.Leaf, new(555, 644), new(123, 59), 6),
        new(Kind.Leaf, new(900, 629), new(132, 72), 6)
    ];

    internal Vector3 Intensity { get; private set; }
    internal bool Reduced { get; set; }
    private GradientTexture2D? _snowDot;
    private double _time;

    internal void SetEnabled(bool enabled)
    {
        Visible = enabled;
        SetProcess(enabled && Intensity != Vector3.Zero);
        if (enabled) QueueRedraw();
    }

    internal void SetSeason(Vector4 weights)
    {
        // Thresholds keep the weaker shoulder-month tint from starting a second effect.
        Intensity = new Vector3(Mathf.SmoothStep(.25f, 1f, weights.W),
            Mathf.SmoothStep(.25f, 1f, weights.X), Mathf.SmoothStep(.30f, 1f, weights.Z));
        SetProcess(Visible && Intensity != Vector3.Zero);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _time += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var patch in Patches)
        {
            float alpha = Intensity[(int)patch.Kind];
            if (alpha <= 0) continue;
            bool snow = patch.Kind == Kind.Snow;
            double motionTime = snow ? _time : _time * .50;
            for (int i = 0; i < patch.Count; i += Reduced && snow ? 2 : 1)
            {
                float seed = i + patch.Center.X * .137f;
                float depth = Mathf.PosMod(seed * .7548777f, 1f);
                float fall = (snow ? 12f : 8f) + 10f * depth;
                float phase = (float)((motionTime * fall / (2 * patch.Radius.Y) + seed * .618034) % 1.0);
                float swing = (float)(motionTime % (Mathf.Tau * 10)) * (snow ? 1.1f : 2.3f) + seed * 4.3f;
                float y = 2 * phase - 1;
                // Stagger the fall phases above and keep each stroke inside its own lane.
                float x = snow
                    ? 2 * Mathf.PosMod(seed * .41421356f, 1f) - 1 + y * .28f + .045f * Mathf.Sin(swing)
                    : 1.68f * ((i + .5f) / patch.Count - .5f) + y * .08f + .055f * Mathf.Sin(swing);
                float edge = 1 - Mathf.SmoothStep(.5f, 1f, x*x + y*y);
                if (edge <= 0) continue;
                var point = patch.Center + new Vector2(x, y) * patch.Radius;
                float opacity = alpha * edge * (.58f + .37f * depth);
                if (snow)
                {
                    float radius = .6f + .88f * depth;
                    if (Reduced)
                    {
                        // Batch soft dots instead of tessellating two circles per flake.
                        _snowDot ??= new GradientTexture2D
                        {
                            Width = 16, Height = 16,
                            Fill = GradientTexture2D.FillEnum.Radial,
                            FillFrom = new Vector2(.5f,.5f), FillTo = new Vector2(1,.5f),
                            Gradient = new Gradient
                            {
                                Colors = [Colors.White, Colors.White, new Color(1,1,1,0)],
                                Offsets = [0f, .45f, 1f]
                            }
                        };
                        var half = Vector2.One * (radius + .55f);
                        DrawTextureRect(_snowDot, new Rect2(point - half, half * 2), false, new Color(1,.99f,.94f,opacity));
                        continue;
                    }
                    DrawCircle(point + new Vector2(.45f,.55f), radius, new Color(.18f,.25f,.32f,.40f*opacity), true, -1, true);
                    DrawCircle(point, radius, new Color(1,.99f,.94f,opacity), true, -1, true);
                    continue;
                }
                bool petal = patch.Kind == Kind.Petal;
                // Balance the different brush widths at half speed (60 s alpha coverage).
                opacity *= petal ? .54f : .51f;
                const float scale = .65f;
                var hue = petal ? new Color("ffd4cb").Lerp(new Color("f19599"),depth)
                    : new Color("fac35d").Lerp(new Color("c34722"),depth);
                var axis = Vector2.FromAngle(.52f + seed + 1.6f * Mathf.Sin(swing));
                var tip = axis * (((petal ? 1.7f : 2.2f) + depth) * scale);
                float fold = (.65f + 1.55f * Mathf.Abs(Mathf.Sin(swing * 2))) * scale;
                DrawLine(point - tip, point + tip, new Color(hue,opacity), fold, true);
                DrawLine(point - tip, point + axis.Orthogonal() * (.85f * scale),
                    new Color(petal ? new Color("fff2dd") : new Color("81361c"),opacity), scale, true);
            }
        }
    }
}
