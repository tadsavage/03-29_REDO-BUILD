// The dirt of a worn machine or a thing on the roof, drawn once more over its own mesh (MachineGrime, WarehouseDirt.Fixtures). See-through where it is clean. _Worn 0 = none, 1 = about to break.
Shader "Warehouse/Wear"
{
    Properties { _Worn ("Worn", Range(0,1)) = 0  _Fades ("1 = goes with reputation", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Wear.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Worn, _Fades;
            CBUFFER_END
            half _WhClean;   // global
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float3 at : TEXCOORD2; float3 an : TEXCOORD3; half fog : TEXCOORD4; };
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n);
                WearSpace(i.p.xyz, i.n, o.at, o.an); o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 w = WearAt(i.at, i.an, _Worn * (1.0h - _Fades * _WhClean));
                half3 n = normalize(i.n);
                SurfaceData s = (SurfaceData)0;
                s.albedo = w.rgb; s.smoothness = 0.05h; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog; d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = half4(1, 1, 1, 1);
                return half4(MixFog(UniversalFragmentPBR(d, s).rgb, i.fog), w.a);
            }
            ENDHLSL
        }
    }
}
