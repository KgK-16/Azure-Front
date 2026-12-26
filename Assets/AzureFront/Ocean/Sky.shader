Shader "AzureFront/Dawn"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            Name "Sky"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Dawn.hlsl"
            struct Out {float4 pos:SV_POSITION; float3 v:TEXCOORD0;};
            Out Vert(float3 p:POSITION)
            {
                Out o;
                o.pos=TransformObjectToHClip(p);
                o.v=p;
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                float3 v=normalize(i.v);
                // Beyond the four corners continue to the horizon in the sky, without another mesh.
                float d=max(.01,_WorldSpaceCameraPos.y)/max(-v.y,.000001);
                float2 delta=v.xz*d;
                float pixel=max(length(ddx(delta)),length(ddy(delta)));
                if(v.y<0 && _WorldSpaceCameraPos.y>0)
                {
                    if(d>180000) return half4(horizonTint(v),1);
                    return half4(dawnSea(_WorldSpaceCameraPos,v,d,pixel),1);
                }
                return half4(dawnSky(v),1);
            }
            ENDHLSL
        }
    }
}
