Shader "AzureFront/Fjord Pavement"
{
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "DisableBatching"="True" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "FjordNoise.hlsl"
        #include "../Weather/Sky.hlsl"
        struct In { float3 p:POSITION; float2 flags:TEXCOORD0; };
        struct Out { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float4 site:TEXCOORD1; };
        Out Vert(In i) {
            Out o;
            o.world=TransformObjectToWorld(i.p);
            o.pos=TransformWorldToHClip(o.world);
            o.site=float4(i.p.xz,i.flags);
            return o;
        }
        float rectDist(float2 p,float2 halfSize) {
            float2 d=abs(p)-halfSize;
            return max(d.x,d.y);
        }
        float joinDist(float a,float b) {
            float f=max(32-abs(a-b),0);
            return min(a,b)-f*f/128;
        }
        void footprint(float4 s) {
            if(s.z<.5) return;
            float2 p=float2(s.x,abs(s.y));
            float runway=rectDist(p,float2(30,1250));
            float taxi=rectDist(p-float2(218,0),float2(17,1085));
            float exitLane=rectDist(p-float2(117,1068),float2(101,17));
            float apron=rectDist(p-float2(334,0),float2(101,360));
            float service=rectDist(p-float2(445,0),float2(13,378));
            clip(-min(min(service,apron),joinDist(min(runway,taxi),exitLane)));
        }
        float paint(float d,float width,float pixel) {
            return saturate(.5+(width-abs(d))/pixel)*saturate(2*width/pixel);
        }
        ENDHLSL
        Pass {
            Tags { "LightMode"="DepthOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Depth
            float Depth(Out i):SV_Target { footprint(i.site); return i.pos.z; }
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Normals
            half4 Normals(Out i):SV_Target { footprint(i.site); return half4(0,1,0,0); }
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Out i):SV_Target {
                float2 p=i.site.xy;
                float2 a=abs(p);
                float2 px=max(.15,fwidth(p));
                float wear=noise2(p/float2(6,69));
                float2 seam=abs(frac(p/9+.5)-.5)*9;
                float joints=max(paint(seam.x,.055,px.x),paint(seam.y,.055,px.y));
                float3 concrete=float3(.205,.205,.185)*(1-.29*joints+.085*(hash2(floor(p/9))-.5)*saturate(6/max(px.x,px.y)));
                float3 asphalt=float3(.065,.07,.073)*(.86+.24*wear);
                float3 col;
                float white, yellow=0, team;
                footprint(i.site);
                if(i.site.z>.5) {
                    float rubber=exp2(-.10*(a.x-5)*(a.x-5)-.000024*(a.y-912)*(a.y-912));
                    col=a.x<30 ? asphalt*(1-.64*rubber*wear) : concrete;
                    if(p.x>432) col=asphalt;
                    white=paint(a.x-28,.65,px.x)*step(a.y,1240);
                    white+=paint(a.x,1,px.x)*paint(frac(p.y/62+.5)*62-31,16,px.y)*step(a.y,1135);
                    white+=paint(frac(p.x/4.6+.5)*4.6-2.3,1.15,px.x)*paint(a.y-1210,21,px.y)*step(a.x,25);
                    white+=paint(a.x-12,3,px.x)*paint(a.y-925,24,px.y);
                    team=paint(a.y-1160,3,px.y)*step(a.x,26);
                    // Centreline with two tangent quarter turns at each end.
                    float2 q=abs(float2(p.x-109,a.y))-float2(79,1038);
                    float curve=length(max(q,0))+min(max(q.x,q.y),0)-30;
                    yellow=paint(curve,.55,max(px.x,px.y))*step(1,p.x);
                    float bay=abs(frac((a.y-65)/110+.5)-.5)*110;
                    yellow+=paint(bay,.7,px.y)*step(218,p.x)*step(p.x,404)*step(a.y,335);
                    yellow+=paint(p.x-445,.45,px.x)*step(a.y,375);
                } else {
                    col=max(a.x,a.y)<60 ? asphalt : concrete;
                    white=max(paint(a.x-21,3.5,px.x)*step(a.y,30),paint(a.y,3.5,px.y)*step(a.x,21));
                    yellow=paint(length(p)-46,1.4,max(px.x,px.y));
                    team=paint(a.y-112,4.5,px.y)*step(a.x,150);
                }
                col=lerp(col,float3(.84,.54,.08),saturate(yellow));
                col=lerp(col,float3(.83,.82,.74),saturate(white));
                col=lerp(col,lerp(float3(.84,.14,.065),float3(.042,.39,.84),i.site.w),team);
                col*=.92+.12*noise2(i.world.xz/88);
                col*=float3(.183,.247,.342)+1.47*_AFDirect*saturate(_AFSun.y)*cloudShadow(i.world);
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
