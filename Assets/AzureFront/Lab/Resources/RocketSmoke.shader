Shader "AzureFront/RocketSmoke"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../../Weather/Sky.hlsl"
            struct Out {float4 pos:SV_POSITION; float2 fade:TEXCOORD1; float3 uv:TEXCOORD0; half4 color:COLOR;};
            Out Vert(float3 p:POSITION,float4 corner:TEXCOORD0,half4 color:COLOR)
            {
                Out o;
                float3 view=mul((float3x3)UNITY_MATRIX_V,p-GetCameraPositionWS());
                // Signed radius keeps hot cores emissive in the same batch.
                float radius=abs(corner.z);
                o.fade=float2(-view.z,rcp(max(.1,radius*.65)));
                view.xy += corner.xy*radius;
                o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                o.uv=float3(corner.xy,corner.w);
                o.color=color;
                if(_AFHaze>0)
                {
                    if(corner.z>0) o.color.rgb*=surfaceLight(1,.52*cloudShadow(p));
                    float3 delta=p-GetCameraPositionWS();
                    float distanceToP=max(.01,length(delta));
                    float3 ray=delta/distanceToP;
                    float h=GetCameraPositionWS().y;
                    o.color.rgb=lerp(o.color.rgb,airTint(ray,h),airOpacity(h,ray.y,distanceToP));
                }
                o.color.a*=saturate(-view.z/4);
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                float2 q=i.uv.xy;
                float edge=dot(q,q)+.095*sin(q.x*8+i.uv.z)*cos(q.y*7-i.uv.z);
                float depth=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos));
                float sceneZ = unity_OrthoParams.w == 0 ? LinearEyeDepth(depth,_ZBufferParams) : LinearDepthToEyeDepth(depth);
                float separation=sceneZ-i.fade.x;
                return half4(i.color.rgb,i.color.a*saturate(separation*i.fade.y)*(1-smoothstep(.04,1,edge)));
            }
            ENDHLSL
        }
    }
}
