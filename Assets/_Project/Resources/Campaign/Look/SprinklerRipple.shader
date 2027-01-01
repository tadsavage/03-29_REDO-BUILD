// Subtle expanding puddle ring spawned where individual raindrops hit the floor around the player (2027-01-01).
Shader "Warehouse/SprinklerRipple"
{
    Properties
    {
        _BaseColor("Ripple Color", Color) = (0.78, 0.90, 0.98, 1)
        _Progress("Progress (0..1)", Range(0, 1)) = 0
        _Alpha("Peak Alpha", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-5" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -3, -3
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half  _Progress;
                half  _Alpha;
            CBUFFER_END

            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(ws);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float d = length(p);
                float radius = lerp(0.14, 0.90, _Progress);
                float thick = lerp(0.11, 0.045, _Progress);
                float ring = 1.0 - smoothstep(0.0, thick, abs(d - radius));
                // Secondary fainter inner echo ring
                float r2 = radius * 0.62;
                float ring2 = (1.0 - smoothstep(0.0, thick * 0.8, abs(d - r2))) * 0.45 * smoothstep(0.15, 0.5, _Progress);
                half fade = (1.0h - _Progress) * (1.0h - _Progress * 0.4h);
                half a = saturate((half)(ring + ring2) * fade * _Alpha);
                if (a < 0.01h) discard;
                return half4(MixFog(_BaseColor.rgb, i.fog), a);
            }
            ENDHLSL
        }
    }
}
