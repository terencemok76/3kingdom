using Godot;

namespace ThreeKingdom.Battle;

internal enum BattleHighlightVisualKind
{
    Movable,
    WallTopMovable,
    MoveCanAttack,
    MoveCannotAttack,
    WallTopMoveCanAttack,
    WallTopMoveCannotAttack,
    Attackable,
    Workable,
    AttackerRetreatExit,
    DefenderRetreatExit,
    Selected
}

public partial class BattleHighlightRenderer : Node2D
{
    private const string OverlayAtlasPath = "res://assets/battle/overlay/overlay.png";
    private const int OverlayTileWidth = BattlePresentationSettings.CellWidth;
    private const int OverlayTileHeight = BattlePresentationSettings.CellHeight;
    private const int WallTopWaypointTileIndex = 2;

    private static readonly Texture2D? OverlayAtlasTexture = GD.Load<Texture2D>(OverlayAtlasPath);

    private BattleHighlightVisualKind _visualKind;
    private bool _hasVisual;

    internal void Configure(BattleHighlightVisualKind visualKind)
    {
        _visualKind = visualKind;
        _hasVisual = true;
        QueueRedraw();
    }

    private (Vector2 Point, Vector2 Direction, bool Stair, bool Ally)[]? _route;

    internal void SetRoute((Vector2 Point, Vector2 Direction, bool Stair, bool Ally)[] steps)
    {
        _route = steps;
        QueueRedraw();
    }

    private (Vector2 Foot, Vector2 Top, bool Hover, bool Down)[]? _stairs;

    internal void SetStairs((Vector2 Foot, Vector2 Top, bool Hover, bool Down)[] stairs)
    {
        _stairs = stairs;
        QueueRedraw();
    }

    private void DrawStairBadge(Vector2 center, bool down, bool hover)
    {
        var ink = new Color("211b17");
        var gold = new Color(hover ? "fff4ac" : "ebc574");
        var at = center + new Vector2(0, 10);
        DrawCircle(at, 12, ink);
        DrawArc(at, 12, 0, Mathf.Tau, 32, gold, hover ? 2 : 1, true);
        var dir = down ? 1 : -1;
        for (var i = 0; i < 3; i++)
        {
            var p = at + new Vector2(-8 + i * 4, 4 + (i - 1) * 3 * dir);
            DrawLine(p, p + new Vector2(4, 0), gold, 2);
        }
        var tip = at + new Vector2(4, -4 + dir * 3);
        DrawPolyline(new[] { tip + new Vector2(-3, -3 * dir), tip, tip + new Vector2(3, -3 * dir) }, gold, 2, true);
    }

