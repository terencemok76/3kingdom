#if DEBUG
using Godot;
using System;
using System.Linq;
using System.Text.Json;
using ThreeKingdom.Data;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    internal void PreviewHeaderLanguage(ThreeKingdom.Core.GameLanguage language)
    {
        _localization.SetLanguage(language);
        ConfigureHud();
    }

    private void CheckLuoyangPass()
    {
        if (SceneFilePath != FieldAtlas.LuoyangWest) return;
        var cells=_mapData!.Cells.Cast<BattleCellData>().ToArray();
        if (cells.Count(c=>c.HillAtlasCoords.X>=0)!=107 || cells.Count(c=>c.IsDefenseOutpost)!=3 ||
            cells.Count(c=>c.Terrain==BattleTerrainType.River)!=74)
            throw new Exception("Luoyang hills, posts or river");
    }

    internal void CheckWestField(BattleSceneController east)
    {
        if (_staticMap==null || !FieldAtlas.IsWest(SceneFilePath) ||
            !_staticMap.GetNode<TileMapLayer>("Engineering").GlobalTransform.IsEqualApprox(_groundLayer!.GlobalTransform))
            throw new Exception("West static map "+SceneFilePath);
        TileMapLayer Layer(string name)=>east.GetNode<TileMapLayer>("MapRoot/"+name+"Layer");
        var definition=(BattleScenarioDefinition)east.ScenarioDefinition!;
        var original=BattleMapData.CreateFromTileMapLayers(Layer("Ground"),Layer("Moat"),Layer("Object"),
            Layer("Castle"),Layer("Overlay"),definition);
        {
            CheckLuoyangPass();
            var art = _staticMap;
            if (!art.Transform.IsEqualApprox(Transform2D.Identity) ||
                !art.GetNode<ColorRect>("Land").GetInstanceShaderParameter("quarter_turn").AsBool())
                throw new Exception("Expected upright art and rotated land");
            foreach (var sprite in art.GetChildren().OfType<Sprite2D>())
            {
                if (sprite.HasMeta("building") && !_buildingDepthSpritesByGrid.ContainsKey(sprite.GetMeta("building").AsVector2I()))
                    throw new Exception("Detached house "+sprite.Name);
                if (sprite.HasMeta("jetty") && WorkCell(sprite.GetMeta("jetty").AsVector2I()).Terrain!=BattleTerrainType.River)
                    throw new Exception("Detached jetty "+sprite.Name);
            }
        }
        foreach (var a in original.Cells.Cast<BattleCellData>())
        {
            var b=_mapData!.GetCell(a.Grid.Y,24-a.Grid.X);
            if(a.Terrain!=b.Terrain || a.Structure!=b.Structure ||
                (FieldAtlas.SceneCity(SceneFilePath)>=13 && a.DeploymentZone!=b.DeploymentZone) ||
                a.BlocksMovement!=b.BlocksMovement || a.MovementCost!=b.MovementCost ||
                a.HasBridgeVisual!=b.HasBridgeVisual || a.HasBridgeVisual && a.BridgeFlipHorizontally==b.BridgeFlipHorizontally)
                throw new Exception($"West grid {SceneFilePath} {a.Grid}");
        }
        foreach(var span in _staticMap.GetNode<Node2D>("Relief").GetChildren().OfType<Node2D>().Where(s=>s.HasMeta("span")))
            if(!span.Visible || span.GetMeta("span").AsVector2Array().Any(g=>!IsPermanentSpan(WorkCell((Vector2I)g))))
                throw new Exception($"Detached bridge {SceneFilePath} {span.Name}");
        var units=GetAllBattlePieces().ToArray();
        var zoom=_camera!.Zoom;
        _camera.Zoom=Vector2.One*BattlePresentationSettings.MinimumBattleCameraZoom;
        var north=GetClampedMapPosition(_camera.GlobalPosition-_groundLayer.MapToLocal(Vector2I.Zero));
        var top=GetViewportRect().Size.Y/2+(north.Y-_camera.GlobalPosition.Y)*_camera.Zoom.Y;
        if(top<_topBar!.GetGlobalRect().End.Y+22) throw new Exception("North corner behind header");
        _camera.Zoom=zoom;
        if(units.Length!=12) throw new Exception("West roster "+SceneFilePath);
        var targets=WestFormationTargets(definition);
        foreach(var (key,grid) in _mapData!.ScenarioDefinition.UnitSpawnGrids)
            if(GetManhattanDistance(targets[key],grid)>3 ||
                !units.Any(p=>p.Grid.Grid==grid && p.Occupant.Marker?.Name==key))
                throw new Exception($"West spawn {SceneFilePath} {key}");
        foreach(bool attack in new[]{true,false})
        {
            int Depth(Vector2I g)=>attack?48-g.X-g.Y:g.X+g.Y;
            var team=new CampaignBattleTeamData { Side=attack?CampaignBattleSide.Attacker:CampaignBattleSide.Defender,
                ReinforcementOrderId=1 };
            var exits=GetRetreatExitGrids(attack).ToHashSet();
            var kind=attack?BattleHighlightVisualKind.AttackerRetreatExit:BattleHighlightVisualKind.DefenderRetreatExit;
            var occupied=units.Select(p=>p.Grid.Grid).ToHashSet();
            var own=units.Where(p=>IsAttackerPiece(p.Occupant)==attack).ToArray();
            var zone=attack?BattleDeploymentZone.Attacker:BattleDeploymentZone.Defender;
            bool authored=_staticMap.HasMeta("turn_exits");
            var sourceExits=attack?definition.AttackerRetreatExitGrids:definition.DefenderRetreatExitGrids;
            if(authored && !exits.SetEquals(sourceExits.Select(WestCell)))
                throw new Exception("Mismatched rotated exits "+SceneFilePath);
            if(exits.Count!=8 || !exits.SetEquals(GetCampaignSpawnGrids(team,occupied)) ||
                exits.Any(g=>(!authored && Depth(g)>10) || !_highlightDepthVisuals.Any(v=>v.Name==$"Highlight_{kind}_{g.X}_{g.Y}_L0") ||
                    !CanRetreatFromGrid(ToGroundGridKey(g),own[0].Occupant)) ||
                own.Any(p=>_mapData.GetCell(p.Grid.X,p.Grid.Y).DeploymentZone!=zone))
                throw new Exception($"Corner {SceneFilePath} attack={attack}");
            var slots=_mapData.Cells.Cast<BattleCellData>().Where(c=>c.DeploymentZone==zone).ToArray();
            bool valley=FieldAtlas.SceneCity(SceneFilePath)==4 && FieldAtlas.MapId(SceneFilePath)==FieldAtlas.DefaultMap;
            bool ambush=FieldAtlas.SceneCity(SceneFilePath)==10 && FieldAtlas.MapId(SceneFilePath)==FieldAtlas.DefaultMap;
            bool relief=FieldAtlas.MapId(SceneFilePath)=="02_Yongqiu";
            bool InZone(Vector2I g)
            {
                if(ambush && !attack) return g.X<=17 && g.Y<=13;
                if(relief) return attack ? (g.X<=8 && g.Y<=6) || (g.X>=17 && g.Y>=16) : g.X<=12 && g.Y>=8;
                return attack?g.X>=14:g.X<=(valley?13:10);
            }
            if(relief && attack && (!own.Any(u=>u.Grid.X<=8) || !own.Any(u=>u.Grid.X>=17)) ||
               ambush && !attack && (!own.Any(u=>u.Grid.X<=7) || !own.Any(u=>u.Grid.X>=14)))
                throw new Exception("Missing detached wing "+SceneFilePath);
            bool split=FieldAtlas.SceneCity(SceneFilePath)>=13 && authored;
            // The small island at Wu and the Chaisang headland lack four
            // clear rows. Check the two constrained defender exits separately.
            int Clearance(Vector2I exit)
            {
                if(attack) return 4;
                if(valley) return 2;
                if(FieldAtlas.MapId(SceneFilePath)!=FieldAtlas.DefaultMap) return 4;
                var ne=new Vector2I(24-exit.Y,exit.X);
                return FieldAtlas.SceneCity(SceneFilePath) switch
                {
                    23 when ne.X==19 && ne.Y is 12 or 13 => 2,
                    25 when ne.X>=22 && ne.Y is >=9 and <=12 => 2,
                    _ => 4
                };
            }
            if(slots.Length!=12 || slots.Any(c=>(split
                ? units.Any(u=>IsAttackerPiece(u.Occupant)!=attack && GetManhattanDistance(c.Grid,u.Grid.Grid)<3)
                : Depth(c.Grid)<9 || !InZone(c.Grid)) ||
                exits.Any(g=>GetManhattanDistance(c.Grid,g)<Clearance(g))))
                throw new Exception($"Compressed formation {SceneFilePath} attack={attack}");
            occupied.UnionWith(exits);
            if(GetCampaignSpawnGrids(team,occupied).Any()) throw new Exception("Blocked reinforcement leaked");
            // A dispersed formation may need several turns to reach the rear.
            if(!own.Any(p=>GetAiRetreatExitAdvanceGrid(p.Grid,p.Occupant) is {} next && next!=p.Grid))
                throw new Exception($"No AI retreat path {SceneFilePath} attack={attack}");
        }
    }

    internal void CheckAuthoredFieldRoutes()
    {
        var units=GetAllBattlePieces().ToArray();
        if(units.Length!=12) throw new Exception("Roster "+SceneFilePath);
        if(FieldAtlas.SceneCity(SceneFilePath)==10 && FieldAtlas.MapId(SceneFilePath)==FieldAtlas.DefaultMap &&
           (_mapData!.ScenarioDefinition.TimeOfDay!=BattleTimeOfDay.Night || _mapData.Cells.Cast<BattleCellData>().Count(c=>c.HasBridgeVisual)!=3))
            throw new Exception("Wei night crossing "+SceneFilePath);
        var reachable=new System.Collections.Generic.HashSet<Vector2I>{units[0].Grid.Grid};
        var pending=new System.Collections.Generic.Queue<Vector2I>(reachable);
        while(pending.TryDequeue(out var g))
            foreach(var d in new[]{Vector2I.Up,Vector2I.Down,Vector2I.Left,Vector2I.Right})
            {
                var n=g+d;
                if(!IsWithinMap(n)) continue;
                var c=_mapData!.GetCell(n.X,n.Y);
                if(!c.BlocksMovement && c.Terrain!=BattleTerrainType.Forest && reachable.Add(n)) pending.Enqueue(n);
            }
        if(units.Any(u=>!reachable.Contains(u.Grid.Grid)) ||
           _mapData!.Cells.Cast<BattleCellData>().Any(c=>(c.IsDefenseOutpost || c.DeploymentZone!=BattleDeploymentZone.None) && !reachable.Contains(c.Grid)) ||
           new[]{true,false}.Any(side=>GetRetreatExitGrids(side).Distinct().Count(reachable.Contains)!=8))
            throw new Exception("Disconnected exits or deployment "+SceneFilePath);
    }

    internal void CheckNorthernField(int city,string map)
    {
        CheckMapSnapshot(city,map);
        var units=GetAllBattlePieces().ToArray();
        var key=FieldAtlas.SceneTitleKey(SceneFilePath) ?? throw new Exception(map);
        var label=GetNode<Label>("UiLayer/TopBar/TopBorder/TopHeaderRow/BattlePlaceLabel");
        if(units.Length!=12 || label.Text!=_localization.T(key) || label.Text==key ||
           (!_staticMap!.HasNode("Relief/NorthernSite") && !_staticMap.HasNode("NorthernSite")) || _groundLayer!.Visible)
            throw new Exception($"Northern scene {map} {label.Text}");
        var reachable=new System.Collections.Generic.HashSet<Vector2I>{units[0].Grid.Grid};
        var pending=new System.Collections.Generic.Queue<Vector2I>(reachable);
        while(pending.TryDequeue(out var g))
            foreach(var d in new[]{Vector2I.Up,Vector2I.Down,Vector2I.Left,Vector2I.Right})
            {
                var n=g+d;
                if(!IsWithinMap(n)) continue;
                var c=_mapData!.GetCell(n.X,n.Y);
                if(!c.BlocksMovement && c.Terrain!=BattleTerrainType.Forest && reachable.Add(n)) pending.Enqueue(n);
            }
        if(units.Any(u=>!reachable.Contains(u.Grid.Grid)) ||
            new[]{true,false}.Any(side=>GetRetreatExitGrids(side).Count(reachable.Contains)!=8))
            throw new Exception("Northern route "+map);
        if(city is >=5 and <=8)
        {
            var cells=_mapData!.Cells.Cast<BattleCellData>().ToArray();
            if(cells.Count(c=>c.IsDefenseOutpost)!=3 ||
                (city==5) != cells.Any(c=>c.Terrain==BattleTerrainType.River) ||
                (city==8) != (_mapData.ScenarioDefinition.TimeOfDay==BattleTimeOfDay.Night))
                throw new Exception("Hebei terrain or time "+map);
        }
        if(city is >=10 and <=13)
        {
            var cells=_mapData!.Cells.Cast<BattleCellData>().ToArray();
            var site=_staticMap.GetNode<Sprite2D>("NorthernSite");
            if(!site.Texture.ResourcePath.EndsWith("/central_sites.png") ||
               cells.Count(c=>c.IsDefenseOutpost)!=3 || cells.Any(c=>c.HasBridgeVisual) ||
               (city==13)!=(_mapData.ScenarioDefinition.TimeOfDay==BattleTimeOfDay.Dawn))
                throw new Exception("Central field terrain or time "+map);
        }
        if(city>=13)
        {
            var cells=_mapData!.Cells.Cast<BattleCellData>().ToArray();
            var site=_staticMap.GetNodeOrNull<Sprite2D>("NorthernSite") ?? _staticMap.GetNode<Sprite2D>("Relief/NorthernSite");
            var region=new[]{"central","huai","eastern","jiangdong","western","jingzhou","relay_shu","frontier","garrisons","southern"}[(city-10)/4];
            if(!site.Texture.ResourcePath.EndsWith("/"+region+"_sites.png") ||
               cells.Count(c=>c.IsDefenseOutpost)!=3 ||
               (site.HasMeta("building") ? !_buildingDepthSpritesByGrid.ContainsKey(site.GetMeta("building").AsVector2I()) : !site.Visible) ||
               !cells.Where(c=>c.IsDefenseOutpost).All(c=>_outpostOwnerFlagsByGrid.ContainsKey(c.Grid)) ||
               (city is 29 or 34 or 47)!=(_mapData.ScenarioDefinition.TimeOfDay==BattleTimeOfDay.Night))
                throw new Exception($"BF13G {map} {site.Texture.ResourcePath} visible={site.Visible} posts={cells.Count(c=>c.IsDefenseOutpost)} flags={_outpostOwnerFlagsByGrid.Count} time={_mapData.ScenarioDefinition.TimeOfDay}");
            CheckAuthoredFieldRoutes();
        }
        GD.Print("Northern routes PASS ",SceneFilePath);
    }

    internal void CheckFerry()
    {
        CheckMapSnapshot(9,"02_Ferry");
        bool west=FieldAtlas.IsWest(SceneFilePath);
        Vector2I Project(int x,int y) => west ? WestCell(new(x,y)) : new(x,y);
        var units=GetAllBattlePieces().ToArray();
        var cells=_mapData!.Cells.Cast<BattleCellData>().ToArray();
        if (_staticMap==null || !_staticMap.HasMeta("ferry") || units.Length!=12 ||
            cells.Count(c=>c.Terrain==BattleTerrainType.River)!=69 || cells.Count(c=>c.HasBridgeVisual)!=3 ||
            cells.Count(c=>c.HillAtlasCoords.X>=0)!=44 || cells.Count(c=>c.Terrain==BattleTerrainType.Coast)!=21 ||
            cells.Count(c=>c.DeploymentZone!=BattleDeploymentZone.None)!=24 ||
            units.Select(u=>_mapData.GetCell(u.Grid.X,u.Grid.Y)).Any(c=>c.BlocksMovement || c.DeploymentZone==BattleDeploymentZone.None))
            throw new Exception("Ferry terrain or deployment "+SceneFilePath);
        foreach (int crossing in new[]{12,19})
        {
            var reachable=new System.Collections.Generic.HashSet<Vector2I>{Project(crossing,12)};
            var pending=new System.Collections.Generic.Queue<Vector2I>(reachable);
            while(pending.TryDequeue(out var g))
            foreach(var d in new[]{Vector2I.Up,Vector2I.Down,Vector2I.Left,Vector2I.Right})
            {
                var next=g+d;
                if(next.X is <0 or >24 || next.Y is <0 or >24) continue;
                var cell=_mapData.GetCell(next.X,next.Y);
                int x=west?24-next.Y:next.X;
                int y=west?next.X:next.Y;
                if(crossing==12 ? cell.Terrain==BattleTerrainType.Coast : cell.HasBridgeVisual) continue;
                if(!cell.BlocksMovement && cell.Terrain!=BattleTerrainType.Forest && reachable.Add(next)) pending.Enqueue(next);
            }
            if (units.Any(u=>!reachable.Contains(u.Grid.Grid)) || !reachable.Contains(Project(13,13)) ||
                new[]{true,false}.Any(side=>!GetRetreatExitGrids(side).Any(reachable.Contains)))
                throw new Exception("Ferry crossing "+crossing);
        }
        GD.Print("Ferry PASS ",SceneFilePath," 625 cells, two crossings, 12 units");
    }

    internal void CheckMapSnapshot(int city,string map)
    {
        var save=CreateBattleSaveData();
        if (save.FieldMapId!=map || save.Cells.Count!=625 ||
            FieldAtlas.Resolve(city,ScenarioType,CreateCampaignBattleSnapshot())!=SceneFilePath ||
            FieldAtlas.Resolve(city,ScenarioType,$"{{\"FieldCityId\":{city},\"FieldWest\":true}}",map)
                !=FieldAtlas.DrillPath(city,true))
            throw new Exception("Map snapshot "+SceneFilePath);
    }

    internal void CheckFieldAtlas(string name,bool classic)
    {
        var save=CreateBattleSaveData();
        CheckMapSnapshot(FieldAtlas.SceneCity(SceneFilePath),FieldAtlas.DefaultMap);
        var snapshot=JsonSerializer.Serialize(save.Cells,BattleSaveJsonOptions);
        System.IO.File.WriteAllText(ProjectSettings.GlobalizePath($"user://{name}.json"),snapshot);
        if(save.Cells.Count!=625 || _groundLayer!.Visible!=classic) throw new Exception(name+" layer");
        var cells=_mapData!.Cells.Cast<BattleCellData>().ToArray();
        var costs=cells.Select(c=>c.MovementCost).ToArray();
        if(name.StartsWith("City"))
        {
            int id=int.Parse(name[4..]);
            bool west=FieldAtlas.IsWest(SceneFilePath);
            if(save.FieldCityId!=id || FieldAtlas.Resolve(id,ScenarioType,null)!=FieldAtlas.Original(SceneFilePath) ||
                FieldAtlas.Resolve(id,ScenarioType,CreateCampaignBattleSnapshot())!=SceneFilePath ||
                FieldAtlas.Resolve(id,ScenarioType,"{}")!=FieldAtlas.PathFor(9))
                throw new Exception(name+" routing");
            var starts=((BattleScenarioDefinition)ScenarioDefinition!).UnitSpawnGrids.Keys.ToDictionary(k=>k,k=>ResolveUnitSpawnGrid(k,default));
            var reachable=new System.Collections.Generic.HashSet<Vector2I>{starts["AttackerA"]};
            var pending=new System.Collections.Generic.Queue<Vector2I>(reachable);
            while(pending.TryDequeue(out var g))
                foreach(var next in new[]{g+Vector2I.Up,g+Vector2I.Down,g+Vector2I.Left,g+Vector2I.Right})
                    if(next.X is >=0 and <25 && next.Y is >=0 and <25 &&
                        !_mapData.GetCell(next.X,next.Y).BlocksMovement && reachable.Add(next)) pending.Enqueue(next);
            if(starts.Values.Distinct().Count()!=12 || cells.Count(c=>c.IsDefenseOutpost)!=3 ||
                (id>=13 ? new[]{true,false}.Any(side=>GetRetreatExitGrids(side).Distinct().Count(reachable.Contains)!=8)
                        : !reachable.Any(g=>(west?g.X:g.Y)==0) || !reachable.Any(g=>(west?g.X:g.Y)==24)) ||
                cells.Any(c=>(c.IsDefenseOutpost || c.DeploymentZone!=BattleDeploymentZone.None) && !reachable.Contains(c.Grid)))
                throw new Exception(name+" inaccessible deployment");
            foreach(var pair in starts)
            {
                var zone=pair.Key.StartsWith("Defender") || pair.Key=="Worker" ? BattleDeploymentZone.Defender : BattleDeploymentZone.Attacker;
                if(_mapData.GetCell(pair.Value.X,pair.Value.Y).DeploymentZone!=zone)
                    throw new Exception(name+" zone "+pair.Key);
            }
        }
        if(!classic)
        {
            var root=_fieldLayer;
            if(root==null || _objectLayer!.Visible) throw new Exception(name+" missing artwork");
            if(name!="Luoyang" && (_fieldArt?.Key!=name || !root.HasNode("Relief"))) throw new Exception(name+" profile");
            if(cells.Any(c=>c.IsDefenseOutpost && !_outpostOwnerFlagsByGrid.ContainsKey(c.Grid)))
                throw new Exception(name+" missing outpost flag");
            var bridge=cells.FirstOrDefault(c=>c.HasBridgeVisual);
            if(bridge!=null)
            {
                _mapData.ApplyBridgeDamage(bridge.Grid,bridge.BridgeHealth);
                RefreshWorkerObjectLayers();
                if(bridge.Terrain!=BattleTerrainType.River || bridge.HasBridgeVisual) throw new Exception(name+" bridge destruction");
            }
            var river=bridge??cells.FirstOrDefault(c=>c.Terrain==BattleTerrainType.River);
            if(river!=null)
            {
                var worker=GetAllBattlePieces().First(p=>p.Occupant.TroopType==BattleUnitTypes.TroopWorker).Occupant;
                if(!ApplyWorkerWork(worker,river.Grid,river,out _) || !river.HasBridgeVisual ||
                    root.GetNode<TileMapLayer>("Engineering").GetCellSourceId(river.Grid)!=8)
                    throw new Exception(name+" bridge work");
            }
        }
        ApplyBattleSaveData(save);
        if(!classic) CheckLuoyangPass();
        if(!costs.SequenceEqual(_mapData.Cells.Cast<BattleCellData>().Select(c=>c.MovementCost)))
            throw new Exception(name+" move cost");
        if(!classic && (_groundLayer.Visible || _mapRoot!.GetChildren().Count(n=>n.Name=="LuoyangPlain" || n.Name=="RegionalField")!=1))
            throw new Exception(name+" layer restore");
        if(snapshot!=JsonSerializer.Serialize(CreateBattleSaveData().Cells,BattleSaveJsonOptions))
            throw new Exception(name+" reload changed grid");
        if(save.FieldWest && name!="Luoyang")
        {
            var mirrored = CreateBattleSaveData();
            var positions = mirrored.Occupants.Select(u=>(u.X,u.Y)).ToArray();
            mirrored.FieldQuarterTurn=false;
            foreach(var cell in mirrored.Cells) cell.Y=24-cell.Y;
            foreach(var unit in mirrored.Occupants) unit.Y=24-unit.Y;
            mirrored.ActiveFires.Add(new BattleFireSaveData{X=4,Y=6,RemainingTurns=1});
            MigrateMirroredField(mirrored);
            MigrateMirroredField(mirrored);
            if(!mirrored.FieldQuarterTurn || mirrored.ActiveFires.Last().Y!=18 ||
                !positions.SequenceEqual(mirrored.Occupants.Select(u=>(u.X,u.Y))) ||
                snapshot!=JsonSerializer.Serialize(mirrored.Cells,BattleSaveJsonOptions))
                throw new Exception(name+" legacy NW coordinates");
        }
    }
}
#endif
