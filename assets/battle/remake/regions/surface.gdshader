shader_type canvas_item;
render_mode unshaded;
uniform sampler2D land : source_color, filter_linear;
uniform sampler2D trail : source_color, filter_linear;
uniform sampler2D field : source_color, filter_linear;
uniform sampler2D layout_mask : filter_linear, repeat_disable;
uniform vec3 tiles;
uniform vec4 water : source_color;
uniform vec2 size_cells;
uniform bool grid;
uniform bool landscape;

float hash(vec2 p) {
    vec3 q = fract(p.xyx * vec3(.1031,.1030,.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x+q.y)*q.z);
}
float noise(vec2 p) {
    vec2 i=floor(p), f=smoothstep(vec2(0.),vec2(1.),fract(p));
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),
               mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
// Overlap neighbouring patches, shifting each crop inside its atlas quadrant.
// The narrow crossfade avoids mirrored leaves, rocks and upside-down stalks.
vec3 swatch(sampler2D atlas,vec2 p,float tile) {
    vec2 corner = vec2(mod(tile,2.),floor(tile*.5))*.5;
    vec2 f=fract(p), blend=smoothstep(vec2(.37),vec2(.63),f);
    vec3 result=vec3(0.);
    for(int i=0;i<4;i++) {
        vec2 j=vec2(float(i%2),float(i/2));
        vec2 weight=mix(1.-blend,blend,j);
        vec2 k=floor(p)+j;
        vec2 offset=vec2(hash(k),hash(k+23.))-.5;
        vec2 uv=corner+.25+(f-j)*.30+offset*.085;
        result+=texture(atlas,uv).rgb*weight.x*weight.y;
    }
    return result;
}
void fragment() {
    vec2 p=(UV-.5)*dot(size_cells,vec2(.5));
    vec2 g=vec2(p.y+p.x,p.y-p.x)+size_cells*.5;
    float mottling=noise(p*1.7)*.6+noise(p*6.)*.3+noise(p*17.)*.1-.5;
    vec2 warp=vec2(noise(p*.58),noise(p*.63+7.))-.5;
    vec4 m=texture(layout_mask,(g+warp*(landscape?.36:.16))/size_cells);
    vec2 q=p+warp*.39;
    vec3 c=swatch(land,q/2.45+.31,tiles.x);
    vec3 crops=swatch(field,vec2(p.x,p.y-p.x)/2.8+.17,tiles.z);
    c=mix(c,crops,smoothstep(.37,.62,m.b+mottling*.35));
    c*=1.-m.a*.29;
    float edge=m.g+mottling*.39;
    c*=1.-.27*smoothstep(.13,.43,edge);
    float ripple=noise(p*vec2(4.,45.)+warp*vec2(.7,4.));
    vec3 lake=water.rgb*(1.25-m.g*.36+ripple*.26+mottling*.25);
    lake+=vec3(.13,.14,.11)*smoothstep(.72,.96,ripple)*(1.-m.g*.75);
    c=mix(c,lake,smoothstep(.39,.68,edge));
    vec3 track=swatch(trail,q/2.1+.23,tiles.y);
    if(landscape) {
        float motion=TIME*.28;
        float current=noise(p*vec2(5.,63.)+warp*8.+vec2(motion*2.,-motion));
        float bank=1.-smoothstep(.01,.19,abs(edge-.54));
        float ford=smoothstep(.47,.85,m.a)*smoothstep(.6,.94,m.g);
        c=mix(c,track*.64+water.rgb*.52,ford);
        c+=vec3(.42,.51,.48)*(bank*.36+smoothstep(.72,.95,current)*(.29+ford*.58))*m.g;
        float rut=1.-smoothstep(.015,.065,abs(m.r-.82+mottling*.13));
        track*=1.-rut*.16;
    }
    c=mix(c,track,smoothstep(.44,.74,m.r+mottling*.46));
    c*=.93+mottling*.18+warp.x*.11;
    if(grid) {
        vec2 d=abs(fract(g)-.5);
        c=mix(c,vec3(.98,.89,.69),.43*smoothstep(.47,.5,max(d.x,d.y)));
    }
    COLOR=vec4(c,1.);
}
