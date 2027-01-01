// Non-periodic stochastic anti-tiling & procedural surface breakup (2026-12-31).
// Combines:
//   1. Hash22/Hash24 (sin-free PCG-style hashes, stable at large world coordinates)
//   2. Simplex-triangle (hex) stochastic texture bombing with analytic mipmap derivatives
//   3. Deliot & Heitz (2019) variance-preserving blending to eliminate washed-out tile seams
//   4. Irrational-angle / golden-ratio dual-scale blending for ultra-large planes
//   5. Two-stage Inigo Quilez FBM domain warping & organic patch generation
#ifndef WH_ANTITILE_INCLUDED
#define WH_ANTITILE_INCLUDED

#define WH_TAU 6.28318530718
#define WH_GOLDEN_ANGLE 2.39996322973

// ---- Sin-free hashes (stable from -100,000 m to +100,000 m) ----
float2 AT_Hash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

float4 AT_Hash24(float2 p)
{
    float4 p4 = frac(float4(p.xyxy) * float4(0.1031, 0.1030, 0.0973, 0.1099));
    p4 += dot(p4, p4.wzxy + 33.33);
    return frac((p4.xxyz + p4.yzzw) * p4.zywx);
}

float AT_Hash21(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

// ---- Smooth value / gradient noise & aperiodic FBM ----
float AT_Noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0); // quintic C2 curve

    float a = AT_Hash21(i + float2(0.0, 0.0));
    float b = AT_Hash21(i + float2(1.0, 0.0));
    float c = AT_Hash21(i + float2(0.0, 1.0));
    float d = AT_Hash21(i + float2(1.0, 1.0));

    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float AT_Fbm(float2 p, int octaves)
{
    // Irrational orthogonal rotation prevents axis alignment between octaves
    const float2x2 rot = float2x2(0.80, 0.60, -0.60, 0.80);
    float v = 0.0;
    float amp = 0.5;
    float norm = 0.0;
    float freq = 1.0;

    [unroll(5)]
    for (int i = 0; i < 5; i++)
    {
        if (i >= octaves) break;
        v += amp * AT_Noise(p * freq);
        norm += amp;
        p = mul(rot, p) + float2(17.13, 31.71);
        freq *= 2.07; // non-power-of-two lacunarity breaks octave beat patterns
        amp *= 0.5;
    }
    return norm > 0.0 ? v / norm : 0.0;
}

// Two-stage domain warp: bends space smoothly so straight edges/grids vanish.
float AT_WarpedFbm(float2 p, float warpStrength, int octaves)
{
    float2 q = float2(
        AT_Fbm(p + float2(0.0, 0.0), 3),
        AT_Fbm(p + float2(5.2, 1.3), 3)
    );
    float2 r = float2(
        AT_Fbm(p + 2.6 * q + float2(1.7, 9.2), 2),
        AT_Fbm(p + 2.6 * q + float2(8.3, 2.8), 2)
    );
    return AT_Fbm(p + warpStrength * (r - 0.5), octaves);
}

// Cheap 2D Voronoi cellular noise (returns F1 distance) for subtle pebble / turf clumping
float AT_VoronoiF1(float2 p)
{
    float2 n = floor(p);
    float2 f = frac(p);
    float md = 8.0;

    [unroll]
    for (int j = -1; j <= 1; j++)
    {
        [unroll]
        for (int i = -1; i <= 1; i++)
        {
            float2 g = float2((float)i, (float)j);
            float2 o = AT_Hash22(n + g);
            float2 r = g + o - f;
            float d = dot(r, r);
            md = min(md, d);
        }
    }
    return sqrt(md);
}

// ---- Simplex-triangle lattice (hex tiling) ----
void AT_TriangleGrid(float2 uv, out float w1, out float w2, out float3 w, out int2 v1, out int2 v2, out int2 v3)
{
    // Skew Cartesian to equilateral simplex grid
    const float2x2 gridToSkewed = float2x2(1.0, 0.0, -0.57735027, 1.15470054);
    float2 skewed = mul(gridToSkewed, uv * 3.464101616); // 2 * sqrt(3)

    int2 baseId = (int2)floor(skewed);
    float2 fracS = frac(skewed);
    float3 temp = float3(fracS.x, fracS.y, 1.0 - fracS.x - fracS.y);

    if (temp.z > 0.0)
    {
        w = float3(temp.z, temp.y, temp.x);
        v1 = baseId;
        v2 = baseId + int2(0, 1);
        v3 = baseId + int2(1, 0);
    }
    else
    {
        w = float3(-temp.z, 1.0 - temp.y, 1.0 - temp.x);
        v1 = baseId + int2(1, 1);
        v2 = baseId + int2(1, 0);
        v3 = baseId + int2(0, 1);
    }
    w1 = w.x;
    w2 = w.y;
}

float2x2 AT_Rot2(float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2x2(c, -s, s, c);
}

