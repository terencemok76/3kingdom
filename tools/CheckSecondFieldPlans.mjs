// BF12A planning checks. Run from the repository root. No scene generation.
import assert from 'node:assert/strict';
import {readFileSync, readdirSync} from 'node:fs';

const read = path => readFileSync(path, 'utf8').replaceAll('\r', '');
const docs = 'docs/static-maps/';
const scenes = 'scenes/battle/maps/cities/';
const cities = readdirSync(scenes).filter(name => /^\d\d_/.test(name)).sort();
const history = read(docs+'FIELD_HISTORY_ZH.md').split('\n');
const proposals = JSON.parse(read(docs+'BF13B-NE/index.html').match(/^const data=(.*);$/m)[1]);
const designs = JSON.parse(read('data/localization/33-field-history.locale.json'));
const plans = read(docs+'BF12A_SECOND_FIELDS_ZH.md').split(/^### /m).slice(1);
const turn = ([x,y]) => [y,24-x];
const key = p => p.join(',');
const points = line => Array.from(line.matchAll(/\((\d+), *(\d+)\)/g), m => [+m[1],+m[2]]);
const titles = new Set(), routes = new Set();
assert.equal(cities.length, 48);
assert.equal(plans.length, 48);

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

// BF13B replaces the six BF12A route anchors with an entire terrain grid.
function checkProposal(folder,id) {
    const plan = proposals.find(m=>m.id===id);
    assert.equal(plan.path,scenes+folder+'/NE.tscn');
    const [ground] = checkGround(folder);
    const [objects] = checkGround(folder,'ObjectLayer');
    if (Number(id.slice(0,2))>=4) assert.equal(checkGround(folder,'OverlayLayer')[0].size,24);
    const floors = {'000000000000':'.','000006000100':'=','000004000100':'W','000006000000':'R'};
    const terrain = {'0100':'V','0200':'F','0300':'S','0400':'H','0500':'M','0700':'A','0800':'B'};
    for (const [cell,tile] of ground) {
        const [x,y] = cell.split(',').map(Number);
        const source = objects.get(cell)?.slice(0,4);
        if (source) assert.equal(floors[tile],source==='0800'?'R':'.',id+' underlying floor '+cell);
        const actual = source && source!=='0c00' ? terrain[source] : floors[tile];
        assert.equal(actual,plan.new[25*y+x],id+' terrain '+cell);
    }
    if(id==='29-1') checkHanzhongRetreat(folder,plan.new);
    return plan;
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
            const expected=Array.from({length:8},(_,j)=>rotate(side==='Attacker'?[2+j,24]:[16+j,0]));
            assert.deepEqual(entry,expected.map(key).sort());
        }
    }
    for (const [unit,p] of spawns[0]) assert.deepEqual(spawns[1].get(unit),turn(p),unit);
}

for (const [i,plan] of plans.entries()) {
    const [id,city,,title] = plan.split('\n')[0].split(' ');
    assert.equal(id,String(i+1).padStart(2,'0'));
    assert(cities[i].startsWith(id+'_'));
    const first = history.find(l=>l.startsWith('| '+id+' '+city+' ' ) || l.startsWith('| '+id+' '+city+'・郊野 '));
    const [, ,theme, , ,terrain] = first.split('|').map(x=>x.trim());
    const remade = Number(id)<=48;
    if (!remade) assert(plan.includes('**首圖**　'+theme+'｜'+terrain),city);
    assert.notEqual(title,theme);
    assert(!titles.has(title),title);
    titles.add(title);
    assert.match(plan,/《三國志》卷(\d\d)〈.+?〉\]\(https:\/\/zh.wikisource.org\/zh-hant\/三國志\/卷\1\)（.+?）/);
    const route = dir => points(plan.split('\n').find(l=>l.startsWith('- **'+dir+'**')));
    const ne = route('NE'), nw = route('NW');
    assert.deepEqual(ne.map(p=>p[1]),[16,12,8,16,12,8],city);
    assert.deepEqual(nw,ne.map(turn),city);
    assert(!routes.has(JSON.stringify(ne)),city);
    routes.add(JSON.stringify(ne));
    // Disjoint corridors even when interpolating between consecutive anchors.
    for (const [j,[x]] of ne.entries()) assert(j<3 ? x>=4 && x<=11 : x>=14 && x<=21,city);
    const root = cities[i]+'/field/';
    const [original] = checkGround(root+'01_Default');
    const enabled=JSON.parse(read(scenes+cities[i]+'/battlefield.json')).fieldMaps.filter(m=>m.enabled);
    const defaultMap=enabled.find(m=>m.id==='01_Default');
    const option=enabled.find(m=>m.id.startsWith('02_'));
    assert(defaultMap?.historyKey && option?.historyKey && option.historyKey!==defaultMap.historyKey,city);
    if (remade) {
        assert.equal(checkProposal(root+defaultMap.id,id+'-1').title,theme);
        assert.equal(designs[defaultMap.historyKey+'.design'].zhHant,'地圖設計　'+terrain);
        assert.equal(checkProposal(root+option.id,id+'-2').name,title);
    }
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
        // All planned control points are roads except the Lulong and Yiyang crossings.
        if (!remade) for (const [j,p] of ne.entries()) {
            const wet = (id==='03' && j===4) || (id==='33' && p[1]===12);
            assert.equal(objects.get(key(p))?.slice(0,4),wet?'0300':undefined,city+' '+key(p));
            assert.equal(grid.get(key(p)),wet?'000000000000':'000006000100',city+' '+key(p));
        }
    }
    if (id==='09') {
        assert.equal(option.id,'02_Ferry');
        assert.equal(title,'河岸渡口');
        assert.deepEqual(ne.map(p=>p[0]),[8,8,8,17,17,17]);
        checkFerry(root+'02_Ferry');
    }
}
console.log('BF12A/BF13B PASS | 48 comparisons, 96 ground pairs, 96 remade maps × 625 cells, Ferry fords/spawns/entries/exits');

