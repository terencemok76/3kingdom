float grain(vec2 cell) {
    vec3 q = fract(cell.xyx * vec3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float wash(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(grain(i), grain(i+vec2(1,0)), f.x),
               mix(grain(i+vec2(0,1)), grain(i+vec2(1,1)), f.x), f.y);
}

float region(vec2 p, vec2 center, vec2 radii) {
    return 1.0 - smoothstep(0.42, 1.0, length((p - center) / radii));
}

float painted_water(vec3 ink) {
    return smoothstep(.054, .118, min(ink.b, ink.g) - ink.r) * smoothstep(.18, .30, ink.b);
}

// Native V3 pixels. Grow from an actual painted bank, never across open water.
float bank_ice(sampler2D base, vec2 uv, vec2 pixel, float winter) {
    vec2 p = uv / pixel;
    if (winter <= .30 || p.y >= 290.0) return 0.0;
    float bay = max(region(p, vec2(962, 217), vec2(56, 38)),
                    region(p, vec2(1046, 157), vec2(51, 60)));
    float bend = max(region(p, vec2(554, 181), vec2(68, 40)),
                     region(p, vec2(669, 202), vec2(46, 62)));
    float frost = smoothstep(.30, .98, winter) * max(bay, bend * .86);
    if (frost <= 0.0) return 0.0;
    float mist = wash(p / vec2(11.0, 6.0));
    float flake = wash(p / 2.7);
    float reach = mix(1.95, 8.5, bay) * (.6 + .65 * mist) * (.45 + .55 * frost);
    float bank = 0.0;
    for (int i = 0; i < 4; i++) {
        float a = float(i) * (TAU / 4.0) + .28;
        vec2 offset = vec2(cos(a), sin(a)) * pixel * reach;
        float outer = painted_water(textureLod(base, uv + offset, 0.0).rgb);
        float inner = painted_water(textureLod(base, uv + .48 * offset, 0.0).rgb);
        bank = max(bank, max(1.0 - inner, .70 * (1.0 - outer)));
    }
    float broken = smoothstep(.27, .66, .5 * mist + .4 * flake + .10 * grain(floor(p)));
    return frost * bank * broken;
}

// The same transparent mineral washes are used in the live map and gallery plates.
vec3 water_paint(vec3 ink, vec2 p, vec4 weights, float ice) {
    float north = 1.0 - smoothstep(245.0, 735.0, p.y + 17.0 * sin(p.x * .014));
    float season = dot(weights, vec4(.66, .82, .57, 1.0));
    vec3 cool = vec3(.017, .023, .052) + weights.w * vec3(.037, .035, .025);
    vec3 jade = vec3(-.012, .048, .012) + weights.y * vec3(.0, .014, .006);
    vec3 tint = ink + mix(jade, cool, north) * season;
    if (ice > 0.0) {
        float brush = wash(p / vec2(5.2, 2.4));
        vec3 glaze = mix(vec3(.49, .64, .69), vec3(.85, .91, .88), brush);
        tint = mix(tint, glaze, ice * .75);
    }
    return tint;
}

// x: spring, y: summer, z: autumn, w: winter. Keep the source ink
// independent of the calendar so the atlas and live view share the same art.
vec3 season_wash(vec3 c, vec2 p, vec4 weights, bool climate) {
    float l = dot(c, vec3(0.30,0.60,0.10));
    float water = smoothstep(-0.016,0.026,min(c.b,c.g) - c.r);
    float warm = smoothstep(0.008,0.098,c.g - c.b);
    // Feather the parchment at the irregular boundary of the painted terrain.
    float paper = smoothstep(100.0,199.0,p.x) * (1.0-smoothstep(1115.0,1190.0,p.x));
    paper *= smoothstep(50.0,103.0,p.y);
    float rim = wash(p/vec2(72.0,35.0))-.5;
    paper *= smoothstep(64.0,181.0,p.y + (p.x-700.0)*0.067 + rim*47.0);
    paper *= 1.0 - region(p,vec2(1165,186),vec2(90,102))*.92;
    paper *= 1.0 - region(p,vec2(1065,144),vec2(27,23))*.74;
    paper *= 1.0 - smoothstep(1065.0,1150.0,p.y);
    float field = paper * (1.0-water) * smoothstep(0.025,0.16,l)
                * smoothstep(-0.004,0.062,c.g-c.b);
    float pigment = field * warm * (1.0-smoothstep(0.53,0.81,l));
    float pool = wash(p/39.0);
    float brush = wash(p/vec2(11.0,7.0));
    float tooth = grain(floor(p));
    float fleck = wash(p/2.65);
    float mottling = (pool-.5)*.48 + (brush-.5)*.32 + (fleck-.5)*.15 + (tooth-.5)*.05;

    // Soft bands based on map coordinates, not a rectangular latitude cutoff.
    float south = p.y + 22.0*sin(p.x*.012) + 46.0*(pool-.5) + 14.0*(brush-.5);
    float evergreen = smoothstep(570.0,894.0,south);
    float grass = smoothstep(-0.052,0.035,c.g-c.r);
    float crown = smoothstep(0.025,0.10,c.g-c.r);
    float highland = max(region(p,vec2(327,399),vec2(153,186)),
                         region(p,vec2(489,430),vec2(205,68)));
    highland = max(highland,region(p,vec2(652,276),vec2(126,141)));
    float rock = highland * (1.0-grass*0.87) * smoothstep(.13,.46,l);
    float chill = 1.0 - smoothstep(202.0,496.0,south);
    float snow_zone = max(chill,rock*.81) * (1.0-smoothstep(469.0,536.0,p.y));
    vec3 paint = c;
    vec3 result = vec3(0.0);
    if (weights.x > 0.0) {
        // Fresh shoots, then sparse blossom clusters on light-facing foliage.
        vec3 leaf = vec3(.91,1.20,.69)*l + vec3(.018,.045,.043);
        float growth = (.38+.49*grass+.22*mottling)*(1.0-.32*evergreen);
        paint = mix(c,leaf,pigment*growth);
        // Favour the Wei and Yellow River plains, Sichuan basin and Yangtze foothills.
        // Let the underlying ink break up the edges and keep exposed rock clear.
        float lowland = max(region(p,vec2(723,369),vec2(333,123)),
                            region(p,vec2(438,517),vec2(126,110)));
        lowland = max(lowland,region(p,vec2(854,536),vec2(246,200)));
        float habitat = max(lowland,grass*.68) * (1.0-rock);
        float grove = smoothstep(.7059,.9759,wash(p/16.0 + vec2(1,35)) - .095*(1.0-habitat));
        float bud = smoothstep(.39,.87,fleck+.14*(tooth-.5));
        // Thin the individual dabs inside each grove as well as the grove edges.
        float bloom = grove*bud*bud*smoothstep(.14,.36,l)*(1.0-evergreen)*(.45+.55*grass);
        vec3 petal = mix(vec3(.74,.105,.17),vec3(1.0,.405,.45),smoothstep(.54,1.0,fleck+.23*tooth));
        paint = mix(paint,petal,pigment*bloom*.86);
        result += paint * weights.x;
    }
    if (weights.y > 0.0) {
        vec3 leaf = l*vec3(.55,1.12,.66) + vec3(.004,.012,.021);
        paint = mix(c,leaf,pigment*(.45+.41*grass+.18*mottling));
        paint *= 1.0 + pigment*(.12*(l-.32) + .06*mottling);
        result += paint * weights.y;
    }
    if (weights.z > 0.0) {
        float copper = smoothstep(.28,.71,pool*.48+brush*.36+fleck*.16);
        float scarlet = clamp(copper*(.34+.78*crown)+.17*crown,0.0,1.0);
        vec3 gold = vec3(1.50,1.03,.48)*l;
        vec3 russet = vec3(1.70,.61,.30)*l;
        vec3 fall = mix(gold,russet,scarlet);
        paint = mix(c,fall,pigment*(.56+.41*grass)*(1.0-evergreen*.90));
        result += paint * weights.z;
    }
    if (weights.w > 0.0) {
        // Keep the original shadows as indigo ink. Snow accumulates on the
        // exposed planes, breaking up into granular patches near the snow line.
        float cold = 1.0-smoothstep(315.0,615.0,south);
        float coverage = smoothstep(.23,.92,snow_zone + mottling*.98 + .23*(l-.30));
        float snow = coverage * smoothstep(.055,.32,l+.12*(fleck-.5))
                   * smoothstep(.025,.15,snow_zone);
        vec3 winter = mix(c,vec3(.81,.94,1.08)*l + vec3(.013,.027,.051),cold*.89);
        winter = mix(winter,vec3(.72,1.13,.70)*l,pigment*(1.0-cold)*.52);
        vec3 powder = mix(vec3(.44,.56,.68),vec3(.99,.966,.922),smoothstep(.08,.62,l));
        powder += .055*(fleck-.5)+.044*(tooth-.5);
        winter = mix(winter,powder,snow*.96);
        paint = mix(c,winter,field);
        result += paint * weights.w;
    }
    if (climate) {
        vec3 zone = mix(vec3(.16,.62,.41),vec3(.69,.75,.36),1.0-evergreen);
        zone = mix(zone,vec3(.96,.69,.31),1.0-smoothstep(365.0,577.0,south));
        zone = mix(zone,vec3(.53,.76,.93),smoothstep(.19,.84,snow_zone));
        result = mix(c,zone*(.55+1.01*l),field*.80);
    }
    return clamp(result,0.0,1.0);
}
