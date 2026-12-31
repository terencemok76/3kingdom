using Godot;
using System;
using System.Linq;
using static ThreeKingdom.Battle.BattleTerrainType;

namespace ThreeKingdom.Battle;

public partial class BattleSceneController
{
    private enum DitchKind { Wide, Standard, Riverbank, Wetland, Dry, Pass }
    private readonly record struct Ditch(DitchKind Kind,int Start=0,int End=24,bool RiverAtStart=false)
    {
        internal bool IsDry => Kind is DitchKind.Dry or DitchKind.Pass;
    }

    // u increases along the wall. Only mountain ditches stop before the map boundary.
    private static Ditch DitchFor(int id) => id switch
    {
        1 => new(DitchKind.Dry), // 薊
        2 => new(DitchKind.Wetland), // 襄平
        3 => new(DitchKind.Dry), // 北平
        4 => new(DitchKind.Pass,5,19), // 晉陽
        5 => new(DitchKind.Wide), // 鄴
        6 => new(DitchKind.Standard), // 南皮
        7 => new(DitchKind.Standard), // 平原
        8 => new(DitchKind.Standard), // 北海
        9 => new(DitchKind.Standard), // 洛陽
        10 => new(DitchKind.Standard), // 長安
        11 => new(DitchKind.Standard), // 許昌
        12 => new(DitchKind.Standard), // 陳留
        13 => new(DitchKind.Standard), // 濮陽
        14 => new(DitchKind.Standard), // 譙
        15 => new(DitchKind.Wetland), // 汝南
        16 => new(DitchKind.Standard), // 宛
        17 => new(DitchKind.Wetland), // 下邳
        18 => new(DitchKind.Standard), // 徐州
        19 => new(DitchKind.Riverbank), // 江夏
        20 => new(DitchKind.Wide), // 壽春
        21 => new(DitchKind.Wetland), // 廬江
        22 => new(DitchKind.Riverbank,RiverAtStart:true), // 建業
        23 => new(DitchKind.Wetland), // 吳
        24 => new(DitchKind.Pass,5,21), // 會稽
        25 => new(DitchKind.Riverbank,RiverAtStart:true), // 柴桑
        26 => new(DitchKind.Dry), // 天水
        27 => new(DitchKind.Dry), // 西涼
        28 => new(DitchKind.Pass,4,18), // 武都
        29 => new(DitchKind.Pass,5,21), // 漢中
        30 => new(DitchKind.Wide), // 襄陽
        31 => new(DitchKind.Riverbank,RiverAtStart:true), // 江陵
        32 => new(DitchKind.Wetland), // 武陵
        33 => new(DitchKind.Riverbank,RiverAtStart:true), // 長沙
        34 => new(DitchKind.Riverbank), // 零陵
        35 => new(DitchKind.Pass,6,22), // 桂陽
        36 => new(DitchKind.Standard), // 成都
        37 => new(DitchKind.Riverbank,RiverAtStart:true), // 江州
        38 => new(DitchKind.Pass,3,19), // 雲南
        39 => new(DitchKind.Riverbank), // 南海
        40 => new(DitchKind.Wetland), // 交趾
        41 => new(DitchKind.Riverbank,RiverAtStart:true), // 北夷城
        42 => new(DitchKind.Pass,6,18), // 梓潼
        43 => new(DitchKind.Dry), // 安定
        44 => new(DitchKind.Pass,5,17), // 永安
        45 => new(DitchKind.Pass,6,20), // 上庸
        46 => new(DitchKind.Pass,3,20), // 建寧
        47 => new(DitchKind.Pass,4,18), // 山越
        48 => new(DitchKind.Wetland), // 南夷城
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    // Standalone east and west siege buttons are the two Luoyang gates.
    private int MoatCity => SiegeCity==0 && _activeCampaign==null ? 9 : SiegeCity;
    private Ditch? _ditch;
    private bool UsesCityDitch => ScenarioType==BattleScenarioType.SiegeAssault && UseEditorAuthoredLayout &&
        MoatCity is >=1 and <=48 && (IsNorthWestSceneVariant() || IsNorthEastSceneVariant());

    private void PrepareCityDitch()
    {
        _ditch=null;
        if(!UsesCityDitch) return;
        var plan=DitchFor(MoatCity);
        _ditch=plan;
        bool west=IsNorthWestSceneVariant();
        var map=_mapData!;
        int tier=GetSiegeHeraldry().Tier;
        var starts=map.ScenarioDefinition.UnitSpawnGrids.Values.ToHashSet();
        void Paint(int u,int v,BattleTerrainType terrain)
        {
            var c=west?map.GetCell(v,u):map.GetCell(u,v);
            if(c.Structure!=BattleStructureType.None || c.DeploymentZone!=BattleDeploymentZone.None ||
                starts.Contains(c.Grid)) return;
            _recordDitch?.Add(new Vector3I(u,v,(int)terrain));
            c.Terrain=terrain;
            c.BlocksMovement=terrain is Moat or River;
            c.GroundAtlasCoords=terrain switch { Road=>new(1,0), River=>new(6,0), Moat or Bridge=>new(5,0), _=>new(0,0) };
            c.ForestAtlasCoords=c.MountainAtlasCoords=c.HillAtlasCoords=c.FarmAtlasCoords=new(-1,-1);
            c.ForestAtlasSourceId=-1;
            c.SwampAtlasCoords=terrain==Swamp?new(u%4,0):new(-1,-1);
            c.HasBridgeVisual=terrain==Bridge;
            c.BridgeHealth=c.BridgeMaxHealth=c.HasBridgeVisual?BattleCellData.BridgeMaxDurability:0;
            c.BridgeFlipHorizontally=c.HasBridgeVisual && west;
            c.BridgeAtlasSourceId=c.HasBridgeVisual?8:-1;
            c.BridgeAtlasCoords=c.HasBridgeVisual?Vector2I.Zero:new(-1,-1);
            c.IsWoodenBridge=c.IsBridgeUnderConstruction=c.BridgeRestoresToRiver=false;
        }

        if(_staticMap!=null)
        {
            foreach(var p in _staticMap.GetMeta("ditch").AsVector3Array()) Paint((int)p.X,(int)p.Y,(BattleTerrainType)(int)p.Z);
            return;
        }
        // Keep rows 8 and 9 free for ladders and gate maneuvers. Only the gate has a crossing.
        for(int u=plan.Start;u<=plan.End;u++)
        {
            int distance=Math.Abs(u-12);
            int width=plan.Kind switch
            {
                DitchKind.Wide => tier>=2 && distance<=4 ? 3 : 2,
                DitchKind.Standard => tier>=2 || distance<3 ? 2 : 1,
                DitchKind.Riverbank => distance<5 ? 2 : 1,
                DitchKind.Wetland => (u+MoatCity)%5<2 && distance>1 ? 2 : 1,
                DitchKind.Dry => distance>4 ? 2 : 1,
                _ => 1
            };
            bool inlet=plan.Kind==DitchKind.Riverbank && (plan.RiverAtStart?u<=4:u>=20);
            int lip=width==1 && distance>3 && plan.Kind is DitchKind.Standard or DitchKind.Riverbank ? 11 : 10;
            if(inlet) {lip=10; width=3;}
            for(int v=lip;v<lip+width;v++)
                Paint(u,v,u==12 ? (plan.IsDry?Road:Bridge) : inlet?River:Moat);
            if(plan.Kind==DitchKind.Wetland && distance>1) Paint(u,lip+width,Swamp);
        }
    }

    private void RestoreDitchProfile()
    {
        // Pre-BF9A snapshots retain their original terrain and tooltip.
        _ditch=UsesCityDitch && _mapData!.Cells.Cast<BattleCellData>().Any(c=>c.Terrain==Moat)
            ? DitchFor(MoatCity) : null;
    }
}