    public override void _Draw()
    {
        if (_stairs != null)
        {
            foreach (var (foot, top, hover, down) in _stairs)
            {
                if (hover)
                {
                    var from = down ? top : foot;
                    var to = down ? foot : top;
                    var dir = (to - from).Normalized();
                    var tip = to + new Vector2(0, 10) - dir * 16;
                    var side = dir.Orthogonal() * 5;
                    DrawDashedLine(from + new Vector2(0, 10), tip, new Color("ffdf89"), 2, 5);
                    DrawPolyline(new[] { tip - dir * 8 + side, tip, tip - dir * 8 - side }, new Color("ffdf89"), 3, true);
                }
                DrawStairBadge(foot, false, hover);
                DrawStairBadge(top, true, hover);
            }
            return;
        }
        if (_route != null)
        {
            foreach (var (point, direction, stair, ally) in _route)
            {
                var color = stair ? new Color("ffdb72") : new Color("75edff");
                var side = direction.Orthogonal();
                var at = point + (ally ? new Vector2(0, 12) : Vector2.Zero);
                var size = ally || stair ? 7f : 4f;
                var tip = at + direction * size;
                var tail = at - direction * size;
                var points = new[] { tail + side * size, tip, tail - side * size };
                DrawPolyline(points, new Color("102534"), 6f, true);
                DrawPolyline(points, color, 3f, true);
            }
            return;
        }
        if (!_hasVisual)
        {
            return;
        }

        switch (_visualKind)
        {
            case BattleHighlightVisualKind.Movable:
                DrawDiamond(44.0f, 22.0f, new Color(0.42f, 0.78f, 0.96f, 0.24f), new Color(0.72f, 0.92f, 1.0f, 0.72f), 2.0f);
                break;
            case BattleHighlightVisualKind.WallTopMovable:
                if (!DrawOverlayAtlasTile(WallTopWaypointTileIndex))
                {
                    DrawDiamond(44.0f, 22.0f, new Color(0.98f, 0.70f, 0.22f, 0.26f), new Color(1.0f, 0.88f, 0.46f, 0.78f), 2.0f);
                }
                break;
            case BattleHighlightVisualKind.MoveCanAttack:
                DrawDiamond(44.0f, 22.0f, new Color(0.20f, 0.82f, 0.38f, 0.28f), new Color(0.56f, 1.0f, 0.68f, 0.90f), 2.0f);
                break;
            case BattleHighlightVisualKind.MoveCannotAttack:
                DrawDiamond(44.0f, 22.0f, new Color(0.98f, 0.76f, 0.16f, 0.30f), new Color(1.0f, 0.92f, 0.48f, 0.92f), 2.0f);
                break;
            case BattleHighlightVisualKind.WallTopMoveCanAttack:
                DrawWallTopMoveDiamond(new Color(0.20f, 0.82f, 0.38f, 0.20f), new Color(0.56f, 1.0f, 0.68f, 0.96f));
                break;
            case BattleHighlightVisualKind.WallTopMoveCannotAttack:
                DrawWallTopMoveDiamond(new Color(0.98f, 0.76f, 0.16f, 0.22f), new Color(1.0f, 0.92f, 0.48f, 0.98f));
                break;
            case BattleHighlightVisualKind.Attackable:
                DrawDiamond(44.0f, 22.0f, new Color(0.96f, 0.34f, 0.28f, 0.22f), new Color(1.0f, 0.70f, 0.62f, 0.78f), 2.0f);
                break;
            case BattleHighlightVisualKind.Workable:
                DrawDiamond(44.0f, 22.0f, new Color(0.34f, 0.82f, 0.44f, 0.24f), new Color(0.72f, 1.0f, 0.68f, 0.84f), 2.0f);
                break;
            case BattleHighlightVisualKind.AttackerRetreatExit:
                DrawDiamond(44.0f, 22.0f, new Color(0.92f, 0.28f, 0.24f, 0.20f), new Color(1.0f, 0.62f, 0.54f, 0.92f), 2.5f);
                break;
            case BattleHighlightVisualKind.DefenderRetreatExit:
                DrawDiamond(44.0f, 22.0f, new Color(0.18f, 0.48f, 0.94f, 0.20f), new Color(0.56f, 0.80f, 1.0f, 0.92f), 2.5f);
                break;
            case BattleHighlightVisualKind.Selected:
                DrawDiamond(54.0f, 27.0f, new Color(1.0f, 0.93f, 0.45f, 0.22f), new Color(1.0f, 0.98f, 0.72f, 0.95f), 3.0f);
                break;
        }
        if (_visualKind is BattleHighlightVisualKind.MoveCanAttack or BattleHighlightVisualKind.WallTopMoveCanAttack)
            DrawMoveMark(true);
        else if (_visualKind is BattleHighlightVisualKind.MoveCannotAttack or BattleHighlightVisualKind.WallTopMoveCannotAttack)
            DrawMoveMark(false);
    }

    private void DrawMoveMark(bool enough)
    {
        var center = new Vector2(0, 9);
        var ink = new Color("171511");
        if (enough)
        {
            DrawArc(center, 5, 0, Mathf.Tau, 20, ink, 5, true);
            DrawArc(center, 5, 0, Mathf.Tau, 20, new Color("afffc4"), 2.5f, true);
        }
        else
        {
            var half = new Vector2(7, 0);
            DrawLine(center - half, center + half, ink, 6, true);
            DrawLine(center - half, center + half, new Color("fff095"), 3, true);
        }
    }

    private void DrawDiamond(float halfWidth, float halfHeight, Color fillColor, Color borderColor, float borderWidth)
    {
        var points = new[]
        {
            new Vector2(0.0f, -halfHeight),
            new Vector2(halfWidth, 0.0f),
            new Vector2(0.0f, halfHeight),
            new Vector2(-halfWidth, 0.0f)
        };
        var colors = new[] { fillColor, fillColor, fillColor, fillColor };
        DrawPolygon(points, colors);
        var outlinePoints = new[]
        {
            points[0],
            points[1],
            points[2],
            points[3],
            points[0]
        };
        DrawPolyline(outlinePoints, borderColor, borderWidth, true);
    }

    private void DrawWallTopMoveDiamond(Color fillColor, Color borderColor)
    {
        DrawOverlayAtlasTile(WallTopWaypointTileIndex);
        DrawDiamond(44.0f, 22.0f, fillColor, borderColor, 2.5f);
    }

    private bool DrawOverlayAtlasTile(int tileIndex)
    {
        if (OverlayAtlasTexture == null)
        {
            return false;
        }

        var region = new Rect2(tileIndex * OverlayTileWidth, 0.0f, OverlayTileWidth, OverlayTileHeight);
        var destination = new Rect2(-OverlayTileWidth * 0.5f, -OverlayTileHeight * 0.5f, OverlayTileWidth, OverlayTileHeight);
        DrawTextureRectRegion(OverlayAtlasTexture, destination, region);
        return true;
    }
}
