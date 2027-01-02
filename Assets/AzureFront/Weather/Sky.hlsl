#ifndef AZURE_FRONT_SKY
#define AZURE_FRONT_SKY
float3 _AFDirect, _AFSun, _AFHorizon, _AFZenith, _AFCloudLight, _AFCloudShade;
float _AFDawn, _AFHaze;
float3 _AFFill;
float4 _AFAir; // Reciprocal scale heights and fraction of haze near the surface.

float nearShadow(float3 world)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    float fade = GetMainLightShadowFade(world);
    [branch] if (fade < 1)
        return lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(world)), 1, fade);
#endif
    return 1;
}

float3 surfaceLight(float ambientVisibility, float diffuse)
{
    return _AFFill*ambientVisibility + 1.47*_AFDirect*diffuse;
}
float4 _AFLayer; // Base, thickness, density and shadow strength.
TEXTURE3D(_AFBanks);
SAMPLER(sampler_AFBanks);
TEXTURE3D(_AFDetail);
SAMPLER(sampler_AFDetail);

float2 cloudUV(float2 p)
{
    // Bend the repeating field over the map without moving it with the camera.
    return p/20500+.093*sin(p.yx*float2(.00016,.00012));
}

float cloudShadow(float3 p)
{
    // Two broad samples are enough for soft patches on land and water.
    float2 direction=_AFSun.xz/max(_AFSun.y,.08);
    float h=_AFLayer.x-p.y;
    float2 low=cloudUV(p.xz+direction*(h+.16*_AFLayer.y));
    float2 high=cloudUV(p.xz+direction*(h+.34*_AFLayer.y));
    float a=SAMPLE_TEXTURE3D_LOD(_AFBanks,sampler_AFBanks,float3(low,.16),2).r;
    float b=SAMPLE_TEXTURE3D_LOD(_AFBanks,sampler_AFBanks,float3(high,.34),2).r;
    return 1-_AFLayer.w*smoothstep(.02,.7,(a+b)*_AFLayer.z)*smoothstep(-.4,0,h/_AFLayer.y);
}

float3 horizonTint(float3 v)
{
    float rim=pow(saturate(dot(v.xz,_AFSun.xz)),3);
    return lerp(_AFHorizon,float3(1,.545,.34),rim*_AFDawn);
}

float3 skyColour(float3 v)
{
    float y=saturate(v.y);
    float altitude=saturate(_WorldSpaceCameraPos.y*.0001);
    float3 blue=lerp(float3(.121,.341,.67),float3(.066,.234,.49),_AFDawn);
    float3 sky=lerp(horizonTint(v),blue,1-exp(-y*8));
    sky=lerp(sky,_AFZenith,smoothstep(.06,.68,y));
    sky*=1-.62*altitude*smoothstep(0,.49,y);
    float ds=length(v-_AFSun);
    return sky+lerp(float3(.51,.46,.39),float3(1,.54,.27),_AFDawn)*
        (.29*exp(-5*ds)+.78*exp(-29*ds));
}

// Integrate from the lower endpoint to avoid exp overflow on steep descents.
float airColumn(float low, float rise, float inverseHeight)
{
    float x=rise*inverseHeight;
    float mean=x<.01 ? 1-.5*x+x*x/6 : (1-exp(-x))/max(x,.00001);
    return exp(-low*inverseHeight)*mean;
}

float airOpacity(float height,float dy,float distanceToPoint)
{
    float2 ends=max(0,float2(height,height+dy*distanceToPoint));
    float low=min(ends.x,ends.y);
    float rise=abs(ends.y-ends.x);
    float density=lerp(airColumn(low,rise,_AFAir.x),airColumn(low,rise,_AFAir.y),_AFAir.z);
    return 1-exp(-density*distanceToPoint*_AFHaze);
}

float3 airTint(float3 ray,float height)
{
    float3 below=lerp(_AFZenith,_AFHorizon,.38);
    return lerp(horizonTint(ray),below,smoothstep(0,.35,-ray.y)*lerp(.42,.66,saturate(height*.00012)));
}
#endif