// Optional offline diagram. Rebuild from the reviewed Markdown to avoid a second catalogue.
if (process.argv.includes('--preview')) {
    const {mkdirSync,writeFileSync} = await import('node:fs');
    const cards = plans.map(plan => {
        const [heading,...body] = plan.split('\n');
        const line = name => body.find(l=>l.startsWith('- **'+name+'**')).split('　').slice(1).join('　');
        const source = line('史料').replace(/\[(.*?)\]\((.*?)\)/,'<a href="$2">$1</a>');
        const diagrams = ['NE','NW'].map(dir => {
            const coords = points(line(dir));
            const west = dir==='NW';
            const rotate = ([x,y]) => west ? turn([x,y]) : [x,y];
            const river = heading.startsWith('09 ');
            let ink = '';
            function dot([x,y],color,size) {
                ink += '<circle cx="'+x+'" cy="'+y+'" r="'+size+'" fill="'+color+'"><title>('+x+','+y+')</title></circle>';
            }
            for (let i=0;i<2;i++) {
                const path = coords.slice(i*3,i*3+3);
                const color = i ? '#ffbe68' : '#69dfcf';
                const x = river ? [8,17][i] : [8,16][i];
                const ends = river ? [20,5] : [20,4];
                const route = [rotate([x,ends[0]]),...path,rotate([x,ends[1]])];
                ink += '<polyline points="'+route.map(key).join(' ')+'" fill="none" stroke="'+color+'" stroke-width=".15" stroke-dasharray=".4 .15"/>';
                path.forEach(p=>dot(p,color,.33));
                dot(route[0],'#ff8177',.42);
                dot(route[4],'#92baff',.42);
            }
            for (let i=0;i<25;i+=4) ink += '<text x="'+i+'" y="-1">'+i+'</text><text x="-1.6" y="'+(i+.18)+'">'+i+'</text>';
            return '<section><b>'+dir+(west?'　右 → 左':'　下 → 上')+'</b><svg viewBox="-2.5 -2 28 27"><defs><pattern id="'+dir+'" width="1" height="1" x=".5" y=".5" patternUnits="userSpaceOnUse"><rect width="1" height="1" stroke="#46524f" stroke-width=".045" fill="#182524"/></pattern></defs><rect x="-.5" y="-.5" width="25" height="25" fill="url(#'+dir+')"/>'+ink+'</svg>'+line(dir).replace('　／　','<br>')+'</section>';
        });
        return {heading,html:'<h2>'+heading+'</h2><small>'+source+'</small><p>'+line('簡介')+'</p><p>首圖　'+line('首圖')+'</p><p>第二圖　'+line('地形')+'</p><main>'+diagrams.join('')+'</main>'};
    });
    const page = `<!doctype html><html lang="zh-Hant"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>BF12A · 野戰路線對照</title>
<style>body{background:#101919;color:#ebeadc;font:16px/1.6 system-ui;margin:2vh auto;padding:0 16px;max-width:940px}nav,main{display:flex;gap:14px;align-items:center;flex-wrap:wrap}select,button{padding:7px;background:#223230;color:inherit;border:1px solid #726545;border-radius:5px;font:inherit;cursor:pointer}h2,b,a{color:#e9c687}h2,p{margin:.5em 0}small,footer{color:#b5c8c3}section{flex:1 1 300px;background:#182524;text-align:center;padding:10px;border-radius:8px;font-size:14px}svg{display:block;margin:auto;width:100%;max-height:44vh;font:.58px sans-serif;text-anchor:middle;fill:#b5c8c3}footer{margin-top:12px}</style>
<nav><b>BF12A　野戰路線對照</b><button id="prev">上一城</button><select aria-label="城市"></select><button id="next">下一城</button></nav>
<article></article><footer><span style="color:#ff8177">● 攻方</span>　<span style="color:#92baff">● 守方</span>　<span style="color:#69dfcf">● 甲路</span>　<span style="color:#ffbe68">● 乙路</span>　虛線只連接參考點，不代表實際行軍路徑。48 城均已提供兩張野戰地圖。</footer>
<script>
const cards=${JSON.stringify(cards)};
const menu=document.querySelector('select');
cards.forEach(({heading})=>menu.add(new Option(heading)));
function show(i){menu.selectedIndex=(i+cards.length)%cards.length;document.querySelector('article').innerHTML=cards[menu.selectedIndex].html}
menu.onchange=()=>show(menu.selectedIndex);
document.querySelector('#prev').onclick=()=>show(menu.selectedIndex-1);
document.querySelector('#next').onclick=()=>show(menu.selectedIndex+1);
show(0);
</script></html>`;
    mkdirSync('tmpbuild/bf12a',{recursive:true});
    writeFileSync('tmpbuild/bf12a/routes.html',page);
}
