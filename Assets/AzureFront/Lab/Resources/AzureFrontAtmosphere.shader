Shader "AzureFront/Atmosphere"
{
    SubShader
    {
        Tags { "Queue"="Transparent-200" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../../Weather/Sky.hlsl"

            float _AFSpacing;

            TEXTURE2D(_AFHalfCloud);
            float4 Vert(uint id:SV_VertexID):SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(id);
            }

            half4 Integrate(float2 uv)
            {
                float device=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    device=lerp(UNITY_NEAR_CLIP_VALUE,1,device);
                #endif
                float3 world=ComputeWorldSpacePosition(uv,device,UNITY_MATRIX_I_VP);
                float3 eye=_WorldSpaceCameraPos;
                float3 ray=normalize(world-eye);
                if(unity_OrthoParams.w>0)
                {
                    ray=-UNITY_MATRIX_V[2].xyz;
                    eye=world-dot(ray,world-eye)*ray;
                }
                float end=length(world-eye);
                bool sky=abs(device-UNITY_RAW_FAR_CLIP_VALUE)<.000001;
                if(sky && ray.y<0 && eye.y>0 && unity_OrthoParams.w==0) end=eye.y/max(-ray.y,.000001);
                float haze=sky && (ray.y>=0 || eye.y<=0) ? 0 : airOpacity(eye.y,ray.y,min(end,200000));
                float3 air=lerp(horizonTint(ray),float3(.172,.36,.57),smoothstep(0,.35,-ray.y)*.45);
                float above=saturate(eye.y*.00013);
                air=lerp(air,float3(.265,.49,.73),above*.59*smoothstep(0,.16,-ray.y));
                float4 background=float4(air*haze,haze);

                float bottom=_AFLayer.x;
                float height=_AFLayer.y;
                float dy=ray.y<0 ? min(ray.y,-.00001) : max(ray.y,.00001);
                float2 slab=(float2(bottom,bottom+height)-eye.y)/dy;
                float start=max(0,min(slab.x,slab.y));
                float stop=min(min(end,58000),max(slab.x,slab.y));
                if(start>=stop || _AFLayer.z<=0) return background;

                float sunward=saturate(dot(ray,_AFSun));
                float3 lit=_AFCloudLight*(1.27+.54*pow(sunward,12));
                float4 clouds=0;

                // Shared distance intervals keep neighbouring rays in phase.
                // See Docs/Decisions/Clouds.md for filtering and depth clipping.
                float nearest=max(0,max(bottom-eye.y,eye.y-bottom-height));
                float origin=nearest-1800;
                // Looking down from high altitude, rays cross a much shorter part of the layer.
                float spacing=_AFSpacing*lerp(1,.52,smoothstep(0,5000,eye.y-bottom-height));
                float ratio=1+spacing;
                float index=floor(log((start-origin)/1800)/log(ratio));
                float t=1800*exp(index*log(ratio));
                [loop]
                for(int n=0;n<180 && origin+t<stop;n++)
                {
                    float a=max(start,origin+t);
                    float stride=t*spacing;
                    t*=ratio;
                    float b=min(stop,origin+t);
                    float d=.5*(a+b);
                    float3 p=eye+ray*d;
                    float h=(p.y-bottom)/height;
                    float mip=clamp(log2(max(1,stride/205)),0,2.4);
                    float2 field=SAMPLE_TEXTURE3D_LOD(_AFBanks,sampler_AFBanks,float3(cloudUV(p.xz),h),mip).rg;
                    if(field.r<.006) continue;
                    float r=SAMPLE_TEXTURE3D_LOD(_AFDetail,sampler_AFDetail,p/1660,log2(max(1,stride/230))).r;
                    float erosion=(r-.55)*1.12;
                    if(stride<820)
                    {
                        float fine=SAMPLE_TEXTURE3D_LOD(_AFDetail,sampler_AFDetail,p/387,log2(max(1,stride/143))).r;
                        erosion+=(fine-.5)*.75*(1-smoothstep(280,820,stride));
                    }
                    float density=field.r+erosion*saturate(field.r*6);
                    float edge=smoothstep(0,.09,h)*(1-smoothstep(.88,1,h));
                    density=smoothstep(.16,.62,density)*edge*_AFLayer.z*(1-smoothstep(30000,58000,d));
                    float opacity=1-exp(-density*max(0,b-a)*.0054);
                    float3 tint=lerp(_AFCloudShade,lit,smoothstep(.23,.82,field.g-.34*erosion));
                    tint=lerp(tint,air,airOpacity(eye.y,ray.y,d)*.74);
                    clouds+=float4(tint,1)*(opacity*(1-clouds.a));
                    if(clouds.a>.998) break;
                }
                return clouds+background*(1-clouds.a);
            }

            half4 Reduced(float4 pos:SV_POSITION):SV_Target
            {
                return Integrate(pos.xy/ceil(_ScaledScreenParams.xy*.5));
            }
            half4 Full(float4 pos:SV_POSITION):SV_Target
            {
                return Integrate(GetNormalizedScreenSpaceUV(pos));
            }
            half4 ResolveCloud(float4 pos:SV_POSITION):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(pos);
                float2 size=ceil(_ScaledScreenParams.xy*.5);
                float2 address=uv*size-.5;
                float2 f=frac(address);
                float depth=SampleSceneDepth(uv);
                float total=0;
                float4 sum=0;
                [unroll] for(int i=0;i<4;i++)
                {
                    float2 offset=float2(i&1,i>>1);
                    float2 cell=clamp(floor(address)+offset,0,size-1);
                    float sampleDepth=SampleSceneDepth((cell+.5)/size);
                    float2 mixWeight=lerp(1-f,f,offset);
                    float dz=abs(depth-sampleDepth)/max(.000001,abs(depth-UNITY_RAW_FAR_CLIP_VALUE));
                    float weight=mixWeight.x*mixWeight.y*rcp(1+400*dz*dz);
                    sum+=LOAD_TEXTURE2D(_AFHalfCloud,int2(cell))*weight;
                    total+=weight;
                }
                // A thin foreground silhouette can be absent from every reduced sample.
                [branch] if(total<.02) return Integrate(uv);
                return sum/total;
            }
        ENDHLSL
        Pass
        {
            Blend Off
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex Vert
            #pragma fragment Reduced
            ENDHLSL
        }
        Pass
        {
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex Vert
            #pragma fragment ResolveCloud
            ENDHLSL
        }
        Pass
        {
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex Vert
            #pragma fragment Full
            ENDHLSL
        }
    }
}
