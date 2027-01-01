shader_type canvas_item;
render_mode unshaded;

uniform sampler2D soil : source_color, filter_linear;
uniform sampler2D masonry : source_color, filter_linear;
uniform bool siege = false;
uniform bool capital_detail = false;
uniform bool west = false;
instance uniform bool quarter_turn = false;
// Channels are road, water, farmland and shade. One texel per logical cell.
uniform sampler2D land : filter_linear, repeat_disable;
uniform vec2 dimensions;
uniform vec2 cell;
uniform vec2 extent;

float hash(vec2 p) {
    vec3 q = fract(vec3(p.xyx) * vec3(.1031,.1030,.0973));
    q += dot(q,q.yzx + 33.33);
    return fract((q.x+q.y)*q.z);
}

float grain(vec2 p) {
    vec2 f = fract(p);
    f = f*f*(3.0-2.0*f);
    vec2 i = floor(p);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),
        mix(hash(i+vec2(0,1)),hash(i+1.0),f.x),f.y);
}

// Reflect within each swatch, keeping filtering away from adjacent materials.
vec3 surface(vec2 p, vec2 swatch) {
    vec2 mirror = 1.0-abs(mod(p,2.0)-1.0);
    return texture(soil,swatch*.5 + .006 + mirror*.488).rgb;
}

// Staggered flagstones and smaller, damp stones along the moat.
// Work in map coordinates so courses follow the gate on either axis.
vec3 stone_course(vec2 uv, vec3 base, float grit, float wear) {
    uv.x += .5*mod(floor(uv.y),2.0);
    vec2 id = floor(uv);
    vec2 f = fract(uv);
    float tone = hash(id);
    vec2 d = min(f,1.0-f)*vec2(1.85,1.0);
    float edge = min(d.x,d.y) - .045*(1.0-grit) - .07*max(.0,.35-d.x-d.y);
    float lip = smoothstep(.0,.055,edge)*(1.0-smoothstep(.055,.14,edge));
    vec3 stone = mix(base,vec3(.53,.49,.42),.24);
    stone *= .86+.22*tone+.12*grit;
    stone *= .61+.39*smoothstep(-.032,.052,edge);
    stone += lip * (f.y < .5 ? .064 : -.032);
    return mix(stone,base,.32*wear);
}

