#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Reflection;
using System.Text;
using ThreeKingdom.Battle;
using static ThreeKingdom.Battle.BattlePresentationSettings;

// Standalone BF1 reference. Exercise the shipped animation player, including its
// uneven atlas columns, mirrored offsets and per-frame cropping.
public partial class BattleScaleAudit : Node2D
{
    private static readonly string[] Units = ["Infantry", "Spearman", "Archer", "Worker", "Cavalry",
        "Car", "CarLadder", "Catapult", "SupplyCar"];
    private static readonly string[] Labels = ["步兵", "槍兵", "弓兵", "工兵", "騎兵", "衝車", "雲梯", "投石車", "糧車"];
    private static readonly float[] Zooms = [MinimumBattleCameraZoom, 1, MaximumBattleCameraZoom];
    private bool _actions;

    public override async void _Ready()
    {
        try
        {
            CheckGrid();
            var paths = typeof(BattleUnitVisualCatalog).GetFields(BindingFlags.Static | BindingFlags.NonPublic)
                .Where(f => f.IsLiteral && f.Name.EndsWith("ScenePath"))
                .Select(f => (string)f.GetRawConstantValue()!).Distinct().Order().ToArray();
            var rows = new StringBuilder("scene\tframe\twidth\theight\tleft\ttop\tright\tbottom\n");
            int frames = 0;
            foreach (string path in paths) frames += Measure(path, rows);
            if (paths.Length < 108) throw new Exception("Incomplete animation catalogue");
            System.IO.File.WriteAllText(ProjectSettings.GlobalizePath("user://bf1.tsv"), rows.ToString());
            if (DisplayServer.GetName() != "headless")
            {
                foreach (string name in new[] { "bf1", "bf1-actions" })
                {
                    _actions = name == "bf1-actions";
                    Board(paths);
                    QueueRedraw();
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var screen = GetViewport().GetTexture().GetImage();
                    if (screen.SavePng($"user://{name}.png") != Error.Ok) throw new Exception("Could not save BF1 board");
                    foreach (var child in GetChildren()) child.Free();
                }
            }
            GD.Print($"BF1 PASS: {paths.Length} scenes / {frames} frames. {OS.GetUserDataDir()}");
            GetTree().Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }

    private void CheckGrid()
    {
        if (CellWidth != 128 || CellHeight != 64 ||
            BattleMapRenderer.GridToWorld(Vector2I.Right) != new Vector2(64, 32) ||
            BattleMapRenderer.GridToWorld(Vector2I.Down) != new Vector2(-64, 32))
            throw new Exception("Ground projection changed");
        var layer = new TileMapLayer { TileSet = BattleTileMapBuilder.CreateSharedTileSet(BattleTileLayerKind.Ground) };
        AddChild(layer);
        var origin = layer.MapToLocal(Vector2I.Zero);
        for (int x = 0; x < BattleMapData.Width; x++)
        for (int y = 0; y < BattleMapData.Height; y++)
        {
            var cell = new Vector2I(x, y);
            if (layer.MapToLocal(cell) - origin != BattleMapRenderer.GridToWorld(cell) ||
                BattleMapRenderer.WorldToGrid(BattleMapRenderer.GridToWorld(cell)) != cell)
                throw new Exception($"Cell round trip failed at {cell}");
        }
        layer.Free();
    }

    private int Measure(string path, StringBuilder rows)
    {
        var player = GD.Load<PackedScene>(path).Instantiate<BattleSpriteAnimationPlayer>();
        if (player.SpriteSheet == null || player.FrameCount < 1 || player.FramesPerSecond <= 0)
            throw new Exception($"Invalid animation {path}");
        AddChild(player);
        var sprite = player.GetNode<Sprite2D>("Sprite");
        using var image = player.SpriteSheet.GetImage();
        if (image.IsCompressed() && image.Decompress() != Error.Ok) throw new Exception(path);
        for (int i = 0; i < player.FrameCount; i++)
        {
            player._Process((i == 0 ? 0.5 : 1) / player.FramesPerSecond);
            var rect = (Rect2I)((AtlasTexture)sprite.Texture).Region;
            if (!new Rect2I(Vector2I.Zero, image.GetSize()).Encloses(rect)) throw new Exception($"{path} crop {i}");
            int l = rect.Size.X, r = -1, t = rect.Size.Y, b = -1;
            for (int y = 0; y < rect.Size.Y; y++)
            for (int x = 0; x < rect.Size.X; x++)
            {
                if (image.GetPixel(rect.Position.X + x, rect.Position.Y + y).A < 0.5f) continue;
                int u = sprite.FlipH ? rect.Size.X - 1 - x : x;
                l = Math.Min(l, u); r = Math.Max(r, u);
                t = Math.Min(t, y); b = Math.Max(b, y);
            }
            if (r < l) throw new Exception($"Empty frame {path} {i}");
            var origin = sprite.GetRect().Position;
            var lift = new Vector2(0, DefaultUnitVisualLift);
            var min = lift + sprite.GlobalTransform * (origin + new Vector2(l, t));
            var max = lift + sprite.GlobalTransform * (origin + new Vector2(r + 1, b + 1));
            rows.AppendLine(FormattableString.Invariant($"{path.GetFile().GetBaseName()}\t{i}\t{max.X-min.X}\t{max.Y-min.Y}\t{min.X}\t{min.Y}\t{max.X}\t{max.Y}"));
        }
        int count = player.FrameCount;
        player.Free();
        return count;
    }

    private void Caption(string text, int x, int y, int size, string color)
    {
        var label = new Label { Text = text, Position = new(x,y) };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color(color));
        AddChild(label);
    }

