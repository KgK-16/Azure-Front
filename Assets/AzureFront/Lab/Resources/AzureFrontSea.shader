Shader "AzureFront/RangeWater"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(o.world);
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                float2 wind = float2(0.13,0.41)*_Time.y;
                float d = distance(_WorldSpaceCameraPos,i.world);
                float ripple = Noise((p + wind)*float2(0.08,0.67));
                float chop = Noise((p - wind)*float2(0.035,0.18));
                float swell = Noise(p*0.006);
                float3 base = lerp(float3(0.021,0.106,0.151),float3(0.049,0.212,0.245),swell);
                float crest = smoothstep(0.69,0.9,0.55*ripple+0.45*chop);
                base += ((ripple-0.5)*0.043+(chop-0.5)*0.055+crest*0.21) * (1-smoothstep(650,2200,d));
                float haze = 1-exp(-0.0000000625*d*d);
                return half4(lerp(base, float3(0.591,0.716,0.776), haze),1);
            }
            ENDHLSL
        }
    }
}
