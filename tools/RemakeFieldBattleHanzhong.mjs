import fs from 'node:fs/promises';
import path from 'node:path';

const root = path.resolve(import.meta.dirname, '..');
import {setLayerData} from './FieldSceneLayers.mjs';
const scenePath = path.join(root, 'scenes', 'battle', 'maps', 'field', 'NE', 'Hanzhong.tscn');
const width = 25;
const height = 25;

function encodeCells(cells) {
    const buffer = Buffer.alloc(cells.length * 12 + 2);
    cells.sort((left, right) => left.y - right.y || left.x - right.x).forEach((cell, index) => {
        const offset = index * 12;
        buffer.writeUInt32LE(cell.x << 16, offset);
        buffer.writeUInt32LE(cell.y | ((cell.source ?? 0) << 16), offset + 4);
        buffer.writeUInt32LE(cell.tile, offset + 8);
    });
    return buffer.toString('base64');
}

function buildGround() {
    const cells = Array.from({ length: width * height }, (_, index) => ({
        x: index % width,
        y: Math.floor(index / width),
        tile: 0
    }));
    const set = (x, y, tile) => { cells[y * width + x].tile = tile; };

    // The Han River crosses the Hanzhong basin beneath the Qinling foothills.
    for (let x = 0; x < width; x++) {
        const riverY = x < 6 ? 10 : x < 15 ? 11 : 12;
        set(x, riverY, 6);
        set(x, riverY + 1, 6);
        set(x, riverY - 1, x % 4 === 0 ? 0x10002 : 0x10001); // Mud and Wet Grass on the floodplain edge.
        set(x, riverY + 2, x >= 10 && x <= 14 ? 0x10003 : 0x10004); // Pebble near the bridge, Shallow Water elsewhere.
    }

    // A western shallow ford offers a slower flank route. The stone bridge remains the fast, direct crossing.
    for (let x = 2; x <= 4; x++) {
        set(x, 10, 0x10004);
        set(x, 11, 0x10004);
    }

    // Keep the authored floodplain banks and southern grassland.
    return cells;
}

function buildObjects() {
    const cells = [];
    const add = (x, y, tile, source = 0) => cells.push({ x, y, tile, source });

    // Qinling closes the north side of the valley; the Daba foothills press in from the south.
    for (let x = 0; x < width; x++) {
        add(x, 0, x % 4, 5);
        add(x, 1, (x + 1) % 4, 5);
        add(x, 24, (x + 2) % 4, 5);
    }
    for (const [from, to, y] of [[0, 5, 2], [18, 24, 2], [0, 3, 23], [21, 24, 23]]) {
        for (let x = from; x <= to; x++) add(x, y, (x + y) % 4, 5);
    }
    [[4, 3], [7, 3], [16, 3], [20, 3], [2, 22], [6, 22], [17, 22], [22, 22]]
        .forEach(([x, y], index) => add(x, y, index % 4, 4));

    // Dense mixed woodland along both mountain fronts creates flank and ambush routes.
    [[1, 3], [3, 4], [5, 5], [7, 4], [9, 3], [15, 3], [17, 4], [19, 5], [22, 4], [23, 6],
        [1, 20], [4, 21], [7, 22], [15, 21], [17, 20], [21, 21], [23, 20]]
        .forEach(([x, y], index) => add(x, y, index % 4, index % 2 === 0 ? 2 : 6));

    // Reeds and wet ground mark the river terraces without blocking all movement around the ford.
    [[2, 9], [4, 9], [6, 10], [8, 10], [16, 11], [18, 11], [20, 12], [23, 12],
        [3, 13], [6, 14], [17, 15], [22, 15]]
        .forEach(([x, y], index) => add(x, y, index % 4, 3));

    // Southern alluvial plain: fields and a small roadside settlement, using existing assets only.
    [[3, 17], [4, 17], [5, 17], [7, 19], [8, 19], [9, 19], [15, 19], [16, 19], [17, 19],
        [3, 20], [4, 20], [5, 20], [15, 20], [16, 20], [17, 20]]
        .forEach(([x, y], index) => add(x, y, index % 4, 7));
    [[9, 8, 0], [15, 9, 1], [6, 18, 2], [20, 17, 0]]
        .forEach(([x, y, tile]) => add(x, y, tile, 1));
    // Fortresses sit behind the river crossings, under the Qinling foothills: attackers must break into
    // the north-bank defense zone instead of immediately capturing an objective at either crossing.
    [[9, 5, 0], [16, 5, 1]]
        .forEach(([x, y, tile]) => add(x, y, tile, 12));
    // bridge_01.png: the sole second-row tile forms both independent stone bridge cells.
    add(12, 11, 0x10000, 8);
    add(12, 12, 0x10000, 8);
    [[2, 7, 0], [7, 8, 1], [17, 7, 2], [22, 8, 0], [2, 16, 1], [23, 17, 2], [10, 21, 0]]
        .forEach(([x, y, tile]) => add(x, y, tile));
    // The farm occupies the same cell as the earlier woodland brush.
    return cells.filter(c => !(c.x === 17 && c.y === 20 && c.source === 2));
}

