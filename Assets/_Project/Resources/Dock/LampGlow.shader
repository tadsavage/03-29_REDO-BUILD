// The soft halo round a lit dock lamp: a quad that faces the camera, added on top of the picture.
Shader "Warehouse/LampGlow"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (1, 0, 0, 1)
        _Pull("Pulled toward the camera (m)", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "RenderType" = "Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Pull;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 offset : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 centre = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                float size = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                centre -= normalize(centre) * _Pull;   // clear of the lamp box, still hidden by anything really in front
                centre.xy += input.positionOS.xy * size;
                o.positionCS = TransformWViewToHClip(centre);
                o.offset = input.positionOS.xy;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half glow = saturate(1 - length(input.offset));
                return half4(_Color.rgb * glow * glow, 0);
            }
            ENDHLSL
        }
    }
}