// Per-vertex UV transform: random offset + random rotation + optional micro-scale jitter
void AT_CellTransform(
    int2 id,
    float2 uv,
    float2 dx,
    float2 dy,
    float rotStrength,
    float scaleJitter,
    out float2 outUV,
    out float2 outDX,
    out float2 outDY)
{
    float4 h = AT_Hash24((float2)id);
    float angle = (h.z - 0.5) * WH_TAU * rotStrength;
    float sc = 1.0 + (h.w - 0.5) * 2.0 * scaleJitter;
    float2x2 rot = AT_Rot2(angle) * sc;

    // Optional axis flip for extra combinatorial entropy
    float2 flip = float2(h.x > 0.5 ? -1.0 : 1.0, h.y > 0.5 ? -1.0 : 1.0);
    if (rotStrength < 0.01) flip = float2(1.0, 1.0);

    float2 p = uv - (float2)id * 0.28867513;
    outUV = mul(rot, p * flip) + h.xy * 11.31;
    outDX = mul(rot, dx * flip);
    outDY = mul(rot, dy * flip);
}

// Variance-preserving weight normalization (Deliot & Heitz 2019).
// Sharpens triangle blend exponent and normalizes L2 norm so contrast stays constant across seams.
float3 AT_VarianceWeights(float3 w, float contrast)
{
    float3 wc = pow(max(w, 1e-5), contrast);
    wc /= max(dot(wc, float3(1.0, 1.0, 1.0)), 1e-5);
    return wc;
}

// ---- Core stochastic hex-tiled texture sampler (with analytic mipmap gradients) ----
half4 AT_SampleStochasticHex(
    TEXTURE2D_PARAM(tex, samp),
    float2 uv,
    float cellScale,
    float rotStrength,
    float scaleJitter,
    float contrast,
    float warpAmount)
{
    float2 dx = ddx(uv);
    float2 dy = ddy(uv);

    // Optional domain warp strictly for cell lookup so triangle edges never look straight
    float2 warp = float2(0.0, 0.0);
    if (warpAmount > 0.001)
    {
        float2 wp = uv * cellScale;
        warp = (float2(AT_Fbm(wp * 0.75, 2), AT_Fbm(wp * 0.75 + float2(7.3, 4.1), 2)) - 0.5) * warpAmount;
    }

    float w1, w2;
    float3 w;
    int2 v1, v2, v3;
    AT_TriangleGrid((uv + warp) * cellScale, w1, w2, w, v1, v2, v3);
    float3 wc = AT_VarianceWeights(w, contrast);

    float2 uv1, dx1, dy1, uv2, dx2, dy2, uv3, dx3, dy3;
    AT_CellTransform(v1, uv, dx, dy, rotStrength, scaleJitter, uv1, dx1, dy1);
    AT_CellTransform(v2, uv, dx, dy, rotStrength, scaleJitter, uv2, dx2, dy2);
    AT_CellTransform(v3, uv, dx, dy, rotStrength, scaleJitter, uv3, dx3, dy3);

    half4 c1 = SAMPLE_TEXTURE2D_GRAD(tex, samp, uv1, dx1, dy1);
    half4 c2 = SAMPLE_TEXTURE2D_GRAD(tex, samp, uv2, dx2, dy2);
    half4 c3 = SAMPLE_TEXTURE2D_GRAD(tex, samp, uv3, dx3, dy3);

    return c1 * (half)wc.x + c2 * (half)wc.y + c3 * (half)wc.z;
}

// Normal-map variant: properly rotates sampled tangent-space XY normals back to base orientation!
half3 AT_SampleStochasticHexNormal(
    TEXTURE2D_PARAM(tex, samp),
    float2 uv,
    float bumpScale,
    float cellScale,
    float rotStrength,
    float scaleJitter,
    float contrast,
    float warpAmount)
{
    float2 dx = ddx(uv);
    float2 dy = ddy(uv);

    float2 warp = float2(0.0, 0.0);
    if (warpAmount > 0.001)
    {
        float2 wp = uv * cellScale;
        warp = (float2(AT_Fbm(wp * 0.75, 2), AT_Fbm(wp * 0.75 + float2(7.3, 4.1), 2)) - 0.5) * warpAmount;
    }

    float w1, w2;
    float3 w;
    int2 v1, v2, v3;
    AT_TriangleGrid((uv + warp) * cellScale, w1, w2, w, v1, v2, v3);
    float3 wc = AT_VarianceWeights(w, contrast);

    // Unpack & blend normal vectors rotated back by inverse cell angle
    float3 nAccum = float3(0.0, 0.0, 0.0);
    [unroll]
    for (int k = 0; k < 3; k++)
    {
        int2 id = (k == 0) ? v1 : ((k == 1) ? v2 : v3);
        float weight = (k == 0) ? wc.x : ((k == 1) ? wc.y : wc.z);
        float4 h = AT_Hash24((float2)id);
        float angle = (h.z - 0.5) * WH_TAU * rotStrength;
        float sc = 1.0 + (h.w - 0.5) * 2.0 * scaleJitter;
        float2 flip = (rotStrength < 0.01) ? float2(1.0, 1.0) : float2(h.x > 0.5 ? -1.0 : 1.0, h.y > 0.5 ? -1.0 : 1.0);

        float2x2 rot = AT_Rot2(angle) * sc;
        float2 p = uv - (float2)id * 0.28867513;
        float2 tuv = mul(rot, p * flip) + h.xy * 11.31;
        float2 tdx = mul(rot, dx * flip);
        float2 tdy = mul(rot, dy * flip);

        half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(tex, samp, tuv, tdx, tdy), bumpScale);
        float2x2 invRot = AT_Rot2(-angle);
        tn.xy = mul(invRot, tn.xy * flip);
        nAccum += tn * weight;
    }
    return normalize(nAccum);
}

