// NE tactical plans. Coordinates are in map cells. Each roster is ordered by
// scenario key, with the extra five/seven campaign slots filled near its wings.
export const northernRemakes = [
 {city:'01_Ji',id:'01_Default',tiles:[1,0,1],site:[8,5,177],fort:true,
  reference:'01-1',extras:[[18,17,146]],posts:[[10,5],[16,16]],
  roster:'6,17 10,18 9,15 6,20 4,19 7,17 5,20 10,6 16,9 10,8 12,4 14,7'},
 {city:'02_Xiangping',id:'01_Default',tiles:[0,2,1],site:[9,11,154],fort:true,trench:true,
  reference:'02-1',posts:[[9,11],[20,7]],
  roster:'17,16 12,19 17,14 14,20 16,19 20,17 12,21 11,8 19,5 15,8 8,5 18,6'},
 {city:'03_Beiping',id:'01_Default',tiles:[1,0,1],site:[7,7,166],fort:true,
  reference:'03-1',posts:[[9,9],[19,7]],
  roster:'14,17 20,15 12,15 16,20 13,19 17,16 15,21 10,7 18,8 12,10 12,3 15,4'},
 {city:'01_Ji',id:'02_Relay',tiles:[1,0,1],site:[8,13,175],
  reference:'01-2',posts:[[5,10],[10,13]],
  roster:'18,14 14,19 16,14 18,18 20,15 16,15 18,20 6,9 5,6 8,7 6,4 8,6'},
 {city:'02_Xiangping',id:'02_Altar',tiles:[0,2,1],site:[16,5,182],
  reference:'02-2',altar:true,posts:[[13,5],[19,7]],
  roster:'6,16 11,19 9,15 6,18 8,19 12,16 10,21 15,8 12,4 14,10 18,3 15,3'},
 {city:'03_Beiping',id:'02_Lulong',tiles:[3,1,1],site:[8,9,141],
  reference:'03-2',posts:[[12,1],[20,8]],
  roster:'7,19 2,15 6,20 3,18 9,21 2,16 8,21 11,3 20,7 18,7 17,3 19,4'}
];

// BF13D. The passes and waterways constrain which edges can receive reinforcements.
const edge=(x,y)=>Array.from({length:8},(_,i)=>[x+i,y]);
export const plainsRemakes = [
 {city:'04_Jinyang',id:'01_Default',key:'Jinyang',tiles:[1,1,0],site:[14,3,150],fort:true,
  reference:'04-1',posts:[[14,10],[10,12]],exits:[edge(6,24),[[14,4],[13,5],[14,5],[13,6],[14,6],[13,7],[14,7],[14,8]]],
  roster:'8,17 12,19 9,16 12,20 13,20 8,18 11,20 12,10 14,11 12,11 12,8 13,9'},
 {city:'04_Jinyang',id:'02_Daling',tile:3,tiles:[2,1,0],site:[10,8,162],earthwork:true,
  reference:'04-2',posts:[[8,8],[13,10]],exits:[edge(0,24),edge(17,0)],
  roster:'11,22 21,16 12,21 22,16 23,16 10,22 22,15 9,6 12,9 12,10 12,8 14,10'},
 {city:'05_Ye',id:'01_Default',key:'Ye',tiles:[0,0,1],site:[10,7,174],fort:true,
  reference:'05-1',posts:[[8,8],[14,12]],exits:[edge(3,24),edge(1,0)],
  roster:'16,18 17,22 15,17 16,19 17,20 17,18 16,21 7,5 9,4 8,7 8,4 10,6'},
 {city:'05_Ye',id:'02_Zhang',tile:0,hebei:true,tiles:[1,0,1],site:[8,9,153],bank:true,
  reference:'05-2',posts:[[5,11],[16,5]],exits:[edge(11,24),edge(14,0)],
  roster:'10,21 3,17 10,19 2,17 2,16 11,20 3,18 15,6 19,4 14,7 19,5 17,6'},
 {city:'06_Nanpi',id:'01_Default',tiles:[1,0,1],site:[10,11,151],extras:[[13,17,139]],fort:true,
  reference:'06-1',posts:[[14,11],[15,15]],exits:[edge(0,24),edge(17,0)],
  roster:'4,14 6,20 9,14 5,16 4,19 3,14 3,18 18,10 21,9 18,9 22,9 20,10'},
 {city:'06_Nanpi',id:'02_EastGate',tile:1,hebei:true,tiles:[2,2,0],site:[5,8,198],trench:true,
  reference:'06-2',posts:[[7,9],[12,8]],exits:[edge(0,24),edge(17,0)],
  roster:'22,14 19,19 22,15 19,20 19,21 23,14 19,22 5,10 7,10 8,10 6,10 10,10'}
];

