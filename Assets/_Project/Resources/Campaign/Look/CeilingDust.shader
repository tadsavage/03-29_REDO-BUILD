// Overhead warehouse ceiling dust motes shader (2027-01-01).
// Drifts softly in the rafters as subtle muted motes, and catches the sunlight brilliantly whenever
// a particle enters any placed skylight's expanding sunbeam cone.
Shader "Warehouse/CeilingDust"
{
    Properties
    {
        _BaseColor("Ambient Dust Color", Color) = (0.72, 0.70, 0.65, 1)
        _BeamColor("Sunlit Beam Color", Color) = (0.88, 0.94, 1.0, 1)
        _AmbientAlpha("Ambient Alpha", Range(0, 1)) = 0.22
        _BeamBoost("Skylight Capture Boost", Range(1, 6)) = 3.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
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
                half4 _BeamColor;
                half  _AmbientAlpha;
                half  _BeamBoost;
            CBUFFER_END

            // Uploaded by WarehouseCeiling: up to 16 active skylight openings (center.x, center.z, halfW, halfD)
            float4 _WhSkylights[16];
            int    _WhSkylightCount;
            float  _WhCeilDeckY;
            half   _WhClean;

            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; float3 ws : TEXCOORD1; half fog : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                o.ws = TransformObjectToWorld(i.p.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.uv = i.uv;
                o.c  = i.c;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                // Soft circular mote with gentle warm core
                float2 d = i.uv - 0.5;
                float r2 = dot(d, d) * 4.0;
                half disc = saturate(1.0 - r2);
                disc = disc * disc;
                if (disc < 0.01h) discard;

                // Measure whether this particle sits inside any skylight's expanding light cone (matches Skylight.Spread = 3)
                float depthBelow = max(0.0, _WhCeilDeckY - i.ws.y);
                float spread = lerp(1.0, 3.0, saturate(depthBelow / 8.0));
                float inBeam = 0.0;
                int count = min(_WhSkylightCount, 16);
                [loop]
                for (int k = 0; k < count; k++)
                {
                    float4 sk = _WhSkylights[k];
                    float2 hw = sk.zw * spread;
                    float2 dist = abs(i.ws.xz - sk.xy) / max(hw, float2(0.05, 0.05));
                    float box = max(dist.x, dist.y);
                    float hit = 1.0 - smoothstep(0.65, 1.05, box);
                    inBeam = max(inBeam, hit);
                }

                // Subtle reputation fade on heavy ambient dust while keeping skylight motes gently alive
                half dirtFactor = lerp(1.0h, 0.35h, saturate(_WhClean));
                half3 col = lerp(_BaseColor.rgb, _BeamColor.rgb * 1.45h, (half)inBeam);
                half alpha = disc * i.c.a * lerp(_AmbientAlpha * dirtFactor, min(0.95h, _AmbientAlpha * _BeamBoost), (half)inBeam);

                return half4(MixFog(col * i.c.rgb, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
