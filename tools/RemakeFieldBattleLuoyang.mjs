import fs from 'node:fs/promises';
import path from 'node:path';

const root = path.resolve(import.meta.dirname, '..');
const scenePath = path.join(root, 'scenes', 'battle', 'maps', 'field', 'NE', 'Luoyang.tscn');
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

    // Mangshan foothills north of the Luoyang river plain.
    for (let y = 0; y <= 3; y++) for (let x = 0; x < width; x++) set(x, y, 4);
    for (let y = 4; y <= 6; y++) {
        for (let x = 0; x < width; x++) {
            if (x <= 5 || x >= 18 || (y === 4 && x >= 9 && x <= 12)) set(x, y, 4);
        }
    }

    // The Luo River runs east-west across the basin, with wet banks and a ford road.
    for (let x = 0; x < width; x++) {
        const riverY = x < 6 || x > 18 ? 13 : 14;
        set(x, riverY, 6);
        set(x, Math.min(height - 1, riverY + 1), 6);
        const northBankTile = x >= 11 && x <= 13
            ? 0x10003 // Pebble at the ford approach.
            : x % 5 === 0
                ? 0x10002 // Mud in the lower wet pockets.
                : 0x10001; // Wet Grass along the river terrace.
        set(x, riverY - 1, northBankTile);
        set(x, Math.min(height - 1, riverY + 2), x >= 11 && x <= 13 ? 0x10003 : 0x10004); // Pebble ford or Shallow Water.
    }

    // The official road is maintained through the important Luo River ford.
    for (const x of [11, 12, 13]) for (let y = 12; y <= 16; y++) set(x, y, 0x10006);
    // Pebble shoulders preserve a visible gravel landing around the wider ford road.
    for (const x of [10, 14]) {
        const riverY = 14;
        set(x, riverY - 1, 0x10003);
        set(x, riverY + 2, 0x10003);
    }
    for (let y = 5; y < height; y++) {
        const x = Math.min(width - 1, 6 + Math.floor((y - 5) * 0.45));
        set(x, y, 0x10005);
        if (y > 16) set(Math.min(width - 1, x + 1), y, 0x10005);
    }
    for (let x = 15; x <= 23; x++) set(x, 8, 0x10005);
    return cells;
}

function buildObjects() {
    const cells = [];
    const forestCanopies = [[1, 1, 0], [5, 2, 1], [9, 1, 2], [13, 2, 3], [17, 1, 0x10000], [21, 2, 0x10001], [3, 4, 0x10002], [19, 4, 0x10003],
        [4, 2, 0], [8, 3, 1], [11, 3, 2], [16, 2, 3], [20, 3, 0x10000], [23, 4, 0x10001], [2, 5, 0x10002], [18, 5, 0x10003]];
    const woodCanopies = [[2, 2, 0], [6, 3, 1], [10, 2, 2], [14, 3, 3], [18, 2, 0x10000], [22, 3, 0x10001], [1, 5, 0x10002], [21, 5, 0x10003],
        [5, 4, 0], [9, 4, 1], [13, 4, 2], [17, 3, 3], [20, 5, 0x10000], [24, 3, 0x10001], [6, 5, 0x10002], [15, 5, 0x10003]];
    const hillTiles = [[3, 1, 0], [7, 2, 1], [11, 1, 2], [15, 1, 3], [4, 5, 0x10000], [8, 4, 0x10001], [12, 5, 0x10002], [16, 4, 0x10003],
        [0, 4, 0], [7, 5, 1], [14, 5, 2], [22, 5, 3]];
    const mountainTiles = [
        ...Array.from({ length: width }, (_, x) => [x, 0, x % 4]),
        [0, 1, 0], [2, 1, 1], [3, 2, 2], [22, 1, 3], [24, 1, 0x10000], [23, 2, 0x10001], [0, 3, 0x10002], [24, 4, 0x10003]
    ];
    const terrainObjectGridKeys = new Set([...forestCanopies, ...woodCanopies, ...hillTiles, ...mountainTiles].map(([x, y]) => `${x},${y}`));
    for (let y = 1; y <= 6; y++) for (let x = 0; x < width; x++) {
        if (!terrainObjectGridKeys.has(`${x},${y}`) && (x * 3 + y * 5) % 7 === 0) cells.push({ x, y, tile: 0 });
    }
    [[3, 7, 1], [20, 7, 1], [2, 11, 2], [22, 11, 2], [4, 17, 0], [20, 18, 0],
        [16, 9, 1], [8, 10, 2], [18, 16, 2], [6, 21, 0], [14, 20, 0]]
        .forEach(([x, y, tile]) => cells.push({ x, y, tile }));

    // Dense but broken woodland runs below the continuous Mangshan ridge without closing the river plain.
    forestCanopies
        .forEach(([x, y, tile]) => cells.push({ x, y, tile, source: 2 }));
    woodCanopies
        .forEach(([x, y, tile]) => cells.push({ x, y, tile, source: 6 }));

    // Mangshan foothills combine traversable hills with an impassable northern mountain ridge.
    hillTiles.forEach(([x, y, tile]) => cells.push({ x, y, tile, source: 4 }));
    mountainTiles.forEach(([x, y, tile]) => cells.push({ x, y, tile, source: 5 }));

    // Twelve crop, wheat, and paddy variations form the southern Luoyang farm plots.
    [[2, 18, 0], [3, 18, 1], [4, 18, 2], [5, 18, 3], [19, 18, 0x10000], [21, 18, 0x10001],
        [18, 19, 0x10002], [19, 19, 0x10003], [20, 19, 0x20000], [21, 19, 0x20001], [9, 21, 0x20002], [10, 21, 0x20003]]
        .forEach(([x, y, tile]) => cells.push({ x, y, tile, source: 7 }));

    // Reeds and pools show the eight swamp variants along both Luo River banks.
    [[3, 12, 0], [5, 12, 1], [6, 13, 2], [7, 13, 3], [17, 13, 0x10000], [18, 13, 0x10001], [19, 12, 0x10002], [21, 12, 0x10003]]
        .forEach(([x, y, tile]) => cells.push({ x, y, tile, source: 3 }));

    // North-bank river settlement and a pair of southern roadside farmhouses.
    [[9, 11, 0], [15, 11, 1], [7, 19, 2], [17, 20, 0]]
        .forEach(([x, y, tile]) => cells.push({ x, y, tile, source: 1 }));
    return cells;
}

// Update tactical data only. Keep the authored art, visibility and inherited node order.
const layers = { GroundLayer: buildGround(), ObjectLayer: buildObjects() };
for (const west of [false, true]) {
    const file = west ? path.join(path.dirname(scenePath), '..', 'NW', 'Luoyang.tscn') : scenePath;
    let scene = await fs.readFile(file, 'utf8');
    for (const [name, cells] of Object.entries(layers)) {
        const start = scene.indexOf('[node name="' + name + '" parent="MapRoot"');
        const end = scene.indexOf('\n[node ', start + 1);
        const block = scene.slice(start, end);
        if (start < 0 || end < 0 || !block.includes('tile_map_data = ')) throw new Error(file + ' ' + name);
        const data = encodeCells(west ? cells.map(c => ({...c, x:c.y, y:width-1-c.x})) : cells);
        scene = scene.slice(0, start) + block.replace(/^tile_map_data = .*$/m,
            'tile_map_data = PackedByteArray("' + data + '")') + scene.slice(end);
    }
    await fs.writeFile(file, scene, 'utf8');
}
