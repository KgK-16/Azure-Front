#ifndef AZURE_FRONT_DAWN
#define AZURE_FRONT_DAWN

#include "../Weather/Sky.hlsl"
float hashSea(float2 p)
{
    float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}

// Value and two analytic derivatives from a single noise cell.
float3 seaNoise(float2 p)
{
    float2 g=floor(p), t=frac(p);
    float2 u=t*t*(3-2*t), du=6*t*(1-t);
    float a=hashSea(g), b=hashSea(g+float2(1,0)), c=hashSea(g+float2(0,1)), d=hashSea(g+1);
    float k=a-b-c+d;
    return float3(a+(b-a)*u.x+(c-a)*u.y+k*u.x*u.y,du*(float2(b-a,c-a)+k*u.yx));
}

float3 dawnSky(float3 v)
{
    float3 col=skyColour(v);
    float ds=length(v-_AFSun);
    float disc=1-smoothstep(.012,.0135,ds);
    col=lerp(col,lerp(float3(2,1.9,1.7),float3(2,1.56,1.1),_AFDawn),disc);
    // Fine, high cirrus stay above the 10 km camera envelope.
    float2 q=(_WorldSpaceCameraPos.xz+v.xz*(13000-_WorldSpaceCameraPos.y)/max(v.y,.023))*.00017;
    q=float2(.87*q.x+.49*q.y,-.49*q.x+.87*q.y)*float2(.85,.26);
    float a=seaNoise(q).x;
    float b=seaNoise(q*2.15+11.7).x;
    float c=seaNoise(q*4.68).x;
    float f=.48*a+.25*b+.16*c+.075*seaNoise(q*9.39).x+.035*seaNoise(q*21.3).x;
    float mask=smoothstep(.53,.78,f)*smoothstep(.06,.35,v.y);
    return lerp(col,lerp(float3(.81,.87,.96),float3(1,.77,.62),_AFDawn),mask*.33);
}

float2 slopes(float2 p,float2 rate,float2 velocity,float2 axis,float pixel)
{
    float2 ortho=float2(-axis.y,axis.x);
    float2 uv=float2(dot(p,axis),dot(p,ortho))*rate+_Time.y*velocity;
    float2 grad=seaNoise(uv).yz;
    return (axis*grad.x+ortho*grad.y*rate.y/rate.x)*(1-smoothstep(.22,1.3,rate.x*pixel));
}

float3 dawnSea(float3 eye,float3 ray,float distanceToSea,float pixel)
{
    float2 p=eye.xz+distanceToSea*ray.xz;
    float2 slope=slopes(p,float2(.018,.012),float2(.033,.017),float2(.92,.392),pixel)*.061;
    slope+=slopes(p,float2(.0048,.0021),float2(-.02,.007),float2(.89,-.456),pixel)*.038;
    slope+=slopes(p,float2(.049,.021),float2(-.085,.024),float2(.975,-.222),pixel)*.063;
    slope+=slopes(p,float2(.127,.055),float2(.152,.091),float2(.81,.586),pixel)*.070;
    slope+=slopes(p,float2(.33,.145),float2(.30,-.084),float2(.92,-.392),pixel)*.072;
    slope+=slopes(p,float2(.86,.61),float2(-.42,.175),float2(.63,.777),pixel)*.053;
    slope+=slopes(p,float2(2.4,1.43),float2(.58,-.38),float2(.96,-.28),pixel)*.039;
    float3 normal=normalize(float3(slope.x,1,slope.y));
    float3 reflected=reflect(ray,normal);
    float facing=saturate(-dot(ray,normal));
    float fresnel=.038+.88*pow(1-facing,4.6);
    float deep=seaNoise(p*.0017).x;
    float3 colour=lerp(float3(.009,.036,.063),float3(.015,.095,.135),deep*.64+.36*saturate(slope.x*4+.4));
    float3 reflection=skyColour(float3(reflected.x,abs(reflected.y),reflected.z));
    float sunlight=cloudShadow(float3(p.x,0,p.y));
    colour*=surfaceLight(1,saturate(_AFSun.y)*sunlight);
    colour=lerp(colour,reflection*.61*lerp(.54,1,sunlight),fresnel);
    float3 halfway=normalize(_AFSun-ray);
    float spread=.00055+.005*smoothstep(1,35,pixel);
    float spec=exp(-max(0.,1-dot(normal,halfway))/spread);
    colour+=_AFDirect*sunlight*spec*(.006/spread)*saturate(.38+fresnel);
    return colour;
}
#endif
