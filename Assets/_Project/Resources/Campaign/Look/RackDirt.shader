// Dust on horizontal tops, rusty/oily tar lip at the ground uprights, rust along 90-degree edges, and yellow staining on rack labels (WarehouseDirt.Racks).
// Drawn as a transparent overlay over each rack's own cached quad-UV mesh so shared palette materials stay untouched. Reputation fades it (_WhClean).
Shader "Warehouse/RackDirt"
{
    Properties
    {
        _IsLabel ("1 = rack label plate (yellow stain)", Float) = 0
        _DustStrength ("Top surface dust", Range(0, 1)) = 0.62
        _EdgeRustStrength ("90-deg edge rust", Range(0, 1)) = 0.85
        _BaseGrimeStrength ("Bottom upright tar/oil/rust", Range(0, 1)) = 0.96
        _LabelStainStrength ("Label yellow stain", Range(0, 1)) = 0.50
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Wear.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _IsLabel, _DustStrength, _EdgeRustStrength, _BaseGrimeStrength, _LabelStainStrength;
            CBUFFER_END
            half _WhClean;   // global: 0 = dirty, 1 = clean

            struct A
            {
                float4 p  : POSITION;
                float3 n  : NORMAL;
                float2 uv : TEXCOORD0;   // quad-local coords in metres (0..w, 0..h)
                float2 wh : TEXCOORD1;   // quad size in metres (w, h)
            };

            struct V
            {
                float4 cs  : SV_POSITION;
                float3 ws  : TEXCOORD0;
                half3  n   : TEXCOORD1;
                float2 uv  : TEXCOORD2;
                float2 wh  : TEXCOORD3;
                float3 at  : TEXCOORD4;
                float3 an  : TEXCOORD5;
                half   fog : TEXCOORD6;
            };

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.n  = TransformObjectToWorldNormal(i.n);
                o.uv = i.uv;
                o.wh = i.wh;
                WearSpace(i.p.xyz, i.n, o.at, o.an);
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half3 TriNoise(float3 at, half3 an, float scale)
            {
                half3 b = abs(an);
                float2 uv = b.y > 0.7h ? at.xz : b.x > b.z ? at.zy : at.xy;
                return SAMPLE_TEXTURE2D(_WhWear, sampler_WhWear, uv / scale).rga;
            }

            half4 frag(V i) : SV_Target
            {
                half dirt = 1.0h - saturate(_WhClean);
                if (dirt <= 0.004h) discard;

                half3 n = normalize(i.n);
                half3 wLarge = TriNoise(i.at, i.an, 1.8);
                half3 wSmall = TriNoise(i.at + float3(1.37, 0.71, 2.13), i.an, 0.45);
                half grain = wSmall.b;

                half edgeU = min(i.uv.x, max(0.0h, i.wh.x - i.uv.x));
                half edgeV = min(i.uv.y, max(0.0h, i.wh.y - i.uv.y));
                half edgeDist = min(edgeU, edgeV);

                half3 col = half3(0, 0, 0);
                half alpha = 0.0h;
                half smooth = 0.05h;

                if (_IsLabel > 0.5h)
                {
                    // Aged yellow staining across the white label plate, slightly heavier around edges & blotches
                    half minSide = max(0.01h, min(i.wh.x, i.wh.y));
                    half edgeMask = 1.0h - smoothstep(0.0h, minSide * 0.42h, edgeDist);
                    half blotch = smoothstep(0.26h, 0.76h, wSmall.b * 0.75h + wLarge.b * 0.35h);
                    half topStreak = saturate(1.0h - (i.wh.y - i.uv.y) / max(0.01h, i.wh.y * 0.65h)) * wSmall.b;

                    half3 yellowBase = half3(0.88h, 0.74h, 0.24h);
                    half3 edgeYellow = half3(0.68h, 0.52h, 0.14h);
                    col = lerp(yellowBase, edgeYellow, saturate(edgeMask * 0.50h + topStreak * 0.30h));
                    alpha = (0.14h + 0.26h * blotch + 0.22h * edgeMask + 0.12h * topStreak) * _LabelStainStrength * dirt;
                    smooth = 0.10h;
                }
                else
                {
                    // 1) Dusty gray on upward-facing horizontal surfaces
                    half upMask = smoothstep(0.65h, 0.90h, n.y);
                    half dustNoise = 0.55h + 0.45h * (wLarge.b * 0.6h + wSmall.b * 0.4h);
                    half dustEdgeBoost = 1.0h - smoothstep(0.0h, 0.08h, edgeDist);
                    half dustA = upMask * saturate(dustNoise * 0.72h + dustEdgeBoost * 0.28h) * _DustStrength;
                    half3 dustCol = lerp(half3(0.35h, 0.35h, 0.34h), half3(0.49h, 0.48h, 0.46h), grain);

                    col = dustCol;
                    alpha = dustA;
                    smooth = 0.03h;

                    // 2) Rust building up around the 90-degree edges / corners of the rack
                    half maxEdgeBand = min(0.048h, max(0.012h, min(i.wh.x, i.wh.y) * 0.36h));
                    half noiseBreak = wSmall.b * 0.65h + wLarge.b * 0.55h;
                    half edgeWidth = maxEdgeBand * (0.45h + 0.95h * noiseBreak);
                    half edgeMask = (1.0h - smoothstep(edgeWidth * 0.25h, edgeWidth, edgeDist));
                    // Clump rust organically along edges so it reads as real corrosion, not a flat outline
                    half rustClump = smoothstep(0.24h, 0.66h, noiseBreak);
                    half rustA = edgeMask * rustClump * _EdgeRustStrength;
                    half3 rustBright = half3(0.34h, 0.12h, 0.035h);
                    half3 rustDark   = half3(0.14h, 0.055h, 0.022h);
                    half3 rustCol    = lerp(rustDark, rustBright, saturate(wSmall.b * 1.1h));

                    col = lerp(col, rustCol, saturate(rustA / max(0.001h, max(alpha, rustA))));
                    alpha = max(alpha, rustA);
                    smooth = lerp(smooth, 0.08h, rustA);

                    // 3) Bottom of the uprights where the rack meets the ground (world y ~ 0):
                    //    thin dark oily/tar lip right at the floor + rusty oily stain creeping upward
                    half h = max(0.0h, i.ws.y);
                    half lipHeight = 0.040h + 0.038h * wSmall.b + 0.018h * wLarge.b;
                    half stainHeight = 0.12h + 0.18h * (wSmall.b * 0.65h + wLarge.b * 0.55h);
                    half onGround = 1.0h - smoothstep(0.28h, 0.34h, h);

                    if (onGround > 0.01h)
                    {
                        // Rusty oily stain creeping up from the base
                        half stainA = (1.0h - smoothstep(lipHeight * 0.7h, stainHeight, h)) * (0.55h + 0.45h * wSmall.b) * onGround * _BaseGrimeStrength;
                        half3 oilyRustCol = lerp(half3(0.095h, 0.048h, 0.022h), half3(0.26h, 0.095h, 0.028h), wSmall.b * 0.9h);
                        col = lerp(col, oilyRustCol, saturate(stainA));
                        alpha = max(alpha, stainA);
                        smooth = lerp(smooth, 0.28h, stainA);

                        // Thin dark tar/oil lip right around the base where metal meets floor
                        half tarLip = (1.0h - smoothstep(lipHeight * 0.48h, lipHeight, h)) * onGround * _BaseGrimeStrength;
                        half3 tarCol = lerp(half3(0.028h, 0.022h, 0.016h), half3(0.065h, 0.042h, 0.024h), grain);
                        col = lerp(col, tarCol, saturate(tarLip * 0.96h));
                        alpha = max(alpha, tarLip * 0.94h);
                        smooth = lerp(smooth, 0.55h, tarLip);
                    }

                    alpha *= dirt;
                }

                if (alpha <= 0.005h) discard;

                SurfaceData s = (SurfaceData)0;
                s.albedo = col;
                s.smoothness = smooth;
                s.occlusion = 1;
                s.alpha = 1;
                s.normalTS = half3(0, 0, 1);

                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.cs;
                d.normalWS = n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = i.fog;
                d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1, 1, 1, 1);

                return half4(MixFog(UniversalFragmentPBR(d, s).rgb, i.fog), saturate(alpha));
            }
            ENDHLSL
        }
    }
}
