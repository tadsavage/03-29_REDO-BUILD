// Glossy reflective wet floor sheen & animated concentric raindrop ripples under active fire sprinklers (2027-01-01).
Shader "Warehouse/WetFloorSheen"
{
    Properties
    {
        _Tint("Wet Reflection Tint", Color) = (0.72, 0.84, 0.94, 1)
        _RippleActive("1 = animate active spray ripples", Float) = 1
        _Wetness("Wetness (0..1)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half  _RippleActive;
                half  _Wetness;
            CBUFFER_END

            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; half fog : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float r = length(p);
                // Organic puddle silhouette
                float ang = atan2(p.y, p.x);
                float wob = sin(ang * 3.0 + i.ws.x * 0.23) * 0.08 + sin(ang * 5.0 - i.ws.z * 0.31) * 0.05;
                float edge = 1.0 - smoothstep(0.62, 1.0, r + wob);
                if (edge < 0.005) discard;

                // Animated concentric sprinkler impact ripples across the wet puddle
                float t = _Time.y;
                float ripple = 0.0;
                if (_RippleActive > 0.5h)
                {
                    float2 g1 = frac(i.ws.xz * 0.85) - 0.5;
                    float d1 = length(g1);
                    float p1 = frac(t * 1.45 + sin(floor(i.ws.x * 0.85) * 12.7 + floor(i.ws.z * 0.85) * 31.3));
                    ripple += smoothstep(0.06, 0.0, abs(d1 - p1 * 0.45)) * (1.0 - p1);

                    float2 g2 = frac(i.ws.xz * 1.35 + 0.37) - 0.5;
                    float d2 = length(g2);
                    float p2 = frac(t * 1.9 + sin(floor(i.ws.x * 1.35) * 19.1 + floor(i.ws.z * 1.35) * 7.9));
                    ripple += smoothstep(0.055, 0.0, abs(d2 - p2 * 0.42)) * (1.0 - p2);
                    ripple *= saturate(1.0 - r * 0.85) * 0.65;
                }

                // Grazing Fresnel wet sheen reflecting overhead warehouse light
                half3 vDir = GetWorldSpaceNormalizeViewDir(i.ws);
                half fresnel = pow(1.0h - saturate(vDir.y), 3.0h);
                half3 refl = lerp(half3(0.06h, 0.07h, 0.08h), _Tint.rgb * 0.85h, fresnel * 0.85h + 0.15h);
                refl += half3(0.45h, 0.52h, 0.58h) * (half)(ripple * 0.85);

                half alpha = (half)edge * _Wetness * (0.20h + fresnel * 0.38h + (half)ripple * 0.28h);
                return half4(MixFog(refl, i.fog), saturate(alpha));
            }
            ENDHLSL
        }
    }
}
