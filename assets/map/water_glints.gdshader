shader_type canvas_item;
render_mode unshaded;
#include "res://assets/map/season_wash.gdshaderinc"

uniform float strength : hint_range(0.0, 1.0) = 0.65;
uniform vec4 season_weights = vec4(0.0);
uniform float coastal_drift = 0.0;
uniform sampler2D river_flow : hint_default_transparent, filter_linear, repeat_disable;

// Sample the baked distance field in map space so even westward bends flow downstream.
float river_light(vec3 field, float t) {
    float downstream = dot(field.rg, vec2(256.0, 1.0)) * (255.0 / 32.0);
    float across = (field.b * 255.0 - 128.0) / 14.0;
    float phase = (downstream - mod(t * 3.0, 96.0)) * (TAU / 96.0);
    float swell = sin(4.0 * phase + .36 * across);
    float bend = sin(7.0 * phase - .67 * across);
    float ripple = sin(17.0 * phase + .9 * bend + .26 * across);
    float shine = smoothstep(.54, 1.45, ripple + .58 * swell)
                * smoothstep(-.62, .69, sin(3.0 * phase + 1.14 * across) + .38 * bend);
    return .021 * swell + .145 * shine;
}

// V3 map pixels. Feather inside the estuaries, leaving inland rivers and lakes alone.
float sea_mask(vec2 p) {
    float edge = mix(931.0, 1006.0, smoothstep(234.0, 300.0, p.y));
    edge = mix(edge, 1107.0, smoothstep(357.0, 470.0, p.y));
    edge = mix(edge, 1092.0, smoothstep(523.0, 575.0, p.y));
    edge = mix(edge, 1010.0, smoothstep(607.0, 753.0, p.y));
    edge = mix(edge, 892.0, smoothstep(764.0, 910.0, p.y));
    float east = smoothstep(edge - 9.0, edge + 10.0, p.x);
    float south = smoothstep(939.0, 965.0, p.y + .26 * (p.x - 704.0))
        * smoothstep(485.0, 550.0, p.x);
    return max(east, south) * smoothstep(106.0, 138.0, p.y);
}

// Integer harmonics keep all translated patterns seamless across the 128px wrap.
float ripples(vec2 q, float t) {
    vec2 a = q * (TAU / 128.0);
    float roll = sin(a.x * 2.0 + a.y * 3.0 + .28 * sin(t * .55));
    float curl = sin(a.x * 3.0 - a.y * 2.0 + roll);
    float ridge = sin(a.y * 23.0 + 1.3 * curl + 1.6 * roll);
    float shine = sin(a.x * 8.0 + a.y * 17.0 + roll + .5 * sin(t * .92));
    float patch_light = sin(a.x - a.y * 4.0 + curl);
    return .021 * roll + .15 * smoothstep(1.0, 1.60, ridge + .64 * shine)
        * smoothstep(.05, 1.0, patch_light);
}

float coastal_light(vec2 p, float t) {
    // Blend light, not coordinates, so boundaries never stretch over long games.
    float d = coastal_drift;
    float west = mod(t * 2.0, 128.0);
    float light = ripples(p - vec2(d, -d), t);
    if (p.y < 480.0) {
        // Softer semi-enclosed Bohai and a mostly alongshore Yellow Sea drift.
        float bay = ripples(p - vec2(d, 0.0), t) * .68;
        float shelf = ripples(p - vec2(0.0, -d), t) * .84;
        light = mix(mix(bay, shelf, smoothstep(240.0, 320.0, p.y)),
                    light, smoothstep(394.0, 480.0, p.y));
    }
    if (p.y > 830.0) {
        // West of the Pearl River, keep the westward component even in summer.
        float gulf = ripples(p + vec2(west, 0.0), t);
        float hainan = ripples(p - vec2(0.0, west), t);
        float branch = smoothstep(692.0, 746.0, p.x) * smoothstep(967.0, 1030.0, p.y);
        float southern = smoothstep(830.0, 934.0, p.y) * (1.0 - smoothstep(780.0, 912.0, p.x));
        light = mix(light, mix(gulf, hainan, branch), southern);
    }
    return light;
}

void fragment() {
    // The V3 ink wash uses cool blue-green water and warm land. Keep the
    // shoreline fixed and derive wave coordinates from the map, not the screen.
    vec3 ink = COLOR.rgb;
    float water = painted_water(ink);
    vec2 p = UV / TEXTURE_PIXEL_SIZE;
    if (water > 0.0) {
        float t = TIME;
        float swell = sin(dot(p, vec2(0.071, 0.135)) + t * 0.74);
        float bend = sin(p.x * 0.117 - p.y * 0.084 - t * 0.46);
        float ridge = sin(p.y * 1.18 + 1.4 * bend + 1.6 * swell - t * 1.22);
        float sparkle = sin(p.x * 0.41 + p.y * 0.83 + swell + t * 0.65);
        float group = sin(p.x * 0.059 - p.y * 0.19 + bend + t * 0.38);
        float crest = smoothstep(1.0, 1.60, ridge + 0.64 * sparkle)
                    * smoothstep(0.05, 1.0, group);
        float sea = sea_mask(p);
        float glow = .024 * swell + .16 * crest;
        if (sea > 0.0) {
            glow = mix(glow, coastal_light(p, t), sea);
        }
        if (sea < 1.0) {
            vec4 channel = textureLod(river_flow, UV, 0.0);
            if (channel.a > 0.0) {
                glow = mix(glow, river_light(channel.rgb, t), channel.a * (1.0 - sea));
            }
        }
        float ice = bank_ice(TEXTURE, UV, TEXTURE_PIXEL_SIZE, season_weights.w);
        vec3 surface = water_paint(ink, p, season_weights, ice);
        COLOR.rgb = mix(ink, surface, water) +
            water * strength * vec3(0.72, 0.92, 1.0) * glow * (1.0 - .85 * ice);
    } else if (any(greaterThan(season_weights, vec4(0.0)))) {
        COLOR.rgb = season_wash(ink, p, season_weights, false);
    }
}
