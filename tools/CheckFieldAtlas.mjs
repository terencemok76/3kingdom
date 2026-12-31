// Pass the user data directory printed by FieldAtlasWindow --atlas.
import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {join} from 'node:path';

const fields=new Set();
let checks=0, forts=0;
for(const row of readFileSync('tools/FieldAtlas.txt','utf8').trim().split(/\r?\n/)) {
    const name='City'+row.split('|')[0].padStart(2,'0');
    const data=JSON.parse(readFileSync(join(process.argv[2],name+'.json'),'utf8'));
    assert.equal(data.length,625);
    const cells=data.sort((a,b)=>a.Y-b.Y || a.X-b.X);
    fields.add(cells.map(c=>c.Terrain).join(','));
    const goals=[],edges=[];
    cells.forEach((c,i)=>{
        assert.equal(i,c.Y*25+c.X);
        if(c.IsDefenseOutpost) {
            goals.push(i);
            forts++;
            assert(!cells.some(t=>(t.HasBridgeVisual || t.Terrain===9) &&
                Math.max(Math.abs(t.X-c.X),Math.abs(t.Y-c.Y))<=1),name+' crossing too close');
        }
        edges.push([i-25,i+25,i-1,i+1].filter(j=>cells[j] && !cells[j].BlocksMovement &&
            Math.abs(cells[j].X-c.X)<=1));
    });
    // Block each passable midfield cell in turn, including individual bridge spans.
    for(let blocked=6*25;blocked<19*25;blocked++) {
        if(cells[blocked].BlocksMovement) continue;
        const queue=[21*25+12], seen=new Uint8Array(625);
        seen[blocked]=seen[queue[0]]=1;
        for(let j=0;j<queue.length;j++) for(const next of edges[queue[j]]) {
            if(seen[next]) continue;
            seen[next]=1;
            queue.push(next);
        }
        assert(goals.length>=2 && goals.every(i=>seen[i]),name+' single bottleneck '+blocked);
        checks++;
    }
}
assert.equal(fields.size,40);
console.log({fields:fields.size,forts,checks});

