// Field layout checks. Run from the repository root. No scene generation.
import assert from 'node:assert/strict';
import {fieldRetreats} from './FieldRetreats.mjs';
import {readFileSync, readdirSync} from 'node:fs';

const read = path => readFileSync(path, 'utf8').replaceAll('\r', '');
const docs = 'docs/static-maps/';
const scenes = 'scenes/battle/maps/cities/';
const cities = readdirSync(scenes).filter(name => /^\d\d_/.test(name)).sort();
const history = read(docs+'FIELD_HISTORY_ZH.md').split('\n');
const layouts = JSON.parse(read('tools/FieldLayouts.json'));
const posts = JSON.parse(read('tools/FieldPosts.json'));
const designs = JSON.parse(read('data/localization/33-field-history.locale.json'));
const turn = ([x,y]) => [y,24-x];
const key = p => p.join(',');
const points = line => Array.from(line.matchAll(/\((\d+), *(\d+)\)/g), m => [+m[1],+m[2]]);
const titles = new Set();
assert.equal(cities.length, 48);
assert.equal(layouts.length, 96);

// Godot TileMapLayer stores a two-byte header and twelve bytes per cell.
function layer(folder, dir, name='GroundLayer') {
    const block = read(scenes+folder+'/'+dir+'.tscn').split('[node name="'+name+'"')[1].split('[node ')[0];
    const data = Buffer.from(block.match(/tile_map_data = PackedByteArray\("([^"]+)"/)[1], 'base64');
    assert.equal((data.length-2)%12,0,folder);
    const grid = new Map();
    for (let i=2; i<data.length; i+=12) {
        const xy = [data.readUInt16LE(i),data.readUInt16LE(i+2)];
        assert(xy.every(n => n < 25));
        grid.set(key(xy), data.subarray(i+4,i+10).toString('hex')); // source and atlas coordinates
    }
    if (name==='GroundLayer') assert.equal(grid.size,625);
    return grid;
}

function checkGround(folder,name='GroundLayer') {
    const ne = layer(folder,'NE',name), nw = layer(folder,'NW',name);
    assert.equal(ne.size,nw.size,folder+' '+name);
    for (const [cell,tile] of ne)
        assert.equal(nw.get(key(turn(cell.split(',').map(Number)))),tile,folder+' '+cell);
    return [ne,nw];
}

// Compare all cells with the current authoring layout.
function checkLayout(folder,id) {
    const plan = layouts.find(m=>m.id===id);
    assert.equal(plan.path,scenes+folder+'/NE.tscn');
    const [ground] = checkGround(folder);
    const [objects] = checkGround(folder,'ObjectLayer');
    const [deployment]=checkGround(folder,'OverlayLayer');
    assert.equal(posts[id].length,3);
    assert.deepEqual(new Set([...objects].filter(([,t])=>t.startsWith('0c00')).map(([p])=>p)),new Set(posts[id].map(key)),id);
    for(const p of posts[id]){
        assert(!deployment.has(key(p)),id+' camp overlaps deployment');
        assert.equal(plan.terrain[p[1]*25+p[0]],'.',id+' camp terrain');
    }
    assert.equal(deployment.size,24);
    if(!['29-1','29-2','41-2'].includes(id)) checkRetreats(folder,id,plan.terrain,deployment,objects);
    const floors = {'000000000000':'.','000006000100':'=','000004000100':'W','000006000000':'R'};
    const terrain = {'0100':'V','0200':'F','0300':'S','0400':'H','0500':'M','0700':'A','0800':'B'};
    for (const [cell,tile] of ground) {
        const [x,y] = cell.split(',').map(Number);
        const source = objects.get(cell)?.slice(0,4);
        if (source) assert.equal(floors[tile],source==='0800'?'R':'.',id+' underlying floor '+cell);
        const actual = source && source!=='0c00' ? terrain[source] : floors[tile];
        assert.equal(actual,plan.terrain[25*y+x],id+' terrain '+cell);
    }
    if(id==='29-1') checkHanzhongRetreat(folder,plan.terrain);
    return plan;
}

function checkRetreats(folder,id,terrain,deployment,objects){
    const config=dir=>read('data/scenarios/battle/cities/'+folder+'/'+dir+'.tres');
    const ne=config('NE'), nw=config('NW');
    const reserved=new Set();
    for(const [i,side] of ['Attacker','Defender'].entries()){
        const exits=(text,type)=>points(text.split('\n').find(l=>l.startsWith(side+type+'Grids = ')));
        const rear=exits(ne,'RetreatExit');
        assert.equal(rear.length,8,id);
        if(fieldRetreats[id]) assert.deepEqual(rear,fieldRetreats[id][i],id);
        for(const type of ['RetreatExit','ReinforcementEntrance']){
            assert.deepEqual(exits(ne,type),rear,id);
            assert.deepEqual(exits(nw,type),rear.map(turn),id);
        }
        for(const [x,y] of rear){
            const k=key([x,y]);
            assert('.='.includes(terrain[25*y+x]) && !objects.has(k) && !deployment.has(k) && !reserved.has(k),id+' '+k);
            reserved.add(k);
        }
        // Start a flood at every exit. Detached groups can use different banks.
        // Exclude bridges and terrain impassable to mounted reinforcements.
        const queue=rear.slice(), reached=new Set(queue.map(key));
        for(const [x,y] of queue){
            for(const [a,b] of [[x-1,y],[x+1,y],[x,y-1],[x,y+1]]){
                if(a<0||a>=25||b<0||b>=25||'BMRFV'.includes(terrain[b*25+a])) continue;
                const k=key([a,b]);
                if(!reached.has(k)){reached.add(k);queue.push([a,b]);}
            }
        }
        for(const [k,tile] of deployment)
            if(parseInt(tile.slice(4,6),16)===i) assert(reached.has(k),id+' stranded '+side+' '+k);
    }
}

function checkHanzhongRetreat(folder,terrain) {
    const config=dir=>read('data/scenarios/battle/cities/'+folder+'/'+dir+'.tres');
    const ne=config('NE'), nw=config('NW');
    const units=[...ne.matchAll(/^"(\w+)": Vector2i\((\d+), (\d+)\)/gm)];
    assert.equal(units.length,12);
    for(const side of ['Attacker','Defender']){
        const exits=(s,type)=>points(s.split('\n').find(l=>l.startsWith(side+type+'Grids = ')));
        const cells=exits(ne,'RetreatExit');
        assert.equal(new Set(cells.map(key)).size,8);
        if(side==='Defender'){
            assert(cells.every(([x,y])=>x>=12 && x<=15 && y>=22 && y<=24),'29-1 foothill exit');
            for(const [x,y] of cells) for(const [,name,u,v] of units)
                assert(Math.abs(x-u)+Math.abs(y-v)>=4,'29-1 exit too close to '+name);
        }
        for(const type of ['RetreatExit','ReinforcementEntrance']){
            assert.deepEqual(exits(ne,type),cells);
            assert.deepEqual(exits(nw,type),cells.map(turn));
        }
        // With all bridge segments removed every unit must still reach its rear.
        const queue=[cells[0]], seen=new Set(queue.map(key));
        for(const [x,y] of queue) for(const [u,v] of [[x-1,y],[x+1,y],[x,y-1],[x,y+1]]){
            if(u<0||u>=25||v<0||v>=25||!'.=HA'.includes(terrain[v*25+u])||seen.has(key([u,v]))) continue;
            seen.add(key([u,v]));
            queue.push([u,v]);
        }
        for(const [x,y] of cells) assert('.='.includes(terrain[y*25+x])&&seen.has(key([x,y])));
        for(const [,name,x,y] of units)
            assert.equal(seen.has(key([x,y])),(name.startsWith('Defender')||name==='Worker')===(side==='Defender'),name);
    }
}

function checkFerry(folder) {
    const grids = checkGround(folder);
    const spawns = [];
    for (const [i,dir] of ['NE','NW'].entries()) {
        const rotate = p => i ? turn(p) : p;
        const grid = grids[i];
        const objects=layer(folder,dir,'ObjectLayer');
        for(let y=10;y<=12;y++) assert.equal(objects.get(key(rotate([12,y]))).slice(0,4),'0800');
        for(let y=8;y<=12;y++) assert.equal(grid.get(key(rotate([19,y]))),'000004000100');
        const config = read('data/scenarios/battle/cities/'+folder+'/'+dir+'.tres');
        const units = [...config.matchAll(/^"(\w+)": Vector2i\((\d+), (\d+)\)/gm)];
        assert.equal(units.length,12);
        spawns.push(new Map(units.map(([,unit,x,y]) => [unit,[+x,+y]])));
        for (const side of ['Attacker','Defender']) {
            const lines = config.split('\n');
            const cells = name => points(lines.find(l => l.startsWith(side+name+'Grids = '))).map(key).sort();
            const entry = cells('ReinforcementEntrance');
            assert.deepEqual(entry,cells('RetreatExit'));
            const expected=fieldRetreats['09-2'][side==='Attacker'?0:1].map(rotate);
            assert.deepEqual(entry,expected.map(key).sort());
        }
    }
    for (const [unit,p] of spawns[0]) assert.deepEqual(spawns[1].get(unit),turn(p),unit);
}

for (const [i,folder] of cities.entries()) {
    const id=String(i+1).padStart(2,'0');
    const layout=layouts.find(m=>m.id===id+'-2');
    const city=layout.city.slice(3), title=layout.name;
    assert(folder.startsWith(id+'_'));
    const first = history.find(l=>l.startsWith('| '+id+' '+city+' ' ) || l.startsWith('| '+id+' '+city+'・郊野 '));
    const [, ,theme, , ,terrain] = first.split('|').map(x=>x.trim());
    assert.notEqual(title,theme);
    assert(!titles.has(title),title);
    titles.add(title);
    const root = cities[i]+'/field/';
    const [original] = checkGround(root+'01_Default');
    const enabled=JSON.parse(read(scenes+cities[i]+'/battlefield.json')).fieldMaps.filter(m=>m.enabled);
    const defaultMap=enabled.find(m=>m.id==='01_Default');
    const option=enabled.find(m=>m.id.startsWith('02_'));
    assert(defaultMap?.historyKey && option?.historyKey && option.historyKey!==defaultMap.historyKey,city);
    assert.equal(checkLayout(root+defaultMap.id,id+'-1').title,theme);
    assert.equal(designs[defaultMap.historyKey+'.design'].zhHant,'地圖設計　'+terrain);
    assert.equal(checkLayout(root+option.id,id+'-2').name,title);
    assert((defaultMap.weight??1)>0 && (option.weight??1)>0,city);
    if (id!=='09') {
        const file = i<4?'34-northern':i<8?'35-hebei':i<13?'36-central':i<17?'37-huai':i<21?'38-eastern':i<25?'39-jiangdong':i<29?'40-western':i<33?'41-jingzhou':i<37?'42-relay-shu':i<41?'43-frontier':i<45?'44-garrisons':'45-southern';
        const locale = JSON.parse(read('data/localization/'+file+'-fields.locale.json'));
        assert.equal(locale[option.titleKey].zhHant,title);
        const [grid] = checkGround(root+option.id);
        assert.notDeepEqual(grid,original,city);
        const objects = layer(root+option.id,'NE','ObjectLayer');
        const west = layer(root+option.id,'NW','ObjectLayer');
        assert.equal(objects.size,west.size);
        for(const [cell,tile] of objects)
            assert.equal(west.get(key(turn(cell.split(',').map(Number)))),tile,city+' '+cell);
    }
    if (id==='09') {
        assert.equal(option.id,'02_Ferry');
        assert.equal(title,'河岸渡口');
        checkFerry(root+'02_Ferry');
    }
}
console.log('BF13 PASS | 48 cities, 96 maps × 625 cells, NE/NW terrain, deployments and exits');
