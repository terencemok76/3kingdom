// Rebuild only the second Luoyang layout. Follow with BakeLuoyangQuarterTurn.gd -- --write-ferry-nw.
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import assert from 'node:assert/strict';
import {setLayerData} from './FieldSceneLayers.mjs';
const root='scenes/battle/maps/cities/09_Luoyang/field/';
const folder=root+'02_Ferry/';
const scenarios='data/scenarios/battle/cities/09_Luoyang/field/';
const original=scenarios+'01_Default/NE.tres';
const scenario=scenarios+'02_Ferry/NE.tres';
mkdirSync(scenarios+'02_Ferry/',{recursive:true});
mkdirSync(folder,{recursive:true});
const grid=Array.from({length:25},()=>Array(25).fill('.'));
const set=(x,y,ch)=>grid[y][x]=ch;
const bed=(x)=>x<3?10:x<6?11:x<11?12:x<16?13:x<20?12:11;
for(let x=0;x<25;x++){
    const half=(x>=11&&x<=15)?3:x<=3||x>=21?1:2;
    for(let d=-half;d<=half;d++)set(x,bed(x)+d,'R');
}
// Long gravel bar inside the river, separated from the banks by open water.
for(const [x,y] of [[11,13],[12,12],[12,13],[13,12],[13,13],[14,13]])set(x,y,'P');
set(10,13,'W');
for(const x of [8,9,17])for(let y=9;y<=16;y++)set(x,y,grid[y][x]==='R'?'W':'=');
// Two approach roads bend around the groves and join each bank's trading path.
function track(points){
    let [x,y]=points[0];
    for (const [u,v] of points) {
        do {
            if(x!==u) x+=Math.sign(u-x);
            else if(y!==v) y+=Math.sign(v-y);
            assert.notEqual(grid[y][x],'R'); set(x,y,'=');
        } while(x!==u||y!==v);
    }
}
track([[8,0],[8,4],[9,4],[9,8],[8,8]]);
track([[16,0],[16,3],[17,3],[17,6],[18,6],[18,8],[17,8]]);
track([[3,7],[4,7],[4,6],[6,6],[6,8],[10,8],[10,7],[14,7],[14,8],[19,8],[19,9]]);
track([[8,17],[8,19],[7,19],[7,22],[8,22],[8,24]]);
track([[17,17],[17,20],[16,20],[16,24]]);
track([[6,17],[11,17],[11,18],[15,18],[15,17],[19,17],[19,16],[21,16]]);
const clusters={
 M:[[1,1],[2,1],[3,2],[4,2],[1,3],[2,3],[19,1],[20,1],[21,2],[20,3],[0,19],[1,19],[22,21],[23,22],[24,21]],
 F:[[1,4],[2,4],[3,4],[4,3],[5,3],[4,5],[2,6],[3,6],[0,7],[1,7],[5,7],[6,2],[7,2],[10,2],[11,3],[13,2],[13,3],[14,3],[18,2],[19,3],[21,4],[22,5],[23,5],[23,6],[24,6],[20,6],[21,7],[2,14],[3,14],[1,15],[2,16],[4,16],[5,17],[6,18],[3,19],[4,20],[5,21],[6,21],[10,22],[11,22],[12,22],[14,19],[14,21],[18,22],[19,22],[19,21],[20,19],[21,19],[21,20],[22,18],[23,16],[24,15],[22,15],[23,14]],
 S:[[2,12],[4,14],[6,15],[10,9],[12,9],[16,9],[18,15],[21,13],[23,9],[5,8]],
 V:[[6,9],[10,17],[16,8],[19,15],[3,7],[21,16]]
};
for(const [ch,points] of Object.entries(clusters)) for(const [x,y] of points){
    assert.notEqual(grid[y][x],'R',String([x,y])); set(x,y,ch);
}
const starts={AttackerA:[8,20],AttackerB:[17,20],AttackerC:[12,19],AttackerWorker:[16,20],
    Catapult:[9,19],Spearman:[15,19],SupplyCart:[10,21],
    DefenderA:[8,5],DefenderB:[17,5],DefenderC:[12,6],DefenderSupplyCart:[15,4],Worker:[9,5]};
