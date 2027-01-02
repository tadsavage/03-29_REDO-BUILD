// Animated sprinkler umbrella rain-stream shader (2027-01-01).
// Bright frothy white right at the brass deflector nozzle, fanning out into crisp translucent cyan-blue
// rain streaks that progressively fade out as they get closer to the ground.
Shader "Warehouse/SprinklerStream"
{
    Properties
    {
        _TopColor("Nozzle Foam Color", Color) = (0.66, 0.78, 0.90, 1)
        _MidColor("Stream Color", Color) = (0.20, 0.46, 0.66, 1)
        _Intensity("Stream Opacity", Range(0, 1)) = 0.52
        _Speed("Scroll Speed", Float) = 3.2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+16" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _MidColor;
                half  _Intensity;
                float _Speed;
            CBUFFER_END

            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; half4 c : COLOR; half fog : TEXCOORD2; };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.uv = i.uv; // uv.x = around cone / across ribbon, uv.y = 1 at nozzle, 0 at floor
                o.c  = i.c;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float v = saturate(i.uv.y); // 1 = top (nozzle), 0 = bottom (ground)

                // Fast downward-scrolling layered rain-streak columns
                float col1 = floor(i.uv.x * 26.0);
                float off1 = Hash21(float2(col1, 1.7));
                float seg1 = frac((1.0 - v) * 3.8 - t * (0.95 + off1 * 0.45) + off1 * 6.0);
                float x1   = abs(frac(i.uv.x * 26.0) - 0.5);
                float str1 = smoothstep(0.42, 0.08, x1) * smoothstep(0.0, 0.12, seg1) * smoothstep(0.95, 0.45, seg1);

                float col2 = floor(i.uv.x * 46.0 + 7.3);
                float off2 = Hash21(float2(col2, 9.1));
                float seg2 = frac((1.0 - v) * 5.6 - t * (1.25 + off2 * 0.55) + off2 * 11.0);
                float x2   = abs(frac(i.uv.x * 46.0 + 7.3) - 0.5);
                float str2 = smoothstep(0.40, 0.06, x2) * smoothstep(0.0, 0.10, seg2) * smoothstep(0.92, 0.40, seg2);

                // Solid-ish bright frothy burst right at the brass deflector nozzle (v > 0.78)
                half nozzleBurst = smoothstep(0.72h, 0.98h, (half)v);

                // Progressive fade: dense/crisp near ceiling, steadily more translucent toward the ground
                half heightFade = pow((half)v, 1.35h) * smoothstep(0.0h, 0.09h, (half)v);

                // Combine discrete rain streaks with subtle translucent mist body
                half streaks = saturate((half)(str1 * 0.95 + str2 * 0.70));
                half alpha = saturate((streaks * 0.85h + 0.14h + nozzleBurst * 0.65h) * heightFade * _Intensity * i.c.a);
                if (alpha < 0.01h) discard;

                half3 col = lerp(_MidColor.rgb, _TopColor.rgb, saturate(nozzleBurst * 0.92h + streaks * 0.25h));
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
