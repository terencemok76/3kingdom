// Offline authoring. Run from project root, then BakeWestFields.gd -- --write-northern-fields.
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {setLayerData} from './FieldSceneLayers.mjs';
import {fieldRetreats} from './FieldRetreats.mjs';

import {northernRemakes,plainsRemakes,riverRemakes,centralRemakes,formation} from './NorthernRemakes.mjs';
const ferryOnly=process.argv.includes('--ferry-only');
import {settings,prepareField} from './RemainingFields.mjs';
const hanzhongCrossing=process.argv.includes('--hanzhong-crossing');
const yangping=process.argv.includes('--yangping');
const chengshan=process.argv.includes('--chengshan');
const batchG=chengshan||yangping||hanzhongCrossing||process.argv.includes('--bf13g');
const batchF=process.argv.includes('--bf13f');
const batchE=ferryOnly||process.argv.includes('--bf13e');
const daling=process.argv.includes('--daling');
const batchD=daling||process.argv.includes('--bf13d');
const remake=process.argv.includes('--bf13c');
const base='scenes/battle/maps/cities/';
const data='data/scenarios/battle/cities/';
const read=p=>readFileSync(p,'utf8').replaceAll('\r','');
// Offline only. Consume the frozen 25×25 proposal without interpolating
// roads a second time or painting over its terrain with scenery.
const references=JSON.parse(read('tools/FieldLayouts.json'));
const fieldPosts=JSON.parse(read('tools/FieldPosts.json'));
function referenceGrid(id,folder,plan){
    const entry=references.find(m=>m.id===id);
    assert.equal(entry?.path,base+folder+'NE.tscn');
    assert(/^[.ABFHMSVRW=]{625}$/.test(entry.terrain),id+' terrain');
    if(batchG) prepareField(plan,entry);
    return entry.terrain.match(/.{25}/g).map(row=>[...row]);
}
const shell=read(base+'01_Ji/field/01_Default/NE.tscn')
    .replace(/^metadata\/turn_exits = true\n/gm,'')
    .replace(/^shader_parameter\/clip_field_mask = true\n/gm,'');
const source={F:2,M:5,H:4,D:4,A:7,S:3,T:12,V:1};
const colors={'=':[255,0,0,0],S:[0,117,0,115],A:[0,0,255,0],H:[0,0,64,255],M:[0,0,0,255],F:[0,0,0,255]};
const hebei=process.argv.includes('--hebei');
const central=batchF||process.argv.includes('--central');
const huai=process.argv.includes('--huai');
const eastern=process.argv.includes('--eastern');
const jiangdong=process.argv.includes('--jiangdong');
const western=process.argv.includes('--western');
const jingzhou=process.argv.includes('--jingzhou');
const relayShu=process.argv.includes('--relay-shu');
const frontier=process.argv.includes('--frontier');
const garrisons=process.argv.includes('--garrisons');
const southern=process.argv.includes('--southern');
assert([hebei,central,huai,eastern,jiangdong,western,jingzhou,relayShu,frontier,garrisons,southern].filter(Boolean).length<=1,'Choose one field batch');
colors.W=[0,255,0,255];
colors.R=[0,255,0,0];
colors.D=[0,255,255,0];
const plans=hebei ? [plainsRemakes[3],plainsRemakes[5],riverRemakes[1],riverRemakes[3]]
    : [central,huai,eastern,jiangdong,western,jingzhou,relayShu,frontier,garrisons,southern].some(Boolean)
    ? [] : [...northernRemakes.slice(3),plainsRemakes[1]];

