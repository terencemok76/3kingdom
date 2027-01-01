#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThreeKingdom.Battle;

public partial class LuoyangWindow : Node
{
    public override async void _Ready()
    {
        try
        {
            var scene = GD.Load<PackedScene>(FieldAtlas.LuoyangEast);
            var battle = scene.Instantiate<BattleSceneController>();
            var preview = battle.GetNode<Node2D>("MapRoot/LuoyangPlain/settlements1");
            if (preview.Owner != battle || battle.GetNode<TileMapLayer>("MapRoot/GroundLayer").Visible)
                throw new Exception("Expected authored Luoyang preview");
            preview.SetMeta("preview_probe",true);
            AddChild(battle);
            var camera = battle.GetNode<Camera2D>("Camera2D");
            var map = battle.GetNode<Node2D>("MapRoot");
            var ground = map.GetNode<TileMapLayer>("GroundLayer");
            bool classic = OS.GetCmdlineUserArgs().Contains("--classic-luoyang");
            if (ground.Visible != classic || map.HasNode("LuoyangPlain") == classic)
                throw new Exception("Unexpected Luoyang renderer");
            async Task Capture(string name, int x, int y, float zoom)
            {
                camera.Zoom = Vector2.One*zoom;
                map.Position = camera.GlobalPosition-ground.MapToLocal(new(x,y));
                for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                if (image.SaveJpg($"user://{name}.jpg",.95f) != Error.Ok) throw new Exception(name);
            }
            await Capture("ford",12,13,1);
            await Capture("farms",7,18,1.35f);
            await Capture("ridge",12,6,.75f);
            await Capture("overview",12,12,.46f);
            battle.CheckLuoCrossing(classic);
            if (!classic && (map.GetNode("LuoyangPlain/settlements1") != preview || !preview.HasMeta("preview_probe")))
                throw new Exception("Authored art was replaced");
            await Capture("restored",12,13,1);
            await Capture("village",17,19,1);
            GD.Print("BF2 PASS ",OS.GetUserDataDir());
            GetTree().Quit();
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
}
#endif
