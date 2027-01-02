shader_type canvas_item;
render_mode unshaded;

uniform sampler2D winter : source_color, filter_linear;
uniform sampler2D spring : source_color, filter_linear;
uniform sampler2D summer : source_color, filter_linear;
uniform sampler2D autumn : source_color, filter_linear;
uniform sampler2D river_flow : filter_linear, repeat_disable;
uniform vec4 season_weights = vec4(0., 0., 0., 1.);
uniform float coastal_drift;

void fragment() {
    vec3 source = COLOR.rgb;
    vec3 ink = vec3(0.0);
    if (season_weights.x > 0.0) ink += textureLod(spring, UV, 0.0).rgb * season_weights.x;
    if (season_weights.y > 0.0) ink += textureLod(summer, UV, 0.0).rgb * season_weights.y;
    if (season_weights.z > 0.0) ink += textureLod(autumn, UV, 0.0).rgb * season_weights.z;
    if (season_weights.w > 0.0) ink += textureLod(winter, UV, 0.0).rgb * season_weights.w;
    float water = smoothstep(.054, .118, min(source.b, source.g) - source.r)
                * smoothstep(.18, .30, source.b);
    if (water > 0.0) {
        vec2 p = UV / TEXTURE_PIXEL_SIZE;
        vec4 field = textureLod(river_flow, UV, 0.0);
        float s = dot(field.rg, vec2(256.0, 1.0)) * (255.0 / 32.0);
        float phase = (s - mod(TIME * 3.0, 96.0)) * (TAU / 96.0);
        float river = sin(15.0 * phase + sin(4.0 * phase) + field.b * 5.0);
        vec2 q = p - vec2(coastal_drift, -coastal_drift);
        if (p.y > 920.0 && p.x < 810.0) q = p + vec2(mod(TIME * 2.0, 128.0), 0.0);
        q *= TAU / 128.0;
        float glint = sin(q.y * 21.0 + sin(q.x * 3.0 - q.y * 4.0));
        float light = smoothstep(.68, 1.0, mix(glint, river, field.a));
        ink += vec3(.028, .038, .04) * water * light * smoothstep(.0, 1.0, .5 + .5 * sin(q.x * 5.0 + q.y));
    }
    COLOR.rgb = ink;
}
