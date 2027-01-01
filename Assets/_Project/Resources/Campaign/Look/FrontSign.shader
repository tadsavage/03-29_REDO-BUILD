// Weathered, faded dirty-brown painted lettering on the player's front warehouse wall (WarehouseFrontSign).
// Renders TextMeshPro SDF atlas (_MainTex) with world-space paint flaking, mottling and rain fade to match TugFront.png.
Shader "Warehouse/FrontSign"
{
    Properties
    {
        [MainTexture] _MainTex ("Font Atlas", 2D) = "white" {}
        _BaseColor ("Paint Color", Color) = (0.42, 0.27, 0.17, 1)
        _EdgeFadeColor ("Faded Dust Color", Color) = (0.50, 0.38, 0.27, 1)
        _Weathering ("Weathering Amount", Range(0, 1)) = 0.72
        _Opacity ("Base Opacity", Range(0, 1)) = 0.86
        _MinLight ("Minimum Light", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-15" "IgnoreProjector"="True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_WhWear);   SAMPLER(sampler_WhWear);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeFadeColor;
                half _Weathering;
                half _Opacity;
                half _MinLight;
            CBUFFER_END

            struct A
            {
                float4 p : POSITION;
                float3 n : NORMAL;
                half4 c : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct V
            {
                float4 cs : SV_POSITION;
                float3 ws : TEXCOORD0;
                half3 n : TEXCOORD1;
                half4 c : COLOR;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.c = i.c;
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                // Anti-aliased SDF glyph alpha from TMP atlas
                half dist = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                half aa = max(fwidth(dist) * 0.85h, 0.015h);
                half glyph = smoothstep(0.5h - aa, 0.5h + aa, dist);
                if (glyph < 0.01h) discard;

                // World-space planar coords along the wall face
                half3 n = normalize(i.n);
                float2 wp = abs(n.x) > abs(n.z) ? i.ws.zy : i.ws.xy;

                // Multi-scale flaking / fading matching TugFront.png
                half blotch = Noise2(wp * 0.55 + float2(3.7, 1.9));
                half midNoise = Noise2(wp * 2.4 + float2(11.3, 5.1));
                half fineChip = Noise2(wp * 11.5 + float2(7.2, 13.7));
                half speck = Noise2(wp * 28.0);
                half wearSample = SAMPLE_TEXTURE2D(_WhWear, sampler_WhWear, wp / 3.0).a;

                // Large soft fade patches + crisp paint chips eating into strokes
                half fadePatch = 1.0h - smoothstep(0.35h, 0.88h, blotch) * 0.58h * _Weathering;
                half chipMask = 1.0h - step(0.80h - 0.12h * _Weathering, fineChip * 0.65h + speck * 0.35h) * (0.72h * _Weathering);
                half streak = 1.0h - smoothstep(0.45h, 0.90h, Noise2(float2(wp.x * 1.9, wp.y * 0.25))) * 0.35h * _Weathering;
                half grimeChip = 1.0h - smoothstep(0.62h, 0.78h, wearSample) * 0.45h * _Weathering;

                half paintAlpha = glyph * _Opacity * i.c.a * fadePatch * chipMask * streak * grimeChip;
                paintAlpha = saturate(paintAlpha * 2.0h);   // twice as solid (Mr Savage, 2026-12-31)

                // Dirty warm-brown color variation (sun-bleached dusty edges + darker grime streaks)
                half tone = saturate(midNoise * 0.6h + blotch * 0.4h);
                half3 col = lerp(_BaseColor.rgb, _EdgeFadeColor.rgb, tone * 0.65h);
                col *= lerp(0.82h, 1.12h, saturate(1.0h - wearSample * 0.5h));

                // Subtle URP lighting so the sign sits naturally on the wall in sun and shadow
                Light sun = GetMainLight();
                half3 lit = max(SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * 0.75h, _MinLight.xxx);
                col *= lit;

                return half4(MixFog(col, i.fog), paintAlpha);
            }
            ENDHLSL
        }
    }
}
