Shader "AzureFront/Tracer"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Out {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
            Out Vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Out o;
                o.pos=TransformObjectToHClip(p);
                o.uv=uv;
                o.color=color;
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                if(i.uv.x>2) return i.color;
                float r=length(i.uv);
                float k=saturate(1-r);
                return half4(lerp(i.color.rgb,half3(1,1,0.84),pow(k,4)),i.color.a*k*(2-k));
            }
            ENDHLSL
        }
    }
}
