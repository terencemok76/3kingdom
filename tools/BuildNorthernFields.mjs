// Offline authoring. Run from project root, then BakeWestFields.gd -- --write-northern-fields.
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {setLayerData} from './FieldSceneLayers.mjs';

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
let references;
function referenceGrid(id,folder,plan){
    if(!references){
        const gallery=read('docs/static-maps/BF13B-NE/index.html');
        references=JSON.parse(gallery.match(/^const data=(\[.*\]);$/m)[1]);
    }
    const entry=references.find(m=>m.id===id);
    assert.equal(entry?.path,base+folder+'NE.tscn');
    assert(/^[.ABFHMSVRW=]{625}$/.test(entry.new),id+' terrain');
    if(batchG) prepareField(plan,entry);
    return entry.new.match(/.{25}/g).map(row=>[...row]);
}
const shell=read(base+'01_Ji/field/01_Default/NE.tscn')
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
const plans=southern ? [
    {city:'46_Jianning',id:'02_Weixian',tiles:[1,0,2],site:[10,12,194],
     lanes:[[8,8,7],[20,16,19]],
     land:'H2 6,8 11,8 15,9;H2 14,13 17,15;F1 3,6 4,9;F1 3,15 5,18;F1 11,17 12,18;F1 21,6 22,9;F1 22,13 22,16;A1 5,11 5,13;A1 18,6 19,7;A1 15,16 17,17',
     links:'8,16 8,8;7,8 11,9 16,9 19,8;8,16 11,15 16,15 20,16;8,10 16,10;8,14 16,14;12,9 12,15;14,9 14,15;12,12 16,12;6,9 6,15 8,15',
     houses:[[6,8],[6,16],[18,15]],
     details:[[11,9,109],[11,11,103],[13,13,110],[11,15,101],[15,9,99],[15,11,114],[15,13,107],[15,15,104],[7,11,96],[7,13,101]]},
    {city:'47_Shanyue',id:'02_Linli',tiles:[1,0,1],site:[13,12,181],ridge:true,night:true,
     lanes:[[5,10,7],[19,19,16]],
     land:'H2 8,8 12,8 16,9;H2 9,12 14,13;H2 17,15 20,12;M0 13,8 13,16;M0 9,10 12,10;M0 5,13 8,13;M0 13,14 16,14;M0 14,9 15,10;F1 3,6 4,9;F1 3,16 4,18;F1 9,17 11,18;F1 20,6 22,9;F1 22,14 22,17;F0 16,11 16,13',
     links:'5,16 8,15 10,16 14,17 19,16;7,8 10,7 14,7 16,8;5,16 6,14 10,14 10,12 7,11 7,8;19,16 20,12 18,9;19,12 17,12 17,10',
     houses:[[6,7],[15,16],[18,8]]},
    {city:'48_SouthernYizhou',id:'02_Landing',tiles:[0,1,0],site:[3,18,172],boats:true,
     lanes:[[10,7,11],[15,19,14]],
     land:'R2 0,13 1,16 2,19 0,22;R1 0,10 0,15;F1 4,6 5,8;F0 6,9 6,7;F0 14,11 14,13;F1 18,6 20,8;F0 17,10 17,14;F1 21,15 22,18;F0 5,11 5,13;F0 6,17 6,18;F0 12,6 13,6',
     links:'5,18 9,17 14,17 18,15;7,12 10,12 10,10 11,8;8,14 8,12;11,8 14,8;10,16 15,16;19,12 19,10 16,8',
     houses:[],details:[[6,16,126],[8,18,109],[12,9,105],[18,13,111]],
     barriers:[[10,5,16,[10]],[14,5,16,[8]]]}
] : garrisons ? [
    {city:'42_Zitong',id:'02_Jiameng',tiles:[1,0,2],site:[10,11,164],
     lanes:[[9,8,7],[16,19,20]],
     land:'H2 15,9 17,12 15,15;A2 4,9 5,14;A1 11,7 15,7;A1 11,16 14,17;A1 15,10 16,14;F1 3,6 4,7;F1 3,16 5,18;F1 21,11 22,14;F0 18,7 18,9',
     links:'7,8 10,9 15,9 20,8;9,16 12,15 16,16;8,12 14,12 19,12;12,9 12,15;7,10 10,10 10,15 8,15;14,9 14,15',
     houses:[[7,9],[7,14],[16,8]],extras:[[9,14,136],[6,12,127]],
     details:[[13,10,117],[13,14,119],[15,11,108]],decor:[[11,10,0,83],[14,13,0,79],[15,14,0,71],[5,11,0,68]]},
    {city:'43_Anding',id:'02_Yangqiu',tiles:[0,0,0],site:[10,12,170],
     lanes:[[6,4,10],[14,17,15]],
     land:'F1 3,6 5,7;F1 3,16 4,18;F1 19,6 21,8;F1 20,16 21,18;H1 2,10 2,14;H1 21,11 22,14;F0 12,6 14,6',
     links:'6,16 10,17 14,16;10,8 15,8;11,8 11,12 12,14 12,16;4,12 6,9 11,9 15,9 17,12;6,16 8,15 15,15 17,12;17,12 19,14 16,16',
     houses:[],extras:[[14,12,163],[7,8,134],[16,16,137]],details:[[9,11,81],[13,13,83],[6,14,87],[16,9,87]],
     barriers:[[10,8,15,[11]],[14,8,15,[11,12,13]]],sides:[8,15]},
    {city:'44_Yongan',id:'02_Pursuit',tiles:[1,0,2],site:[6,12,189],boats:true,
     lanes:[[6,10,5],[15,15,17]],
     land:'H2 12,8 13,12 12,16;M0 12,10 13,13;F1 9,6 11,7;F1 9,17 11,18;F1 19,8 21,10;F1 19,14 21,16;A1 17,11 18,13;R2 0,6 2,9 6,12 2,15 0,18;R2 0,9 1,13 0,16',
     links:'5,8 8,8 12,9 17,8;6,16 8,15 12,15 15,16;10,12 10,10 12,9;10,12 10,14 12,15;15,12 17,10 17,14 15,15',
     houses:[[16,9],[16,15]],details:[[9,11,121],[7,15,107]],decor:[[8,12,2,113,true],[5,10,2,97,true],[6,15,2,105,true]]},
    {city:'45_Shangyong',id:'02_ShenYi',tiles:[1,0,1],site:[11,11,114],landmark:'.',
     lanes:[[5,9,7],[17,14,19]],
     land:'F1 3,6 5,7;F1 3,16 4,18;F1 20,6 22,8;F1 20,16 21,18;H1 2,10 2,14;H1 22,10 22,14;F0 11,6 14,6;F0 11,18 14,18',
     links:'5,16 8,17 13,16 17,16;7,8 11,8 15,7 19,8;7,14 9,12 14,12 16,14;8,10 8,12 3,12 3,15 5,16;17,10 17,12 21,12 21,9 19,8;8,12 17,12',
     houses:[[10,9],[13,9],[10,15],[13,15]],markers:[[13,13,112]],
     barriers:[[10,4,20,[8,17]],[14,4,20,[7,16]]]}
] : frontier ? [
    {city:'38_Yunnan',id:'02_Boundary',tiles:[1,0,2],site:[12,10,117],landmark:'H',
     lanes:[[5,8,4],[18,16,20]],
     land:'H2 8,8 12,9 16,8;H2 8,16 12,15 16,16;H1 2,9 3,14;H1 22,9 21,15;M0 2,10 3,13;M0 21,10 22,13;M0 10,8 13,8;M0 11,16 13,16;F1 4,6 5,7;F1 18,6 19,7;F1 4,17 6,18;F1 19,17 21,18;F0 7,10 8,9;F0 17,14 16,15',
     links:'8,12 16,12;9,11 15,11;9,13 15,13;5,16 9,14 15,14 18,16;4,8 9,10 15,10 20,8;10,10 10,14;14,10 14,14',
     houses:[[5,13],[18,10],[15,17]],details:[[11,10,88],[13,14,99],[8,14,82],[16,10,89]]},
    {city:'39_Nanhai',id:'02_Luoli',tiles:[1,0,2],site:[10,11,111],landmark:'F',
     lanes:[[9,7,11],[18,21,16]],
     land:'F0 4,7 4,17;F0 6,8 6,16;F0 8,7 8,17;F0 10,7 10,17;F0 12,7 12,17;F0 14,8 14,16;F0 16,9 16,15;A1 18,7 19,8;A1 18,16 19,17;H1 2,9 2,15;F1 22,6 22,8;F1 22,16 22,18',
     links:'7,12 21,12;11,11 15,11;11,13 15,13;9,16 13,16 18,16;11,8 16,8;9,8 9,16;13,8 13,16;16,8 21,10 21,14 18,16',
     houses:[[5,9],[5,15],[15,7],[15,17]],details:[[11,11,88],[14,13,89],[15,11,87],[9,13,78]]},
    {city:'40_Jiaozhi',id:'02_Hepu',tiles:[2,0,0],site:[11,11,156],ford:true,
     lanes:[[8,6,5],[15,17,14]],
     land:'H1 2,8 3,15;F1 3,6 4,7;F1 4,15 5,18;F1 10,6 11,7;F1 10,17 12,18;H1 9,9 10,15;S1 19,7 18,10 19,14 19,17;S0 16,11 18,11;S0 16,13 18,13;R2 24,5 21,9 22,12 21,16 24,19;R1 24,8 24,16',
     links:'5,8 8,9 12,9 14,8;8,16 10,15 14,15 15,16;6,12 12,12 17,12;12,9 12,15;8,10 8,14',
     houses:[[7,10],[7,14]],extras:[[10,14,129]],details:[[15,10,115],[16,14,113],[18,12,106]]},
    {city:'41_NorthernYizhou',id:'02_Chengshan',tiles:[3,0,0],site:[12,12,196],boats:true,
     lanes:[[8,4,9],[16,20,15]],
     land:'H1 2,9 2,14;H1 22,10 22,15;F1 4,6 5,7;F1 19,6 20,7;F1 4,16 6,18;F1 18,17 20,18;R2 9,12 11,11 14,11 15,12;R1 10,14 14,14;R0 12,8 12,10;R1 12,5 12,7;R1 12,0 12,2;R0 12,3 12,5',
     links:'8,16 16,16;4,12 6,10 9,8;20,12 18,10 15,8;8,16 6,15 5,12;16,16 18,15 19,12',
     houses:[[6,8],[18,8],[9,17],[15,17]],reefs:[[9,11,109],[8,13,96],[12,9,106],[14,13,121],[16,11,95],[11,14,82],[12,6,114]]}
] : relayShu ? [
    {city:'34_Lingling',id:'02_NightRide',tiles:[1,0,2],site:[10,12,189],night:true,
     lanes:[[8,5,10],[16,14,18]],
     land:'F1 3,6 4,9;F1 2,12 3,15;F1 5,17 6,18;F1 12,6 13,7;F1 12,17 13,18;F1 20,7 22,10;F1 20,15 21,17;F0 16,11 16,14;H1 18,12 19,14;A1 6,6 7,7',
     links:'8,16 10,15 12,14 12,10 10,8;10,8 14,9 18,8;8,16 12,16 16,16;5,12 8,12 8,10 10,8;8,12 8,14 10,15;12,12 14,12',
     houses:[[8,9],[9,13],[13,10],[17,15],[18,9]],obstacles:[[10,10,104],[10,14,111]],
     decor:[[9,11,2,71],[11,13,2,69],[7,15,2,65],[15,10,2,61]]},
    {city:'35_Guiyang',id:'02_RiceWharf',tiles:[1,0,2],site:[4,12,196],boats:true,
     lanes:[[6,9,5],[19,17,15]],
     land:'S1 2,7 4,10 5,12 4,14 2,17;R2 0,6 2,9 3,12 2,15 0,18;R1 0,9 1,15;H1 7,11 10,13;F1 11,6 12,7;F1 10,17 11,18;F1 21,7 22,10;F1 21,15 22,17;A1 13,9 14,10;A1 13,14 15,15',
     links:'5,8 9,9 12,8 15,8;6,16 10,15 15,16 19,16;6,12 12,12 17,12;12,8 12,15;7,10 7,14',
     houses:[[10,10],[10,14],[16,9],[17,15]],obstacles:[[6,11,91],[6,13,95],[11,11,93],[13,13,91],[15,11,84]],
     decor:[[5,12,1,142,true]]},
    {city:'36_Chengdu',id:'02_Mutiny',tiles:[1,2,0],site:[14,10,197],
     lanes:[[10,10,8],[18,21,18]],
     land:'F1 3,7 4,10;F1 3,15 5,17;F1 21,6 22,8;F1 21,16 22,18;F0 6,10 6,14;F0 17,9 17,11;F0 17,13 17,15;M0 9,10 9,14;M0 11,10 11,14',
     links:'8,8 18,8;7,16 18,16;10,9 18,9 18,15 10,15;12,12 21,12;12,11 16,11 16,13 12,13 12,11;7,8 7,16;10,8 10,16',
     houses:[[6,8],[6,16],[13,7],[15,17],[19,10],[19,14]],extras:[[14,14,192]],
     details:[[13,11,88],[16,12,92],[8,15,85]]},
    {city:'37_Jiangzhou',id:'02_Baxi',tiles:[1,1,0],site:[8,12,157],ridge:true,
     lanes:[[9,5,8],[14,18,15]],
     land:'H2 5,8 3,12 6,16;H2 9,9 9,14 12,16;H2 16,10 19,12 17,15;M0 11,8 11,16;M0 10,10 8,12 10,14;M0 3,9 3,15;M0 4,11 4,13;M0 6,12 8,12;M0 14,10 15,13 13,15;F1 3,6 5,7;F1 4,17 6,18;F1 19,6 21,9;F1 21,14 20,17;F0 13,9 13,12',
     links:'8,8 10,7 14,7 15,8;9,16 11,17 14,16;15,8 19,10 18,12',
     houses:[[7,7],[16,16]],markers:[[8,10,67],[8,14,62],[16,11,65],[12,15,61]]}
] : jingzhou ? [
    {city:'30_Xiangyang',id:'02_Xianshan',tiles:[1,0,2],site:[7,12,253],ridge:true,
     lanes:[[10,9,8],[20,16,14]],
     land:'H2 5,8 7,12 7,16;H2 17,8 20,11;H1 13,14 16,16;M0 6,8 7,12 8,16;M0 5,10 6,13;F1 3,6 4,9;F1 3,14 5,18;F1 10,7 11,9;F1 11,12 13,14;F1 12,17 14,18;F1 21,6 22,8;F1 22,16 22,18',
     links:'8,8 10,6 14,8;10,16 13,16 16,15 20,16;9,11 12,11 14,9;16,12 19,11 21,13 20,16',
     houses:[[15,7],[17,16],[4,12]],markers:[[8,11,85],[11,14,94],[9,9,75],[14,12,87],[17,10,75]]},
    {city:'31_Jiangling',id:'02_Merchant',tiles:[1,0,2],site:[4,10,231],boats:true,
     lanes:[[7,7,8],[18,21,16]],
     land:'S1 4,7 5,12 4,17;R2 0,5 3,9 3,15 0,19;R1 0,8 1,16;F1 11,6 12,7;F1 11,17 13,18;H2 12,11 14,13;F1 13,11 14,13;F1 22,7 22,9;F1 22,15 22,17;A1 9,12 9,14',
     links:'7,9 10,9 14,8 16,8;7,15 10,16 14,15 18,16;7,10 7,14;17,9 17,15;17,12 21,12;10,9 10,11 12,10',
     houses:[[16,10],[18,10],[16,14],[18,14],[20,11],[20,13],[10,8],[10,15]],
     extras:[[4,14,208]],details:[[6,10,131],[6,14,129]]},
    {city:'32_Wuling',id:'02_OpenGate',tiles:[1,2,0],site:[11,12,214],gateway:true,
     lanes:[[6,11,6],[18,19,15]],
     land:'H1 3,10 6,12 9,12;H1 13,12 15,12;M0 4,11 7,12 10,12;M0 12,12 15,12 16,11;F1 3,7 3,9;F1 3,15 4,18;F1 12,6 13,7;F1 12,17 14,18;F1 21,7 22,9;F1 21,15 22,17;F0 16,13 17,14',
     links:'6,8 9,7 13,9 15,8;6,16 9,17 13,15 18,16;8,9 13,9 11,11 11,13 13,15 8,15;15,8 17,10 19,12',
     houses:[[8,6],[14,10],[8,18],[15,15]]},
    {city:'33_Changsha',id:'02_Yiyang',tiles:[1,0,2],site:[16,9,181],ford:true,
     lanes:[[7,9,8],[18,20,18]],
     land:'A1 5,7 6,8;A1 12,16 13,17;F1 3,6 3,9;F1 3,16 5,18;F1 12,6 14,7;F1 21,6 22,8;F1 21,16 22,18;S2 0,11 4,11 7,12 11,12;S1 12,13 15,13 17,12;S0 17,12 22,12 24,11;S0 23,12',
     links:'7,16 11,15 15,15 18,16;8,8 12,9 15,8 18,8;18,11 21,11;18,13 21,13',
     houses:[[6,15],[11,8],[15,16]],extras:[[14,14,146]],
     markers:[[16,11,93],[18,10,88],[21,10,103],[18,14,89],[21,14,108],[22,11,75],[7,9,84],[9,15,74]]}
] : western ? [
    {city:'26_Tianshui',id:'02_Duangu',tiles:[3,1,0],site:[12,12,157],ridge:true,
     lanes:[[4,7,10],[14,17,20]],
     land:'H2 8,16 12,12 16,8;H1 2,13 7,7;H1 18,17 22,11;F1 3,6 4,7;F1 20,16 21,18;F0 17,14 18,13;M0 8,16 12,12 16,8;M0 8,15 15,8;M0 1,13 6,8;M0 19,16 23,12',
     links:'4,16 7,18 12,18 14,16;10,8 12,6 17,6 20,8;4,16 4,13 7,13 7,10 10,10 10,8',
     houses:[],markers:[[7,15,101],[9,12,94],[11,9,113],[14,14,86],[17,10,97],[18,8,79]]},
    {city:'27_XiLiang',id:'02_Changli',tiles:[0,0,0],site:[10,10,165],
     lanes:[[7,4,5],[15,16,18]],
     land:'H2 2,7 3,10;H1 2,14 4,17;H2 20,9 21,14;F1 5,6 6,7;F1 11,17 12,18;F1 20,16 21,18;F0 13,6 14,7;M0 9,12 14,12',
     links:'7,16 8,14 8,10 9,8 12,7 18,8;7,16 10,15 14,15 15,16;5,8 9,8;16,12 16,9 13,8;4,12 6,10 8,10',
     houses:[],extras:[[13,10,144],[11,14,132],[6,9,149],[18,14,143],[12,6,131]]},
    {city:'28_Wudu',id:'02_Sanguan',tiles:[1,1,0],site:[10,12,149],ridge:true,
     lanes:[[10,6,11],[18,20,17]],
     land:'H2 3,14 6,14;H2 10,12 15,12;H1 18,10 22,13;F1 3,7 4,10;F1 5,17 6,18;F1 12,6 14,7;F1 14,16 15,18;F1 21,6 22,8;M0 0,14 7,14;M0 8,12 16,12;M0 13,11 15,11;M0 21,16 23,13',
     links:'10,16 14,15 18,16;11,8 15,9 17,8;6,12 6,10 11,10 11,8;9,14 9,13 6,13;14,15 18,13 18,10 15,9',
     houses:[[6,8],[18,15]],markers:[[5,13,74],[9,11,83],[16,13,79],[17,11,64],[5,15,81]]},
    {city:'29_Hanzhong',id:'02_Yangping',tiles:[1,0,1],site:[10,12,156],ridge:true,night:true,
     lanes:[[8,8,11],[19,21,15]],
     land:'H2 3,12 6,12;H2 11,12 18,12;H1 20,9 22,13;F1 3,7 5,8;F1 3,16 5,17;F1 12,16 14,17;F1 12,6 14,6;F1 21,6 22,8;M0 0,12 7,12;M0 9,12 18,12;M0 13,11 16,11',
     links:'8,16 10,15 17,15 19,16;8,10 11,8 15,8;5,9 8,10 13,9 17,10 19,11;8,14 5,15',
     houses:[[6,9],[12,10],[15,10],[17,9]],markers:[[7,13,69],[9,13,73],[7,11,62],[12,13,69],[16,13,64],[19,12,70],[16,8,59]]}
] : jiangdong ? [
    {city:'22_Jianye',id:'02_Procession',tiles:[1,2,0],site:[12,12,163],
     lanes:[[9,10,9],[15,14,15]],
     land:'F1 3,6 4,9;F1 3,15 5,18;F1 20,7 22,10;F1 21,14 20,17;F0 7,10 7,14;F0 17,10 17,14;H1 2,11 2,13;H1 22,11 22,13',
     links:'5,8 19,8;5,16 19,16;5,8 5,16;19,8 19,16;9,8 9,16;15,8 15,16;12,8 12,16',
     houses:[[6,7],[18,7],[6,17],[18,17]],extras:[[12,10,152],[12,14,152]],
     details:[[11,8,83],[13,8,83],[11,16,83],[13,16,83]]},
    {city:'23_Wu',id:'02_Haichang',tiles:[2,1,0],site:[11,12,189],
     lanes:[[5,8,6],[16,17,14]],
     land:'F1 3,6 3,8;F1 21,15 22,18;F1 12,17 13,18;H2 3,12 4,16;H2 18,7 21,10;D0 1,9 5,9 5,14 2,14;D0 20,5 20,12 23,12;D0 7,17 10,17 10,19;D0 16,9 18,9 18,14 22,14',
     links:'6,8 11,8 14,8;5,16 10,15 16,16;8,12 9,11 16,11 17,12;9,11 9,15;14,8 14,15;10,13 15,13',
     houses:[[8,7],[19,15],[6,18]],extras:[[11,9,161]],
     details:[[12,12,89],[10,10,89],[13,9,84],[11,14,93],[15,12,79]]},
    {city:'24_Kuaiji',id:'02_Dongye',tiles:[1,0,2],site:[6,9,166],
     lanes:[[8,6,9],[20,18,21]],
     land:'F1 2,6 3,8;F1 3,15 5,17;F1 11,17 12,18;F1 16,7 17,8;F1 22,13 22,15;A1 10,13 11,14;A1 14,7 14,8;S1 12,11 13,14;R0 13,10 13,15 16,15;R0 3,10 3,13 0,13',
     links:'8,11 8,9;4,8 9,8 14,9 18,10 21,8;6,12 10,16 16,17 20,16;15,12 18,12',
     houses:[],extras:[[10,7,151],[5,14,143],[15,13,157],[19,10,149]],bridge:[8,10]},
    {city:'25_Chaisang',id:'02_Sortie',tiles:[1,0,2],site:[12,7,212],
     lanes:[[6,5,10],[18,20,14]],
     land:'F1 3,6 5,8;F1 19,6 22,8;F1 2,14 4,17;F1 21,16 22,18;H1 3,10 2,13;H1 22,10 23,13;F1 12,17 12,18',
     links:'5,12 20,12;10,8 14,8;12,8 12,10 8,15 6,16;12,10 16,15 18,16;8,15 16,15;8,6 16,6',
     houses:[[9,6],[15,6],[5,9],[19,9]],
     details:[[9,10,112],[11,10,100],[13,10,105],[15,10,112],[8,14,113],[10,14,109],[14,14,111],[16,14,115]]}
] : eastern ? [
    {city:'18_Xuzhou',id:'02_Yuanmen',tiles:[0,0,1],site:[12,10,177],
     lanes:[[10,10,10],[17,21,17]],
     land:'F1 3,7 4,10;F1 4,15 6,17;F1 13,6 15,7;F1 13,17 14,18;F1 21,6 22,8;F1 21,17 22,18;A1 5,11 5,13;A1 18,6 19,7',
     links:'6,9 10,8 13,8 17,8;6,15 10,16 14,16 17,16;10,9 12,9;10,12 14,12 17,10;14,12 17,14;7,9 7,15',
     houses:[[6,8],[15,8],[15,16],[6,16]],
     details:[[9,10,101],[9,13,100],[9,15,93],[12,13,105],[12,15,92],[15,10,87]]},
    {city:'19_Jiangxia',id:'02_Miankou',tiles:[1,0,2],site:[4,10,192],boats:true,
     lanes:[[8,9,5],[16,18,20]],
     land:'S1 2,7 6,10 7,13 4,16;R2 0,6 3,10 4,13 0,17;R1 0,9 1,13 0,15;H2 10,9 13,11 14,14;F1 11,10 12,13;F1 12,6 14,7;F1 10,17 12,18;F1 21,11 22,14;A1 17,8 18,9;A1 18,16 20,17',
     links:'5,8 8,7 12,8 16,10 20,8;8,16 11,15 15,16 18,13;9,12 10,14 14,14 18,12;7,10 9,10;7,15 8,14',
     houses:[[9,8],[14,9],[16,13],[19,15]],extras:[[4,14,179]],
     details:[[6,10,117],[6,14,117]]},
    {city:'20_Shouchun',id:'02_ReliefGap',tiles:[1,1,0],site:[9,12,172],
     lanes:[[9,11,10],[20,19,16]],
     land:'H2 3,12 8,11;H2 14,12 16,11;M0 2,13 5,12 7,12;M0 14,11 16,12;F1 4,7 6,8;F1 4,16 6,17;F1 12,7 13,7;F1 12,16 15,17;F1 21,8 22,10;H1 22,14 22,16',
     links:'5,10 8,9 10,8 13,9 16,8;6,15 9,16 12,14 16,15 20,16;11,12 12,10 16,9;11,13 14,14 17,13 19,12;2,10 1,13 3,15 6,15',
     houses:[[7,9],[17,9],[7,15],[16,16]],extras:[[13,12,160]],
     details:[[8,11,123],[14,13,115],[17,11,118],[5,13,108]]},
    {city:'21_Lujiang',id:'02_WanPaddies',tiles:[1,0,0],site:[12,12,178],
     lanes:[[6,10,7],[18,15,19]],
     land:'A2 4,8 9,8 9,15 4,15;A2 15,8 20,8 20,15 14,15;A1 4,10 4,13;A1 12,7 12,9;S0 7,10 7,14;S1 12,11 13,13;S0 18,10 18,14;F1 2,10 2,13;F1 22,10 22,13;F1 11,17 13,18',
     links:'4,8 7,8 10,9 14,9 19,8;6,16 9,16 12,15 15,16 18,16;10,12 11,12 11,10;15,12 15,14 11,14;4,12 6,12;19,12 21,12',
     houses:[[4,7],[10,7],[17,17],[20,13]],details:[[8,13,116],[14,10,101],[13,15,103],[17,11,108],[5,14,96]]}
] : huai ? [
    {city:'14_Qiao',id:'02_GuoShipyard',tiles:[1,0,1],site:[5,11,194],
     lanes:[[6,6,9],[15,18,14]],
     land:'S1 2,6 5,9 4,14 2,17;R2 0,6 2,9 2,14 0,17;R1 0,10 0,13;A2 19,8 21,10;A1 19,16 21,17;F1 10,6 13,6;F1 12,12 13,14;F1 10,17 12,18;F1 21,12 22,14;F0 14,9 16,9',
     links:'6,9 9,8 11,9 14,8;6,12 10,12 11,10 15,10;8,9 8,15 11,16 15,16;6,16 9,16;10,12 10,16;15,14 18,12 20,12',
     houses:[[11,8],[14,15],[18,8],[20,14]],extras:[[5,14,159],[7,8,148]],
     details:[[7,10,105],[9,13,98],[7,15,118],[12,10,89]]},
    {city:'15_Runan',id:'02_Rally',tiles:[0,0,0],site:[8,11,171],
     lanes:[[8,10,6],[17,19,16]],
     land:'H2 4,12 7,13;H2 12,10 14,13 16,12;H1 19,9 21,8;F1 2,7 4,8;F1 4,16 5,17;F1 11,7 12,6;F1 12,16 14,18;F1 21,14 22,16;A1 7,6 9,7;A1 17,17 19,18;F0 13,11 15,12',
     links:'6,8 9,9 12,8 16,8;10,12 11,11 12,10;8,16 11,15 15,15 17,16;3,10 6,10 8,9;16,8 16,10 19,12;17,14 19,12',
     houses:[[4,9],[6,16],[20,10]],extras:[[17,13,155]],
     details:[[6,11,93],[9,14,101],[18,10,88],[15,14,95]]},
    {city:'16_Wancheng',id:'02_Anzhong',tiles:[3,1,0],site:[13,12,161],
     lanes:[[5,4,8],[16,14,17]],
     land:'H2 7,11 10,12 12,12;H2 17,11 21,12;M1 7,12 10,12;M0 11,12 12,12;M1 18,11 20,12;M0 17,12 16,12;H1 1,10 2,14;F1 5,7 6,8;F1 8,16 10,17;F1 12,6 14,7;F1 19,15 21,17;F0 10,9 12,9;F1 21,6 22,8',
     links:'8,8 10,7 13,8 17,8;5,16 7,15 11,15 14,14 16,16;14,12 14,9 17,8;16,16 19,14 22,13 22,10 19,8;4,12 6,10',
     houses:[[4,8],[11,16],[19,9]],details:[[5,13,109],[7,14,113],[15,10,105],[16,15,100]]},
    {city:'17_Xiapi',id:'02_SideGate',tiles:[1,2,0],site:[15,7,192],
     lanes:[[7,5,6],[15,15,18]],
     land:'A2 3,8 3,11;A1 20,14 21,16;F1 3,15 4,17;F1 10,17 11,18;F1 20,7 21,10;F0 9,9 9,12;F0 12,14 13,16;F0 18,11 18,13',
     links:'7,16 5,13 5,9 6,8;7,16 6,13 6,10 7,8;6,8 10,8 12,7 15,8 18,8;5,12 8,12 10,14 12,13 15,13;15,16 15,8;12,7 12,10 15,10;15,12 17,11',
     houses:[[7,7],[8,10],[8,14],[10,7],[10,11],[11,13],[13,6],[13,9],[17,7],[18,15],[19,12]],
     details:[[14,11,123],[16,9,129],[14,14,110],[16,13,114]]}
] : central ? [
    centralRemakes[1], centralRemakes[3], centralRemakes[5],
    {city:'13_Puyang',id:'02_DawnCamp',tiles:[1,0,0],site:[13,11,181],dawn:true,
     lanes:[[9,11,8],[18,20,15]],
     land:'F1 2,8 4,10;F1 4,14 6,16;F1 11,6 13,7;F1 13,17 16,18;F1 21,7 22,9;A1 5,7 6,8;A2 20,16 21,17;H1 15,10 16,12;H1 7,12 8,14',
     links:'8,8 10,9 14,9 15,8;9,16 11,14 15,14 18,16;11,12 13,12 14,14;5,11 8,11 11,12;15,8 17,10 17,13 15,14;9,16 6,17',
     houses:[[5,9],[7,15],[12,8],[18,9],[18,14]],extras:[[9,12,124]],
     details:[[14,13,116],[10,11,98],[16,10,105]]}
] : hebei ? [
    plainsRemakes[3], plainsRemakes[5],
    riverRemakes[1], riverRemakes[3]
] : [
    ...northernRemakes.slice(3),
    plainsRemakes[1]
];

