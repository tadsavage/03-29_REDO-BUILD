// Flat colour that takes only part of the scene's fog, so a shape stays black against a bright, hazy doorway.
// Borrows URP Lit's shadow and depth passes: the truck still casts a shadow and sits correctly in depth of field.
Shader "ForkIt/TitleSilhouette"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.03, 0.008, 0.006, 1)
        _Haze ("Share of the fog", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Haze;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float fog : TEXCOORD0; };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 hazy = MixFog(_BaseColor.rgb, i.fog);
                return half4(lerp(_BaseColor.rgb, hazy, _Haze), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
