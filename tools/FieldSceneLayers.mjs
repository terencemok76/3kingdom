// Preserve the merged NE artwork and authored node properties. After editing
// terrain, update the land mask and run BakeWestFields.gd to rebuild NW.
export function setLayerData(scene, name, base64) {
    const start = scene.indexOf('[node name="' + name + '" parent="MapRoot"');
    const end = scene.indexOf('\n[node ', start+1);
    const block = scene.slice(start,end);
    if (start < 0 || end < 0 || !block.includes('tile_map_data = '))
        throw new Error('Missing authored field layer ' + name);
    const bytes = base64 ? '"' + base64 + '"' : '';
    return scene.slice(0,start) + block.replace(/^tile_map_data = .*$/m,
        'tile_map_data = PackedByteArray(' + bytes + ')') + scene.slice(end);
}
