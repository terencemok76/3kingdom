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
uniform bool battlefield;
uniform sampler2D marsh : source_color, filter_linear;
uniform sampler2D upland : source_color, filter_linear;
uniform bool valley;
uniform bool urban = false;
uniform bool west = false;
instance uniform bool quarter_turn = false;
uniform sampler2D masonry : source_color, filter_linear;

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
    if(battlefield) p*=2.;
    vec2 g=vec2(p.y+p.x,p.y-p.x)+size_cells*.5;
    // p is in 2:1 isometric units. Sample ruts, banks and sand in the
    // original field frame, but keep upright crops and ripples in view space.
    vec2 terrain = quarter_turn ? vec2(-p.y,p.x) : p;
    if (quarter_turn) g=vec2(size_cells.x-g.y,g.x);
    float mottling=noise(terrain*1.7)*.6+noise(terrain*6.)*.3+noise(terrain*17.)*.1-.5;
    vec2 warp=vec2(noise(terrain*.58),noise(terrain*.63+7.))-.5;
    vec4 m=texture(layout_mask,(g+warp*(landscape?.36:.16))/size_cells);
    vec2 q=p+warp*.39;
    vec3 c=swatch(land,q/2.45+.31,tiles.x);
    if(battlefield && valley) {
        // Keep the damp and rocky swatches close to the actual banks and heights.
        vec3 meadow=swatch(upland,q/2.65+.36,1.);
        c=mix(meadow,c,.14+.42*m.a+.42*m.g+.12*warp.y);
    }
    // Mirror before the row shear, never across the atlas quadrant boundary.
    float row_x = quarter_turn ? -p.x : p.x;
    vec3 crops=swatch(field,vec2(row_x,p.y-row_x)/2.8+.17,tiles.z);
    c=mix(c,crops,smoothstep(.37,.62,m.b+mottling*.35));
    c*=1.-m.a*.29;
    float edge=m.g+mottling*.39;
    c*=1.-.27*smoothstep(.13,.43,edge);
    float ripple=noise(p*vec2(4.,45.)+warp*vec2(.7,4.));
    vec3 lake=water.rgb*(1.25-m.g*.36+ripple*.26+mottling*.25);
    lake+=vec3(.13,.14,.11)*smoothstep(.72,.96,ripple)*(1.-m.g*.75);
    c=mix(c,lake,smoothstep(.39,.68,edge));
    vec2 path_uv=terrain+warp*.39;
    vec3 track=swatch(trail,path_uv/2.1+.23,tiles.y);
    if(landscape) {
        float motion=TIME*.28;
        float current;
        if (quarter_turn && m.g>.0) {
            // Measure water continuity along both grid axes. Cross-fade
            // independent currents at bends so their phase never stretches.
            vec2 uv=g/size_cells;
            vec2 step_uv=1.5/size_cells;
            float along_x=textureLod(layout_mask,uv+vec2(step_uv.x,0.),0.).g
                         +textureLod(layout_mask,uv-vec2(step_uv.x,0.),0.).g;
            float along_y=textureLod(layout_mask,uv+vec2(0.,step_uv.y),0.).g
                         +textureLod(layout_mask,uv-vec2(0.,step_uv.y),0.).g;
            float axis=smoothstep(-.55,.55,along_x-along_y);
            float drift=TIME*.045;
            vec2 phase=p*vec2(5.,63.)+warp*8.;
            float right=noise(phase-vec2(5.,63.)*drift);
            float left=noise(phase+vec2(5.,-63.)*drift);
            current=mix(right,left,axis);
        } else {
            current=noise(p*vec2(5.,63.)+warp*8.+vec2(motion*2.,-motion));
        }
        float bank=1.-smoothstep(.01,.19,abs(edge-.54));
        float ford=smoothstep(.47,.85,m.a)*smoothstep(.6,.94,m.g);
        c=mix(c,track*.64+water.rgb*.52,ford);
        c+=vec3(.42,.51,.48)*(bank*.36+smoothstep(.72,.95,current)*(.29+ford*.58))*m.g;
        float rut=1.-smoothstep(.015,.065,abs(m.r-.82+mottling*.13));
        track*=1.-rut*.16;
    }
    c=mix(c,track,smoothstep(.44,.74,m.r+mottling*.46));
    if(battlefield) {
        if(urban) {
            vec2 street=west?g.yx:g;
            float inside=1.-smoothstep(7.45,7.7,street.y);
            vec3 stones=texture(masonry,vec2(.505)+.49*fract(street*.35)).rgb;
            float avenue=1.-smoothstep(1.35,1.58,abs(street.x-12.5));
            float crossroad=1.-smoothstep(.37,.55,abs(street.y-4.5));
            c=mix(c,stones,inside*max(.55*m.r,.92*max(avenue,crossroad)));
        }
        float hill=smoothstep(.12,.23,m.b)*smoothstep(.38,.82,m.a);
        if(hill>.01) {
            float relief=noise(q*vec2(.55,1.3))+.34*noise(q*2.6);
            vec3 slopes=swatch(upland,q/2.7,0.)*vec3(.92,1.07,.9);
            c=mix(c,slopes*(.58+.6*relief),hill);
        }
        float reeds=smoothstep(.19,.42,m.g)*(1.-smoothstep(.47,.63,m.g))*smoothstep(.19,.4,m.a);
        if(reeds>.01) c=mix(c,swatch(marsh,path_uv/2.05,0.),reeds*.87);
        float shallow=smoothstep(.64,.92,m.a)*smoothstep(.66,.95,m.g);
        vec3 sand=vec3(.67,.59,.42)*(.86+mottling*.56);
        c=mix(c,sand*.73+lake*.48,shallow*.9);
        c+=shallow*vec3(.24,.21,.17)*smoothstep(.69,.87,ripple);
        // Dry cuts carry both green and blue in the siege mask. Shade the
        // floor and leave sunlit earth along the lip, without moving ripples.
        if(urban && min(m.g,m.b)>.22) {
            float cut=min(m.g,m.b);
            vec2 local=west?g.yx:g;
            float strata=noise(local*vec2(6.,20.))+.35*noise(g*12.);
            vec3 soil=swatch(upland,q/1.48,2.);
            vec3 bank=mix(vec3(.77,.54,.32),vec3(.32,.21,.12),smoothstep(.45,.83,cut));
            float brace=1.-smoothstep(.03,.08,abs(fract(local.x*3.)-.5));
            float slope=smoothstep(.45,.56,cut)*(1.-smoothstep(.72,.88,cut));
            bank*=.59+.48*strata+.46*soil;
            bank*=1.-.32*brace*slope;
            bank+=vec3(.18,.13,.07)*(1.-smoothstep(.0,.06,abs(cut-.47)));
            c=mix(c,bank,smoothstep(.22,.44,cut));
        }
        float border=min(min(g.x,g.y),min(size_cells.x-g.x,size_cells.y-g.y));
        c*=.32+.68*smoothstep(-.06,.035,border);
        c+=vec3(.36,.30,.15)*(1.-smoothstep(.0,.022,abs(border)));
    }
    c*=.93+mottling*.18+warp.x*.11;
    if(grid) {
        vec2 d=abs(fract(g)-.5);
        c=mix(c,vec3(.98,.89,.69),.43*smoothstep(.47,.5,max(d.x,d.y)));
    }
    COLOR=vec4(c,1.);
}
