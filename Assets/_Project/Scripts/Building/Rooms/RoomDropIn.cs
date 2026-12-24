using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A new room falls in and bounces into place, one piece after the other, with dust where each one hits. Only the height moves, and it ends exactly where it was.</summary>
public class RoomDropIn : MonoBehaviour
{
    const float Height = 2.4f, Fall = 0.55f, Step = 0.028f;
    static RoomDropIn s_live;
    static ParticleSystem s_dust;   // outlives the drop, so the last puffs can fade
    public static bool Playing => s_live != null;
    readonly List<(Transform t, float wait)> _pieces = new();
    readonly List<float> _lift = new();
    readonly HashSet<int> _landed = new();

    public static void Play(List<GameObject> pieces)
    {
        FinishAll();
        if (pieces.Count == 0) return;
        s_live = new GameObject("RoomDropIn").AddComponent<RoomDropIn>();
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i] == null) continue;
            s_live._pieces.Add((pieces[i].transform, i * Step));
            s_live._lift.Add(0f);
            s_live.Lift(s_live._lift.Count - 1, Height);
        }
        s_live.StartCoroutine(s_live.Run());
    }

    /// <summary>Puts everything down now (before anything records where the walls stand).</summary>
    public static void FinishAll()
    {
        if (s_live == null) return;
        for (int i = 0; i < s_live._pieces.Count; i++) s_live.Lift(i, 0f);
        s_live.gameObject.SetActive(false);
        Destroy(s_live.gameObject);
        s_live = null;
    }

    void Lift(int i, float height)
    {
        var t = _pieces[i].t;
        if (t == null) return;
        t.position += Vector3.up * (height - _lift[i]);
        _lift[i] = height;
    }

    void Puff(int i)
    {
        var t = _pieces[i].t;
        if (t == null) return;
        if (s_dust == null) s_dust = DustPuff.Make("RoomDust", null);
        if (s_dust == null) return;
        var ep = new ParticleSystem.EmitParams { position = t.position + Vector3.up * (0.08f - _lift[i]), applyShapeToPosition = true };
        s_dust.Emit(ep, 9);
    }

    // Falls, then two smaller bounces.
    static float Bounce(float x)
    {
        const float n = 7.5625f, d = 2.75f;
        if (x < 1f / d) return n * x * x;
        if (x < 2f / d) { x -= 1.5f / d; return n * x * x + 0.75f; }
        if (x < 2.5f / d) { x -= 2.25f / d; return n * x * x + 0.9375f; }
        x -= 2.625f / d;
        return n * x * x + 0.984375f;
    }

    IEnumerator Run()
    {
        float total = Fall + _pieces.Count * Step;
        for (float time = 0f; time < total; time += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            for (int i = 0; i < _pieces.Count; i++)
            {
                float x = Mathf.Clamp01((time - _pieces[i].wait) / Fall);
                Lift(i, Height * (1f - Bounce(x)));
                if (x >= 1f / 2.75f && _landed.Add(i)) Puff(i);   // the first touch, before the little bounces
            }
            yield return null;
        }
        GameCore.Hud.HudFx.Sound("UIClick");
        FinishAll();
        NavMeshManager.Instance?.MarkDirty();
    }
}
