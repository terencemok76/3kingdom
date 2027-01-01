shader_type canvas_item;
render_mode unshaded;

uniform sampler2D finishes : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
instance uniform float origin_x = 0.0;
instance uniform bool gallery = false;
varying vec4 tint;
varying float along;

void vertex() {
    tint = COLOR;
    // Coordinates in the authored rampart, independent of camera pan and zoom.
    along = origin_x + VERTEX.x;
}

float fold(float x) { return 1.0-abs(mod(x,2.0)-1.0); }

void fragment() {
    vec4 paint = texture(TEXTURE,UV);
    if (gallery) {
        // Recover the ridge tiles and bracket details lost at the small sentry scale.
        vec3 fine = texture(TEXTURE,UV,-.65).rgb;
        vec3 base = texture(TEXTURE,UV,1.1).rgb;
        paint.rgb = clamp(fine + .32*(fine-base), vec3(0.),vec3(1.))*vec3(1.08,1.035,1.);
    } else {
        vec2 tile = floor(UV*2.);
        vec2 p = (fract(UV*2.)-.01)/.98;
        if (tile.y < .5 && tile.x < .5) {
            // Broad lifts pass across panel joints. A second scale breaks up mirrored stains.
            float x = along/187.;
            vec3 earth = texture(finishes,.012+.476*vec2(fold(x),p.y)).rgb;
            vec3 dust = texture(finishes,.018+.464*vec2(fold(x*.63+.24),.93-.76*p.y)).rgb;
            vec3 clay = mix(earth,dust,.28);
            float eaves = smoothstep(.05,.19,p.y);
            float damp = smoothstep(.55,.87,p.y+.17*(dust.g-.55));
            paint.rgb = mix(clay,paint.rgb,.22)*mix(.54,1.03,eaves)
                * mix(vec3(1.),vec3(.64,.72,.73),damp);
        } else if (tile.y < .5) {
            vec2 stone = vec2(fold(along/116.+.23),p.y);
            paint.rgb = texture(finishes,vec2(.506,.005)+.488*stone).rgb;
            paint.rgb *= .74+.31*smoothstep(.0,.04,p.y);
        } else if (tile.x < .5) {
            vec3 lacquer = texture(finishes,vec2(.007,.508)+.484*p).rgb;
            float edge = min(p.x,1.-p.x);
            float inset = smoothstep(.04,.18,edge)*smoothstep(.0,.23,p.y);
            paint.rgb = lacquer*(.56+.61*inset)*(1.-.37*smoothstep(.76,1.,p.y));
        } else {
            // Retain the stone wall walk, with contact shade behind the parapet.
            paint.rgb *= 1.09-.40*smoothstep(.67,1.,p.y);
        }
    }
    COLOR = paint*tint;
}
