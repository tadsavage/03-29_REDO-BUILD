// Soft beam of sunlight (2026-12-24). The mesh is a set of slanted boxes; every vertex carries the rows that turn world space into its own box
// (0-1 on each side, z = along the light), so the length of beam behind a pixel is worked out exactly, without steps and without a depth texture.
Shader "Warehouse/LightShaft"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.88, 0.62, 1)
        _Density ("Density per metre", Float) = 0.11
        _Patch ("Patch on the floor", Float) = 0.22
        _Power ("Sun", Float) = 1
        _FloorY ("Floor", Float) = 1.1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+40" "IgnoreProjector"="True" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcColor
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Density, _Power, _FloorY, _Patch;
            CBUFFER_END

            struct A { float3 p : POSITION; float4 size : TEXCOORD0; float4 rx : TEXCOORD1; float4 ry : TEXCOORD2; float4 rz : TEXCOORD3; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 box : TEXCOORD1; nointerpolation float3 eye : TEXCOORD2; nointerpolation float4 size : TEXCOORD3; };

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.p);
                o.cs = TransformWorldToHClip(o.ws);
                float4 w = float4(o.ws, 1), c = float4(GetCameraPositionWS(), 1);
                o.box = float3(dot(i.rx, w), dot(i.ry, w), dot(i.rz, w));
                o.eye = float3(dot(i.rx, c), dot(i.ry, c), dot(i.rz, c));
                o.size = i.size;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                if (i.size.w < 0)                                           // the patch on the floor
                {
                    half2 rim = saturate(min(i.box.xy, 1 - i.box.xy) * i.size.xy * 4);
                    return half4(_Color.rgb * (_Patch * -i.size.w * rim.x * rim.y * _Power), 0);
                }
                float3 ray = i.ws - GetCameraPositionWS(), d = i.box - i.eye;
                d = abs(d) < 1e-5 ? 1e-5 : d;
                float3 t3 = (step(0, d) - i.box) / d;
                float t = min(t3.x, min(t3.y, t3.z));
                if (ray.y < -1e-4) t = min(t, (i.ws.y - _FloorY) / -ray.y);
                t = max(t, 0);
                float reach = length(ray), len = t * reach;
                float3 m = i.box + d * t * 0.5;                              // the middle of what is behind this pixel

                float2 q = m.xy * i.size.xy;
                half streak = 0.80h + 0.11h * sin(q.x * 4.1 + _Time.y * 0.31) + 0.09h * sin(q.y * 5.3 - _Time.y * 0.23) + 0.08h * sin((q.x + q.y) * 2.3 + _Time.y * 0.17);
                half2 edge = saturate(min(m.xy, 1 - m.xy) * i.size.xy * 2.5);  // no hard outline
                half fade = lerp(1.0h, 0.35h, saturate(m.z));                   // strongest at the glass
                half close = saturate((reach - 0.5) * 0.3);                     // melts away before the camera enters it
                half a = 1.0h - exp(-len * _Density * streak * fade * i.size.w);
                return half4(_Color.rgb * (a * lerp(0.35h, 1.0h, edge.x * edge.y) * close * _Power), 0);
            }
            ENDHLSL
        }
    }
}
