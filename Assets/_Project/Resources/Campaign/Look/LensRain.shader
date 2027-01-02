// Water running down the camera lens under the sprinklers (2027-01-01). Drawn by LensRain.cs over the whole screen:
// clear everywhere except inside a drop or its wet trail, where the picture behind is bent.
Shader "Warehouse/LensRain"
{
    Properties
    {
        _Amount("How wet the lens is", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+200" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Amount;
            CBUFFER_END

            float4 vert(float3 p : POSITION) : SV_POSITION { return float4(p.xy, 0.5, 1); }

            float3 Hash32(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yxz + 33.33);
                return frac((q.xxy + q.yzz) * q.zyx);
            }

            // A round drop: gives the slope of its surface (for bending and light) and how much of the pixel it covers
            void Drop(float2 d, float radius, float strength, inout float2 slope, inout float cover)
            {
                float2 n = d / radius;
                float r = length(n);
                float m = smoothstep(1.0, 0.75, r) * strength;
                if (m > cover) { cover = m; slope = n; }
            }

            // Drops sliding down in columns, each leaving a thin wet trail and beads behind it
            void Runners(float2 p, float width, float seed, float t, inout float2 slope, inout float cover)
            {
                float column = floor(p.x / width);
                float3 own = Hash32(float2(column, seed));
                float cycle = t * lerp(0.07, 0.16, own.x) + own.y * 7.0;    // 6 to 14 seconds a run
                float run = floor(cycle);
                float age = cycle - run;
                float3 h = Hash32(float2(column + seed * 13.1, fmod(run, 233.0) + 1.7));
                if (h.x > 0.65 * _Amount) return;                             // not every column, fewer on a drying lens

                float stutter = age + sin(age * (17.0 + h.y * 12.0)) * 0.014; // water sticks, then slips
                float headY = 1.08 - stutter * 1.3;
                float centre = (column + 0.3 + h.y * 0.4) * width;
                float wander = sin(p.y * 23.0 + h.z * 6.0) * width * 0.08 + sin(p.y * 61.0 + h.x * 20.0) * width * 0.03;
                float dx = p.x - centre - wander;
                float radius = width * lerp(0.09, 0.16, h.z);

                Drop(float2(dx, (p.y - headY) * 0.62), radius, 1.0, slope, cover);

                float above = p.y - headY;
                if (above > 0.0)
                {
                    float fade = saturate(1.0 - above / 0.6);
                    float trail = smoothstep(radius * 0.55, radius * 0.25, abs(dx)) * fade * 0.75;
                    if (trail > cover) { cover = trail; slope = float2(dx / (radius * 0.55), 0.0); }
                    float bead = radius * 2.1;
                    float cell = floor(p.y / bead);
                    float3 b = Hash32(float2(cell, column + seed + run));
                    Drop(float2(dx - (b.x - 0.5) * radius * 0.6, p.y - (cell + 0.5) * bead), radius * 0.45 * b.y, fade, slope, cover);
                }
            }

            // Small beads that sit on the glass a while and evaporate
            void Beads(float2 p, float cell, float t, inout float2 slope, inout float cover)
            {
                float2 id = floor(p / cell);
                float3 own = Hash32(id + 91.0);
                float life = t * lerp(0.08, 0.2, own.x) + own.y * 11.0;
                float3 h = Hash32(id + fmod(floor(life), 227.0) * float2(7.31, 3.17));
                if (h.z > 0.22 * _Amount) return;
                float2 centre = (id + 0.25 + h.xy * 0.5) * cell;
                float age = frac(life);
                float strength = smoothstep(0.0, 0.04, age) * (1.0 - smoothstep(0.55, 1.0, age));
                Drop(p - centre, cell * lerp(0.06, 0.15, own.z), strength * 0.85, slope, cover);
            }

            half4 frag(float4 cs : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(cs);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = float2(uv.x * aspect, uv.y);   // one unit = the screen's height
                float t = _Time.y;

                float2 slope = 0;
                float cover = 0;
                Beads(p, 0.075, t, slope, cover);
                Runners(p, 0.11, 3.0, t, slope, cover);
                Runners(p + float2(0.043, 0.0), 0.17, 29.0, t, slope, cover);
                if (cover < 0.01) discard;

                // A drop is a little lens: it shows the picture behind it upside down and squeezed
                float2 bent = uv - slope * float2(1.0 / aspect, 1.0) * 0.028;
                half3 col = SampleSceneColor(saturate(bent));
                float edge = saturate(dot(slope, slope));
                col *= 1.04h - 0.42h * (half)(edge * edge);                                   // brighter middle, dark rim
                float glint = saturate(1.0 - length(slope - float2(-0.35, 0.45)) * 2.6);
                col += half3(0.24h, 0.3h, 0.36h) * (half)(glint * glint);
                return half4(col, saturate(cover * saturate(_Amount * 2.0h)));
            }
            ENDHLSL
        }
    }
}
