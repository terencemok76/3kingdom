shader_type canvas_item;
varying vec4 tint;
void vertex() {
    tint = COLOR;
}
void fragment() {
    // The painted atlas has a faint paper wash even in the empty gutters.
    COLOR = tint * texture(TEXTURE,UV,-.65);
    COLOR.a *= smoothstep(.47,.78,COLOR.a);
    COLOR.rgb *= vec3(.93,.96,.91);
}
