// Crisp translucent water spray streaks & mist shader for fire sprinklers (2027-01-01).
Shader "Warehouse/SprinklerWater"
{
    Properties
    {
        _BaseColor("Water Tint", Color) = (0.82, 0.92, 1.0, 1)
        _Brightness("Brightness", Range(0.5, 2.5)) = 1.25
        _TopY("Nothing is drawn above this height", Float) = 10000
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+15" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half  _Brightness;
                float _TopY;
            CBUFFER_END

            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; half fog : TEXCOORD1; float y : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(ws);
                o.uv = i.uv;
                o.y = ws.y;
                o.c  = i.c;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                clip(_TopY - i.y);
                float2 d = i.uv - 0.5;
                float r2 = dot(d, d) * 4.0;
                half a = saturate(1.0h - (half)r2);
                a = a * a * i.c.a * _BaseColor.a;
                if (a < 0.01h) discard;
                half3 col = _BaseColor.rgb * i.c.rgb * _Brightness;
                return half4(MixFog(col, i.fog), a);
            }
            ENDHLSL
        }
    }
}
