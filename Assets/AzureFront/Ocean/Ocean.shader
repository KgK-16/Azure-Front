Shader "AzureFront/Sunrise Ocean"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "WaterDepth"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 DepthVertex(float3 p:POSITION):SV_POSITION { return TransformObjectToHClip(p); }
            float DepthFragment(float4 p:SV_POSITION):SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "WaterNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment NormalFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 DepthVertex(float3 p:POSITION):SV_POSITION { return TransformObjectToHClip(p); }
            half4 NormalFragment():SV_Target { return half4(0,1,0,0); }
            ENDHLSL
        }
        Pass
        {
            Name "Water"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Dawn.hlsl"
            struct Out {float4 pos:SV_POSITION; float3 delta:TEXCOORD0;};
            Out Vert(float3 p:POSITION)
            {
                Out o;
                float3 w=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(w);
                o.delta=w-_WorldSpaceCameraPos;
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                float pixel=max(length(ddx(i.delta.xz)),length(ddy(i.delta.xz)));
                return half4(dawnSea(_WorldSpaceCameraPos,normalize(i.delta),length(i.delta),pixel),1);
            }
            ENDHLSL
        }
    }
}
