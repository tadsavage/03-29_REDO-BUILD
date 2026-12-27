using UnityEngine;

/// <summary>One person on the podium: turns, claps, hops, boos, and the winner's arms with the golden forklift. Real time throughout.</summary>
[DefaultExecutionOrder(1003)]
public class PodiumActor : MonoBehaviour
{
    public EmployeeRecord Who { get; private set; }

    private const float Front = 180f;
    private Animator _body;
    private MoodClipPlayer _clips;
    private Vector3 _stand;
    private float _yaw = Front, _toYaw = Front, _wait, _t;
    private bool _hop;
    private System.Action _next;
    private Transform _trophy;
    private float _lift = -1f;

    public static PodiumActor Put(GameObject body, EmployeeRecord who, Transform stand)
    {
        body.transform.SetParent(stand, false);
        body.transform.localPosition = Vector3.zero;
        var a = body.AddComponent<PodiumActor>();
        a.Who = who; a._stand = stand.position;
        a._body = body.GetComponent<Animator>();
        a._clips = MoodClipPlayer.For(a);
        a._clips.Unscaled = true;
        body.transform.rotation = Quaternion.Euler(0f, Front, 0f);
        return a;
    }

    public Vector3 Head { get { var h = _body != null && _body.isHuman ? _body.GetBoneTransform(HumanBodyBones.Head) : null; return h != null ? h.position : transform.position + Vector3.up * 1.65f; } }

    /// <summary>Stand and look at the camera.</summary>
    public void Rest() { _next = null; _hop = false; _toYaw = Front; _clips.Stop(); }

    /// <summary>Their moment.</summary>
    public void Shine(bool booed, float after, int pick)
    {
        string clip = booed ? "Taunt" : (pick % 4) switch { 0 => "Cheering", 1 => "Silly Dancing", 2 => "Laughing", _ => "Hip Hop Dancing" };
        _hop = false; _toYaw = Front; _wait = after;
        _next = () => Clip(clip, booed ? 2.6f : 4.5f);
    }

    public void Clap(Vector3 at, float after, bool jump)
    {
        _hop = false; _wait = after;
        _next = () => { Face(at, 0.55f); _hop = jump; Clip(jump ? "Cheering" : "Clapping", 20f); };
    }

    public void Boo(Vector3 at, float after, bool finger)
    {
        _hop = false; _wait = after;
        _next = () => { Face(at, 0.8f); Clip(finger ? "Insult" : "Yelling", finger ? 2.6f : 20f); if (finger) { _wait = 2.5f; _next = () => Clip("Yelling", 20f); } };
    }

    private static readonly string[] Moves = { "Hip Hop Dancing", "Silly Dancing", "Shuffling", "Robot Hip Hop Dance", "Cheering" };

    /// <summary>Until the show is over. The winner keeps the trophy up and dances under it.</summary>
    public void Dance(int pick, float after)
    {
        _toYaw = Front; _hop = false; _wait = after;
        _next = () => { string move = Moves[pick % Moves.Length]; _hop = move == "Cheering"; Clip(move, 120f); };
    }

    /// <summary>Both hands under it, then up over the head.</summary>
    public void Lift(Transform trophy) { _trophy = trophy; trophy.gameObject.SetActive(true); _lift = 0f; _next = null; _hop = false; _toYaw = Front; _clips.Stop(); }

    private void Clip(string name, float seconds) { var c = MoodClipLibrary.Exact(name); if (c != null) _clips.Play(c, seconds); }

    private void Face(Vector3 at, float share)
    {
        var d = at - transform.position; d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        _toYaw = Front + Mathf.DeltaAngle(Front, Quaternion.LookRotation(d).eulerAngles.y) * share;
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (PodiumShow.Hold) dt = 0f;
        _t += dt;
        if (_next != null && (_wait -= dt) <= 0f) { var n = _next; _next = null; n(); }
        _yaw = Mathf.LerpAngle(_yaw, _toYaw, 1f - Mathf.Exp(-7f * dt));
        float up = _hop ? Mathf.Abs(Mathf.Sin(_t * 6.2f)) * 0.16f : Mathf.Max(0f, transform.position.y - _stand.y - dt * 1.5f);
        transform.SetPositionAndRotation(_stand + Vector3.up * up, Quaternion.Euler(0f, _yaw, 0f));
        if (_lift >= 0f) _lift += dt;
    }

    private void LateUpdate()
    {
        if (_lift < 0f || _trophy == null || _body == null || !_body.isHuman) return;
        float grab = Ease(_lift / 0.5f), up = Back(Mathf.Clamp01((_lift - 0.9f) / 0.7f));
        float pump = _lift > 1.9f ? Mathf.Abs(Mathf.Sin((_lift - 1.9f) * 3.4f)) * 0.07f : 0f;
        Vector3 head = transform.InverseTransformPoint(Head);
        var low = new Vector3(0f, head.y - 0.62f, 0.34f);
        var high = new Vector3(0f, head.y + 0.34f, 0.10f);
        var hold = Vector3.LerpUnclamped(low, high, up) + Vector3.up * pump;
        hold.z += Mathf.Sin(Mathf.Clamp01(up) * Mathf.PI) * 0.16f;      // round the face, not through it
        Hand(true, hold + new Vector3(0.19f, 0f, 0f), grab, up);
        Hand(false, hold + new Vector3(-0.19f, 0f, 0f), grab, up);
        var r = GuardPoses.Palm(_body, true); var l = GuardPoses.Palm(_body, false);
        _trophy.SetPositionAndRotation((r + l) * 0.5f + Vector3.up * 0.03f, transform.rotation * Quaternion.Euler(0f, 62f + Mathf.Sin(_lift * 0.8f) * 16f, 0f));
        _trophy.localScale = Vector3.one * Mathf.Max(0.001f, Ease(_lift / 0.6f));
    }

    private void Hand(bool right, Vector3 to, float w, float up)
    {
        var u = _body.GetBoneTransform(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
        var f = _body.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
        var h = _body.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        if (u == null || f == null || h == null) return;
        Quaternion u0 = u.rotation, f0 = f.rotation, h0 = h.rotation;
        float side = right ? 1f : -1f;
        BreakActivity.SolveTwoBone(u, f, h, transform.TransformPoint(to), transform.right * side + transform.up * Mathf.Lerp(-0.9f, 0.1f, up));
        u.rotation = Quaternion.Slerp(u0, u.rotation, w); f.rotation = Quaternion.Slerp(f0, f.rotation, w);
        // palms up under the load
        var fingers = _body.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
        if (fingers != null)
        {
            var want = (transform.right * -side + transform.forward * 0.4f).normalized;
            h.rotation = Quaternion.Slerp(h.rotation, Quaternion.FromToRotation(fingers.position - h.position, want) * h.rotation, w * 0.8f);
        }
    }

    private static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    private static float Back(float x) { x -= 1f; return 1f + 2.3f * x * x * x + 1.3f * x * x; }
}
