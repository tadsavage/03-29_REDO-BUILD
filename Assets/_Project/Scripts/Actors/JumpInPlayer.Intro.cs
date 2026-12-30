using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>The first Jump In of a game (2026-12-26): the camera sweeps to the boss, they put on a hi-vis vest, say something, and the camera
/// swings round behind them. Any key or click skips it. Runs on unscaled time, so it plays while the game is paused.
/// Numbers and lines: <see cref="BossIntroRules"/>; the vest: <see cref="BossVest"/>.</summary>
public sealed partial class JumpInPlayer
{
    private static bool s_introPlayed;   // once for each loaded game

    private BossVest _vest;
    private GameObject _held;
    private Transform _voice;
    private bool _intro, _said;
    private float _introT, _bossYaw;
    private int _introStartFrame;
    private Vector3 _fromPosition;
    private Quaternion _fromRotation;

    /// <summary>Is the scene running?</summary>
    public static bool IntroPlaying { get; private set; }

    private void StartIntro(Vector3 fromPosition, Quaternion fromRotation)
    {
        s_introPlayed = true;
        _intro = IntroPlaying = true;
        _said = false;
        _introT = 0f;
        _introStartFrame = Time.frameCount;
        _fromPosition = fromPosition;
        _fromRotation = fromRotation;
        _bossYaw = ClearFacing(fromPosition);
        _body.transform.rotation = _controller.transform.rotation = Quaternion.Euler(0f, _bossYaw, 0f);
        _vest?.Show(false, false);
        if (_vest != null) _held = MakeHeld();
        if (_held != null) _held.SetActive(false);
        _voice = new GameObject("BossVoice").transform;       // the body mesh reports a box far taller than the boss: the bubble hangs on this instead
        _voice.SetParent(_body.transform, false);
        if (_visual != null) _visual.SetActive(true);
        Cursor.visible = false;
        _camera.transform.SetPositionAndRotation(fromPosition, fromRotation);
    }

