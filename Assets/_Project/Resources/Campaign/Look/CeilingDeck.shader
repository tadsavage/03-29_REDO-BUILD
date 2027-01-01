// Underside warehouse ceiling deck & structural steel shader (2027-01-01).
// Matches the Hanna-Barbera / illustrative gouache style of TugInside.png and stays softly lit
// from below so rafters, corrugated ribs, conduit, and skylight cutouts read clearly inside.
Shader "Warehouse/CeilingDeck"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor]   _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _MinLight("Minimum Indoor Fill", Range(0, 1)) = 0.48
        _Smoothness("Smoothness", Range(0, 1)) = 0.08
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _MinLight;
                half   _Smoothness;
            CBUFFER_END

            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; half4 c : COLOR; };

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.n  = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.cs.z);
                o.c = i.c;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb * i.c.rgb;
                half3 n = normalize(i.n);

                // Combine soft bounced interior fill with subtle directional contrast so rafters pop cleanly
                half3 sh = SampleSH(n);
                half3 fill = max(sh, _MinLight.xxx);
                half hemi = lerp(0.88h, 1.08h, saturate(n.y * 0.5h + 0.5h));
                half3 col = albedo * fill * hemi;

                // Subtle extra brightness from nearby additional lights (skylights / fixtures)
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint li = 0u; li < count; ++li)
                {
                    Light l = GetAdditionalLight(li, i.ws);
                    half ndl = saturate(dot(n, l.direction) * 0.5h + 0.5h);
                    col += albedo * l.color * (l.distanceAttenuation * l.shadowAttenuation * ndl * 0.35h);
                }
                #endif

                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
