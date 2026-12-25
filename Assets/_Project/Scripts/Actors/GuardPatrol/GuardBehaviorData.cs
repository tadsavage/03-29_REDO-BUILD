using System;
using UnityEngine;

/// <summary>Every number of the guard patrol, in one asset: Resources/GuardBehaviorData. Changes work while playing. Without the asset the values below count.</summary>
[CreateAssetMenu(fileName = "GuardBehaviorData", menuName = "Warehouse/Guard Behavior Data")]
public class GuardBehaviorData : ScriptableObject
{
    [Header("Personalities: the bits each one does most")]
    public GuardBit[] tryHard = { GuardBit.SpeedTrap, GuardBit.BollardSalute, GuardBit.Notepad };
    public GuardBit[] slacker = { GuardBit.SneakySmoke, GuardBit.BreakRoomSniff, GuardBit.ClumsyNightstick };
    public GuardBit[] paranoid = { GuardBit.CartoonStealth, GuardBit.BadgeInspection, GuardBit.Confiscation };
    [Range(0f, 1f), Tooltip("How often the next bit is one of their own; otherwise it is somebody else's.")] public float ownBitChance = 0.8f;

    [Header("Morale: what being bothered costs a worker")]
    [Min(0f), Tooltip("Points off Appreciated (off Fun in the break room).")] public float feelingLoss = 2f;
    [Min(0f), Tooltip("Game hours before the same worker can lose points again.")] public float hoursBetweenHits = 4f;
    [Min(0), Tooltip("0 = guards never cost morale and never stop anybody.")] public int hitsPerDay = 2;

    [Header("The round (real seconds at 1x, metres)")]
    [Tooltip("Ordinary stops to look around between two bits.")] public Vector2Int plainStops = new(1, 2);
    public Vector2 lookAroundSeconds = new(2f, 5f);
    [Min(5f), Tooltip("How far a guard goes to bother somebody.")] public float workerRange = 40f;
    [Min(10f), Tooltip("A walk that takes longer than this is given up.")] public float walkPatience = 70f;

    [Header("The bits (real seconds at 1x, metres)")]
    [Min(0.5f)] public float speedLimitMph = 3f;
    [Min(2f)] public float trapSeconds = 14f;
    [Min(2f)] public float trapRange = 14f;
    [Min(1f)] public float saluteSeconds = 4f;
    [Min(1f)] public float inspectSeconds = 4.5f;
    [Min(1f)] public float writeSeconds = 5f;
    [Min(3f)] public float smokeSeconds = 16f;
    [Min(1f), Tooltip("Somebody (or a machine) this close, and the cigarette goes under the boot.")] public float smokeAlarmRange = 6f;
    [Min(2f)] public float sniffSeconds = 7f;
    [Min(0.1f)] public float sneakSpeed = 0.6f;
    public Vector2 sneakSteps = new(2f, 4f);
    [Min(0.2f)] public float sneakFreeze = 1.2f;
    [Min(0f), Tooltip("How long confiscated things lie at the guard shack.")] public float evidenceSeconds = 240f;

    [Header("Props: size, place in the hand, or a model of your own")]
    public Prop baton = new(), radarGun = new(), magnifier = new(), notepad = new(), pencil = new(), soda = new(), cone = new();

    [Serializable]
    public class Prop
    {
        [Tooltip("Empty = the built-in low-poly one.")] public GameObject model;
        [Tooltip("Shift from the palm: right, up, forward.")] public Vector3 offset;
        [Tooltip("Extra turn in degrees.")] public Vector3 turn;
        [Min(0.1f)] public float size = 1f;
    }

    public GuardBit[] Own(GuardStyle s) => s == GuardStyle.TryHard ? tryHard : s == GuardStyle.Slacker ? slacker : paranoid;

    private static GuardBehaviorData s_current;
    public static GuardBehaviorData Current
    {
        get
        {
            if (s_current == null) s_current = Resources.Load<GuardBehaviorData>("GuardBehaviorData");
            if (s_current == null) s_current = CreateInstance<GuardBehaviorData>();
            return s_current;
        }
    }
}