export const riverRemakes = [
 {city:'07_Pingyuan',id:'01_Default',tiles:[0,0,0],fort:true,reference:'07-1',
  posts:[[8,11],[17,6]],exits:[edge(11,24),edge(1,0)],
  roster:'17,20 20,20 16,19 21,20 21,21 18,20 22,21 9,5 8,10 10,9 8,9 9,10'},
 {city:'07_Pingyuan',id:'02_TwinCamps',tile:2,hebei:true,tiles:[0,0,0],site:[14,5,156],extras:[[21,11,155]],
  reference:'07-2',posts:[[13,6],[18,10]],exits:[edge(0,24),edge(7,0)],
  roster:'5,18 2,14 7,17 1,14 1,16 4,18 0,15 15,5 20,9 16,8 19,9 17,10'},
 {city:'08_Beihai',id:'01_Default',tiles:[0,0,0],site:[3,21,158],fort:true,reference:'08-1',
  posts:[[9,8],[18,11]],exits:[edge(0,24),edge(17,0)],
  roster:'5,17 4,19 8,17 3,18 3,17 4,17 2,17 8,8 18,10 7,8 16,8 17,9'},
 {city:'08_Beihai',id:'02_NightMarket',tile:3,hebei:true,tiles:[1,2,1],night:true,site:[13,10,175],extras:[[5,9,144],[7,16,135]],
  reference:'08-2',posts:[[7,10],[15,11]],exits:[edge(16,24),edge(17,0)],
  roster:'2,16 11,23 3,16 11,24 12,24 1,16 12,23 18,10 20,6 13,9 21,6 16,8'},
 {city:'09_Luoyang',id:'01_Default',key:'Luoyang',tiles:[0,0,0],fort:true,reference:'09-1',
  posts:[[9,13],[15,9]],exits:[edge(1,21),edge(16,0)],
  roster:'13,20 15,21 12,19 14,20 16,21 13,21 17,21 12,8 8,10 13,9 11,8 10,10'},
 {city:'09_Luoyang',id:'02_Ferry',tiles:[0,0,0],fort:true,key:'LuoyangFerry',reference:'09-2',
  ferries:[[6,14,137],[15,10,117]],
  posts:[[11,9],[20,7]],exits:[edge(2,24),edge(16,0)],
  roster:'12,20 17,22 12,18 17,23 18,24 12,21 19,24 9,4 6,5 10,6 5,5 8,5'}
];

