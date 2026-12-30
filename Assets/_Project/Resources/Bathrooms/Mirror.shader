// The picture in a mirror (2026-12-29), unlit: the light is already in it. _Grime = the spotted, cloudy glass of a dingy bathroom.
Shader "Warehouse/Mirror"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Grime ("Grime", Range(0,1)) = 0
        _Undo ("Root taken (set by the game)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Grime;
                float _Undo;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1, 0)), f.x), lerp(Hash(c + float2(0, 1)), Hash(c + 1), f.x), f.y);
            }

            half4 frag(V i) : SV_Target
            {
                half3 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb * _Tint.rgb;
                if (_Grime > 0)
                {
                    float2 edge = abs(i.uv - 0.5) * 2;
                    float cloud = Noise(i.uv * 5) * 0.6 + Noise(i.uv * 17) * 0.4;
                    float dirt = saturate((max(edge.x, edge.y) - 0.55) * 1.6 + (cloud - 0.5) * 1.2);
                    float spots = smoothstep(0.78, 0.86, Noise(i.uv * 46));
                    col = lerp(col, half3(0.13, 0.12, 0.08), saturate(dirt * 0.75 + spots * 0.55) * _Grime);
                }
                return half4(pow(max(col, 0), _Undo), 1);
            }
            ENDHLSL
        }
    }
}
