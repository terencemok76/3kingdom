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