function encode(rows){
    const bytes=Buffer.alloc(2+12*rows.length);
    rows.forEach((row,i)=>row.forEach((n,j)=>bytes.writeUInt16LE(n,2+12*i+j*2)));
    return bytes.toString('base64');
}
const coords=s=>s.split(' ').map(p=>p.split(',').map(Number));
const selected=batchG?settings:batchF?centralRemakes:batchE?riverRemakes:batchD?plainsRemakes:remake?northernRemakes:plans;
assert(selected.length && selected.every(p=>p.reference),'Legacy regions are retired. Use --bf13f for cities 10–12 or --bf13g for cities 13–48.');
for(const [ordinal,plan] of selected.entries()){
    if(hanzhongCrossing && plan.reference!=='29-1') continue;
    if(yangping && plan.reference!=='29-2') continue;
    if(chengshan && plan.reference!=='41-2') continue;
    const index=plan.tile??(remake?ordinal%3:ordinal);
    const {city,id:mapId,tiles,lanes}=plan;
    // Keep old per-map paint operations out of the frozen proposal.
    const id=batchG?'BF13G':mapId;
    if(ferryOnly && id!=='02_Ferry') continue;
    if(daling && id!=='02_Daling') continue;
    const folder=city+'/field/'+mapId+'/';
    for(const root of [base,data]) mkdirSync(root+folder,{recursive:true});
    const grid=plan.reference?referenceGrid(plan.reference,folder,plan):Array.from({length:25},()=>Array(25).fill('.'));
    const {site}=plan;
    // Interpolate along the dominant axis. Road elbows also fill the orthogonal step.
    function paint(points,c='=',radius=0){
        let [x,y]=points[0];
        function mark(a,b){
            for(let j=b-radius;j<=b+radius;j++)for(let i=a-radius;i<=a+radius;i++){
                if(!grid[j]?.[i] || Math.hypot(i-a,j-b)>radius+.25) continue;
                if(c==='=' && grid[j][i]==='S' && !hebei && !eastern) continue;
                grid[j][i]=c;
            }
        }
        mark(x,y);
        for(const [u,v] of points.slice(1)){
            const n=Math.max(Math.abs(u-x),Math.abs(v-y));
            for(let k=1;k<=n;k++){
                const a=Math.round(x+(u-x)*k/n),b=Math.round(y+(v-y)*k/n);
                if(c==='=' || c==='D') mark(a,Math.round(y+(v-y)*(k-1)/n));
                mark(a,b);
            }
            x=u; y=v;
        }
    }
    for(const s of plan.land?.split(';')??[]) paint(coords(s.slice(3)),s[0],Number(s[1]));
    for(const s of plan.links?.split(';')??[]) paint(coords(s));
    for(const [i,[a,b,c]] of (lanes??[]).entries()){
        const x=i?16:8;
        // Leave the Yangping choke straight for one more cell before turning uphill.
        const neck=id==='02_Mutiny' && !i ? [[10,9]] : (id==='02_Yangping'||plan.gateway||id==='02_Baxi') && !i ? [[b,11]] : [];
        paint([[x,24],[x,19],[a,16],[b,12],...neck,[c,8],[x,5],[x,0]]);
    }
    const props=[site,...(plan.extras??[])];
    if(!plan.reference) for(const [x,y] of props){
        if(plan.boats) assert.equal(grid[y][x],'R','Boat off river');
        else if(plan.gateway) assert.equal(grid[y][x],'=','Open gateway must straddle the road');
        else grid[y][x]=plan.landmark??(plan.ridge?'M':'V');
    }
    for(const [x,y] of [...(plan.houses??[]),...(plan.ramparts??[]),...(plan.details??[])]) grid[y][x]='V';
    for(const [x,y] of plan.obstacles??[]) grid[y][x]='M';
    // Apply defenses after road interpolation so elbows cannot widen the openings.
    for(const [y,left,right,gaps] of plan.barriers??[])
        for(let x=left;x<=right;x++) grid[y][x]=gaps.includes(x)?'=':'M';
    for(const x of plan.sides??[]) paint([[x,11],[x,13]],'M');
    if(id==='02_Anzhong') grid[site[1]][site[0]]='M';
    for(const [x,y] of plan.posts??[[8,5],[16,5]]){
        if(plan.reference) assert.equal(grid[y][x],'.',id+' outpost terrain');
        grid[y][x]='T';
    }
    if(plan.reference==='03-1') assert.equal(grid.flat().filter(c=>c==='H').length,40);
    const zones=[],ground=[],objects=[],mask=[];
    if(plan.zones) zones.push(...plan.zones);
    else if(!plan.roster) for(const y of [20,4]) for(const x of [6,7,8,9,10,11,14,15,16,17,18,19]){
        zones.push([x,y,0,+(y===4)]);
        assert('.='.includes(grid[y][x]),id+' deployment '+x+','+y);
    }
    const starts=plan.starts??(plan.roster?formation(plan,grid,zones):{AttackerA:[8,20],AttackerB:[16,20],AttackerC:[10,20],AttackerWorker:[15,20],
        Catapult:[7,20],Spearman:[17,20],SupplyCart:[9,20],DefenderA:[8,4],DefenderB:[16,4],
        DefenderC:[10,4],DefenderSupplyCart:[15,4],Worker:[7,4]});
    // Freeze deployment first: the historical pair was part of the spare-slot search.
    for(const row of grid) for(let x=0;x<row.length;x++) if(row[x]==='T') row[x]='.';
    const camps=fieldPosts[plan.reference];
    assert.equal(camps.length,3);
    for(const [x,y] of camps){
        assert.equal(grid[y][x],'.',folder+' camp terrain');
        assert(!zones.some(([a,b])=>a===x && b===y),folder+' camp in deployment');
        grid[y][x]='T';
    }
    let scenario=read(plan.fort||plan.exits?data+folder+'NE.tres':'tools/FieldScenarioTemplate.txt')
        .replace('TimeOfDay = 1','TimeOfDay = '+(plan.night?3:plan.dawn?0:1))
        .replaceAll('1_field_luoyang','1_field_north').replace('Luoyang Ferry',id==='02_Ferry'?'Luoyang Ferry':city.slice(3))
        .replace(/(UnitSpawnGrids = [^{]*\{)\s*[^}]+/,'$1\n'+Object.entries(starts).map(([k,[x,y]])=>'"'+k+'": Vector2i('+x+', '+y+')').join(',\n')+'\n');
    assert(scenario.includes("UnitSpawnGrids = "),folder);
    if(fieldRetreats[plan.reference]) plan.exits=fieldRetreats[plan.reference];
    if(plan.exits){
        scenario=scenario.replace(/^(Attacker|Defender)(ReinforcementEntrance|RetreatExit)Grids = .*\n?/gm,'').trimEnd()+'\n';
        for(const [i,side] of ['Attacker','Defender'].entries()){
            const list=plan.exits[i].map(([x,y])=>'Vector2i('+x+', '+y+')').join(', ');
            for(const kind of ['ReinforcementEntrance','RetreatExit'])
                scenario+=side+kind+'Grids = Array[Vector2i](['+list+'])\n';
        }
    }
    // Keep the authored reinforcement and retreat slots clear even where terrain reaches the edge.
    for(const row of scenario.split('\n').filter(s=>/^(Attacker|Defender)(ReinforcementEntrance|RetreatExit)Grids/.test(s))){
        for(const [,x,y] of row.matchAll(/Vector2i\((\d+), (\d+)\)/g))
            assert('.='.includes(grid[y][x]),id+' entry/exit '+x+','+y);
    }
    writeFileSync(data+folder+'NE.tres',scenario);
    let art='',relief='';
    const decks=plan.reference && grid.some(row=>row.includes('B'));
    if(decks){ source.B=8; colors.B=colors.R; }
    if(plan.bridge){
        const [x,y]=plan.bridge;
        paint([[0,y],[15,y]],'R');
        grid[y][x]='B';
        colors.B=colors.R;
        source.B=8;
        // The span owns the deck so rotation and destruction affect both together.
        relief=`[node name="StoneBridge" type="Node2D" parent="MapRoot/RegionalField/Relief"]
position = Vector2(${(x-y)*64}, ${(x+y-24)*32})
metadata/span = PackedVector2Array(${x}, ${y})

[node name="Deck" type="Polygon2D" parent="MapRoot/RegionalField/Relief/StoneBridge"]
texture_filter = 4
texture = ExtResource("detail")
polygon = PackedVector2Array(-89, -82, 89, -82, 89, 51, -89, 51)
uv = PackedVector2Array(1, 628, 626, 628, 626, 1253, 1, 1253)

`;
    }
    function sprite(name,x,y,texture,tile,width,tag='',flip=false){
        const local=!tag && !((plan.altar||plan.hillSite||plan.bank) && name==='NorthernSite'), px=(x-y)*64+(local?0:64),py=(x+y)*32+(local?-768:32);
        // Leave the bank-side camp visible without changing the boat's logical cell.
        const offshore=tag==='jetty' && mapId==='02_Chengshan'?48:0;
        // The 1774 x 887 Jingzhou sheet has a one-pixel gutter between rows.
        const wide=(jingzhou||plan.region==='jingzhou') && texture==='north', w=texture==='ferry'?768:wide?887:627, h=texture==='ferry'?512:wide?443:627;
        const lift=(southern||plan.region==='southern') && texture==='north'?[151,249,68,229][tile]:
            (southern||plan.region==='southern') && texture==='detail'?[202,185,191,101][tile]:
            (garrisons||plan.region==='garrisons') && texture==='props'?[95,78,65,139][tile]:
            (garrisons||plan.region==='garrisons') && texture==='north'?[152,118,61,230][tile]:
            texture==='props'?[115,95,239,171][tile]:wide?[157,67,151,133][index]:
            (frontier||plan.region==='frontier') && texture==='north'?[224,221,193,136][index]:tag==='jetty'?35:local?182:157;
        const lines=['[node name="'+name+'" type="Sprite2D" parent="MapRoot/RegionalField'+(local?'/Relief':'')+'"]',
            'position = Vector2('+(px+offshore)+', '+(py-offshore/2)+')','scale = Vector2('+width/w+', '+width/w+')',
            'texture_filter = 4','texture = ExtResource("'+texture+'")','offset = Vector2(0, '+(-lift)+')',
            'region_enabled = true','region_rect = Rect2('+tile%2*w+', '+Math.floor(tile/2)*(wide?444:h)+', '+w+', '+h+')',
            'region_filter_clip_enabled = true','flip_h = '+flip];
        if(!local && !tag) lines.push('z_index = 3');
        if(tag) lines.push('z_index = 20','metadata/'+tag+' = Vector2i('+x+', '+y+')');
        if(tag==='outpost') lines.push('metadata/annex_foot = Vector2(0, 0)');
        if(tag==='jetty'){
            if(mapId==='02_RiceWharf') lines.push('metadata/moored = true');
            // Three translucent contours below the waterline, in boat-local pixels.
            for(let i=0;i<3;i++){
                const points=[];
                for(let j=0;j<32;j++){
                    const a=Math.PI*j/16,x=(265-i*18)*Math.cos(a);
                    points.push(Math.round(x),Math.round(57-.37*x+(64-i*12)*Math.sin(a)));
                }
                lines.push('', '[node name="Waterline'+i+'" type="Polygon2D" parent="MapRoot/RegionalField/'+name+'"]',
                    'show_behind_parent = true','color = Color(0.035, 0.115, 0.115, 0.17)',
                    'polygon = PackedVector2Array('+points.join(', ')+')');
            }
        }
        if(local) relief+=lines.join('\n')+'\n\n';
        else art+=lines.join('\n')+'\n\n';
    }
    
    plan.ferries?.forEach(([x,y,width],i)=>{
        assert.equal(grid[y][x],'R');
        sprite('Ferry'+i,x,y,'ferry',0,width,'jetty');
    });
    if(plan.boats) props.forEach(([x,y,width],i)=>sprite(i?'SecondBoat':'NorthernSite',x,y,'north',index,width,'jetty'));
    grid.forEach((row,y)=>row.forEach((c,x)=>{
        const v=(x*7+y*13+x*y+index)%11, name=c+x+'_'+y;
        ground.push([x,y,0,...(c==='='?[6,1]:c==='W'?[4,1]:c==='R'||c==='B'?[6,0]:[0,0])]);
        // Continue the paving beneath the procession and gate without changing object rules.
        const paved=((id==='02_Procession'||id==='02_Sortie') && props.some(p=>p[0]===x && p[1]===y))
            || (id==='02_Mutiny' && (c==='M'||c==='V')) || (c==='M' && plan.obstacles);
        // Close the ditch against a rocky bank. A cut on x=0 would smear
        // indefinitely into the dim border because the shader clamps UVs.
        const cut=c==='M' && (plan.earthwork || (plan.trench && x>0));
        mask.push(...(cut && plan.earthwork?[0,0,0,0]:cut?colors.D:plan.ford && c==='S'?[0,255,0,255]:colors[paved?'=':c]??[0,0,0,0]));
        if(c==='B' && decks){
            const across=(row[x+1]==='='||batchG&&(row[x-1]==='='||row[x+1]==='B'||row[x-1]==='B')) && grid[y-1]?.[x]!=='B' && grid[y+1]?.[x]!=='B';
            relief+=`[node name="Deck${x}_${y}" parent="MapRoot/RegionalField/Relief" instance=ExtResource("deck")]
position = Vector2(${(x-y)*64}, ${(x+y-24)*32})
scale = Vector2(${across?-1:1}, 1)
metadata/span = PackedVector2Array(${x}, ${y})

`;
            // Fill the inside bend between adjacent parallel deck segments.
            // Each half belongs to its own destructible cell.
            if(!across) for(const sign of [-1,1]){
                if(row[x+sign]!=='B') continue;
                for(let k=0;k<5;k++){
                    const u=sign*(16+k*4), a=sign*4;
                    const corner=(t,v)=>[(t-v), (t+v)*.5-9];
                    const points=[corner(u,-20),corner(u+a,-20),corner(u+a,20),corner(u,20)].flat();
                    relief+=`[node name="Plank${sign}_${k}" type="Polygon2D" parent="MapRoot/RegionalField/Relief/Deck${x}_${y}"]
color = Color(${k%2?'0.67, 0.46, 0.25':'0.85, 0.65, 0.40'}, 1)
polygon = PackedVector2Array(${points.join(', ')})

`;
                }
            }
            objects.push([x,y,8,0,0,across?4096:0]);
        }
        else if(source[c]) objects.push([x,y,source[c],v%(c==='B'?1:c==='T'?2:c==='V'?3:4)]);
        if(batchG && !plan.fort && c!=='V' && x===site[0] && y===site[1]){
            sprite('NorthernSite',x,y,'north',index,site[2],plan.boat?'jetty':'');
            if(c==='M') return;
        }
        // The altar crowns a passable hill. Do not register it as a house.
        if((plan.altar||plan.hillSite||plan.bank) && x===site[0] && y===site[1]){
            assert.equal(c,plan.bank?'W':'H');
            sprite('NorthernSite',x,y,'north',index,site[2]);
        }
        if(c==='T') sprite(name,x,y,'2_fkn77',3,x===camps[0][0] && y===camps[0][1]?168:141,'outpost');
        if(c==='V'){
            const extra=plan.extras?.find(p=>p[0]===x && p[1]===y);
            const detail=plan.details?.find(p=>p[0]===x && p[1]===y);
            if(plan.fort && x===site[0] && y===site[1]) sprite('Headquarters',x,y,'2_fkn77',2,site[2],'building');
            else if(x===site[0] && y===site[1]) sprite('NorthernSite',x,y,'north',index,site[2],'building',id==='02_Procession');
            else if(extra && plan.fort) sprite(name,x,y,'2_fkn77',2,extra[2],'building',true);
            else if(extra) sprite(name,x,y,'north',index,extra[2],'building',id==='02_Procession'||x>12);
            else if(detail) sprite(name,x,y,'detail',index,detail[2],'building',x>12);
            else if(id==='02_ShenYi') sprite(name,x,y,'2_fkn77',x===10?0:2,119,'building',y>12);
            else if(id==='02_Hepu') sprite(name,x,y,'2_fkn77',3,119,'building',x>12);
            else if(id==='02_Mutiny') sprite(name,x,y,'2_fkn77',v%2?3:2,122,'building',x>12);
            else if(id==='02_Merchant' && x>=16) sprite(name,x,y,'2_fkn77',v%2?3:2,122,'building',x>17);
            else if(eastern && (index===0 || index===2)) sprite(name,x,y,'2_fkn77',v%2?3:2,112,'building',x>12);
            else if(eastern && v%2===0) sprite(name,x,y,'10_obtwl',1,115,'building',x>12);
            else if(huai && id==='02_SideGate' && y<=10) sprite(name,x,y,'2_fkn77',x%3===0?0:2,113+v,'building',x>12);
            else if(huai && v%2===1) sprite(name,x,y,'10_obtwl',1,112,'building',v>4);
            else if(id==='02_Changping' && x<15) sprite(name,x,y,'2_fkn77',x%3===0?0:2,102+v*2,'building',x<11);
            else if(central && id!=='02_Changping' && v%2===0) sprite(name,x,y,'2_fkn77',id==='02_Yongqiu'?2:3,114,'building',x>12);
            else if(plan.night && x%2===0) sprite(name,x,y,'2_fkn77',y%2?0:2,119,'building',v>5);
            else if(plan.night && y%3===0) sprite(name,x,y,'10_obtwl',1,115,'building',v>5);
            else if(plan.ramparts?.some(p=>p[0]===x && p[1]===y)) sprite(name,x,y,'north',3,129,'building',x<12);
            else sprite(name,x,y,'10_obtwl',0,(plan.reference?82:106)+v*2,'building',v%2===1);
        }
        if(plan.landmark && x===site[0] && y===site[1]) sprite('NorthernSite',x,y,'north',index,site[2]);
        else if(id==='02_Luoli' && c==='F' && x<=16) sprite(name,x,y,'north',index,75+v*2,'',v>5);
        else if(c==='M' && x===site[0] && y===site[1]){
            if(!jingzhou) sprite('NorthernSite',x,y,'north',index,site[2]);
        }
        else if(cut) return;
        else if((batchG||id==='02_Lulong'||plan.reference==='04-1'||plan.reference==='08-1') && c==='M'){
            // Keep the contour of the narrow bypass visible in both projections.
            const shoulder=[grid[y-1]?.[x],grid[y+1]?.[x],row[x-1],row[x+1]].includes('=');
            sprite(name,x,y,'8_o0epx',v%4,(shoulder?62:103)+v*2,'',v>5);
        }
        else if(id==='02_Linli' && c==='M') sprite(name,x,y,'detail',1,95+v*3,'',x!==13);
        else if(id==='02_Landing' && c==='M') sprite(name,x,y,'detail',3,93+v*2,'',true);
        else if(id==='02_Landing' && c==='F') sprite(name,x,y,'north',3,83+v*3,'',v>4);
        else if(c==='M' && plan.barriers) sprite(name,x,y,'props',index,index===1?99:82,'',!!plan.sides?.includes(x) && y>10 && y<14);
        else if(c==='M' && plan.obstacles) sprite(name,x,y,'detail',index,plan.obstacles.find(p=>p[0]===x && p[1]===y)[2],'',y>12);
        else if(c==='M' && id==='02_Mutiny') sprite(name,x,y,'props',0,96);
        else if(c==='M' && id==='02_Baxi' && v%3!==0) sprite(name,x,y,'props',3,106+v*2,'',v>5);
        else if(c==='M' && plan.gateway) sprite(name,x,y,'detail',index,125+v*2,'',x===16);
        else if(c==='M' && id==='02_Xianshan' && (y===9||y===15)) sprite(name,x,y,'north',index,176,'',true);
        else if(c==='M' && id==='02_Changli') sprite(name,x,y,'detail',index,143,'',x%2===0);
        else if(c==='M' && id==='02_Duangu' && x+y===24 && x>=8 && x<=16)
            sprite(name,x,y,'north',index,119+v*3,'',x<12);
        else if(c==='M' && id==='02_Sanguan' && (y===14||y===12)) sprite(name,x,y,'north',index,111+v*2,'',x%3===0);
        else if(c==='M' && id==='02_Yangping' && [5,15,18].includes(x) && y===12) sprite(name,x,y,'north',index,122+v,'',true);
        else if(c==='F'||c==='M') sprite(name,x,y,c==='F'?'9_6qexh':'8_o0epx',v%4,(c==='F'?78:115)+v*3,'',v>5);
    }));
    // Keep the pine crown and open doorway in front of their adjacent terrain.
    if(jingzhou && (plan.ridge || plan.gateway)) sprite('NorthernSite',site[0],site[1],'north',index,site[2]);
    // Trail markers are purely visual. They never create structures or fire.
    for(const [x,y,w] of plan.reefs??[]){
        assert.equal(grid[y][x],'R','Reef off water '+x+','+y);
        sprite('Reef'+x+'_'+y,x,y,'detail',index,w,'',x>12);
    }
    for(const [x,y,tile,w,flip] of plan.decor??[]){
        if(id==='02_Pursuit') assert(grid[y][x]==='R' && '=V'.includes(grid[y][x+1]),'Detached landing '+x+','+y);
        sprite('Decor'+x+'_'+y,x,y,'props',tile,w,'',flip);
    }
    for(const [x,y,w] of plan.markers??[]){
        assert('.H'.includes(grid[y][x]),id+' marker '+x+','+y);
        sprite('Marker'+x+'_'+y,x,y,'detail',index,w,'',x>12);
    }
    let scene=shell.split('[node name="landmarks1"')[0]
        .replace('01_Ji/field/01_Default/',folder).replace('FieldBattleCity01',plan.fort?'FieldBattle'+(plan.key??'City'+city.slice(0,2)):'FieldBattle'+city.slice(3)+mapId.slice(3))
        .replace('[sub_resource type="Image"', '[ext_resource type="Texture2D" path="res://assets/battle/regions/northern_sites.png" id="north"]\n\n[sub_resource type="Image"')
        .replace(/"data": PackedByteArray\(.*\)/,'"data": PackedByteArray('+mask.join(', ')+')')
        .replace('tiles = Vector3(1, 0, 1)','tiles = Vector3('+tiles.join(', ')+')');
    if(decks) scene=scene.replace('[sub_resource type="Image"', '[ext_resource type="PackedScene" path="res://scenes/battle/maps/shared/components/FieldBridgeDeck.tscn" id="deck"]\n\n[sub_resource type="Image"');
    if(plan.ferries) scene=scene.replace('metadata/west = false','metadata/west = false\nmetadata/ferry = true')
        .replace('[sub_resource type="Image"', '[ext_resource type="Texture2D" path="res://assets/battle/cities/09_Luoyang/ferry.png" id="ferry"]\n\n[sub_resource type="Image"');
    if(plan.fort){
        // Other regional batches reuse the Ji header up to the first landmark.
        scene=scene.replace(/^\[ext_resource .*id="north"\]\n\n/m,'');
        if(!plan.ferries) art=art.replace(/^\[node name="[^"]+"/,'[node name="landmarks1"');
    }
    if(plan.exits) scene=scene.replace('metadata/west = false','metadata/west = false\nmetadata/turn_exits = true');
    if(hebei||plan.hebei) scene=scene.replace('northern_sites.png','hebei_sites.png');
    if(relayShu) scene=scene.replace('[sub_resource type="Image"', '[ext_resource type="Texture2D" path="res://assets/battle/regions/relay_shu_props.png" id="props"]\n\n[sub_resource type="Image"');
    if(garrisons) scene=scene.replace('[sub_resource type="Image"', '[ext_resource type="Texture2D" path="res://assets/battle/regions/garrisons_props.png" id="props"]\n\n[sub_resource type="Image"');
    if(plan.region || (central && !plan.fort) || huai || eastern || jiangdong || western || jingzhou || relayShu || frontier || garrisons || southern){
        const atlas=plan.region??(southern?'southern':garrisons?'garrisons':frontier?'frontier':relayShu?'relay_shu':jingzhou?'jingzhou':western?'western':jiangdong?'jiangdong':eastern?'eastern':huai?'huai':'central');
        scene=scene.replace('northern_sites.png',atlas+'_sites.png')
            .replace('[sub_resource type="Image"', '[ext_resource type="Texture2D" path="res://assets/battle/regions/'+atlas+'_details.png" id="detail"]\n\n[sub_resource type="Image"');
    }
    if(plan.reference) scene=scene.replace('shader_parameter/valley = false','shader_parameter/valley = false\nshader_parameter/clip_field_mask = true');
    if(plan.reference && grid.some(row=>row.includes('H'))) scene=scene.replace('shader_parameter/valley = false','shader_parameter/valley = false\nshader_parameter/ridge_shading = true');
    if(plan.trench||['02_EastGate','02_Haichang'].includes(id)) scene=scene.replace('shader_parameter/valley = false','shader_parameter/valley = false\nshader_parameter/field_ditches = true');
    if(['02_Lulong','02_Zhang','02_GuoShipyard','02_Miankou','02_WanPaddies'].includes(id)) scene=scene.replace('shader_parameter/valley = false','shader_parameter/valley = false\nshader_parameter/upright_reeds = true');
    if((garrisons && index!==1)||(frontier && index<2)||jingzhou||relayShu||id==='02_Miankou'||id==='02_WanPaddies'||(jiangdong && id!=='02_Haichang')) scene=scene.replace('shader_parameter/land = ExtResource("5_bvlta")','shader_parameter/land = ExtResource("6_yrow5")');
    if(southern) scene=scene.replace('shader_parameter/land = ExtResource("5_bvlta")',
        id==='02_Landing'?'shader_parameter/land = ExtResource("7_3kk84")':'shader_parameter/land = ExtResource("6_yrow5")');
    if((plan.boats && id!=='02_Landing')||plan.ford) scene=scene.replace('shader_parameter/valley = false','shader_parameter/valley = true');
    if(plan.boats||plan.ford) scene=scene
        .replace(/shader_parameter\/water = Color\(.*\)/,'shader_parameter/water = Color(0.204, 0.494, 0.514, 1)');
    if(batchG){
        const land={north:'5_bvlta',south:'6_yrow5',track:'7_3kk84'}[plan.land];
        scene=scene.replace('land = ExtResource("5_bvlta")','land = ExtResource("'+land+'")')
            .replace(/shader_parameter\/water = Color\(.*\)/,'shader_parameter/water = Color('+plan.water+')');
        if(plan.boat) scene=scene.replace('shader_parameter/valley = false','shader_parameter/valley = true');
    }
    for(const [key,rows] of Object.entries({GroundLayer:ground,ObjectLayer:objects,OverlayLayer:zones}))
        scene=setLayerData(scene,key,encode(rows));
    scene+=art+shell.slice(shell.indexOf('[node name="Land"'),shell.indexOf('position = Vector2(64, 800)')+'position = Vector2(64, 800)'.length)
        +'\n\n'+relief+shell.slice(shell.indexOf('[node name="UiLayer"'));
    if(plan.earthwork){
        const footprint=grid.flat().flatMap(c=>[c==='M'?255:0,0,0,255]);
        scene=scene.replace('[sub_resource type="Image"',`[ext_resource type="PackedScene" path="res://scenes/battle/maps/shared/components/Earthwork.tscn" id="bank"]
[ext_resource type="Shader" path="res://assets/battle/regions/earthwork.gdshader" id="bank_shader"]

[sub_resource type="Image" id="BankImage"]
data = {
"data": PackedByteArray(${footprint.join(', ')}),
"format": "RGBA8",
"height": 25,
"mipmaps": false,
"width": 25
}

[sub_resource type="ImageTexture" id="BankMask"]
image = SubResource("BankImage")

[sub_resource type="ShaderMaterial" id="BankMaterial"]
shader = ExtResource("bank_shader")
shader_parameter/upland = ExtResource("5_bvlta")
shader_parameter/use_mask = true
shader_parameter/layout_mask = SubResource("BankMask")

[sub_resource type="Image"`).replace('[node name="Relief"',`[node name="Earthwork" parent="MapRoot/RegionalField" instance=ExtResource("bank")]
position = Vector2(64, 800)
material = SubResource("BankMaterial")
polygon = PackedVector2Array(-1664, -864, 1664, -864, 1664, 864, -1664, 864)

[node name="Relief"`);
    }
    writeFileSync(base+folder+'NE.tscn',scene);
    console.log(folder,objects.length,'objects');
}
