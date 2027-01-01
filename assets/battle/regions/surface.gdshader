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
uniform bool upright_reeds = false;
uniform bool field_ditches = false;
uniform bool ridge_shading = false;
uniform bool clip_field_mask = false;
uniform sampler2D upland : source_color, filter_linear;
uniform bool valley;
uniform bool urban = false;
uniform bool west = false;
instance uniform bool quarter_turn = false;
uniform sampler2D masonry : source_color, filter_linear;
uniform sampler2D streets : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform int town_tier = -1;

#include "terrain_sampling.gdshaderinc"
vec3 paving(vec2 p,vec2 tile) {
    return texture(streets,.5*tile+.01+.48*(1.-abs(mod(p,2.)-1.)),-.3).rgb;
}

vec3 town(vec2 local,vec3 ground,float wear) {
    float tier=float(town_tier);
    float u=abs(local.x-12.5);
    float span=1.-smoothstep(4.+tier*2.,4.8+tier*2.,u+wear);
    float avenue=abs(local.x-(west?13.:12.));
    float lane=abs(local.y-4.5);
    if(town_tier>=2) lane=min(lane,abs(u-7.)+.07);
    vec3 dust=paving(local*.42,vec2(0.,1.));
    vec3 stone=paving(local*vec2(.32,.36),vec2(0.));
    vec3 brick=paving(local*.49,vec2(1.,0.));
    vec3 cobble=paving(local*.78,vec2(1.));
    vec3 yard=mix(ground,dust,.61*span);
    float width=1.04+tier*.12;
    float curb=avenue-width;
    float lip=lane-.42+.09*wear;
    yard=mix(yard,cobble*.78,1.-smoothstep(.10,.21,lip));
    yard=mix(yard,mix(brick,dust,.46-.074*tier),1.-smoothstep(-.03,.04,lip));
    float drain=(1.-smoothstep(.05,.12,abs(curb-.09)))*smoothstep(.32,.55,lane);
    yard=mix(yard,cobble*.64,drain);
    vec3 road=mix(stone*1.1,dust,.42-.079*tier+.12*wear);
    road*=1.-.16*(1.-smoothstep(.01,.09,abs(avenue-.46+.02*sin(local.y*2.))));
    road*=1.-.22*smoothstep(-.17,-.12,curb)*smoothstep(.32,.55,lane);
    return mix(road,yard,smoothstep(-.03,.025,curb))*mix(vec3(1.),water.rgb,.085);
}

// Only a single texel carrying both channels denotes a dry cut. Testing the
// filtered mask alone also catches a green river next to a blue farm.
float ditch_cell(ivec2 cell) {
    vec2 mark=texelFetch(layout_mask,clamp(cell,ivec2(0),textureSize(layout_mask,0)-1),0).gb;
    return step(.95,min(mark.x,mark.y));
}

float ditch_weight(vec2 pos) {
    ivec2 cell=ivec2(floor(pos-.5));
    vec2 f=fract(pos-.5);
    return mix(mix(ditch_cell(cell),ditch_cell(cell+ivec2(1,0)),f.x),
               mix(ditch_cell(cell+ivec2(0,1)),ditch_cell(cell+ivec2(1)),f.x),f.y);
}

