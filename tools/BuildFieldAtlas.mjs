// Run node tools/BuildFieldAtlas.mjs from the project root. No runtime generation.
// id | name | volume | zh | en | attacker,pass,defender[f=ford] ... | terrain strokes | branch polylines
// M mountain, F forest, H hill, S swamp, A farm, W shallows, R river.
// Each stroke gives brush radius and x y control points. R1 paints two rows.
import {readFileSync, writeFileSync, mkdirSync} from 'node:fs';
import assert from 'node:assert/strict';
const read = file => readFileSync(file,'utf8').replace(/^\uFEFF/,'');
const cities = JSON.parse(read('data/scenarios/map_locations.json')).locations;
const locale = JSON.parse(read('data/localization/28-field-atlas.locale.json'));
const maps = new Set(), ids = new Set();
let guide = '# BF8 四十城野戰配置與取材\n\n主選單 → 獨立戰鬥 · AI 演練 → 野戰下拉選城 → 進入所選野戰。戰役依目標城自動選圖。\n\n卷次連到《三國志》相關人物、地區或戰事。地圖取材地方地貌，方位、村寨與通路均經戰術設計。西涼、山越沿用遊戲地域名，北夷城、南夷城屬遊戲設定，卷四十七僅作渡海背景。\n\n| 城市 | 戰場 | 取材 | 地形與打法 |\n|---|---|---|---|\n';

// Godot TileMapLayer format 0, then x,y,source,atlas x,atlas y,alternative.
import {setLayerData} from './FieldSceneLayers.mjs';
function encodeLayer(cells) {
    const bytes=Buffer.alloc(2+12*cells.length);
    cells.forEach((cell,i)=>cell.forEach((v,j)=>bytes.writeUInt16LE(v,2+12*i+2*j)));
    return cells.length ? bytes.toString('base64') : '';
}

