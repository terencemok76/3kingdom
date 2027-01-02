shader_type canvas_item;
render_mode unshaded;
#include "res://assets/map/season_wash.gdshaderinc"

uniform int season : hint_enum("Spring","Summer","Autumn","Winter","Climate") = 0;

void fragment() {
    vec4 weights = vec4(0.0);
    if (season < 4) {
        weights[season] = 1.0;
    }
    vec2 p = UV / TEXTURE_PIXEL_SIZE;
    float water = painted_water(COLOR.rgb);
    if (season < 4 && water > 0.0) {
        float ice = bank_ice(TEXTURE, UV, TEXTURE_PIXEL_SIZE, weights.w);
        COLOR.rgb = mix(COLOR.rgb, water_paint(COLOR.rgb, p, weights, ice), water);
    } else {
        COLOR.rgb = season_wash(COLOR.rgb, p, weights, season == 4);
    }
}
