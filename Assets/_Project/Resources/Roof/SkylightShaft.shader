Shader "Warehouse/SkylightShaft"
{
    Properties
    {
        _Color ("Tint", Color) = (1.0, 0.96, 0.86, 1.0)
        _Intensity ("Intensity", Range(0, 1)) = 0.14
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+50" "IgnoreProjector"="True" }
        Pass
        {
            Name "Shaft"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // uv.x runs 0..1 across each face; uv.y runs 0 (skylight top) to 1 (floor).
                half sideFade = sin(saturate(input.uv.x) * PI);
                sideFade = pow(saturate(sideFade), 0.75h);

                half topFade = smoothstep(0.0h, 0.08h, (half)input.uv.y);
                half bottomFade = pow(saturate(1.0h - (half)input.uv.y * 0.72h), 1.35h);

                // Subtle streaking for airy sunlight feel without needing a texture.
                half streak = 0.86h + 0.14h * sin((half)input.uv.x * 18.8495h + (half)input.uv.y * 2.5h);

                // Fade faces viewed edge-on to avoid sharp seam lines.
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half facing = pow(saturate(abs(dot(normalize(input.normalWS), viewDir))), 0.7h);

                half alpha = _Intensity * _Color.a * sideFade * topFade * bottomFade * streak * facing;
                half3 col = MixFog(_Color.rgb, input.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