    /// <summary>The boss faces the way the sweep comes from, turned as far as it takes for the camera to fit both in front and behind.</summary>
    private float ClearFacing(Vector3 from)
    {
        Vector3 towards = Vector3.ProjectOnPlane(from - _body.transform.position, Vector3.up);
        float first = towards.sqrMagnitude > 0.01f ? Quaternion.LookRotation(towards).eulerAngles.y : _yaw;
        float best = first, bestRoom = -1f;
        for (int i = 0; i < 12; i++)
        {
            float yaw = first + (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 30f;
            float room = Mathf.Min(Room(yaw + 180f, BossIntroRules.FrontPitch, BossIntroRules.FrontPivot * _tall), Room(yaw, BossIntroRules.BackPitch, BossIntroRules.BackPivot));
            if (room > bestRoom) { best = yaw; bestRoom = room; }
            if (room >= BossIntroRules.Distance - 0.01f) break;
        }
        return best;
    }

    private float Room(float yaw, float pitch, float pivot)
    {
        Vector3 at = _body.transform.position + Vector3.up * pivot;
        Vector3 back = -(Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);
        return _solids.SphereCast(at, 0.15f, back, BossIntroRules.Distance, out var hit) ? Mathf.Max(0f, hit.distance - 0.05f) : BossIntroRules.Distance;
    }

    private void IntroUpdate(Keyboard keyboard, Mouse mouse)
    {
        bool skip = Time.frameCount > _introStartFrame + 1 && Application.isFocused &&
            ((keyboard.anyKey.wasPressedThisFrame && !keyboard.vKey.wasPressedThisFrame) ||
             mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
        _introT += Mathf.Min(Time.unscaledDeltaTime, 0.05f);   // a hitch never jumps over a part of it
        var part = BossIntroRules.At(_introT, out float into);
        FollowWalker();
        UpdateDoors();
        if (skip || part == BossIntroRules.Part.Done) { EndIntro(); return; }
        Cursor.visible = false;
        _body.transform.rotation = Quaternion.Euler(0f, _bossYaw, 0f);

        float swing = part == BossIntroRules.Part.Swing ? into / BossIntroRules.SwingSeconds : 0f;
        BossIntroRules.Orbit(swing, _bossYaw, out float yaw, out float pitch, out float pivot);
        pivot *= Mathf.Lerp(_tall, 1f, BossIntroRules.Ease(swing));     // looks at this boss's chest, and ends where the player's camera takes over
        var rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 at = _body.transform.position + Vector3.up * pivot;
        Vector3 position = at - rotation * Vector3.forward * Room(yaw, pitch, pivot);

        if (part == BossIntroRules.Part.Sweep)
        {
            float k = BossIntroRules.Ease(into / BossIntroRules.SweepSeconds);
            Vector3 p = Vector3.Lerp(_fromPosition, position, k);
            p += Vector3.up * (Mathf.Sin(k * Mathf.PI) * 1.2f);
            var look = Quaternion.LookRotation(at - p);
            _camera.transform.SetPositionAndRotation(p, Quaternion.Slerp(_fromRotation, look, BossIntroRules.Ease(k * 1.8f)));
        }
        else _camera.transform.SetPositionAndRotation(position, rotation);

        if ((part == BossIntroRules.Part.Vest || part == BossIntroRules.Part.Line) && !_said)
        {
            _said = true;
            WorldSpeechBubbles.Show(_voice, BossIntroRules.Line(Random.Range(0, BossIntroRules.Lines), PlayerPrefs.GetString("PlayerName", "")),
                BossIntroRules.VestSeconds + BossIntroRules.LineSeconds + 0.5f);
        }
    }

    /// <summary>The camera is the player's: behind the boss, as far away as the scene ended.</summary>
    private void EndIntro()
    {
        ClearIntro();
        _animSpeed = 0f;
        HandOver(_bossYaw);
    }

    private void ClearIntro()
    {
        if (_intro) Cursor.visible = _previousVisible;
        _intro = IntroPlaying = false;
        if (_held != null) Destroy(_held);
        _held = null;
        _vest?.Show(true, true);
    }

    private void ShowControlsToast() => UIToast.Show(JumpInHelp.KeyText + " = show or hide the controls,  V = back to the overview.", 6f);

    // ---- the arms, after the Animator ----

    /// <summary>The vest as a thing in the hands: the two halves as they are cut, a little flattened.</summary>
    private GameObject MakeHeld()
    {
        var held = new GameObject("BossVestHeld");
        held.transform.SetParent(_body.transform, false);
        var turn = Quaternion.Inverse(Quaternion.LookRotation(_vest.Ahead, _vest.Up));
        foreach (var mesh in new[] { _vest.LeftMesh, _vest.RightMesh })
        {
            var piece = new GameObject(mesh.name) { layer = _body.layer };
            piece.transform.SetParent(held.transform, false);
            piece.transform.localScale = Vector3.one * _vest.Scale;
            piece.transform.localRotation = turn;
            piece.transform.localPosition = -(turn * _vest.Centre) * _vest.Scale;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials = _vest.Materials;
        }
        return held;
    }

    private void IntroArms()
    {
        if (_animator == null || !_animator.isHuman) return;
        var chest = _animator.GetBoneTransform(HumanBodyBones.Chest) ?? _animator.GetBoneTransform(HumanBodyBones.Spine);
        var shoulder = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (chest == null || shoulder == null) return;

        var part = BossIntroRules.At(_introT, out float t);
        Transform body = _body.transform;
        float high = body.InverseTransformPoint(shoulder.position).y;   // everything is measured from the shoulders

        Vector3 right = default, left = default;
        float wr = 0f, wl = 0f;
        if (part == BossIntroRules.Part.Sweep)
        {
            // already holding it up as the camera arrives
            right = new Vector3(0.27f, high - 0.16f, 0.36f); left = new Vector3(-0.27f, high - 0.16f, 0.36f);
            wr = wl = BossIntroRules.Ease(t / BossIntroRules.SweepSeconds * 2f - 0.6f);
        }
        else if (part == BossIntroRules.Part.Vest)
        {
            if (t < BossIntroRules.ShowUntil)
            {
                float shake = Mathf.Sin(t * 18f) * 0.02f * (t > 0.6f ? 1f : 0f);      // a snap to shake it out
                right = new Vector3(0.27f, high - 0.12f + shake, 0.38f); left = new Vector3(-0.27f, high - 0.12f + shake, 0.38f);
            }
            else if (t < BossIntroRules.OverUntil)
            {
                float k = BossIntroRules.Ease((t - BossIntroRules.ShowUntil) / (BossIntroRules.OverUntil - BossIntroRules.ShowUntil));
                left = Arc(new Vector3(-0.27f, high - 0.12f, 0.38f), new Vector3(0.10f, high + 0.12f, -0.16f), new Vector3(-0.2f, high + 0.5f, 0.2f), k);
                right = Vector3.Lerp(new Vector3(0.27f, high - 0.12f, 0.38f), new Vector3(0.30f, high - 0.28f, -0.18f), k);
            }
            else if (t < BossIntroRules.RightArmMid)      // right arm in, punched out to the side
            {
                float k = BossIntroRules.Ease((t - BossIntroRules.OverUntil) / (BossIntroRules.RightArmMid - BossIntroRules.OverUntil));
                right = Arc(new Vector3(0.30f, high - 0.28f, -0.18f), new Vector3(0.34f, high - 0.45f, 0.16f), new Vector3(0.75f, high + 0.05f, -0.05f), k);
                left = Vector3.Lerp(new Vector3(0.10f, high + 0.12f, -0.16f), new Vector3(0.04f, high, 0.20f), k);
            }
            else if (t < BossIntroRules.TugFrom)      // and the left
            {
                float k = BossIntroRules.Ease((t - BossIntroRules.RightArmMid) / (BossIntroRules.TugFrom - BossIntroRules.RightArmMid));
                left = Arc(new Vector3(0.04f, high, 0.20f), new Vector3(-0.34f, high - 0.45f, 0.16f), new Vector3(-0.75f, high + 0.05f, -0.05f), k);
                right = Vector3.Lerp(new Vector3(0.34f, high - 0.45f, 0.16f), new Vector3(0.12f, high - 0.18f, 0.24f), k);
            }
            else      // two tugs on the front
            {
                float pull = Mathf.Abs(Mathf.Sin((t - BossIntroRules.TugFrom) / (BossIntroRules.VestSeconds - BossIntroRules.TugFrom) * Mathf.PI * 2f));
                right = new Vector3(0.11f, high - 0.20f - pull * 0.14f, 0.23f); left = new Vector3(-0.11f, high - 0.20f - pull * 0.14f, 0.23f);
            }
            wr = wl = 1f;
        }
        else if (part == BossIntroRules.Part.Line)
        {
            // a fist up: here it comes
            float pump = Mathf.Sin(t * 9f) * 0.04f * Mathf.Clamp01(1.4f - t);
            right = new Vector3(0.33f, high + 0.14f + pump, 0.26f);
            wr = BossIntroRules.Ease(t / 0.35f) * BossIntroRules.Ease((BossIntroRules.LineSeconds - t) / 0.5f);
            left = new Vector3(-0.11f, high - 0.20f, 0.23f);
            wl = 1f - BossIntroRules.Ease(t / 0.5f);
        }

        Vector3 elbow = -body.up * 0.5f - body.forward * 0.3f;
        Reach(true, body.TransformPoint(right), wr, part == BossIntroRules.Part.Line ? -body.up + body.right * 0.35f : elbow + body.right);
        Reach(false, body.TransformPoint(left), wl, elbow - body.right);
        Dress(part, t);
    }

    private static Vector3 Arc(Vector3 from, Vector3 to, Vector3 by, float k) => Vector3.Lerp(Vector3.Lerp(from, by, k), Vector3.Lerp(by, to, k), k);

    private void Reach(bool right, Vector3 to, float weight, Vector3 pole)
    {
        if (weight <= 0.001f) return;
        var upper = _animator.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
        var lower = _animator.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
        var hand = _animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        if (upper == null || lower == null || hand == null) return;
        Quaternion u = upper.rotation, l = lower.rotation;
        BreakActivity.SolveTwoBone(upper, lower, hand, to, pole);
        upper.rotation = Quaternion.Slerp(u, upper.rotation, weight);
        lower.rotation = Quaternion.Slerp(l, lower.rotation, weight);
    }

    /// <summary>Where the vest is: in the hands, or half or wholly on.</summary>
    private void Dress(BossIntroRules.Part part, float t)
    {
        if (_vest == null) return;
        bool before = part == BossIntroRules.Part.Sweep || (part == BossIntroRules.Part.Vest && t < BossIntroRules.RightArmAt);
        bool rightOn = !before;
        bool leftOn = !before && (part != BossIntroRules.Part.Vest || t >= BossIntroRules.LeftArmAt);
        _vest.Show(leftOn, rightOn);
        if (_held == null) return;
        _held.SetActive(before);
        if (!before) return;
        var l = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
        var r = _animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (l == null || r == null) return;
        Vector3 between = (l.position + r.position) * 0.5f;
        float over = part == BossIntroRules.Part.Vest ? BossIntroRules.Ease((t - BossIntroRules.ShowUntil) / (BossIntroRules.OverUntil - BossIntroRules.ShowUntil)) : 0f;
        _held.transform.SetPositionAndRotation(Vector3.Lerp(between + Vector3.down * 0.16f, l.position + Vector3.down * 0.22f, over),
            _body.transform.rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(over * Mathf.PI) * 35f));
        _held.transform.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.45f, 0.8f, over));
    }
}
