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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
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

            float3 Hash32(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yxz + 33.33);
                return frac((q.xxy + q.yzz) * q.zyx);
            }

            // Raindrop rings, one live per invisible cell. Every new drop gets its own spot and size, every cell
            // its own speed and start time, so no grid shows. Rings reach half a cell at most: 4 cells cover a pixel.
            float Rings(float2 pos, float cell, float seed, float t)
            {
                float2 g = pos / cell;
                float2 first = floor(g - 0.5);
                float sum = 0.0;
                for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                {
                    float2 c = first + float2(x, y) + seed;
                    float3 own = Hash32(c);
                    float tt = t * lerp(0.8, 2.3, own.x) + own.y * 19.0;
                    float drop = floor(tt);
                    float age = tt - drop;
                    float3 h = Hash32(c + fmod(drop, 289.0) * float2(17.31, 5.87));
                    float2 centre = first + float2(x, y) + h.xy;
                    float reach = lerp(0.14, 0.5, h.z);
                    float width = 0.045 / cell;   // 4.5 cm
                    float ring = smoothstep(width, 0.0, abs(length(g - centre) - age * reach));
                    sum += ring * (1.0 - age) * lerp(0.6, 1.0, own.z);
                }
                return sum;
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
                    float2 w = i.ws.xz;
                    float2 turned = float2(w.x * 0.799 - w.y * 0.601, w.x * 0.601 + w.y * 0.799);   // second layer off the first one's axes
                    ripple = Rings(w, 1.25, 0.0, t) + Rings(turned, 0.78, 41.0, t);
                    ripple *= saturate(1.0 - r * 0.85) * 0.65;
                }

                // Grazing Fresnel wet sheen reflecting overhead warehouse light
                half3 vDir = GetWorldSpaceNormalizeViewDir(i.ws);
                half fresnel = pow(1.0h - saturate(vDir.y), 3.0h);
                half3 refl = lerp(half3(0.06h, 0.07h, 0.08h), _Tint.rgb * 0.85h, fresnel * 0.85h + 0.15h);
                refl += half3(0.45h, 0.52h, 0.58h) * (half)(ripple * 0.85);

                half alpha = (half)edge * _Wetness * (0.20h + fresnel * 0.38h + (half)ripple * 0.28h);
                #if defined(_SCREEN_SPACE_REFLECTION)
                alpha *= 0.45h;   // the floor under it mirrors the room now: don't paint over that
                #endif
                return half4(MixFog(refl, i.fog), saturate(alpha));
            }
            ENDHLSL
        }
    }
}
