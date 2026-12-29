#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Battle;

public partial class LuoyangSiegeWindow : Node
{
    public override async void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            bool west = args.Contains("--west");
            var tree = GetTree();
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            var scene = GD.Load<PackedScene>(west ? "res://scenes/battle/BattleSceneNorthWest.tscn" :
                "res://scenes/battle/BattleScene.tscn");
            var battle = scene.Instantiate<BattleSceneController>();
            // Scene setup resolves directional scenario resources from CurrentScene.
            tree.CurrentScene = null;
            tree.Root.AddChild(battle);
            tree.CurrentScene = battle;
            var camera = battle.GetNode<Camera2D>("Camera2D");
            var map = battle.GetNode<Node2D>("MapRoot");
            var ground = map.GetNode<TileMapLayer>("GroundLayer");
            async Task Shot(string name,float zoom,int distance)
            {
                camera.Zoom = Vector2.One*zoom;
                var focus = west ? new Vector2I(7+distance,13) : new Vector2I(12,7+distance);
                map.Position = camera.GlobalPosition-ground.MapToLocal(focus)+new Vector2(-110,zoom>1 ? 206 : 155);
                for (int i=0;i<4;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                if (image.SaveJpg($"user://{name}.jpg",.96f) != Error.Ok) throw new Exception(name);
            }
            await battle.CheckLuoSiege(west,args.Contains("--classic-luoyang"),Shot);
            GD.Print("BF3 PASS ",OS.GetUserDataDir());
            tree.Quit();
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
#endif
