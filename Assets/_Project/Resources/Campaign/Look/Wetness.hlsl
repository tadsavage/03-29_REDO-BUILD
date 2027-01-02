// Shared global wetness field driven by FireSprinklerSystem (2027-01-01).
// Up to 12 active/drying wet zones (xy = world XZ center, z = radius in metres, w = wetness 0..1).
#ifndef WH_WETNESS_INCLUDED
#define WH_WETNESS_INCLUDED

#define WH_PUDDLE_MIRROR 0.35h   // how strongly a soaked floor mirrors the room (needs Screen Space Reflections: Ultra)

float4 _WhWetSpots[12];
int    _WhWetCount;

// Returns organic wetness mask (0 = dry, 1 = soaked) at world position ws.
// Lightweight (no heavy FBM) so it is safe inside Warehouse/Lit and Warehouse/TugOld.
half WhWetnessAt(float3 ws)
{
    int count = min(_WhWetCount, 12);
    if (count <= 0) return 0.0h;

    // Cheap non-periodic puddle edge wobble (stable over world coords)
    float w1 = sin(ws.x * 1.13 + ws.z * 0.79) * 0.5 + sin(ws.x * 0.47 - ws.z * 1.37) * 0.5;
    float w2 = sin(ws.x * 2.61 - ws.z * 2.13) * 0.35;
    float wobble = (w1 * 0.14 + w2 * 0.08);

    float wet = 0.0;
    [loop]
    for (int i = 0; i < count; i++)
    {
        float4 sp = _WhWetSpots[i];
        if (sp.w <= 0.001 || sp.z <= 0.01) continue;
        float d = length(ws.xz - sp.xy) / sp.z + wobble;
        float zone = (1.0 - smoothstep(0.55, 1.05, d)) * sp.w;
        wet = max(wet, zone);
    }
    return saturate((half)wet);
}

#endif
