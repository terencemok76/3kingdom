shader_type canvas_item;

// Use the same full-resolution remake atlases and alpha treatment as the NE scene.
uniform bool paper_cutout = false;
uniform bool ground_shadow = false;
varying vec4 tint;
varying float side;

void vertex() {
    tint = COLOR;
    // Local geometry remains upright when Sprite2D mirrors the atlas UVs.
    side = VERTEX.x / (paper_cutout ? 207.0 : 313.5);
}

void fragment() {
    if (ground_shadow) {
        // The shadow quad extends to the right of the foot, towards the shade.
        // Its width is 96/83 of the sprite width and the centre is offset by 12%.
        vec2 foot = (UV - vec2(0.39625, 0.5)) * vec2(2.9, 3.8);
        float contact = 1.0 - smoothstep(0.0, 1.0, length(foot));
        vec4 shade = texture(TEXTURE, UV);
        shade.a = shade.a * 0.76 + contact * 0.24;
        COLOR = tint * shade;
    } else {
        vec4 paint = texture(TEXTURE, UV, paper_cutout ? -0.65 : 0.0);
        if (paper_cutout) {
            paint.a *= smoothstep(0.47, 0.78, paint.a);
            paint.rgb *= vec3(0.93, 0.96, 0.91);
        }
        // Keep the sunlit edge on screen left, independent of the painted facing.
        float light = smoothstep(-0.7, 0.7, side);
        paint.rgb *= mix(vec3(1.085, 1.065, 1.035), vec3(0.92, 0.94, 0.97), light);
        COLOR = tint * paint;
    }
}
