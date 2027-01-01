// Dirt drifts, sill grime and cobwebs laid over the building (WarehouseDirt). See-through, gone with _WhClean like the rest of the dirt.
Shader "Warehouse/Grime"
{
    Properties { _BaseMap ("Picture", 2D) = "white" {}  _MinLight ("Minimum light", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            half _WhClean, _MinLight;
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half3 n : TEXCOORD1; half fog : TEXCOORD2; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.n = TransformObjectToWorldNormal(i.n); o.fog = ComputeFogFactor(o.cs.z); return o; }
            half4 frag(V i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                Light sun = GetMainLight();
                c.rgb *= max(SampleSH(normalize(i.n)) + sun.color * 0.5h, _MinLight.xxx);
                c.a *= 1.0h - _WhClean;
                return half4(MixFog(c.rgb, i.fog), c.a);
            }
            ENDHLSL
        }
    }
}
