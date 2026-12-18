using UnityEngine;

/// <summary>
/// A guard on the guard shack carries a flashlight at night (Mr Savage, 2026-12-17): a small torch in the right hand and a
/// spot light that shines ahead of them and a little down. On from dusk to dawn by the game clock (<see cref="DayNightCycle.IsNight"/>),
/// off by day. Added by <see cref="GuardPost"/> when the guard takes the post, removed when they leave it.
/// </summary>
public class GuardFlashlight : MonoBehaviour
{
    private const float BeamRange = 14f, BeamAngle = 42f, BeamIntensity = 7f, BeamDownDeg = 22f;
    private static readonly Color BeamColor = new Color(1f, 0.95f, 0.82f);

    private GameObject _torch;
    private Light _beam;
    private Transform _hand;
    private float _findAt;

    /// <summary>0..1: on patrol the beam sweeps slowly side to side (GuardFlair sets it; 0 = straight ahead).</summary>
    public float Sweep;
    private float _sweepT;

    private void LateUpdate()
    {
        bool on = DayNightCycle.IsNight;
        if (!on) { if (_torch != null && _torch.activeSelf) _torch.SetActive(false); return; }

        if (_torch == null)
        {
            if (Time.time < _findAt) return;
            _findAt = Time.time + 1f;
            if (!Build()) return;
        }
        if (!_torch.activeSelf) _torch.SetActive(true);
        if (_hand == null) { Destroy(_torch); _torch = null; return; }   // the avatar was rebuilt (Pimp My Employee): find the new hand

        // The torch sits in the hand; the beam points where the guard looks (hand swing would throw it about), tipped down a little.
        _torch.transform.position = _hand.position;
        Vector3 fwd = transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        _sweepT += Time.deltaTime * Mathf.Clamp01(Sweep);
        float yaw = Mathf.Sin(_sweepT * 1.7f) * 38f * Mathf.Clamp01(Sweep);
        _torch.transform.rotation = Quaternion.LookRotation(fwd.normalized) * Quaternion.Euler(BeamDownDeg + 8f * Mathf.Clamp01(Sweep), yaw, 0f);
    }

    /// <summary>The visible avatar's right hand (the root Animator drives a hidden logic rig, measured on the guard).</summary>
    private Transform FindHand()
    {
        Transform best = null;
        foreach (var a in GetComponentsInChildren<Animator>(true))
        {
            if (a == null || !a.isHuman) continue;
            var h = a.GetBoneTransform(HumanBodyBones.RightHand);
            if (h == null) continue;
            if (a.transform != transform) return h;   // the ModularAvatar child: the one you see
            best = h;
        }
        return best;
    }

    private bool Build()
    {
        _hand = FindHand();
        if (_hand == null) return false;

        _torch = new GameObject("GuardFlashlight");
        _torch.transform.SetParent(transform, false);

        // the torch body: a short dark cylinder along the beam
        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Torch";
        var col = body.GetComponent<Collider>();
        if (col != null) Destroy(col);
        body.transform.SetParent(_torch.transform, false);
        body.transform.localScale = new Vector3(0.045f, 0.09f, 0.045f);   // 18 cm long, 4.5 cm across
        body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);     // lie along the beam (local forward)
        body.transform.localPosition = new Vector3(0f, 0f, 0.05f);
        var rend = body.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.14f));
            mpb.SetColor("_Color", new Color(0.12f, 0.12f, 0.14f));
            rend.SetPropertyBlock(mpb);
        }

        var lightGo = new GameObject("Beam");
        lightGo.transform.SetParent(_torch.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0f, 0.15f);
        _beam = lightGo.AddComponent<Light>();
        _beam.type = LightType.Spot;
        _beam.range = BeamRange;
        _beam.spotAngle = BeamAngle;
        _beam.innerSpotAngle = BeamAngle * 0.45f;
        _beam.intensity = BeamIntensity;
        _beam.color = BeamColor;
        _beam.shadows = LightShadows.None;
        return true;
    }

    private void OnDestroy()
    {
        if (_torch != null) Destroy(_torch);
    }
}
