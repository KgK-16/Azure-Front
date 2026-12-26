float hash2(float2 p) {
    float3 q=frac(p.xyx*.1031);
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float noise2(float2 p) {
    float2 b=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(hash2(b),hash2(b+float2(1,0)),f.x),lerp(hash2(b+float2(0,1)),hash2(b+1),f.x),f.y);
}
