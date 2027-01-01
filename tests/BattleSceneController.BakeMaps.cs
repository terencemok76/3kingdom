#if DEBUG
using Godot;
using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private static readonly Dictionary<string,PackedScene> Fronts=new();
    private static TileSet? _engineeringSet;
    private static void SaveStatic(Node2D root,string path)
    {
        void Assign(Node p)
        {
            foreach(var n in p.GetChildren())
            {
                n.Owner=root;
                if(n.SceneFilePath=="") Assign(n);
            }
        }
        Assign(root);
        Directory.CreateDirectory(Path.GetDirectoryName(ProjectSettings.GlobalizePath(path))!);
        using var scene=new PackedScene();
        if(scene.Pack(root)!=Error.Ok || ResourceSaver.Save(scene,path)!=Error.Ok) throw new Exception(path);
        root.Free();
    }

    internal void CheckOrBakeMap(bool bake)
    {
        string path=StaticMapPath();
        if(path=="") throw new Exception("No map for "+SceneFilePath);
        var live=_luoLandscape ?? _fieldLayer ?? throw new Exception("Missing art "+path);
        if (live==EmbeddedArt)
        {
            if (live!=_staticMap || live.Owner!=this) throw new Exception("Expected embedded map");
            bake=false; // Never overwrite hand-authored scenes with the legacy baker.
        }
        var snapshot=JsonSerializer.Serialize(CreateBattleSaveData().Cells,BattleSaveJsonOptions);
        string baseline=ProjectSettings.GlobalizePath("res://tmpbuild/maps-baseline/"+path.Substring(MapsFolder.Length).Replace("field/NE/","field/")+".txt");
        if(!bake)
        {
            if(live!=_staticMap || live!=EmbeddedArt && live.SceneFilePath!=path) throw new Exception("Fallback "+path);
            if(File.Exists(baseline) && File.ReadAllText(baseline)!=snapshot) throw new Exception("Grid changed "+path);
            if(live.GetNode<TileMapLayer>("Engineering").TileSet==null) throw new Exception("Engineering "+path);
            if(_luoWall!=null && live.GetNodeOrNull<Sprite2D>("Rampart/Gatehouse/Tower")==null)
                throw new Exception("Tower "+path);
            var ground=live.GetNode<ColorRect>(_luoLandscape!=null?"LuoValley":"Land");
            var tex=((ShaderMaterial)ground.Material).GetShaderParameter(_luoLandscape!=null?"land":"layout_mask").As<Texture2D>();
            if(tex==null || tex.GetWidth()!=25) throw new Exception("Mask "+path);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(baseline)!);
        File.WriteAllText(baseline,snapshot);
        var root=new Node2D{Name=live.Name};
        root.SetMeta("west",IsNorthWestSceneVariant());
        if(_ditch!=null)
        {
            Vector3[] Final(List<Vector3> paint)=>paint.GroupBy(v=>(v.X,v.Y)).Select(g=>g.Last()).ToArray();
            root.SetMeta("approach",Final(_recordApproach!));
            root.SetMeta("ditch",Final(_recordDitch!));
        }
        int serial=0;
        foreach(var child in live.GetChildren())
        {
            if(child is SiegeDrawbridge) continue;
            if(child is LuoyangRampart wall)
            {
                string kit=MapsFolder+"components/"+(wall.Region??"capital")+(wall.West?"West":"East")+wall.Arms.Tier+".tscn";
                if(!Fronts.TryGetValue(kit,out var packed))
                {
                    if(!ResourceLoader.Exists(kit) || !OS.GetCmdlineUserArgs().Contains("--opposite"))
                    {
                        var piece=new Node2D{Name="Rampart",ZIndex=wall.ZIndex,TextureFilter=wall.TextureFilter};
                        wall.CaptureInto(piece);
                        SaveStatic(piece,kit);
                    }
                    Fronts[kit]=packed=GD.Load<PackedScene>(kit);
                }
                var assembly=packed.Instantiate<Node2D>();
                assembly.Position=wall.Position;
                root.AddChild(assembly);
            }
            else if(child is BattleLandscape terrain)
            {
                var relief=new Node2D{Name="Relief",Position=terrain.Position,ZIndex=terrain.ZIndex,TextureFilter=terrain.TextureFilter,YSortEnabled=true};
                root.AddChild(relief);
                terrain.CaptureInto(relief);
                foreach(var span in relief.GetChildren().OfType<Node2D>())
                {
                    var data=span.Name.ToString().Split('_').Skip(1).Select(int.Parse).ToArray();
                    span.SetMeta("span",Enumerable.Range(0,data[2]).Select(i=>new Vector2(data[0],data[1])+(data[3]==1?Vector2.Down:Vector2.Right)*i).ToArray());
                }
                foreach(var tree in terrain.GetChildren().OfType<Sprite2D>())
                {
                    var copy=(Sprite2D)tree.Duplicate(0);
                    copy.Name=Path.GetFileNameWithoutExtension(copy.Texture.ResourcePath)+(++serial);
                    relief.AddChild(copy);
                }
            }
            else if(child is TileMapLayer layer)
            {
                const string set=MapsFolder+"components/Engineering.tres";
                if(!ResourceLoader.Exists(set))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(ProjectSettings.GlobalizePath(set))!);
                    if(ResourceSaver.Save(layer.TileSet.Duplicate(),set)!=Error.Ok) throw new Exception(set);
                }
                var copy=(TileMapLayer)layer.Duplicate(0);
                copy.TileSet=_engineeringSet??=GD.Load<TileSet>(set);
                root.AddChild(copy);
            }
            else
            {
                var copy=child.Duplicate(0);
                if(copy is Sprite2D sprite)
                    copy.Name=(sprite.Texture is GradientTexture2D?"Shadow":Path.GetFileNameWithoutExtension(sprite.Texture.ResourcePath))+(++serial);
                root.AddChild(copy);
            }
        }
        foreach(var (grid,house) in _buildingDepthSpritesByGrid)
        {
            var copy=(Sprite2D)house.Duplicate(0);
            foreach(var n in copy.GetChildren()) n.Free();
            copy.SetMeta("building",grid);
            copy.ZIndex=20;
            root.AddChild(copy);
        }
        SaveStatic(root,path);
    }
}
#endif
