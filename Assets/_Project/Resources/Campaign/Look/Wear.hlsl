// Rust and grime that grow with one number (2026-12-28). Shared by TugOld (doors, frames) and Wear (machines). Picture: TugWear.png, 3 m;
// its alpha says how early a spot shows. A global texture (WarehouseGrime sets it), so no material has to carry it.
// Uses hex-triangle stochastic sampling (AntiTile.hlsl) so grime never shows a repeating grid on large surfaces.
#ifndef WH_WEAR_INCLUDED
#define WH_WEAR_INCLUDED
#include "AntiTile.hlsl"
TEXTURE2D(_WhWear); SAMPLER(sampler_WhWear);

// Metres on the piece itself, so the dirt moves along with a door leaf or a machine.
void WearSpace(float3 p, float3 n, out float3 at, out float3 nrm)
{
    float4x4 m = UNITY_MATRIX_M;
    float3 size = max(float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22)), 1e-4);
    float3 up = normalize(mul(float3(0, 1, 0), (float3x3)m) / size), any = abs(up.x) > 0.7 ? float3(0, 1, 0) : float3(1, 0, 0);
    float3 right = normalize(cross(any, up)), ahead = cross(up, right);
    float3 q = p * size, k = normalize(n / size);
    at = float3(dot(q, right), dot(q, up), dot(q, ahead)); nrm = float3(dot(k, right), dot(k, up), dot(k, ahead));   // y is up now
}

// rgb = colour of the dirt, a = how much of it covers the piece
half4 WearAt(float3 at, half3 n, half amount)
{
    half3 b = abs(n);
    float2 uv = b.y > 0.7h ? at.xz : b.x > b.z ? at.zy : at.xy;
    half4 w = AT_SampleStochasticHex(TEXTURE2D_ARGS(_WhWear, sampler_WhWear), uv / 3.0, 0.75, 0.35, 0.12, 2.8, 0.18);
    half edge = lerp(1.05h, 0.42h, amount);
    half spot = smoothstep(edge - 0.03h, edge + 0.03h, w.a) * 0.92h;
    half film = amount * (0.12h + 0.3h * w.a);                               // a thin brown film over everything
    w.rgb = lerp(half3(0.09h, 0.06h, 0.035h), w.rgb, step(film, spot));
    w.a = max(spot, film);
    return w;
}
#endif