export const centralRemakes = [
 {city:'10_Changan',id:'01_Default',tiles:[3,1,1],fort:true,night:true,reference:'10-1',
  posts:[[11,7],[13,14]],exits:[edge(1,24),edge(10,0)],
  roster:'5,19 4,14 6,18 3,14 2,14 4,19 3,15 12,7 19,16 12,11 20,14 18,16'},
 {city:'10_Changan',id:'02_Changping',tile:0,tiles:[3,1,1],site:[12,12,184],
  reference:'10-2',posts:[[11,8],[16,11]],exits:[edge(4,24),edge(16,0)],
  details:[[10,11,137],[13,9,122],[11,13,114]],
  roster:'17,20 22,15 16,17 23,15 24,15 17,21 23,14 7,8 11,5 8,9 11,4 12,7'},
 {city:'11_Xuchang',id:'01_Default',tiles:[0,0,0],fort:true,site:[10,5,158],reference:'11-1',
  posts:[[9,3],[14,9]],exits:[edge(15,24),edge(16,0)],
  roster:'8,22 4,18 8,20 7,21 4,19 8,23 5,20 13,6 18,5 12,7 19,5 15,7'},
 {city:'11_Xuchang',id:'02_Guandu',tile:1,tiles:[2,1,0],site:[8,6,155],hillSite:true,
  markers:[[5,8,96],[17,6,92],[8,16,104],[19,18,98]],
  reference:'11-2',posts:[[8,10],[16,14]],exits:[edge(1,24),edge(16,0)],
  roster:'9,18 14,21 10,17 14,22 14,23 13,18 15,22 12,5 16,8 12,7 16,7 15,9'},
 {city:'12_Chenliu',id:'01_Default',tiles:[0,0,0],fort:true,site:[14,5,161],extras:[[21,7,155]],
  reference:'12-1',posts:[[10,6],[16,8]],exits:[edge(14,24),edge(17,0)],
  roster:'7,20 9,18 6,20 9,19 9,20 10,17 8,19 14,6 21,8 14,8 20,8 18,10'},
 {city:'12_Chenliu',id:'02_Yongqiu',tile:2,tiles:[0,0,0],site:[11,10,166],earthwork:true,
  details:[[10,9,112],[12,10,111],[10,11,103]],
  reference:'12-2',posts:[[9,9],[16,10]],exits:[edge(1,24),edge(3,0)],
  roster:'21,6 5,18 20,7 4,18 4,19 21,7 3,18 9,10 14,12 14,10 13,12 15,12'}
];

export function formation(plan,grid,zones){
    const names='AttackerA AttackerB AttackerC AttackerWorker Catapult Spearman SupplyCart DefenderA DefenderB DefenderC DefenderSupplyCart Worker'.split(' ');
    const cells=plan.roster.split(' ').map(s=>s.split(',').map(Number));
    const dist=([x,y],[u,v])=>Math.abs(x-u)+Math.abs(y-v);
    for(const side of [0,1]){
        const line=side?cells.slice(7):cells.slice(0,7);
        const pass=side && plan.reference==='04-1';
        // Two detached wings follow the ambush and relief routes in BF13B.
        function sector(x,y){
            if(plan.reference==='10-1' && side) return x>=11 && y<=17;
            if(plan.reference==='12-2') return side?y<=12 && x<=16:
                (x>=18 && y<=8) || (x<=8 && y>=17);
            return side?(pass?x>=10 && x<=14 && y<=13:y<=10):y>=14;
        }
        const allowed=['10-2','11-2'].includes(plan.reference)?'.=H':'.=';
        const valid=([x,y])=>allowed.includes(grid[y][x]) && sector(x,y)
            && (side?y+24-x>=9:24-y+x>=9)
            && (!plan.exits || plan.exits[side].every(q=>dist(q,[x,y])>=(pass?2:4)));
        const spare=grid.flatMap((row,y)=>row.map((_,x)=>[x,y])).filter(valid);
        const score=p=>Math.min(...line.map(q=>dist(p,q)));
        const extra=spare.filter(score).sort((a,b)=>score(a)-score(b)||Math.abs(a[1]-12)-Math.abs(b[1]-12));
        for(const p of [...line,...extra.slice(0,12-line.length)]){
            if(!valid(p)) throw Error(plan.city+plan.id+' invalid spawn '+p+' '+grid[p[1]][p[0]]);
            zones.push([...p,0,side]);
        }
    }
    if(new Set(zones.map(z=>z.slice(0,2).join())).size!==24) throw Error(plan.city+' deployment');
    return Object.fromEntries(names.map((name,i)=>[name,cells[i]]));
}