function encode(rows){
    const bytes=Buffer.alloc(2+12*rows.length);
    rows.forEach((row,i)=>row.forEach((n,j)=>bytes.writeUInt16LE(n,2+12*i+j*2)));
    return bytes.toString('base64');
}
const coords=s=>s.split(' ').map(p=>p.split(',').map(Number));
const selected=batchG?settings:batchF?centralRemakes:batchE?riverRemakes:batchD?plainsRemakes:remake?northernRemakes:plans;
assert(selected.every(p=>p.reference),'Legacy regions are retired. Use --bf13f for cities 10–12 or --bf13g for cities 13–48.');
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
    let scenario=read(plan.fort||plan.exits?data+folder+'NE.tres':'tools/FieldScenarioTemplate.txt')
        .replace('TimeOfDay = 1','TimeOfDay = '+(plan.night?3:plan.dawn?0:1))
        .replaceAll('1_field_luoyang','1_field_north').replace('Luoyang Ferry',id==='02_Ferry'?'Luoyang Ferry':city.slice(3))
        .replace(/(UnitSpawnGrids = [^{]*\{)\s*[^}]+/,'$1\n'+Object.entries(starts).map(([k,[x,y]])=>'"'+k+'": Vector2i('+x+', '+y+')').join(',\n')+'\n');
    assert(scenario.includes("UnitSpawnGrids = "),folder);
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
        // The 1774 x 887 Jingzhou sheet has a one-pixel gutter between rows.
        const wide=(jingzhou||plan.region==='jingzhou') && texture==='north', w=texture==='ferry'?768:wide?887:627, h=texture==='ferry'?512:wide?443:627;
        const lift=(southern||plan.region==='southern') && texture==='north'?[151,249,68,229][tile]:
            (southern||plan.region==='southern') && texture==='detail'?[202,185,191,101][tile]:
            (garrisons||plan.region==='garrisons') && texture==='props'?[95,78,65,139][tile]:
            (garrisons||plan.region==='garrisons') && texture==='north'?[152,118,61,230][tile]:
            texture==='props'?[115,95,239,171][tile]:wide?[157,67,151,133][index]:
            (frontier||plan.region==='frontier') && texture==='north'?[224,221,193,136][index]:tag==='jetty'?35:local?182:157;
        const lines=['[node name="'+name+'" type="Sprite2D" parent="MapRoot/RegionalField'+(local?'/Relief':'')+'"]',
            'position = Vector2('+px+', '+py+')','scale = Vector2('+width/w+', '+width/w+')',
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
        if(c==='T') sprite(name,x,y,'2_fkn77',3,141,'outpost');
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
