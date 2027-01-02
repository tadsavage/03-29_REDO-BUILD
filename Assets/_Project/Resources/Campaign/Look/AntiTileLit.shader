// Universal URP Lit shader with stochastic hex-triangle anti-tiling, dual-scale golden-angle blending,
// domain warping, and macro tonal breakup (2026-12-31).
// Automatically applied to large placed & scene meshes with repeating textures by LargeMeshAntiTiler.
Shader "Warehouse/AntiTileLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor]   _BaseColor("Color", Color) = (1,1,1,1)
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1.0
        _Smoothness("Smoothness", Range(0, 1)) = 0.25
        _Metallic("Metallic", Range(0, 1)) = 0.0

        [Header(Anti Tiling)]
        _CellScale("Hex Cell Scale", Range(0.1, 4.0)) = 0.65
        _RotationStrength("Random Rotation (0=Aligned, 1=Full 360)", Range(0, 1)) = 1.0
        _ScaleJitter("Random Scale Jitter", Range(0, 0.35)) = 0.14
        _Contrast("Variance-Preserving Contrast", Range(1.0, 12.0)) = 5.5
        _WarpAmount("Domain Warp Strength", Range(0, 0.6)) = 0.22
        _MacroStrength("Macro Tonal Variation", Range(0, 1)) = 0.45
        _Pixelate("Pixelate UV Density (0=Off)", Float) = 0.0
        _DualScale("Dual Golden-Ratio Layer (0/1)", Float) = 1.0
        _UseBumpMap("Use Normal Map (0/1)", Float) = 0.0
        _WorldSpaceUV("World-Space Planar UV (0=Mesh UV, 1=World XZ)", Float) = 0.0
        _WorldUVScale("World UV Scale (tiles/meter)", Float) = 0.25
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _BumpScale;
            half   _Smoothness;
            half   _Metallic;
            float  _CellScale;
            float  _RotationStrength;
            float  _ScaleJitter;
            float  _Contrast;
            float  _WarpAmount;
            half   _MacroStrength;
            float  _Pixelate;
            half   _DualScale;
            half   _UseBumpMap;
            half   _WorldSpaceUV;
            float  _WorldUVScale;
        CBUFFER_END
        struct A
        {
            float4 p : POSITION;
            float3 n : NORMAL;
            float4 t : TANGENT;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AntiTile.hlsl"
            #include "Wetness.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            float _PresetGlossScale;

            struct V
            {
                float4 cs : SV_POSITION;
                float3 ws : TEXCOORD0;
                half3  n  : TEXCOORD1;
                half4  t  : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half   fog : TEXCOORD4;
            };

            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                VertexNormalInputs nrm = GetVertexNormalInputs(i.n, i.t);
                o.n = nrm.normalWS;
                o.t = half4(nrm.tangentWS, i.t.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half3 nWS = normalize(i.n);
                float2 uv = i.uv;
                if (_WorldSpaceUV > 0.5h)
                {
                    half3 an = abs(nWS);
                    float2 wp = an.y > 0.5h ? i.ws.xz : (an.x > 0.5h ? i.ws.zy : i.ws.xy);
                    uv = wp * _WorldUVScale;
                }
                if (_Pixelate > 0.5)
                    uv = (floor(uv * _Pixelate) + 0.5) / _Pixelate;

                half4 albedoSample = _DualScale > 0.5h
                    ? AT_SampleStochasticDual(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), uv, _CellScale, _RotationStrength, _ScaleJitter, _Contrast, _WarpAmount)
                    : AT_SampleStochasticHex(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), uv, _CellScale, _RotationStrength, _ScaleJitter, _Contrast, _WarpAmount);

                half3 macro = AT_MacroTint(i.ws.xz, _MacroStrength);
                half3 finalAlbedo = albedoSample.rgb * _BaseColor.rgb * macro;

                half3 normalTS = half3(0, 0, 1);
                if (_UseBumpMap > 0.5h)
                {
                    normalTS = AT_SampleStochasticHexNormal(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), uv, _BumpScale, _CellScale, _RotationStrength, _ScaleJitter, _Contrast, _WarpAmount);
                    half3 bitangent = i.t.w * cross(nWS, i.t.xyz);
                    nWS = normalize(normalTS.x * i.t.xyz + normalTS.y * bitangent + normalTS.z * nWS);
                }

                half glossScale = _PresetGlossScale > 0.001 ? _PresetGlossScale : 1.0;
                half wet = WhWetnessAt(i.ws);

                SurfaceData s = (SurfaceData)0;
                s.albedo = finalAlbedo * lerp(1.0h, 0.72h, wet);
                s.metallic = _Metallic;
                s.smoothness = lerp(_Smoothness * glossScale, 0.84h, wet);
                s.occlusion = 1.0h;
                s.alpha = 1.0h;
                s.normalTS = half3(0, 0, 1);

                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.cs;
                d.normalWS = nWS;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = i.fog;
                d.bakedGI = SampleSH(nWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1, 1, 1, 1);

                half4 c = UniversalFragmentPBR(d, s);
                #if defined(_SCREEN_SPACE_REFLECTION)
                // Puddles mirror the room. Real water only mirrors a few percent from above, too faint to read, so this is a game look.
                // Always the SHARP picture (roughness 0): URP's blurred copy came out one flat shade here (17.7, D3D11). Floors only, not wet walls.
                half pool = wet * saturate((d.normalWS.y - 0.7h) * 4);
                if (pool > 0.01h)
                {
                    half4 mirror = GetScreenSpaceReflection(d.normalizedScreenSpaceUV, i.ws, 0);
                    c.rgb = lerp(c.rgb, mirror.rgb * GetInvPreExposureMultiplier(), saturate(mirror.a * pool * WH_PUDDLE_MIRROR));
                }
                #endif
                return half4(MixFog(c.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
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
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float _PresetGlossScale;
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #include "Wetness.hlsl"
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; float3 ws : TEXCOORD1; };
            V vert(A i) { UNITY_SETUP_INSTANCE_ID(i); V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target
            {
                half smooth = 0;
                #if defined(_WRITE_SMOOTHNESS)
                smooth = lerp(_Smoothness * (_PresetGlossScale > 0.001 ? _PresetGlossScale : 1.0), 0.84h, WhWetnessAt(i.ws));   // screen space reflections read it here: keep it the same as ForwardLit
                #endif
                return half4(normalize(i.n), smooth);
            }
            ENDHLSL
        }
    }
}
