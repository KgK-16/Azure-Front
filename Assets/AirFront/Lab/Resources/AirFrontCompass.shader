Shader "AirFront/Compass"
{
    Properties { _MainTex("Font", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct Out {float4 pos : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0;};
            sampler2D _MainTex;
            Out Vert(float3 p: POSITION, half4 col: COLOR, float2 uv: TEXCOORD0)
            {
                Out o;
                float2 xy = p.xy / _ScreenParams.xy * 2 - 1;
                o.pos = float4(xy.x,xy.y * _ProjectionParams.x,0.5,1);
                o.col = half4(SRGBToLinear(col.rgb),col.a);
                o.uv = uv;
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                half a = tex2D(_MainTex,i.uv).a;
                return half4(i.col.rgb, i.col.a * (i.uv.x < 0 ? 1 : a));
            }
            ENDHLSL
        }
    }
}
