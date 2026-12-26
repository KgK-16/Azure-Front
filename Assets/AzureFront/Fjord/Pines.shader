Shader "AzureFront/Pines"
{
    SubShader
    {
        Tags { "Queue"="Geometry-50" "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "../Weather/Sky.hlsl"
        TEXTURE2D(_Ground);
        TEXTURE2D(_Catchments);
        TEXTURE2D(_Massif);
        TEXTURE2D(_Pines);
        TEXTURE2D(_Stand);
        struct Out {float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 tint:TEXCOORD1; float4 uv:TEXCOORD2;};
        Out Vert(float3 slot:POSITION)
        {
            Out o=(Out)0;
            o.pos=float4(2,2,2,1);
            uint id=(uint)slot.y;
            float range=id>>6;
            if(_WorldSpaceCameraPos.y>range+900) return o;
            int2 block=int2(floor(_WorldSpaceCameraPos.xz/40)+slot.xz);
            int2 index=block & 31;
            float4 record=_Stand.Load(int3(index.x*16+int((id>>2)&15),index.y,0));
            float2 xz=40*(block+record.xy);
            float kind=floor(round(record.w*255)/16);
            float seed=frac(round(record.w*255)/16);
            float limit=range*(.78+.22*frac(record.x*21+record.y*17));
            float2 offset=xz-_WorldSpaceCameraPos.xz;
            if(dot(offset,offset)>limit*limit) return o;
            float2 uv=xz/81920+.5;
            float cover=SAMPLE_TEXTURE2D_LOD(_Catchments,sampler_LinearClamp,uv,0).a;
            if(cover<.13+.83*seed || any(abs(xz)>40940)) return o;
            // Terrain encodes normalized height in the lower half of an R16 texture.
            float h=SAMPLE_TEXTURE2D_LOD(_Ground,sampler_LinearClamp,(uv*4096+.5)/4097,0).r*10000-1000;
            float3 p=float3(xz.x,h,xz.y);
            float fade=1-smoothstep(.72,1,distance(p,_WorldSpaceCameraPos)/limit);
            if(fade<=0 || h<5) return o;
            float size=(8+16*record.z)*lerp(.56,1,fade);
            // Reject whole cards before sampling terrain and cloud shadows.
            float3 center=p+float3(0,size*.43-1,0);
            float4 bound=TransformWorldToHClip(center);
            float4x4 vp=GetWorldToHClipMatrix();
            float2 pad=.76*size*(float2(length(vp[0].xyz),length(vp[1].xyz))+length(vp[3].xyz));
            if(any(abs(bound.xy)>bound.w+pad)) return o;
            float2 corner=float2(id&1,(id>>1)&1);
            float3 eye=normalize(_WorldSpaceCameraPos-p+float3(0,0,.001));
            float3 right=normalize(float3(-eye.z,0,eye.x)+float3(.00001,0,0));
            float3 up=cross(right,eye);
            float top=smoothstep(.43,.88,eye.y);
            float horizon=SAMPLE_TEXTURE2D_LOD(_Massif,sampler_LinearClamp,uv,0).a;
            float alignment=dot(_AFSun.xz,float2(.788011,-.615661))/max(.001,length(_AFSun.xz));
            float sun=lerp(1,smoothstep(-.06,.06,_AFSun.y-2*horizon*length(_AFSun.xz)),smoothstep(.97,.999,alignment));
            float3 light=float3(.24,.32,.4)+.94*sun*_AFDirect*cloudShadow(p);
            o.tint=light*float3(.178,.198,.20)*(.73+.6*frac(seed*7+record.y));
            p=center+size*(.91*right*(corner.x-.5)+1.19*up*(corner.y-.5));
            o.pos=TransformWorldToHClip(p);
            o.world=p;
            float2 tile=float2(fmod(kind,8),1-floor(kind/8));
            o.uv=float4((tile+lerp(.009,.991,corner))*float2(.125,.25),top,fade);
            return o;
        }
        half3 crown(Out i)
        {
            float2 dx=ddx(i.uv.xy),dy=ddy(i.uv.xy);
            float4 side=0,top=0;
            [branch] if(i.uv.z<1) side=SAMPLE_TEXTURE2D_GRAD(_Pines,sampler_LinearClamp,i.uv.xy+float2(0,.5),dx,dy);
            [branch] if(i.uv.z>0) top=SAMPLE_TEXTURE2D_GRAD(_Pines,sampler_LinearClamp,i.uv.xy,dx,dy);
            float4 tree=lerp(side,top,i.uv.z);
            clip(tree.a-lerp(1.01,.34,sqrt(i.uv.w)));
            return tree.rgb;
        }
        ENDHLSL
        Pass {
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(Out i):SV_Target {crown(i); return 0;}
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Normals
            half4 Normals(Out i):SV_Target {crown(i); return half4(normalize(cross(ddy(i.world),ddx(i.world))),0);}
            ENDHLSL
        }
        Pass {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Out i):SV_Target {return half4(i.tint*crown(i),1);}
            ENDHLSL
        }
    }
}
