shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

uniform sampler2D upland : source_color, filter_linear;
uniform sampler2D layout_mask : filter_linear, repeat_disable;
uniform bool use_mask = false;
instance uniform bool quarter_turn = false;
instance uniform float length_cells : hint_range(1, 9, 1) = 5.;
instance uniform float width_cells : hint_range(1, 3, 1) = 2.;
varying vec2 local_pixel;

#include "terrain_sampling.gdshaderinc"
#include "earthwork.gdshaderinc"

void vertex() {
    local_pixel=VERTEX;
}

void fragment() {
    // Isometric 128 x 64 cells. Rotate the footprint, keeping light and posts upright.
    vec2 p=local_pixel/vec2(128.,64.);
    vec2 terrain=quarter_turn?vec2(-p.y,p.x):p;
    vec2 g=vec2(terrain.y+terrain.x,terrain.y-terrain.x)+12.5;
    vec2 warp=vec2(noise(terrain*.58),noise(terrain*.63+7.))-.5;
    vec4 bank=rammed_earth(g,warp,quarter_turn);
    float mottling=noise(terrain*1.7)*.6+noise(terrain*6.)*.3+noise(terrain*17.)*.1-.5;
    bank.rgb*=.93+mottling*.18+warp.x*.11;
    COLOR=bank*COLOR.a;
}
