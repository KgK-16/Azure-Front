Shader "AirFront/Compass"
{
    Properties { _MainTex("HUD atlas", 2D) = "black" {} }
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
            struct Out {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
            sampler2D _MainTex;
            Out Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                Out o;
                o.pos = TransformObjectToHClip(p);
                o.uv = uv;
                return o;
            }
            half4 Frag(Out i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // На обратной стороне только исправляем зеркальность цифр.
                float2 uv=i.uv;
                if (uv.y < 12.0/17.0 && !IS_FRONT_VFACE(face,true,false)) uv.x=1-uv.x;
                half2 mask=tex2D(_MainTex,uv).rg;
                half a = smoothstep(0.035,0.68,mask.g);
                half brightness = smoothstep(0.035,0.60,mask.r);
                return half4(lerp(half3(0.002,0.056,0.012),half3(0.30,1,0.025),brightness),a);
            }
            ENDHLSL
        }
    }
}
