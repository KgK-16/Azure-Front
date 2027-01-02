Shader "AzureFront/Fjord Pavement"
{
    Properties { [HideInInspector] _FaceCull("Cull", Float) = 2 }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "DisableBatching"="True" }
        Cull [_FaceCull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "FjordNoise.hlsl"
        #include "../Weather/Sky.hlsl"
        struct In { float3 p:POSITION; float3 flags:TEXCOORD0; };
        struct Out { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float4 site:TEXCOORD1; float3 relative:TEXCOORD2; };
        Out Vert(In i) {
            Out o;
            o.world=TransformObjectToWorld(i.p);
            o.relative=o.world-GetCameraPositionWS();
            o.pos=mul(UNITY_MATRIX_P,float4(mul((float3x3)UNITY_MATRIX_V,o.relative),1));
            o.site=i.flags.z>.5 ? float4(i.flags.xy,-i.flags.z,0) : float4(i.p.xz,i.flags.xy);
            return o;
        }
        float3 pavementLight(float3 world, float cosine) {
            float sun=cosine*cloudShadow(world);
            sun*=nearShadow(world);
            return surfaceLight(1,sun);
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
        // Negative codes select civil surfaces. Road UVs are metres across and along the alignment.
        float3 FaceNormal(Out i) {
            float3 n=SafeNormalize(cross(ddy(i.relative),ddx(i.relative)));
            return n.y<-.01 ? -n : n;
        }
        half4 Civil(Out i) {
            float code=-i.site.z;
            float2 uv=i.site.xy;
            float2 px=max(.04,fwidth(uv));
            float x=abs(uv.x);
            float3 color=float3(.064,.069,.074);
            float3 normal=FaceNormal(i);
            if(code<2.5) {
                bool major=code>1.5;
                float limit=major ? 10.1 : 3.65;
                float white=paint(x-limit,.105,px.x);
                float yellow=paint(x-(major ? 2.4 : .12),.085,px.x);
                if(major) {
                    white+=paint(x-6.25,.095,px.x)*paint(frac(uv.y/12+.5)*12-6,1.8,px.y);
                    color=lerp(color,float3(.12,.133,.105),paint(x,1.9,px.x));
                    color+=.19*paint(x-1.94,.18,px.x);
                }
                float track=abs(frac((x-(major ? 2.4 : 0))/3.82)*3.82-1.91);
                color*=.92+.19*noise2(uv/float2(6,84))-.14*paint(track-.92,.28,px.x);
                color*=1+.34*smoothstep(limit,limit+.42,x);
                color=lerp(color,float3(.9,.6,.12),yellow);
                color=lerp(color,float3(.84,.84,.79),saturate(white));
            } else if(code<3.5) {
                float2 seams=abs(frac(uv/12+.5)-.5)*12;
                float panel=max(paint(seams.x,.05,px.x),paint(seams.y,.05,px.y));
                float variation=(hash2(floor(uv/12))-.5)*(1-smoothstep(3,12,max(px.x,px.y)));
                color=float3(.205,.212,.207)*(.99+.12*variation-.35*panel);
                color*=.86+.25*noise2(uv/128)+.09*noise2(uv/730);
            } else if(code<5.5) {
                color=code<4.5 ? float3(.15,.16,.17) : float3(.3,.31,.3);
                color*=.58+.42*smoothstep(.5,4,i.world.y);
            } else if(code<6.5) color=.004;
            float sun=saturate(dot(normal,_AFSun.xyz));
            color*=pavementLight(i.world,sun);
            return half4(color,1);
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
            half4 Normals(Out i):SV_Target {
                footprint(i.site);
                return half4(i.site.z<0 ? FaceNormal(i) : float3(0,1,0),0);
            }
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 Frag(Out i):SV_Target {
                if(i.site.z<0) return Civil(i);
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
                col*=pavementLight(i.world,saturate(_AFSun.y));
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
