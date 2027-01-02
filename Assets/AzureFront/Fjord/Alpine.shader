Shader "AzureFront/Alpine"
{
    Properties {
        [HideInInspector] _IslandSpan("Island span",Float)=0
        [NoScaleOffset] _Drainage("Drainage",2D)="gray"{}
        [NoScaleOffset] _Meadow("Meadow",2D)="gray"{}
        [NoScaleOffset] _Catchments("Catchments",2D)="gray"{}
        [NoScaleOffset] _Canopy("Canopy",2D)="gray"{}
        [NoScaleOffset] _Fracture("Fracture",2D)="gray"{}
        [NoScaleOffset] _Massif("Terrain normal, sky, horizon",2D)="gray"{}
        [NoScaleOffset] _Bedrock("Rock normal, sky, height",2D)="gray"{}
        [HideInInspector] _MainTex("Base",2D)="white"{}
        [HideInInspector] _BaseColor("Tint",Color)=(1,1,1,1)
        [HideInInspector] _Control("Control",2D)="white"{}
        [HideInInspector] _TerrainHolesTexture("Holes",2D)="white"{}
    }
    SubShader
    {
        Tags { "Queue"="Geometry-100" "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "DisableBatching"="True" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "FjordNoise.hlsl"
            #include "../Weather/Sky.hlsl"
            float _IslandSpan;
            float2 terrainUV(float2 p) { return p/(_IslandSpan>0 ? _IslandSpan : 81920)+.5; }
            TEXTURE2D(_Massif);
            SAMPLER(sampler_Massif);
            struct In { float3 p:POSITION; float2 morph:TEXCOORD0; };
            struct Out {float4 pos:SV_POSITION; float3 world:TEXCOORD0;};
            Out Vert(In i) {
                // All passes move to the parent surface before its index buffer takes over.
                float3 eye=GetCameraPositionWS()-TransformObjectToWorld(float3(0,0,0));
                float radius=_IslandSpan>0 ? _IslandSpan/100 : 2560;
                float3 delta=max(0,float3(abs(eye.x)-radius,eye.y-2400,abs(eye.z)-radius));
                float zoom=clamp(abs(UNITY_MATRIX_P._m11)*.57735,.7,2);
                float t=saturate((length(delta)/zoom/max(1,i.morph.y)-.74)/.26);
                i.p.y=lerp(i.p.y,i.morph.x,i.morph.y>0 ? t*t*(3-2*t) : 0);
                Out o;
                o.world=TransformObjectToWorld(i.p);
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }
        ENDHLSL
        Pass {
            Tags { "LightMode"="DepthOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Depth
            float Depth(Out i):SV_Target { return i.pos.z; }
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Normals
            half4 Normals(Out i):SV_Target {
                float2 s=SAMPLE_TEXTURE2D(_Massif,sampler_Massif,terrainUV(i.world.xz)).rg*2-1;
                return half4(normalize(float3(s.x,sqrt(max(.01,1-dot(s,s))),s.y)),0);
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
            TEXTURE2D(_Fracture);
            TEXTURE2D(_Canopy);
            TEXTURE2D(_Catchments);
            TEXTURE2D(_Meadow);
            TEXTURE2D(_Drainage);
            TEXTURE2D(_Bedrock);
            SAMPLER(sampler_Bedrock);

            // Blend projected normal offsets in world space before removing the normal component.
            // See Docs/Decisions/Alpine.md for packed channels and distance limits.
            void strata(Texture2D rockMap, float2 meanBA, float3 p, float3 w, float strength, inout float3 tilt, inout float2 surface) {
                float3 dx=ddx(p), dy=ddy(p);
                [branch] if (strength>0) {
                    float4 x=0,y=0,z=0;
                    [branch] if(w.x>0) x=SAMPLE_TEXTURE2D_GRAD(rockMap,sampler_Bedrock,p.zy,dx.zy,dy.zy);
                    [branch] if(w.y>0) y=SAMPLE_TEXTURE2D_GRAD(rockMap,sampler_Bedrock,p.xz,dx.xz,dy.xz);
                    [branch] if(w.z>0) z=SAMPLE_TEXTURE2D_GRAD(rockMap,sampler_Bedrock,p.xy,dx.xy,dy.xy);
                    float3 offset=float3(0,x.gr*2-1)*w.x + float3(y.r*2-1,0,y.g*2-1)*w.y
                                 + float3(z.rg*2-1,0)*w.z;
                    tilt+=offset*strength;
                    surface+=((x.ba*w.x+y.ba*w.y+z.ba*w.z)-meanBA)*strength;
                }
            }

            half4 Frag(Out i):SV_Target {
                float3 p=i.world;
                float dist=distance(_WorldSpaceCameraPos,p);
                float4 map=SAMPLE_TEXTURE2D(_Massif,sampler_Massif,terrainUV(p.xz));
                float4 land=_IslandSpan>0 ? float4(.5,.5,.5,0) : SAMPLE_TEXTURE2D(_Catchments,sampler_Massif,terrainUV(p.xz));
                float4 basin=_IslandSpan>0 ? float4(0,0,.5,0) : SAMPLE_TEXTURE2D(_Drainage,sampler_Massif,terrainUV(p.xz));
                float channel=basin.r*basin.a;
                float debris=basin.g*basin.a;
                float convex=(basin.b-.5)*basin.a;
                float ribs=land.b-.5;
                float2 slope=map.rg*2-1;
                float3 n=normalize(float3(slope.x,sqrt(max(.01,1-dot(slope,slope))),slope.y));
                float steep=1-n.y;
                float3 w=n*n;
                w=max(0,w*w-.014);
                w/=w.x+w.y+w.z;
                float broad=noise2(p.xz/1150);
                float bend=noise2(p.xz/370);
                float3 q=p + float3(bend*32,broad*74+bend*18,broad*57);
                // One broad projected layer survives beyond the triplanar range.
                float farWeight=smoothstep(1900,9000,dist);
                float2 farUV=(p.xz+float2(broad,bend)*127)/2350;
                float2 farX=ddx(farUV),farY=ddy(farUV);
                float4 facets=0;
                [branch] if (farWeight>0) facets=SAMPLE_TEXTURE2D_GRAD(_Bedrock,sampler_Bedrock,farUV,farX,farY);
                float3 tilt=float3(facets.r*2-1,0,facets.g*2-1)*farWeight;
                float2 surface=float2(1,.5)+(facets.ba-float2(.936,.505))*farWeight;
                float2 facetMean=float2(.936,.505);
                strata(_Bedrock,facetMean,q/1070,w,.76*(1-smoothstep(7400,18500,dist)),tilt,surface);
                strata(_Bedrock,facetMean,(q+float3(27,73,112))/256,w,.68*(1-smoothstep(500,2700,dist)),tilt,surface);
                float joints=smoothstep(.002,.063,steep)*(1-smoothstep(1800,10200,dist));
                strata(_Fracture,float2(.858,.606),q/362,w,.59*joints,tilt,surface);
                tilt.xz+=(land.rg-.5)*lerp(.24,1.15,smoothstep(.02,.2,steep));
                float relief=surface.y-.5;
                float hollow=1-map.b;
                float rise=clamp(relief,-.56,.56)+.24*(bend-.5)+.31*(broad-.5)+.62*ribs;
                rise+=.23*convex-.14*channel;
                float rock=smoothstep(.054,.164,steep+.13*rise+.043*debris);
                // Folded beds continue over cliffs. Drop the fine band before aliasing.
                float bed=(p.y+.072*p.x-.046*p.z+113*broad+19*bend)/94;
                float footprint=fwidth(bed);
                float strataTone=.13*sin(6.283185*bed)*(1-smoothstep(.16,.53,footprint))
                                +.07*sin(18.84956*bed+.73)*(1-smoothstep(.045,.17,footprint));
                strataTone*=smoothstep(.06,.32,steep);
                float alpine=smoothstep(745,1270,p.y+rise*270);
                if (_IslandSpan<=0) rock=max(rock,alpine);
                float exposure=steep+max(0,relief)*.36;
                float snow=smoothstep(1050,1140,p.y-1240*steep-290*rise+210*hollow);
                if (_IslandSpan>0) snow=0;
                snow*=1-smoothstep(.115,.36,exposure);
                float2 meadowUV=(p.xz+float2(bend,broad)*135)/1740;
                float2 tuftUV=float2(.8*p.x+.6*p.z,.8*p.z-.6*p.x)/283;
                float2 meadowX=ddx(meadowUV),meadowY=ddy(meadowUV);
                float2 tuftX=ddx(tuftUV),tuftY=ddy(tuftUV);
                float2 crownUV=p.xz/1280;
                float2 crownX=ddx(crownUV),crownY=ddy(crownUV);
                float4 meadow=.5,tufts=.5,crown=0;
                [branch] if (rock<1 || p.y<20) {
                    meadow=SAMPLE_TEXTURE2D_GRAD(_Meadow,sampler_Bedrock,meadowUV,meadowX,meadowY);
                    tufts=SAMPLE_TEXTURE2D_GRAD(_Meadow,sampler_Bedrock,tuftUV,tuftX,tuftY);
                }
                [branch] if (land.a>.01 && rock<1)
                    crown=SAMPLE_TEXTURE2D_GRAD(_Canopy,sampler_Bedrock,crownUV,crownX,crownY);
                float wet=saturate(.6*meadow.r+.32*tufts.r+.86*hollow-.45*ribs-.35*relief);
                float dry=saturate(.49*meadow.g+.28*tufts.g+.36*broad+.25*rise-.39*wet);
                wet=saturate(wet+.39*channel-.21*convex);
                dry=saturate(dry+.26*debris-.24*channel);
                float3 moss=lerp(float3(.072,.115,.049),float3(.263,.214,.105),smoothstep(.2,.8,dry));
                moss=lerp(moss,float3(.033,.073,.043),smoothstep(.49,.95,wet));
                moss*=.76+.34*tufts.b+.26*meadow.b-.24*meadow.a-.085*tufts.a;
                float stand=smoothstep(.09,.92,land.a+land.a*(1-land.a)*(.88*(tufts.g-.5)+.8*(meadow.r-.5)));
                float distant=smoothstep(170,970,dist);
                float3 floorTint=moss*float3(.33,.43,.43)+float3(.008,.015,.009);
                float3 crowns=float3(.024,.043,.028)+crown.r*float3(.061,.083,.05)+crown.g*float3(.035,.025,-.002);
                float treeMix=saturate(.24*crown.a+.65*crown.r+.86*crown.b);
                float3 woodland=lerp(floorTint, crowns, distant*treeMix);
                moss=lerp(moss,woodland,stand);
                float3 stone=lerp(float3(.049,.054,.061),float3(.38,.321,.254),saturate(.49+.84*rise));
                stone*=1+strataTone+.19*convex-.26*channel;
                stone=lerp(stone,float3(.245,.211,.17)*(.8+.34*relief+.21*broad),.49*debris);
                if (_IslandSpan>0) {
                    moss=lerp(moss,float3(.022,.082,.041)*(.77+.48*broad+.28*tufts.g),.64);
                    stone=lerp(stone,float3(.28,.29,.26)*(.76+.4*rise+strataTone),.65);
                }
                float3 col=lerp(moss,stone,rock);
                float shore=lerp(smoothstep(2,11+6*rise+3*tufts.g,p.y),1,smoothstep(.02,.18,steep));
                col=lerp(float3(.31,.237,.16)*(.72+.42*tufts.g+.29*rise),col,shore);
                col=lerp(col,float3(.84,.9,.98),snow);
                float rough=lerp(.49,1.14,rock)*(1-.66*snow);
                float3 litNormal=normalize(n+(tilt-n*dot(n,tilt))*rough);
                float sky=map.b*saturate(.96+(surface.x-1)*rough*2.2);
                sky*=1-.14*channel;
                float2 sunXZ=_AFSun.xz;
                float alignment=dot(sunXZ,float2(.788011,-.615661))/max(.001,length(sunXZ));
                float horizon=_AFSun.y-2*map.a*length(sunXZ);
                float visible=lerp(1,smoothstep(-.06,.06,horizon),smoothstep(.97,.999,alignment));
                float diffuse=saturate(dot(litNormal,_AFSun))*visible*cloudShadow(p)*nearShadow(p);
                diffuse*=1-.69*stand*(1-rock)*crown.a*(1-distant*treeMix)*smoothstep(.97,.999,alignment);
                col*=surfaceLight(sky,diffuse);
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
