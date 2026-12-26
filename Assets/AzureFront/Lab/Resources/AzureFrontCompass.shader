Shader "AzureFront/Compass"
{
    Properties
    {
        _MainTex("HUD atlas", 2D) = "black" {}
        _Ink("HUD color", Color) = (0.55,1,0.35,0.9)
    }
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
            half4 _Ink;
            Out Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                Out o;
                o.pos = TransformObjectToHClip(p);
                o.uv = uv;
                return o;
            }
            half4 Frag(Out i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // Mirror digits on back faces so they read correctly from inside the ring.
                float2 uv=i.uv;
                if (uv.y < 12.0/17.0 && !IS_FRONT_VFACE(face,true,false)) uv.x=1-uv.x;
                half stroke = smoothstep(0.018,0.50,tex2D(_MainTex,uv).r);
                return half4(_Ink.rgb, _Ink.a * stroke);
            }
            ENDHLSL
        }
    }
}
