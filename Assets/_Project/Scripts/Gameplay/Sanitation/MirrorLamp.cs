using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Unity.AI.Navigation;

/// <summary>The little light over a mirror (Mr Savage, 2026-12-29): a lamp bar on the wall and a soft light down onto whoever stands
/// there, so the face and the reflection can be seen. It goes out with the glass (build ghost, floor out of view).</summary>
public class MirrorLamp : MonoBehaviour
{
    private const float Strength = 4f, DingyStrength = 5f, Range = 3f, Cone = 130f;
    private static readonly Color Warm = new(1f, 0.90f, 0.76f), Yellow = new(1f, 0.82f, 0.52f);

    private WallMirror _mirror;
    private Light _light;
    private MeshRenderer _bar;
    private static Material s_warm, s_yellow;

    public static void Attach(WallMirror mirror)
    {
        Transform glass = mirror.transform;   // the sheet: it looks out of the wall
        var top = glass.position + Vector3.up * (mirror.Height / 2f + 0.13f);   // clear of the frame

        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = "MirrorLamp";
        bar.layer = 2;   // not solid on foot
        Destroy(bar.GetComponent<Collider>());
        bar.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        bar.transform.SetPositionAndRotation(top + glass.forward * 0.07f, glass.rotation);
        bar.transform.localScale = new Vector3(mirror.Width * 0.7f, 0.05f, 0.07f);
        bar.transform.SetParent(glass, true);

        var go = new GameObject("MirrorLight");
        go.transform.SetParent(glass, false);
        go.transform.position = top + glass.forward * 0.24f;
        Vector3 face = glass.position + glass.forward * 0.6f;   // about where a head is
        go.transform.rotation = Quaternion.LookRotation(face - go.transform.position);
        var light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = Cone;
        light.innerSpotAngle = 60f;
        light.range = Range;
        light.intensity = mirror.Dingy ? DingyStrength : Strength;
        light.color = mirror.Dingy ? Yellow : Warm;
        light.shadows = LightShadows.None;

        var lamp = glass.gameObject.AddComponent<MirrorLamp>();
        lamp._mirror = mirror;
        lamp._light = light;
        lamp._bar = bar.GetComponent<MeshRenderer>();
        lamp._bar.shadowCastingMode = ShadowCastingMode.Off;
        lamp._bar.sharedMaterial = mirror.Dingy ? Glow(ref s_yellow, Yellow) : Glow(ref s_warm, Warm);
    }

    private void LateUpdate()
    {
        bool on = _mirror.Shown;
        _light.enabled = on;
        _bar.enabled = on;
    }

    private static Material Glow(ref Material material, Color color)
    {
        if (material != null) return material;
        material = new Material(Resources.Load<Shader>("Bathrooms/MirrorLamp")) { hideFlags = HideFlags.DontSave };
        material.SetColor("_Color", color * 1.4f);
        return material;
    }
}
