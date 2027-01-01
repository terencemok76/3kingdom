// Cell coordinates are centered on the dragged instance. A full field
// supplies a red-channel mask, one texel per NE cell, black outside.
float bank_mask(vec2 cell) {
    if (!use_mask) {
        vec2 d=abs(cell-12.5)-vec2(length_cells,width_cells)*.5;
        return clamp(.5-d.x,0.,1.)*clamp(.5-d.y,0.,1.);
    }
    vec2 size_cells=vec2(textureSize(layout_mask,0));
    vec2 pos=cell-12.5+size_cells*.5;
    vec2 edge=clamp(min(pos,size_cells-pos)+.5,vec2(0.),vec2(1.));
    return textureLod(layout_mask,pos/size_cells,0.).r*edge.x*edge.y;
}

// Occasional paired stakes along exposed edges. Anchor to the same cell
// boundary in both views, but draw the shafts and their shadows upright.
vec4 bank_stakes(vec4 col,vec2 cap,vec2 down,vec2 right,vec2 axis) {
    vec2 edge_center=floor(cap+down*.11+axis*.5)+.5-axis*.5;
    float seed=hash(edge_center);
    float inward=bank_mask(edge_center+axis*.5)-bank_mask(edge_center-axis*.5);
    if(seed<.72 || abs(inward)<.9) return col;
    edge_center+=axis*inward*.17;
    for(int k=0;k<2;k++) {
        vec2 d=cap-edge_center-axis.yx*(float(k)-.5)*.15;
        vec2 xy=vec2(dot(d,right)*64.,dot(d,down)*32.);
        float h=10.+seed*8.+float(k)*3.;
        float x=xy.x+xy.y*(seed-.46)*.22;
        float shade=.54*(1.-smoothstep(.25,1.,length((xy-vec2(3.,1.))/vec2(10.,3.8))));
        col.rgb*=1.-shade;
        col.a+=(1.-col.a)*shade;
        float wood=1.-smoothstep(2.,3.2,abs(x));
        wood*=smoothstep(-h-1.,-h+1.,xy.y)*(1.-smoothstep(-1.,1.5,xy.y));
        vec3 bark=mix(vec3(.44,.30,.17),vec3(.16,.10,.06),smoothstep(-1.8,1.,x));
        bark+=vec3(.16,.12,.07)*(1.-smoothstep(.1,.7,abs(x+1.)));
        col=mix(col,vec4(bark,1.),wood);
        col=mix(col,vec4(.76,.58,.35,1.),1.-smoothstep(.64,1.1,length(vec2(x,xy.y+h)*vec2(.4,.76))));
    }
    return col;
}

vec4 rammed_earth(vec2 g,vec2 warp,bool turned) {
    vec2 down=turned?vec2(-1.,1.):vec2(1.);
    vec2 right=turned?vec2(1.):vec2(1.,-1.);
    vec2 foot=g+warp*.19;
    float toe=bank_mask(foot);
    float shadow=bank_mask(foot-down*.19-right*.09);
    vec2 cap=foot+down*.46;
    float top=bank_mask(cap);
    if(max(max(toe,top),shadow)<.08) return vec4(0.);

    float grit=noise(g*42.);
    float chips=noise(g*16.+warp);
    float crack=noise(g*6.+warp*.6);
    float wear=(chips-.5)*.13+(grit-.5)*.08;
    float crest=smoothstep(.73,.83,top+wear);
    float wall=smoothstep(.26,.49,max(toe,top*.64)+wear);
    float light=bank_mask(cap+right*.32)-bank_mask(cap-right*.32);
    float slope=bank_mask(cap+down*.28)-bank_mask(cap-down*.28);
    // Interpolate the face between the base and the projected top lip.
    float height=clamp((toe-.36)/max(.13,toe-top+.43),0.,1.);
    float lift=fract(height*5.+crack*.42+chips*.15);
    float seam=smoothstep(.68,.94,lift);
    vec3 face=mix(vec3(.34,.23,.14),vec3(.66,.47,.30),height);
    face*=.92+.30*light+.19*slope-.23*seam;
    vec3 clay=mix(vec3(.54,.39,.245),vec3(.74,.58,.39),crack);
    clay*=.85+.19*noise(g*1.43)+.12*light;
    float rim=1.-smoothstep(.015,.082,abs(top+wear-.81));
    vec3 bank=mix(face,clay,crest)+rim*vec3(.12,.10,.07);
    vec3 soil=swatch(upland,g/1.45,2.);
    bank*=.42+.49*soil+.33*grit+.29*chips;
    float rubble=smoothstep(.61,.83,chips)*smoothstep(.36,.8,grit);
    bank+=vec3(.35,.29,.22)*rubble*(1.-crest);
    float shade=.46*smoothstep(.13,.52,shadow+wear);
    vec4 result=vec4(bank*wall,wall+shade*(1.-wall));
    result=bank_stakes(result,g+down*.28,down,right,vec2(1.,0.));
    return bank_stakes(result,g+down*.28,down,right,vec2(0.,1.));
}
