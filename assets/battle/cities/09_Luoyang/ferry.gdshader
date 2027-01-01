shader_type canvas_item;
render_mode unshaded;

// Painted materials in reading order: grass, path, gravel, river surface.
uniform sampler2D soil : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D land : filter_linear, repeat_disable;
uniform vec2 dimensions;
uniform vec2 cell;
uniform vec2 extent;
instance uniform bool quarter_turn = false;

float hash(vec2 p) {
    vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
float noise2(vec2 p) {
    vec2 f=fract(p), i=floor(p);
    f=f*f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+1.),f.x),f.y);
}
vec3 tile(vec2 uv,vec2 swatch) {
    vec2 local=1.-abs(mod(uv,2.)-1.);
    return texture(soil,swatch*.5+.009+local*.482,-.32).rgb;
}
void fragment() {
    vec2 p=(UV-.5)*extent/cell;
    vec2 g=vec2(p.y+p.x,p.y-p.x)+dimensions*.5;
    if(quarter_turn) g=vec2(dimensions.x-g.y,g.x);
    vec2 edge=min(g,dimensions-g);
    float border=min(edge.x,edge.y);
    float variation=noise2(g*.61);
    float clump=noise2(g*2.6);
    float grain=noise2(g*21.);
    float jitter=.13*(clump-.5)+.08*(grain-.5);
    // Independent channels for tracks, depth, shingle and tree shade.
    vec4 m=texture(land,g/dimensions);
    vec3 grass=tile(g*.205+.02*clump,vec2(0.))*vec3(.96,1.09,1.15);
    vec3 earth=tile(g*.26,vec2(1.,0.));
    vec3 gravel=tile(g*.148+.005*clump,vec2(0.,1.));
    vec3 turf=mix(grass,earth,.05+.31*smoothstep(.43,.94,variation));
    turf*=.99+.18*(clump-.5)-.25*m.a;
    float rut=1.-smoothstep(.01,.064,abs(m.r-.78+.23*jitter));
    float road=m.r+1.45*jitter+.13*(variation-.5);
    vec3 base=mix(turf,earth*(1.06-.16*rut),smoothstep(.26,.69,road));
    float water=m.g+jitter;
    float beach=smoothstep(.11,.72,m.b+jitter);
    base=mix(base,gravel*(.79+.22*variation),beach);
    if(water>.06) {
        vec2 drift=vec2(quarter_turn?1.:-1.,-1.)*TIME*.017;
        vec2 uv=(p+drift)*vec2(.32,.31);
        float wave=noise2(g*3.-vec2(.19*TIME,0.));
        vec3 glints=tile(uv+vec2(.012*wave,.004*clump),vec2(1.));
        float ripple=noise2(vec2(p.x*13.+drift.x*18.,p.y*99.+.6*sin(p.x*7.+TIME)));
        vec3 stream=mix(glints*vec3(.71,1.04,1.13),vec3(.105,.32,.34),.46);
        stream+=.071*(wave-.5)+.15*smoothstep(.72,.96,ripple);
        vec3 shallows=mix(gravel*vec3(.76,.86,.81),stream,.32);
        base=mix(base,shallows,smoothstep(.09,.32,water));
        base=mix(base,stream,smoothstep(.41,.92,water));
        float foam=1.-smoothstep(.01,.08,abs(water-.54+.08*(wave-.5)));
        base+=vec3(.36,.39,.33)*foam*smoothstep(.28,.89,ripple);
        base+=.1*smoothstep(.68,.97,ripple)*(1.-smoothstep(.28,.48,water));
    }
    base=mix(turf*.36,base,smoothstep(-.055,.035,border));
    base+=vec3(.36,.30,.15)*(1.-smoothstep(0.,.022,abs(border)));
    COLOR=vec4(base,1.)*COLOR;
}