// ---- Dual-scale golden-angle stochastic blend for huge planes (yards, lots, horizons) ----
half4 AT_SampleStochasticDual(
    TEXTURE2D_PARAM(tex, samp),
    float2 uv,
    float cellScale,
    float rotStrength,
    float scaleJitter,
    float contrast,
    float warpAmount)
{
    half4 nearCol = AT_SampleStochasticHex(TEXTURE2D_ARGS(tex, samp), uv, cellScale, rotStrength, scaleJitter, contrast, warpAmount);

    // Secondary layer rotated by golden angle and scaled by irrational ratio (1 / phi)
    float2x2 gRot = AT_Rot2(WH_GOLDEN_ANGLE);
    float2 farUV = mul(gRot, uv * 0.3718) + float2(13.7, 29.3);
    half4 farCol = AT_SampleStochasticHex(TEXTURE2D_ARGS(tex, samp), farUV, cellScale * 0.5, rotStrength, scaleJitter, contrast, warpAmount * 0.6);

    float mask = smoothstep(0.28, 0.72, AT_Fbm(uv * 0.085 + float2(3.1, 7.9), 3));
    return lerp(nearCol, farCol, (half)(mask * 0.42));
}

// ---- Pure procedural aperiodic organic ground/wear patches (zero repeating texture artifacts!) ----
// Quantizes world coordinates to crisp world-space pixels so breakup reads stylized/pixelated instead of airbrushed.
// Outputs:
//   x = macro patches (15..60 m scale)
//   y = medium clumps (3..10 m scale, domain-warped)
//   z = fine organic grain / pebbles (0.5..2 m scale)
//   w = combined natural patchiness (0..1)
half4 AT_OrganicGround(float2 worldXZ, float seedOffset, float pixelsPerMeter)
{
    float2 baseP = worldXZ + float2(seedOffset * 17.3, seedOffset * 29.1);
    float2 pMacro = pixelsPerMeter > 0.0 ? (floor(baseP * (pixelsPerMeter * 0.35)) + 0.5) / (pixelsPerMeter * 0.35) : baseP;
    float2 pMid   = pixelsPerMeter > 0.0 ? (floor(baseP * pixelsPerMeter) + 0.5) / pixelsPerMeter : baseP;
    float2 pFine  = pixelsPerMeter > 0.0 ? (floor(baseP * (pixelsPerMeter * 2.5)) + 0.5) / (pixelsPerMeter * 2.5) : baseP;

    float macro = AT_WarpedFbm(pMacro * 0.032, 2.2, 3);
    float mid   = AT_WarpedFbm(mul(AT_Rot2(WH_GOLDEN_ANGLE), pMid * 0.16) + float2(11.7, 5.3), 1.9, 3);
    float fine  = AT_Fbm(mul(AT_Rot2(1.07), pFine * 0.78) + float2(23.1, 17.9), 2);
    float speck = AT_Hash21(floor(baseP * max(pixelsPerMeter * 2.5, 1.0)) + float2(41.7, 13.3));
    float clod  = 1.0 - saturate(AT_VoronoiF1(pMid * 0.52 + mid * 1.3));

    float combined = saturate(macro * 0.36 + mid * 0.32 + fine * 0.16 + clod * 0.08 + speck * 0.08);
    return half4((half)macro, (half)mid, (half)(fine * 0.55 + speck * 0.45), (half)combined);
}

// Quantize a continuous 0..1 signal into crisp discrete palette steps (keeps full aperiodic distribution).
half AT_Posterize(half v, half steps)
{
    return floor(saturate(v) * steps) / max(steps - 1.0h, 1.0h);
}

// Subtle low-frequency tonal variation for huge surfaces (prevents flat/uniform expanses)
half3 AT_MacroTint(float2 worldXZ, half strength)
{
    float n1 = AT_WarpedFbm(worldXZ * 0.022 + float2(4.2, 8.7), 2.0, 3);
    float n2 = AT_Fbm(mul(AT_Rot2(WH_GOLDEN_ANGLE), worldXZ * 0.068) + float2(19.3, 2.1), 2);
    float brightness = 1.0 + ((n1 - 0.5) * 0.24 + (n2 - 0.5) * 0.12) * strength;
    // Slight warm-cool soil/weathering drift
    half3 shift = lerp(half3(0.95h, 0.96h, 1.03h), half3(1.04h, 1.00h, 0.93h), (half)n2);
    return lerp(half3(1.0h, 1.0h, 1.0h), shift, strength * 0.65h) * (half)brightness;
}

#endif
