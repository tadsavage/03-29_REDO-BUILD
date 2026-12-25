using System.Collections.Generic;
using UnityEngine;

/// <summary>A stair to the second floor. It stands on the ground floor's grid; people walk on <see cref="Walk"/>, a plain slope nobody sees
/// (NavMeshManager.AddSecondFloorSources). A gate closes each side at the top that has no deck next to it.</summary>
[RequireComponent(typeof(PlacedObject))]
public class SecondFloorStair : MonoBehaviour
{
    static readonly List<SecondFloorStair> s_all = new();
    public static IReadOnlyList<SecondFloorStair> All => s_all;

    [SerializeField] Mesh walk;
    [SerializeField, Tooltip("One for each exit square, in the order of SecondFloorRules.StairExits.")] GameObject[] gates;

    PlacedObject _placed;

    public Mesh Walk => walk;
    public PlacedObject Placed => _placed != null ? _placed : _placed = GetComponent<PlacedObject>();
    public int Id => Placed.data.id;
    public Vector2Int Root => new(Placed.gridX, Placed.gridY);
    public int Turns => Placed.rotation & 3;
    public Vector2Int[] Squares => SecondFloorRules.StairSquares(Id, Root, Turns);
    public Vector2Int[] Exits => SecondFloorRules.StairExits(Id, Root, Turns);
    public Vector2Int[] Foot => SecondFloorRules.StairFoot(Id, Root, Turns);

    void OnEnable() => s_all.Add(this);
    void OnDisable() => s_all.Remove(this);

    public void ShowGates()
    {
        var exits = Exits;
        for (int i = 0; i < gates.Length && i < exits.Length; i++) if (gates[i] != null) gates[i].SetActive(!SecondFloor.Deck.Contains(exits[i]));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_all.Clear();
}
