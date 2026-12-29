// The old look of Uncle Tug's building (2026-12-27). One material a kind, no copies a piece.
// The player's own building wears it too while nobody knows the company: _WhClean (set by WarehouseGrime) fades it away with reputation.
// _Generic 1 = not Tug's building: outside or inside is asked of _WhIndoor, the squares under a roof.
// _Mode 0 = wall: painted by its place in the building (front / other sides / inside), height from the piece's own foot, so it sinks with the wall.
// _Mode 1 = ground: the piece keeps its own colours, a grey picture (128 = unchanged) makes them dirtier.
// _Mode 2 = door leaves, frames, rails: own colours with rust and grime on the piece itself (Wear.hlsl), so it moves along with a door.
Shader "Warehouse/TugOld"
{
    Properties
    {
        [MainTexture] _BaseMap ("Own colours", 2D) = "white" {}
        _Front ("Front", 2D) = "gray" {}
        _Side ("Other sides", 2D) = "gray" {}
        _Inside ("Inside", 2D) = "gray" {}
        _Dirt ("Dirt", 2D) = "gray" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Rect ("Wall middle lines (xmin, zmin, xmax, zmax)", Vector) = (0,0,1,1)
        _Size ("Metres: side, inside, dirt, wall height", Vector) = (16,8,12,9)
        _Mode ("0 wall, 1 ground, 2 door leaf or frame", Float) = 0
        _Foot ("How high this part's middle sits above the wall's foot", Float) = 0
        _Generic ("1 = not Tug's building", Float) = 0
        _Keyed ("Paint only the wall's own colours (doors)", Float) = 0
        _Painted ("1 = floor with lines on it: rubbed and dusty too", Float) = 0
        _Smoothness ("Smoothness", Range(0,1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _Rect, _Size; half4 _Tint; half _Mode, _Keyed, _Smoothness, _Generic, _Painted; float _Foot;
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Wear.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Front); SAMPLER(sampler_Front);
            TEXTURE2D(_Side); SAMPLER(sampler_Side);
            TEXTURE2D(_Inside); SAMPLER(sampler_Inside);
            TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt);
            TEXTURE2D(_WhIndoor); SAMPLER(sampler_WhIndoor);
            float4 _WhGrid; half _WhClean;   // global: grid origin x, z, one over its width and depth; 0 = as dirty as it gets
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; float3 at : TEXCOORD4; float3 an : TEXCOORD5; };

            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.fog = ComputeFogFactor(o.cs.z);
                if (_Mode > 1.5h) WearSpace(i.p.xyz, i.n, o.at, o.an); else { o.at = o.ws; o.an = o.n; }
                return o;
            }

            half3 Worn(half3 own, float3 at, half3 n) { half4 w = WearAt(at, n, 0.85h); return lerp(own, w.rgb, w.a); }

            half Near(half3 c, half3 k) { return step(max(abs(c.r - k.r), max(abs(c.g - k.g), abs(c.b - k.b))), 0.025h); }

            half3 Wall(half3 own, float3 ws, half3 n)
            {
                if (_Keyed > 0.5h)
                {
                    half3 g = LinearToSRGB(own);
                    half on = Near(g, half3(.882, .875, .851)) + Near(g, half3(.902, .898, .878)) + Near(g, half3(.949, .945, .937)) + Near(g, half3(.992, .996, 1)) + Near(g, half3(.243, .243, .243)) + Near(g, half3(.537, .702, .765)) + Near(g, half3(.418, .418, .418));   // the last one: the beam under the roof
                    if (on < 0.5h) return Worn(own, ws, n);
                }
                float v = saturate((ws.y - UNITY_MATRIX_M._m13 + _Foot) / _Size.w) * 0.998 + 0.001;
                if (_Generic > 0.5h)
                {
                    if (abs(n.y) > 0.7h) return own;                                  // the top of a wall
                    float at = abs(n.x) > abs(n.z) ? ws.z : ws.x;
                    float indoor = SAMPLE_TEXTURE2D_LOD(_WhIndoor, sampler_WhIndoor, (ws.xz + n.xz - _WhGrid.xy) * _WhGrid.zw, 0).r;   // a metre out from this face
                    if (indoor > 0.25 && indoor < 0.75)   // landed on a wall cell at a T-junction or corner: check the cells on either side
                    {
                        float2 perp = float2(-n.z, n.x) * 1.325;
                        float s1 = SAMPLE_TEXTURE2D_LOD(_WhIndoor, sampler_WhIndoor, (ws.xz + n.xz + perp - _WhGrid.xy) * _WhGrid.zw, 0).r;
                        float s2 = SAMPLE_TEXTURE2D_LOD(_WhIndoor, sampler_WhIndoor, (ws.xz + n.xz - perp - _WhGrid.xy) * _WhGrid.zw, 0).r;
                        indoor = (s1 > 0.75 || s2 > 0.75) ? 1.0 : 0.0;
                    }
                    if (indoor > 0.5) return SAMPLE_TEXTURE2D(_Inside, sampler_Inside, float2(at / _Size.y, v)).rgb;
                    return SAMPLE_TEXTURE2D(_Side, sampler_Side, float2(at / _Size.x, v)).rgb;
                }
                bool front = ws.z < _Rect.y && n.z < 0.5h, back = ws.z > _Rect.w, side = ws.x < _Rect.x || ws.x > _Rect.z;
                float2 q = min(abs(ws.xz - _Rect.xy), abs(ws.xz - _Rect.zw));
                float along = q.y < q.x ? ws.x : ws.z;                              // which wall this is, not which way the face looks
                // the sign is on the outside only: a face that looks into the building would show it backwards
                if (front && !side) return SAMPLE_TEXTURE2D(_Front, sampler_Front, float2((ws.x - _Rect.x + 0.6625) / (_Rect.z - _Rect.x + 1.325), v)).rgb;
                if (front || back || side) return SAMPLE_TEXTURE2D(_Side, sampler_Side, float2(along / _Size.x, v)).rgb;
                return SAMPLE_TEXTURE2D(_Inside, sampler_Inside, float2(along / _Size.y, v)).rgb;
            }

            half3 Ground(half3 own, float3 ws, half3 n)
            {
                float2 uv = abs(n.y) > 0.5h ? ws.xz : abs(n.x) > 0.5h ? ws.zy : ws.xy;
                half d = SAMPLE_TEXTURE2D(_Dirt, sampler_Dirt, uv / _Size.z).r;     // linear picture: 0.5 = unchanged
                half3 c = own * _Tint.rgb * (d * 2.0h);
                if (_Painted > 0.5h)
                {
                    half worn = SAMPLE_TEXTURE2D(_WhWear, sampler_WhWear, uv / 2.7).a;
                    c = lerp(c, half3(0.10h, 0.08h, 0.055h), smoothstep(0.5h, 0.62h, worn) * 0.6h);      // the paint is gone, or something was spilt
                    c = lerp(c, half3(0.13h, 0.095h, 0.055h), 0.2h + 0.3h * worn);                        // years of dust
                }
                return c;
            }

            half4 frag(V i) : SV_Target
            {
                half3 own = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb, n = normalize(i.n);
                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(_Mode < 0.5h ? Wall(own, i.ws, n) : _Mode < 1.5h ? Ground(own, i.ws, n) : Worn(own * _Tint.rgb, i.at, i.an), _Mode > 1.5h ? own * _Tint.rgb : own, _WhClean);
                s.smoothness = _Smoothness; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog; d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentPBR(d, s);
                return half4(MixFog(c.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 ws = TransformObjectToWorld(i.p.xyz), n = TransformObjectToWorldNormal(i.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - ws);
                #else
                float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.p.xyz); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(A i) { UNITY_SETUP_INSTANCE_ID(i); V o; o.cs = TransformObjectToHClip(i.p.xyz); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
