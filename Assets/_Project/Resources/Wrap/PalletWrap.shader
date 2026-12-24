// Clear stretch film round a pallet (2026-12-24). uv.x = how far round (0-1), uv.y = height in metres, uv2.x = height 0-1.
// _Grow: 0 = none, 1 = first lap done (low band), 2 = second lap done (high band). _Open: 0-1 = the film peels away from the cut line.
Shader "Warehouse/PalletWrap"
{
    Properties
    {
        _Film ("Film (R bump, G streaks)", 2D) = "gray" {}
        _Tint ("Tint", Color) = (0.86, 0.94, 1, 1)
        _Clear ("Alpha per layer", Range(0,0.5)) = 0.11
        _Grow ("Grow", Float) = 2.01
        _Start ("Start (turns)", Float) = 0
        _Dir ("Direction", Float) = 1
        _Open ("Open", Range(0,1)) = 0
        _CutAt ("Cut at (turns)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" "IgnoreProjector"="True" }
        Pass
        {
            Name "Film"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Film); SAMPLER(sampler_Film);
            CBUFFER_START(UnityPerMaterial)
                float4 _Film_ST; half4 _Tint; half _Clear; float _Grow, _Start, _Dir, _Open, _CutAt;
            CBUFFER_END

            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 h : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float3 uvh : TEXCOORD2; half fog : TEXCOORD3; };

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.uvh = float3(i.uv, i.h.x);
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half3 Shine(Light l, half3 n, half3 v, inout half gloss)
            {
                half3 c = l.color * (l.distanceAttenuation * l.shadowAttenuation);
                half s = pow(saturate(dot(n, normalize(l.direction + v))), 70.0h);
                gloss += s * saturate(max(c.r, max(c.g, c.b)));
                return c * (saturate(dot(n, l.direction)) * 0.8h);
            }

            half4 frag(V i) : SV_Target
            {
                float a = i.uvh.x, y = i.uvh.y, k = i.uvh.z;
                float turn = frac((a - _Start) * _Dir);
                // the film's edges wander a little, like a hand-held roll
                float wob = 0.02 * sin(a * 18.85) + 0.012 * sin(a * 43.98 + 1.3);
                half low = step(turn, _Grow) * step(k, 0.62 + wob);
                half high = step(1.0 + turn, _Grow) * step(0.38 + wob, k);
                half layers = low + high;
                float fromCut = abs(frac(a - _CutAt + 0.5) - 0.5) * 2.0;
                clip(min(layers - 0.5, fromCut - _Open));

                // two sizes of the same film: long pulled streaks and small creases
                float2 u = float2(a * 4.0, y);
                half4 f1 = SAMPLE_TEXTURE2D(_Film, sampler_Film, u * float2(0.5, 0.9) + float2(0, a));
                half4 f2 = SAMPLE_TEXTURE2D(_Film, sampler_Film, u * float2(1.0, 2.1) + float2(0.37, -a * 2.0));
                half bump = f1.r + f2.r - 1.0h;
                half streak = f1.g * 0.65h + f2.g * 0.35h;

                half3 v = SafeNormalize(GetCameraPositionWS() - i.ws);
                half3 n = normalize(i.n);
                half3 side = normalize(cross(half3(0, 1, 0), n) + 1e-4h);
                n = normalize(n + side * bump * 0.55h + half3(0, 1, 0) * (streak - 0.5h) * 0.35h);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.ws;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                half gloss = 0;
                half3 light = SampleSH(n);
                light += Shine(GetMainLight(TransformWorldToShadowCoord(i.ws)), n, v, gloss);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint d = 0; d < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); d++) light += Shine(GetAdditionalLight(d, i.ws), n, v, gloss);
                #endif
                LIGHT_LOOP_BEGIN(count)
                    light += Shine(GetAdditionalLight(lightIndex, i.ws), n, v, gloss);
                LIGHT_LOOP_END
                #endif

                half rim = pow(1.0h - saturate(dot(n, v)), 3.0h);
                // the overlapping edges of each band of film
                float band = frac(y / 0.34 + a);
                half edge = smoothstep(0.955, 0.985, band) * (1.0h - smoothstep(0.985, 1.0, band));
                half crease = smoothstep(0.10h, 0.42h, abs(bump));
                half pull = smoothstep(0.34h, 0.85h, streak);
                half al = saturate(_Clear * layers + pull * 0.34h + crease * 0.30h + rim * 0.40h + edge * 0.30h);
                half3 col = _Tint.rgb * max(light, 0.55h) * al * 1.25h + saturate(gloss) * 0.6h;
                col = MixFogColor(col, unity_FogColor.rgb * al, i.fog);
                return half4(col, saturate(al + gloss * 0.35h));
            }
            ENDHLSL
        }
    }
}