    private int Columns => _actions ? 5 : Units.Length;
    private int Rows => _actions ? 4 : Zooms.Length;
    private int X(int col) => _actions ? 300 + col * 270 : 129 + col * 174;
    private int Y(int row) => _actions ? 306 + row * 165 : 300 + row * 246;
    private float ScaleAt(int row) => _actions ? 1 : Zooms[row];

    private void Board(string[] paths)
    {
        string[] actions = ["Idle", "Move", "Attack", "Hurt"];
        string[] names = ["待機", "移動", "攻擊", "受擊"];
        Caption("戰場比例校準    /    BF1", 48, 28, 32, "ffdc92");
        Caption(_actions ? "東南向動作   ·   取中間幀     /     十字為格心，菱形為地面投影" :
            "東南向待機   ·   第 1 幀     /     十字為格心，菱形為地面投影", 48, 83, 18, "c0ccc4");
        Caption("128 × 64 px     /     1.00×", 1280, 48, 20, "ffdc92");
        for (int col = 0; col < Columns; col++)
        {
            int x = X(col);
            Caption(Labels[col], x - 22, 127, 22, "f4e9cd");
            for (int row = 0; row < Rows; row++)
            {
                int y = Y(row);
                float zoom = ScaleAt(row);
                if (col == 0) Caption(_actions ? names[row] : FormattableString.Invariant($"{zoom:F2}×"),
                    44, y - 112, 21, "ffdc92");
                var marker = new BattlePieceMarker { Position = new(x, y + DefaultUnitVisualLift * zoom),
                    Scale = Vector2.One * zoom, ProcessMode = ProcessModeEnum.Disabled };
                AddChild(marker);
                string action = _actions ? actions[row] : "Idle";
                marker.SetupSpriteAnimationScene(paths.Single(p => p.EndsWith("/" + Units[col] + action + "Se.tscn")));
                var player = marker.GetChildren().OfType<BattleSpriteAnimationPlayer>().Single();
                player._Process(_actions ? (player.FrameCount / 2 + 0.5) / player.FramesPerSecond : 0);
            }
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0,0,1600,900), new Color("161d20"));
        for (int row = 0; row < Rows; row++)
        {
            float y = Y(row);
            DrawLine(new(32,y+48), new(1568,y+48), new Color("43534e"));
            for (int col = 0; col < Columns; col++)
            {
                var c = new Vector2(X(col), y);
                var dx = Vector2.Right * CellWidth * ScaleAt(row) / 2;
                var dy = Vector2.Down * CellHeight * ScaleAt(row) / 2;
                DrawColoredPolygon([c-dx,c-dy,c+dx,c+dy], new Color("727758"));
                DrawPolyline([c-dx,c-dy,c+dx,c+dy,c-dx], new Color("b1b58a"));
                DrawLine(c-Vector2.Right*6,c+Vector2.Right*6,Colors.White);
                DrawLine(c-Vector2.Down*6,c+Vector2.Down*6,Colors.White);
            }
        }
    }
}
#endif