for(const row of read('tools/FieldAtlas.txt').trim().split(/\r?\n/)) {
    const [number,title,vol,zhHant,en,routes,strokes,branches]=row.split('|');
    const id=Number(number), key='City'+number.padStart(2,'0');
    const city=cities.find(c=>c.id===id);
    assert(city && !ids.has(id) && ![4,5,9,17,22,29,30,31].includes(id));
    ids.add(id);
    // These first maps now share their art, paths and deployment authoring
    // with their second maps. Never replace just their cells with BF8 routes.
    if(id<=48){
        const label=locale['ui.field.'+key+'.title'].zhHant;
        const description=locale['ui.field.'+key+'.hint'].zhHant;
        guide+=`| ${id} ${city.nameChi} | ${label} | [卷${vol}](https://zh.wikisource.org/zh-hant/三國志/卷${vol}) | ${description} |\n`;
        continue;
    }
    const grid=Array.from({length:25},()=>Array(25).fill('.'));
    // Paint relief first. Deep channels take precedence over marsh, fields and streams.
    for(const stroke of strokes.split(';')) {
        const [brush,...coords]=stroke.split(' '), kind=brush[0], radius=Number(brush[1]);
        const p=coords.map(Number);
        assert(p.length>=4 && !(p.length%2) && p.every(v=>v>=0 && v<25));
        for(let i=0;i<p.length-2;i+=2) {
            const [x,y,u,v]=p.slice(i,i+4), n=Math.max(Math.abs(u-x),Math.abs(v-y));
            for(let j=0;j<=n;j++) {
                const cx=Math.round(x+(u-x)*j/n), cy=Math.round(y+(v-y)*j/n);
                for(let dy=-radius;dy<=radius;dy++) for(let dx=-radius;dx<=radius;dx++) {
                    const a=cx+dx,b=cy+dy,old=grid[b]?.[a];
                    if(!old || old==='R' || (old==='W' && kind!=='R')) continue;
                    if(kind==='R' && radius===1 ? dx!==0 || dy<0 : Math.hypot(dx,dy)>radius+.25) continue;
                    grid[b][a]=kind;
                }
            }
        }
    }
    const lanes=routes.split(' ').map(s=>[...s.replace('f','').split(',').map(Number),s.endsWith('f')]);
    const zones=new Map();
    for(const [i,[a,p,d,ford]] of lanes.entries()) {
        const top=6+i%2, bottom=18-i%2;
        for(let y=3;y<=21;y++) {
            const x=y<top?d:y>bottom?a:p;
            const elbow=y===top?d:y===bottom?a:x;
            for(let k=Math.min(x,elbow);k<=Math.max(x,elbow);k++) {
                const wet=grid[y][k];
                const shallow=id===23 ? (y<12)===(i===1) : ford;
                grid[y][k]=wet==='R' && y>top && y<bottom ? (shallow?'W':'B') :
                    wet==='W' && y>top && y<bottom ? 'W':'=';
            }
        }
        for(const [x0,y0,side] of [[a,19,0],[d,2,1]]) {
            for(let y=y0;y<y0+4;y++) for(let x=x0-2;x<=x0+2;x++) {
                if(grid[y][x]!=='=') grid[y][x]='.';
                zones.set(y*25+x,[x,y,0,side]);
            }
        }
        grid[5][d]='T';
        grid[4][d+(d<12?-2:2)]='V';
    }
    // Secondary tracks follow banks and contour lines. They cannot cut new
    // crossings. The final point of a spur on dry ground is a hamlet.
    for(const branch of branches.split(';')) {
        const path=branch.split(' ').map(Number);
        assert(path.length%2===0 && path.length>=4);
        let [x,y]=path;
        function track() {
            if(!'RWBTV'.includes(grid[y][x])) grid[y][x]='=';
        }
        track();
        for(let i=2;i<path.length;i+=2) {
            const u=path[i],v=path[i+1];
            while(x!==u || y!==v) {
                if(x!==u) { x+=Math.sign(u-x); track(); }
                if(y!==v) { y+=Math.sign(v-y); track(); }
            }
        }
        if(grid[y][x]==='=' && !lanes.some(([,p])=>p===x)) grid[y][x]='V';
    }
    // Lower the foreground shoulder so tall peak sprites do not cover a pass.
    grid.forEach((line,y)=>line.forEach((c,x)=>{
        if(c==='M' && (grid[y-1]?.[x]==='=' || line[x-1]==='=')) line[x]='H';
    }));
    const [left,right]=[lanes[0],lanes.at(-1)], mid=lanes[1];
    const a=left[0],b=right[0],d=left[2],e=right[2];
    const starts={AttackerA:[a,21],AttackerB:[b,21],AttackerC:[lanes.length===3?mid[0]:a+1,21],
        AttackerWorker:[b-1,22],Catapult:[a,20],Spearman:[b,20],SupplyCart:[a+1,22],
        DefenderA:[d,5],DefenderB:[e,5],DefenderC:[lanes.length===3?mid[2]:d+1,5],
        DefenderSupplyCart:[e-1,3],Worker:[d,3]};
    assert.equal(new Set(Object.values(starts).map(String)).size,12);
    const ground=[],objects=[],sources={F:2,S:3,H:4,M:5,A:7,B:8,T:12,V:1};
    grid.forEach((line,y)=>line.forEach((c,x)=>{
        ground.push([x,y,0,...({R:[6,0],B:[6,0],W:[4,1],'=':[6,1]}[c]??[0,0])]);
        if(sources[c]) objects.push([x,y,sources[c],(x*3+y+id)%(c==='B'?1:c==='T'?2:c==='V'?3:4)]);
    }));
    maps.add(grid.flat().join(''));
    const cityDir=String(id).padStart(2,'0')+'_'+city.nameEn.replaceAll(' ','')+'/';
    const folder='scenes/battle/maps/cities/'+cityDir;
    const catalog=JSON.parse(read(folder+'battlefield.json'));
    assert.equal(catalog.sceneKey,key);
    assert(catalog.fieldMaps.some(m=>m.id==='01_Default' && m.enabled));
    const scenarioDir='data/scenarios/battle/cities/'+cityDir+'field/01_Default/';
    mkdirSync(scenarioDir,{recursive:true});
    const resource=scenarioDir+'NE.tres';
    writeFileSync(resource,`[gd_resource type="Resource" script_class="BattleScenarioDefinition" format=3]

[ext_resource type="Script" path="res://scripts/battle/BattleScenarioDefinition.cs" id="1_def"]

[resource]
script = ExtResource("1_def")
DisplayName = "Field Battle (${city.nameEn})"
ScenarioType = 1
Weather = ${[2,15,20,40].includes(id)?2:strokes.includes('F2')?1:0}
WindDirection = 2
WindPower = 1
TimeOfDay = ${id===16?3:strokes.includes('M2')?1:2}
UnitSpawnGrids = Dictionary[String, Vector2i]({
${Object.entries(starts).map(([name,[x,y]])=>`"${name}": Vector2i(${x}, ${y})`).join(',\n')}
})
`);
    const file=folder+'field/01_Default/NE.tscn';
    let scene=read(file);
    for(const [name,cells] of Object.entries({GroundLayer:ground,ObjectLayer:objects,CastleLayer:[],OverlayLayer:[...zones.values()]}))
        scene=setLayerData(scene,name,encodeLayer(cells));
    writeFileSync(file,scene);
    locale['ui.field.'+key+'.title']={zhHant:title,en:city.nameEn};
    locale['ui.field.'+key+'.hint']={zhHant,en};
    guide+=`| ${id} ${city.nameChi} | ${title} | [卷${vol}](https://zh.wikisource.org/zh-hant/三國志/卷${vol}) | ${zhHant} |\n`;
}
assert.equal(ids.size,40);
assert.equal(maps.size,0,'BF13 owns all field scene layers');
mkdirSync('docs/bf8',{recursive:true});
writeFileSync('docs/bf8/.gdignore','');
writeFileSync('docs/bf8/README.md',guide);
writeFileSync('data/localization/28-field-atlas.locale.json',JSON.stringify(locale,null,'\t')+'\n');
console.log(ids.size,'atlas entries, BF13 scenes preserved');

