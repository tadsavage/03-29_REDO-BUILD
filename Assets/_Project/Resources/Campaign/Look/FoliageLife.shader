// Reputation-driven weathering & bloom for grass, trees, shrubs, plants, vines, and flowerbeds (WarehouseFoliage).
// Reads global _WhClean (0 = dead/withered "crack house yard", 0.35..0.75 = growing back in spots, 1 = lush & blooming)
// and global _WhWear (seamless organic noise, set by WarehouseGrime). Affects only foliage/flower pixels so trunks, soil,
// pots, and stone keep their own colours.
Shader "Warehouse/FoliageLife"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor]   _BaseColor ("Base Color", Color) = (1,1,1,1)
        _FoliageKind  ("0=Grass, 1=Tree/Shrub/Plant, 2=Flowerbed", Float) = 0
        _Smoothness   ("Smoothness", Range(0,1)) = 0.08
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _FoliageKind;
            half   _Smoothness;
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_WhWear);  SAMPLER(sampler_WhWear);
            half _WhClean;   // global: 0 = dead/withered, 1 = lush & thriving

            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };

            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.n  = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half3 AdjustSat(half3 c, half sat)
            {
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                return lerp(l.xxx, c, sat);
            }

            half4 frag(V i) : SV_Target
            {
                half clean = saturate(_WhClean);
                half3 own = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 n = normalize(i.n);

                // Seamless organic patchiness in world space (big patches + finer breakup)
                half patchBig = SAMPLE_TEXTURE2D(_WhWear, sampler_WhWear, i.ws.xz / 14.0).a;
                half patchMid = SAMPLE_TEXTURE2D(_WhWear, sampler_WhWear, (i.ws.xz + i.ws.y * 0.7) / 4.2).a;
                half patchFine = SAMPLE_TEXTURE2D(_WhWear, sampler_WhWear, (i.ws.xz + i.ws.y * 1.1) / 1.4).a;
                half patch = patchBig * 0.50h + patchMid * 0.35h + patchFine * 0.15h;

                half maxC = max(own.r, max(own.g, own.b));
                half minC = min(own.r, min(own.g, own.b));
                half chroma = maxC - minC;

                // Classify pixel: green leaf/grass vs. colourful flower petal vs. bark/soil/pot/rock
                half isGreen = smoothstep(0.015h, 0.06h, own.g - max(own.r * 0.94h, own.b * 1.02h)) * smoothstep(0.04h, 0.12h, chroma);
                half isFlower = step(1.5h, _FoliageKind) * (1.0h - isGreen)
                                * smoothstep(0.18h, 0.35h, chroma)
                                * (1.0h - smoothstep(0.12h, 0.25h, abs(own.r - own.g * 1.65h)) * step(own.b, own.g * 0.65h)); // skip plain dirt brown

                half3 deadGrass  = lerp(half3(0.24h, 0.18h, 0.10h), half3(0.38h, 0.30h, 0.16h), patchMid);
                half3 deadLeaf   = lerp(half3(0.19h, 0.14h, 0.08h), half3(0.33h, 0.25h, 0.13h), patchFine);
                half3 deadPetal  = half3(0.25h, 0.18h, 0.11h);

                half3 outCol = own;
                half outSmooth = _Smoothness;

                if (_FoliageKind < 0.5h)
                {
                    // ── Grass / lawns: dead brown dirt -> patchy olive/green spots -> lush glowing green ──
                    half regrow = smoothstep(patch - 0.16h, patch + 0.16h, clean * 1.15h - 0.05h);
                    half3 lush = AdjustSat(own * 1.14h, 1.24h) + half3(0.015h, 0.032h, 0.008h);
                    half3 thriving = lerp(own, lush, smoothstep(0.55h, 1.0h, clean));
                    outCol = lerp(deadGrass, thriving, regrow);
                    outSmooth = lerp(0.02h, 0.12h, regrow);
                }
                else if (_FoliageKind < 1.5h)
                {
                    // ── Trees / shrubs / plants / vines: withered twiggy brown w/ sparse dead leaves -> patchy regrowing -> lush green ──
                    // (No alpha discard: these are closed low-poly canopy shells, so clipping would punch holes into the sky.)
                    if (isGreen > 0.15h)
                    {
                        half cluster = patchMid * 0.62h + patchFine * 0.38h;
                        half deadBark = lerp(half3(0.16h, 0.12h, 0.08h), half3(0.28h, 0.21h, 0.13h), patchFine);
                        half sparseLeaf = step(0.68h, cluster);
                        half3 deadCanopy = lerp(deadBark, half3(0.32h, 0.26h, 0.13h), sparseLeaf * 0.85h);

                        half regrow = smoothstep(patch * 0.85h - 0.14h, patch * 0.85h + 0.16h, clean * 1.18h - 0.04h);
                        half3 lush = AdjustSat(own * 1.16h, 1.28h) + half3(0.012h, 0.038h, 0.010h);
                        half3 thriving = lerp(own, lush, smoothstep(0.55h, 1.0h, clean));
                        outCol = lerp(own, lerp(deadCanopy, thriving, regrow), isGreen);
                        outSmooth = lerp(_Smoothness, lerp(0.03h, 0.16h, regrow), isGreen);
                    }
                }
                else
                {
                    // ── Flowerbeds: withered brown & no blooms -> green stems -> vibrant blooming flowers ──
                    if (isGreen > 0.15h)
                    {
                        half regrow = smoothstep(patch - 0.15h, patch + 0.15h, clean * 1.2f - 0.02h);
                        half3 lushLeaf = AdjustSat(own * 1.15h, 1.25h) + half3(0.01h, 0.03h, 0.008h);
                        outCol = lerp(own, lerp(deadLeaf, lerp(own, lushLeaf, smoothstep(0.55h, 1.0h, clean)), regrow), isGreen);
                    }
                    else if (isFlower > 0.15h)
                    {
                        // Flowers stay withered/absent until reputation passes ~0.35, then bloom vividly
                        half bloom = smoothstep(0.32h, 0.88h, clean + (patchMid - 0.5h) * 0.22h);
                        half3 vibrant = AdjustSat(own * 1.18h, 1.32h);
                        outCol = lerp(deadPetal, vibrant, bloom);
                        outSmooth = lerp(0.04h, 0.22h, bloom);
                    }
                }

                SurfaceData s = (SurfaceData)0;
                s.albedo = outCol;
                s.smoothness = outSmooth;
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

                half4 c = UniversalFragmentPBR(d, s);
                return half4(MixFog(c.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 ws = TransformObjectToWorld(i.p.xyz), n = TransformObjectToWorldNormal(i.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - ws);
                #else
                float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.p.xyz); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(A i) { UNITY_SETUP_INSTANCE_ID(i); V o; o.cs = TransformObjectToHClip(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