const zones=[],ground=[],objects=[],mask=[];
for(const [name,[x,y]] of Object.entries(starts)){
    assert('.='.includes(grid[y][x]));
    zones.push([x,y,0,+(name.startsWith('Defender')||name==='Worker')]);
}
for(const [x,y] of [[7,20],[9,20],[12,20],[13,19],[16,19]])zones.push([x,y,0,0]);
for(const [x,y] of [[7,5],[10,5],[11,6],[13,6],[15,5],[16,5],[18,5]])zones.push([x,y,0,1]);
assert.equal(new Set(zones.map(([x,y])=>x+25*y)).size,24);
function encode(rows){
    const bytes=Buffer.alloc(2+12*rows.length);
    rows.forEach((row,i)=>row.forEach((n,j)=>bytes.writeUInt16LE(n,2+12*i+j*2)));
    return bytes.toString('base64');
}
const source={F:2,M:5,S:3,V:1};
grid.forEach((row,y)=>row.forEach((c,x)=>{
    ground.push([x,y,0,...({R:[6,0],W:[4,1],P:[3,1],'=':[6,1]}[c]??[0,0])]);
    if(source[c])objects.push([x,y,source[c],(x+y)%(c==='V'?3:4)]);
    const bank=[[0,-1],[0,1],[1,0],[-1,0]].some(([i,j])=>'RW'.includes(grid[y+j]?.[x+i]??'.'));
    mask.push(c==='='?255:0,c==='R'?255:c==='W'?85:0,'RWP'.includes(c)?255:bank?145:0,'FM'.includes(c)?230:c==='S'?180:0);
}));
let scene=readFileSync(root+'01_Default/NE.tscn','utf8').split('[node name="settlements1"')[0]
    .replace(original,scenario)
    .replace('plain.gdshader','ferry.gdshader').replace('soil.png','riverbank.png')
    .replace('settlements.png','ferry.png').replace('FieldBattleLuoyang','FieldBattleLuoyangFerry')
    .replace('regions/landmarks.png','cities/09_Luoyang/quay.png')
    .replace('metadata/west = false','metadata/west = false\nmetadata/ferry = true')
    .replace(/^"data": PackedByteArray\(.*$/m,'"data": PackedByteArray('+mask.join(', ')+'),')
    .replace(/^shader_parameter\/(siege|west) = null\r?\n/gm,'')
    .replace(/ unique_id=\d+/g,'')
    .replace(/^(?:\[ext_resource .*?(?:foliage.gdshader|landmarks.png).*?\]|\[sub_resource .*?uyitn"\]|shader = ExtResource\("4_vsqhh"\))\r?\n/gm,'')
    .replace(/(\[node name="OverlayLayer".*\r?\nvisible = false)/,'$1\ntile_map_data = PackedByteArray("'+encode(zones)+'")');
for(const [name,rows] of Object.entries({GroundLayer:ground,ObjectLayer:objects,RiverObjectLayer:[],FarmObjectLayer:[],ForestEdgeObjectLayer:[]}))
    scene=setLayerData(scene,name,rows.length?encode(rows):'');
const base=readFileSync(original,'utf8').split('UnitSpawnGrids')[0];
const vec=(x,y)=>'Vector2i('+x+', '+y+')';
let def=base.replace('(Luoyang)','(Luoyang Ferry)')+'UnitSpawnGrids = Dictionary[String, Vector2i]({\n'+
    Object.entries(starts).map(([key,pt])=>'"'+key+'": '+vec(...pt)).join(',\n')+'\n})\n';
for(const side of ['Attacker','Defender'])for(const kind of ['ReinforcementEntrance','RetreatExit'])
    def+=side+kind+'Grids = Array[Vector2i](['+[7,8,9,10,14,15,16,17].map(x=>vec(x,side==='Attacker'?24:0)).join(', ')+'])\n';
writeFileSync(scenario,def);
const point=(x,y)=>[64*(x-y),32*(x+y-24)];
const vector=(x,y)=>'Vector2('+x.toFixed(5)+', '+y.toFixed(5)+')';
const art='MapRoot/LuoyangPlain';
function sprite(name,parent,position,properties){
    scene+='\n[node name="'+name+'" type="Sprite2D" parent="'+parent+'"]\nposition = '+position+'\n'+properties+'\n';
}
function region(texture,col,row,w,h,size,lift,flip){
    return 'texture_filter = 4\nscale = '+vector(size/w,size/w)+'\ntexture = ExtResource("'+texture+'")\noffset = '+vector(0,-lift*h)+
        '\nflip_h = '+flip+'\nregion_enabled = true\nregion_rect = Rect2('+[col*w,row*h,w,h].join(', ')+')\nregion_filter_clip_enabled = true';
}
function prop(name,index,x,y,size,tag,lift,flip){
    const [u,v]=point(x,y);
    sprite('Shadow'+name+index,art,vector(u+64+size*.095,v+800),
        'z_index = 2\nscale = '+vector(size/91,size/125)+'\ntexture = SubResource("GradientTexture2D_ejjtm")');
    const [col,row]=name==='Ferry'?[0,0]:name==='Landing'?[1,0]:[0,1];
    sprite(name+index,art,vector(u+64,v+778),'z_index = 4\n'+region('5_yrepk',col,row,768,512,size,lift-33/size,flip)+'\nmetadata/'+tag+' = '+vec(x,y));
}
clusters.V.forEach(([x,y],i)=>prop(i<4?'Landing':'Hamlet',i,x,y,i<4?142:176,'building',.3,i%2===1));
[[5,10],[11,15],[15,11],[20,12]].forEach(([x,y],i)=>{
    assert.equal(grid[y][x],'R');prop('Ferry',i,x,y,i%2===0?147:119,'jetty',.19,false);
});
scene+='\n[node name="Relief" type="Node2D" parent="'+art+'"]\nz_index = 3\ny_sort_enabled = true\nposition = Vector2(64, 800)\n';
for(const type of ['F','M','S']){
    clusters[type].forEach(([x,y],i)=>{
        const [u,v]=point(x,y);
        const props=type==='S'?region('5_yrepk',1,1,768,512,83+i%3*11,.32,i%2===0):
            region(type==='F'?'7_esd2u':'6_2e5kc',i%2,Math.floor(i/2)%2,627,627,(type==='F'?82:127)+i%4*10,.29,i%3===1);
        sprite(({F:'Grove',M:'Crag',S:'Willow'})[type]+i,art+'/Relief',vector(u,v),props);
    });
}
// Position planks lengthwise across the bank. These props do not create traversable bridges.
function detail(name,col,row,x,y,w,lift,flip=false) {
    const [u,v]=point(x,y);
    sprite(name,art+'/Relief',vector(u,v),region('8_3nd8d',col,row,768,512,w,lift,flip));
}
[[5.8,10.2],[11.6,16.08],[15.2,10.1],[19.46,13.75]].forEach(([x,y],i)=>
    detail('Pier'+i,0,0,x,y,135,.06));
[[5.08,8.54],[10.88,17.23],[15,8.9],[18.4,15.4],[20.05,16.37]].forEach(([x,y],i)=>
    detail('Cargo'+i,1,0,x,y,66+i%2*13,.33,i%2===0));
[[4.4,8.4],[6.9,9.2],[13.4,13.1],[14.5,9.25],[20.45,8.7],[3.3,13.35],[11.9,17.5],[18.5,16.2],[22,13.35]].forEach(([x,y],i)=>
    detail('RiverWillow'+i,0,1,x,y,i===2?82:119+i%3*14,.43,i%2===1));
for(let x=0;x<25;x++){
    if([5,6,8,9,11,15,17,19].includes(x)) continue;
    const river=grid.map(row=>row[x]);
    for(const [i,y] of [river.indexOf('R')-.67,river.lastIndexOf('R')+.67].entries()){
        if((x+i)%3===0) continue;
        detail('Reeds'+x+'_'+i,1,1,x+.2*Math.sin(x),y,38+((x*3+i)%5)*6,.34,i===1);
    }
}
scene+='\n[node name="UiLayer" parent="." index="2"]\nvisible = false\n';
writeFileSync(folder+'NE.tscn',scene.replaceAll('\r\n','\n'));
console.log(grid.map(line=>line.join('')).join('\n'));
