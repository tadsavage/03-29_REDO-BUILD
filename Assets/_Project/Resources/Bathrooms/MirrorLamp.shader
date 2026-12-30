// The glowing tube of the lamp over a mirror: one bright colour, no lighting.
Shader "Warehouse/MirrorLamp"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (2, 1.8, 1.5, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag() : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