float ridge_height(vec2 cell) {
    vec4 mark=texture(layout_mask,cell/size_cells);
    return min(mark.a,mark.b*4.);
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
    // A road or crop reaching the last cell must not streak into the apron.
    if(clip_field_mask) {
        vec2 inside=min(g,size_cells-g);
        m*=smoothstep(-.05,.02,min(inside.x,inside.y));
    }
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
        // Apply the same phase speed after scaling the ripple pattern in both
        // views. Moving p first would multiply vertical motion by 63 in NW.
        vec2 motion=vec2(2.,-1.)*(TIME*.28);
        vec2 phase=p*vec2(5.,63.)+warp*8.;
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
            // Blend the glints after thresholding so opposite currents don't
            // wash out the highlights on lakes and wide bends.
            float right=smoothstep(.72,.95,noise(phase+vec2(-motion.x,motion.y)));
            float left=smoothstep(.72,.95,noise(phase+motion));
            current=mix(right,left,axis);
        } else {
            current=smoothstep(.72,.95,noise(phase+motion));
        }
        float bank=1.-smoothstep(.01,.19,abs(edge-.54));
        float ford=smoothstep(.47,.85,m.a)*smoothstep(.6,.94,m.g);
        c=mix(c,track*.64+water.rgb*.52,ford);
        c+=vec3(.42,.51,.48)*(bank*.36+current*(.29+ford*.58))*m.g;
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
            if(town_tier>=0 && inside>0.) {
                c=mix(c,town(street,c,mottling),inside);
            } else {
                c=mix(c,stones,inside*max(.55*m.r,.92*max(avenue,crossroad)));
            }
        }
        float hill=smoothstep(.12,.23,m.b)*smoothstep(.38,.82,m.a);
        if(hill>.01) {
            float relief=noise(q*vec2(.55,1.3))+.34*noise(q*2.6);
            vec3 slopes=swatch(upland,q/2.7,0.)*vec3(.92,1.07,.9);
            if(ridge_shading) {
                // Light the far lip and shade the near slope in screen space.
                vec2 along=quarter_turn ? vec2(-.42,1.) : vec2(1.,.42);
                vec2 cell=g+warp*.36;
                float aspect=ridge_height(cell+along)-ridge_height(cell-along);
                float crest=ridge_height(cell+along*.55)*ridge_height(cell-along*.55);
                vec3 rock=swatch(upland,path_uv/1.8,3.);
                slopes=mix(slopes,rock,smoothstep(.35,.92,relief)*.28);
                slopes*=vec3(.90,.87,.84)*(.86+.46*aspect+.24*crest);
            }
            c=mix(c,slopes*(.58+.6*relief),hill);
        }
        float reeds=smoothstep(.19,.42,m.g)*(1.-smoothstep(.47,.63,m.g))*smoothstep(.19,.4,m.a);
        if(reeds>.01) {
            vec2 reed_uv = upright_reeds && quarter_turn ? vec2(-p.x,p.y)+warp*.39 : path_uv;
            c=mix(c,swatch(marsh,reed_uv/2.05,0.),reeds*.87);
        }
        float shallow=smoothstep(.64,.92,m.a)*smoothstep(.66,.95,m.g);
        vec3 sand=vec3(.67,.59,.42)*(.86+mottling*.56);
        c=mix(c,sand*.73+lake*.48,shallow*.9);
        c+=shallow*vec3(.24,.21,.17)*smoothstep(.69,.87,ripple);
        // Dry cuts carry both green and blue in the siege mask. Shade the
        // floor and leave sunlit earth along the lip, without moving ripples.
        float cut=0.;
        if((urban || field_ditches) && min(m.g,m.b)>.12) cut=ditch_weight(g+warp*(landscape?.36:.16));
        if(urban && town_tier>=0 && cut<.12 && m.g>.22 && m.g<.84 && m.a<.2) {
            float shore=1.-smoothstep(.02,.25,abs(edge-.48));
            vec3 gravel=paving(g*.75,vec2(1.));
            c=mix(c,gravel*vec3(.73,.78,.71),shore*(.53+.34*mottling));
        }
        if(cut>.12) {
            vec2 local=west?g.yx:g;
            float strata=noise(local*vec2(6.,20.))+.35*noise(g*12.);
            vec3 soil=swatch(upland,q/1.48,2.);
            vec3 bank=mix(vec3(.53,.39,.25),vec3(.29,.20,.13),smoothstep(.39,.83,cut));
            float brace=1.-smoothstep(.03,.08,abs(fract(local.x*3.)-.5));
            float slope=smoothstep(.45,.56,cut)*(1.-smoothstep(.72,.88,cut));
            bank*=.48+.47*strata+.46*soil;
            bank*=1.-.32*brace*slope;
            bank+=vec3(.08,.06,.04)*(1.-smoothstep(.0,.06,abs(cut-.47)));
            c=mix(c,bank,smoothstep(.12,.36,cut));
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
