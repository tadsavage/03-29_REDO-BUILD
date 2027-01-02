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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Wear.hlsl"
            #include "Wetness.hlsl"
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
                    if (abs(n.y) > 0.7h)
                    {
                        // Horizontal wall caps & skirting ledges: match the worn concrete/mold aesthetic instead of flat white
                        half dCap = AT_SampleStochasticDual(TEXTURE2D_ARGS(_Dirt, sampler_Dirt), ws.xz / max(_Size.z * 0.45, 1.0), 0.75, 1.0, 0.14, 5.0, 0.20).r;
                        half4 orgCap = AT_OrganicGround(ws.xz, 3.7, 3.0);
                        half3 capCol = v < 0.25
                            ? lerp(half3(0.20h, 0.20h, 0.185h), half3(0.30h, 0.295h, 0.27h), orgCap.y) * (0.72h + dCap * 0.55h)
                            : own * (0.58h + dCap * 0.65h) * AT_MacroTint(ws.xz, 0.45h);
                        // Subtle damp seam mold along low ledges
                        if (v < 0.25)
                        {
                            half ledgeMold = smoothstep(0.45h, 0.85h, orgCap.w) * 0.30h;
                            capCol = lerp(capCol, half3(0.032h, 0.035h, 0.026h), ledgeMold);
                        }
                        return capCol;
                    }
                    float at = abs(n.x) > abs(n.z) ? ws.z : ws.x;
                    float indoor = SAMPLE_TEXTURE2D_LOD(_WhIndoor, sampler_WhIndoor, (ws.xz + n.xz - _WhGrid.xy) * _WhGrid.zw, 0).r;   // a metre out from this face
                    if (indoor > 0.25 && indoor < 0.75)   // landed on a wall cell at a T-junction or corner: check the cells on either side
                    {
                        float2 perp = float2(-n.z, n.x) * 1.325;
                        float s1 = SAMPLE_TEXTURE2D_LOD(_WhIndoor, sampler_WhIndoor, (ws.xz + n.xz + perp - _WhGrid.xy) * _WhGrid.zw, 0).r;
                        float s2 = SAMPLE_TEXTURE2D_LOD(_WhIndoor, sampler_WhIndoor, (ws.xz + n.xz - perp - _WhGrid.xy) * _WhGrid.zw, 0).r;
                        indoor = (s1 > 0.75 || s2 > 0.75) ? 1.0 : 0.0;
                    }
                    if (indoor > 0.5)
                    {
                        half3 col = SAMPLE_TEXTURE2D(_Inside, sampler_Inside, float2(at / _Size.y, v)).rgb;
                        // True interior corners + visible ceiling line (deck sits at ~v=0.89 below the parapet top)
                        float2 perpC = float2(-n.z, n.x);
                        float2 pRoom = ws.xz + n.xz * 1.15 - _WhGrid.xy;
                        float cw1 = SAMPLE_TEXTURE2D_LOD(_WhIndoor, sampler_WhIndoor, (pRoom + perpC * 1.325) * _WhGrid.zw, 0).r;
                        float cw2 = SAMPLE_TEXTURE2D_LOD(_WhIndoor, sampler_WhIndoor, (pRoom - perpC * 1.325) * _WhGrid.zw, 0).r;
                        float nearCorner = max(step(0.25, cw1) * step(cw1, 0.75), step(0.25, cw2) * step(cw2, 0.75));
                        float ceilV = 0.89;
                        float topDist = saturate((ceilV - v) * 9.0);
                        float botDist = saturate(v * 8.0);
                        float edgeDist = min(topDist, botDist);
                        float nMold = AT_Fbm(float2(at * 1.15, ws.y * 1.15) + float2(7.3, 19.1), 3);
                        float stipple = AT_Hash21(floor(float2(at, ws.y) * 18.0));
                        // Crisp mid-century gouache watermark edge with subtle dry-brush stipple inside
                        float cornerMask = nearCorner * smoothstep(0.42, 0.56, nMold);
                        float seamMask = (1.0 - edgeDist) * smoothstep(0.46, 0.58, nMold);
                        float dryBrush = lerp(0.58, 1.0, stipple);
                        half moldAmt = saturate((cornerMask * 0.34 + seamMask * 0.24 * (0.55 + 0.45 * nearCorner)) * dryBrush);
                        half3 moldCol = half3(0.058h, 0.062h, 0.048h);
                        // Gentle shadow tucked right underneath the rafters at the wall-ceiling line
                        float ceilShade = lerp(0.80, 1.0, saturate((ceilV - v) * 10.5));
                        return lerp(col * (half)ceilShade, moldCol, moldAmt);
                    }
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
                half d = AT_SampleStochasticDual(TEXTURE2D_ARGS(_Dirt, sampler_Dirt), uv / _Size.z, 0.65, 1.0, 0.14, 5.5, 0.22).r;     // linear picture: 0.5 = unchanged
                half3 macro = AT_MacroTint(uv, 0.45h);
                half3 c = own * _Tint.rgb * (d * 2.0h) * macro;
                if (_Painted > 0.5h)
                {
                    half worn = AT_SampleStochasticHex(TEXTURE2D_ARGS(_WhWear, sampler_WhWear), uv / 2.7, 0.75, 1.0, 0.15, 5.5, 0.20).a;
                    c = lerp(c, half3(0.10h, 0.08h, 0.055h), smoothstep(0.5h, 0.62h, worn) * 0.6h);      // the paint is gone, or something was spilt
                    c = lerp(c, half3(0.13h, 0.095h, 0.055h), 0.2h + 0.3h * worn);                        // years of dust
                }
                return c;
            }

            half4 frag(V i) : SV_Target
            {
                half3 own = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb, n = normalize(i.n);
                half3 col = lerp(_Mode < 0.5h ? Wall(own, i.ws, n) : _Mode < 1.5h ? Ground(own, i.ws, n) : Worn(own * _Tint.rgb, i.at, i.an), _Mode > 1.5h ? own * _Tint.rgb : own, _WhClean);
                // Fire sprinkler wetness: darker damp albedo + glossy reflective sheen on floors, walls & doors in affected area
                half wet = WhWetnessAt(i.ws);
                col *= lerp(1.0h, 0.72h, wet);
                SurfaceData s = (SurfaceData)0;
                s.albedo = col;
                s.smoothness = lerp(_Smoothness, 0.84h, wet);
                s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog; d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentPBR(d, s);
                #if defined(_SCREEN_SPACE_REFLECTION)
                // Puddles mirror the room. Real water only mirrors a few percent from above, too faint to read, so this is a game look.
                // Always the SHARP picture (roughness 0): URP's blurred copy came out one flat shade here (17.7, D3D11). Floors only, not wet walls.
                half pool = wet * saturate((d.normalWS.y - 0.7h) * 4);
                if (pool > 0.01h)
                {
                    half4 mirror = GetScreenSpaceReflection(d.normalizedScreenSpaceUV, i.ws, 0);
                    c.rgb = lerp(c.rgb, mirror.rgb * GetInvPreExposureMultiplier(), saturate(mirror.a * pool * WH_PUDDLE_MIRROR));
                }
                #endif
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
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #include "Wetness.hlsl"
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; float3 ws : TEXCOORD1; };
            V vert(A i) { UNITY_SETUP_INSTANCE_ID(i); V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target
            {
                half smooth = 0;
                #if defined(_WRITE_SMOOTHNESS)
                smooth = lerp(_Smoothness, 0.84h, WhWetnessAt(i.ws));   // screen space reflections read it here: keep it the same as ForwardLit
                #endif
                return half4(normalize(i.n), smooth);
            }
            ENDHLSL
        }
    }
}
