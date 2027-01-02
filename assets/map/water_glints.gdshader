shader_type canvas_item;
render_mode unshaded;

uniform float strength : hint_range(0.0, 1.0) = 0.65;

void fragment() {
    // The V3 ink wash uses cool blue-green water and warm land. Keep the
    // shoreline fixed and derive wave coordinates from the map, not the screen.
    vec3 ink = COLOR.rgb;
    float water = smoothstep(0.054, 0.118, min(ink.b, ink.g) - ink.r)
                * smoothstep(0.18, 0.30, ink.b);
    if (water > 0.0) {
        vec2 p = UV / TEXTURE_PIXEL_SIZE;
        float t = TIME;
        float swell = sin(dot(p, vec2(0.071, 0.135)) + t * 0.74);
        float bend = sin(p.x * 0.117 - p.y * 0.084 - t * 0.46);
        float ridge = sin(p.y * 1.18 + 1.4 * bend + 1.6 * swell - t * 1.22);
        float sparkle = sin(p.x * 0.41 + p.y * 0.83 + swell + t * 0.65);
        float group = sin(p.x * 0.059 - p.y * 0.19 + bend + t * 0.38);
        float crest = smoothstep(1.0, 1.60, ridge + 0.64 * sparkle)
                    * smoothstep(0.05, 1.0, group);
        COLOR.rgb = ink + water * strength * vec3(0.72, 0.92, 1.0)
                        * (0.024 * swell + 0.16 * crest);
    }
}