function buildRiverObjects() {
    // source 9 is visual-only river decoration; bridge cells stay clear for gameplay readability.
    return [
        { x: 2, y: 10, tile: 0, source: 9 }, // ferry boat
        { x: 5, y: 11, tile: 1, source: 9 }, // skiff
        { x: 8, y: 11, tile: 0x10002, source: 9 }, // water disturbance
        { x: 16, y: 12, tile: 0x10000, source: 9 }, // reeds and lilies
        { x: 20, y: 13, tile: 0x10001, source: 9 } // river rock
    ];
}

function buildFarmObjects() {
    // source 10 is visual-only farm decoration; positions intentionally avoid crop, road, and building cells.
    return [
        { x: 2, y: 17, tile: 0, source: 10 }, // haystack
        { x: 6, y: 17, tile: 1, source: 10 }, // scarecrow
        { x: 14, y: 19, tile: 2, source: 10 }, // harvest cart
        { x: 9, y: 20, tile: 0x10000, source: 10 }, // grain sacks
        { x: 18, y: 20, tile: 0x10002, source: 10 } // produce basket
    ];
}

function buildForestEdgeObjects() {
    // source 11 is visual-only: scattered where the Qinling and Daba woodland opens toward the basin.
    return [
        { x: 2, y: 4, tile: 0, source: 11 }, // fallen log
        { x: 6, y: 5, tile: 1, source: 11 }, // stump
        { x: 16, y: 4, tile: 2, source: 11 }, // tall woodland tree
        { x: 21, y: 5, tile: 3, source: 11 }, // shrub
        { x: 2, y: 21, tile: 0x10001, source: 11 }, // mossy rock at the southern forest edge
        { x: 16, y: 20, tile: 0x10002, source: 11 } // bamboo clump
    ];
}

let scene = await fs.readFile(scenePath, 'utf8');
for (const [name, build] of Object.entries({
    GroundLayer:buildGround, ObjectLayer:buildObjects, RiverObjectLayer:buildRiverObjects,
    FarmObjectLayer:buildFarmObjects, ForestEdgeObjectLayer:buildForestEdgeObjects
})) scene = setLayerData(scene, name, encodeCells(build()));
if (process.argv.includes('--emit-patch')) {
    const previous = await fs.readFile(scenePath, 'utf8');
    const withoutTrailingLine = content => content.split('\n').filter((_, index, lines) => index < lines.length - 1);
    console.log(`*** Begin Patch\n*** Update File: ${scenePath}\n@@\n${withoutTrailingLine(previous).map(line => `-${line}`).join('\n')}\n${withoutTrailingLine(scene).map(line => `+${line}`).join('\n')}\n*** End Patch`);
} else {
    await fs.writeFile(scenePath, scene, 'utf8');
    console.log(`Remade ${scenePath} with the Hanzhong basin layout.`);
}
