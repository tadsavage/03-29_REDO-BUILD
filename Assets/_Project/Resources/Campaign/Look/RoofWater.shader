// Rainwater standing on an old roof (WarehouseDirt.Pools): murky brown, algae at the edges, a dull shine. Dries up inwards as _WhClean grows.
Shader "Warehouse/RoofWater"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-15" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half _WhClean;
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; half fog : TEXCOORD2; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.fog = ComputeFogFactor(o.cs.z); return o; }
            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.ws.xz;
                float n = noise(p * 2.3) * 0.6 + noise(p * 6.1 + 7) * 0.4;
                float e = i.uv.x + (n - 0.5) * 0.06 + _WhClean * 1.15;                  // 1 = the water's edge
                float water = saturate((1.0 - e) * 28.0);
                float deep = saturate((1.0 - e) * 2.2);
                half3 brown = lerp(half3(0.27, 0.20, 0.105), half3(0.12, 0.083, 0.038), deep) * (0.8 + 0.45 * n);

                // algae: a scum along the edge and rafts further in
                float scum = noise(p * 1.7 + 31) * 0.55 + noise(p * 5.3 + 3) * 0.3 + noise(p * 15.0) * 0.15;
                float green = saturate((scum - lerp(0.51, 0.64, deep)) * 9.0);
                half3 algae = lerp(half3(0.13, 0.20, 0.045), half3(0.30, 0.38, 0.09), noise(p * 11.0 + 5));

                // barely moving
                float2 q = p * 1.9 + _Time.y * float2(0.05, 0.035); const float d = 0.15;
                float h0 = noise(q);
                float3 nor = normalize(float3((h0 - noise(q + float2(d, 0))) * 0.35, 1, (h0 - noise(q + float2(0, d))) * 0.35));
                float3 view = normalize(GetWorldSpaceViewDir(i.ws));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 light = SampleSH(half3(0, 1, 0)) + sun.color * (0.55h * lerp(0.45h, 1.0h, sun.shadowAttenuation));
                half3 c = lerp(brown, algae, green * 0.85) * light;

                float3 r = reflect(-view, nor);
                float fresnel = 0.26 + 0.6 * pow(1.0 - saturate(dot(view, nor)), 3.0);
                half3 sky = GlossyEnvironmentReflection((half3)r, 0.12h, 1.0h);
                sky = lerp(sky, dot(sky, half3(0.3, 0.6, 0.1)), 0.75) * half3(1.12, 0.92, 0.62);     // dirty water gives the sky back brown
                c = lerp(c, sky, fresnel * (1.0 - 0.8 * green));
                c += sun.color * sun.shadowAttenuation * pow(saturate(dot(r, sun.direction)), 220.0) * 0.5 * (1.0 - green);

                // the wet, muddy rim outside the water
                float rim = saturate((1.12 - e) * 9.0) * (1.0 - water);
                half3 mud = half3(0.12, 0.085, 0.045) * light;
                float a = max(water * 0.95, rim * 0.6) * saturate((1.0 - _WhClean) * 5.0);
                return half4(MixFog(lerp(mud, c, water), i.fog), a);
            }
            ENDHLSL
        }
    }
}