void fragment() {
    vec2 p = (UV-.5)*extent/cell;
    vec2 g = vec2(p.y+p.x,p.y-p.x) + dimensions*.5;
    // Inverse of (x,y) -> (y,24-x) in continuous cell space, including half-texel centres.
    if (quarter_turn) g = vec2(dimensions.x-g.y,g.x);
    vec2 edge = min(g,dimensions-g);
    float border = min(edge.x,edge.y);
    float clump = grain(g*1.8);
    float speck = grain(g*17.0);
    float weather = grain(g*.55);
    float jitter = .14*(clump-.5) + .105*(speck-.5);
    vec4 m = texture(land,g/dimensions);
    vec3 earth = surface(g*.32,vec2(1,0));
    vec3 turf = surface(g*.24 + .018*clump,vec2(0,0));
    turf = mix(turf*vec3(.91,1.08,1.16),earth,.13+.36*smoothstep(.4,.85,weather));
    turf *= 1.06 - .24*m.a + .12*(clump-.5);
    vec3 ground = turf;
    if (m.b > .1) {
        vec2 ridge = abs(fract(g)-.5);
        // g already turns the row axis and the earth between plots together.
        // A second horizontal reflection here would undo the NW row direction.
        vec3 crop = surface(g*vec2(.43,.99),vec2(step(13.0,g.x),1));
        float bank = smoothstep(.415,.49,max(ridge.x,ridge.y)+.16*jitter);
        ground = mix(ground,mix(crop,earth*.87,bank),smoothstep(.4,.55,m.b+jitter*.38));
    }
    float road = m.r + jitter;
    // The worn road bends by a cell at each terrace. Carry the centre line
    // across diagonal joins so that the interpolation saddle stays connected.
    float track = 6.5 + smoothstep(6.4,7.6,g.y) + smoothstep(8.4,9.6,g.y) + smoothstep(10.4,11.6,g.y);
    float verge = abs(g.x-track);
    if (!siege && g.y > 5.5 && g.y < 12.0) road = max(road,1.0-1.38*verge+jitter);
    vec3 dust = earth * (1.04 + .14*(weather-.5));
    float rut = 1.0-smoothstep(.009,.048,abs(m.r-.82+jitter*.27));
    ground = mix(ground,dust*(1.0-.13*rut),smoothstep(.33,.61,road));
    // The original central crossing is solid traversable road. Show gravel
    // through a shallow sheet of water, without implying a destructible bridge.
    float ford = siege ? 0.0 : smoothstep(8.6,10.1,g.x)*(1.0-smoothstep(14.1,15.3,g.x));
    float channel = 1.0-smoothstep(.35,1.36,abs(g.y-14.2+.26*(weather-.5)));
    float water = max(m.g,min(1.0,ford*2.1)*channel*.58) + jitter*.65;
    if (water > .06) {
        // The Luo follows the original X axis. Match the ripple drift to
        // the broad wave below (0.16 / 3 cells per second) across the ford.
        vec2 drift = quarter_turn ? p + vec2(1.0,-1.0)*(TIME*.16/6.0) : p;
        float ripple = grain(vec2(drift.x*15.0 + (quarter_turn ? 0.0 : TIME*.35),
                                  drift.y*126.0 + .4*sin(TIME+drift.x*6.0)));
        float wave = grain(g*3.0+vec2(TIME*.16,0));
        vec3 pool = mix(vec3(.32,.54,.49),vec3(.16,.36,.39),smoothstep(.48,.98,water));
        pool += .085*(wave-.5) + .16*smoothstep(.63,.95,ripple);
        vec3 bank = mix(earth*.84,vec3(.32,.37,.21),.52*clump);
        ground = mix(ground,bank,smoothstep(.08,.31,water));
        ground = mix(ground,mix(earth*.75,pool,.52),smoothstep(.32,.47,water));
        ground = mix(ground,pool,smoothstep(.48,.68,water));
        ground = mix(ground,earth*.93,ford*.43*channel);
        ground += vec3(.12,.12,.09)*ford*channel*smoothstep(.5,.9,ripple);
        ground += vec3(.17,.18,.13)*(1.0-smoothstep(.0,.049,abs(water-.49)))*ripple;
    }
    if (siege) {
        vec2 local = west ? g.yx : g;
        float avenue = abs(local.x - (west ? 13.0 : 12.0));
        vec3 paving = texture(masonry,vec2(.505)+.49*fract(local*.35)).rgb;
        if (capital_detail) {
            // Keep atlas joints out of the new stone faces.
            vec3 mineral = mix(earth,vec3(.57,.54,.49),.51);
            mineral += .12*(earth-vec3(.6,.48,.35)) + .048*(grain(local*38.0)-.5);
            if (local.y < 10.0) {
                paving = stone_course(local*vec2(2.0,4.0),mineral,speck,clump);
            }
            float bank = abs(local.y-11.0);
            if (bank > .79 && bank < 1.52) {
                float dist = bank + jitter*.8;
                vec3 stones = stone_course(vec2(local.x,bank)*vec2(4.0,8.0)+.06*speck,mineral,speck,weather);
                stones *= mix(vec3(.42,.59,.56),vec3(.89,.91,.81),smoothstep(.95,1.27,dist));
                float rim = smoothstep(.87,1.01,dist)*(1.0-smoothstep(1.14,1.38,dist+.18*(clump-.5)));
                ground = mix(ground,stones,rim*smoothstep(.4,.69,abs(local.x-12.5)));
            }
        }
        if (local.y < 8.0) {
            vec3 yard = mix(earth, paving, .26+.19*clump);
            float seam = abs(avenue-1.65);
            ground = mix(yard,paving*1.14,1.0-smoothstep(1.55,1.65,avenue));
            ground *= 1.0-.33*(1.0-smoothstep(.025,.085,seam));
        } else {
            ground = mix(ground,paving, (1.0-smoothstep(8.4,10.0+jitter,local.y))*smoothstep(.42,.7,road));
        }
    }
    // Keep the playable outline readable even at the widest camera setting.
    vec3 beyond = siege && (west ? g.x : g.y) < 0.0 ? ground*.59 : turf*.38;
    ground = mix(beyond,ground,smoothstep(-.06,.035,border));
    ground += vec3(.36,.30,.15)*(1.0-smoothstep(.0,.022,abs(border)));
    COLOR = vec4(ground,1.0) * COLOR;
}
