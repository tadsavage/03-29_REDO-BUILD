using UnityEngine;

/// <summary>
/// Marks something hung on a wall (window, upper cabinet, clock, notice board) that is NOT part of the wall mesh.
/// When <see cref="WallVisibilityManager"/> slides <see cref="wall"/> down, every renderer under this object that would
/// stick up above the wall's new top is hidden, so nothing floats in the air; raising the wall back shows it again.
/// </summary>
public class WallMountedDecor : MonoBehaviour
{
    [Tooltip("The wall (an object on the Walls layer) this item hangs on.")]
    public Transform wall;

    [Tooltip("Pieces with the same wall and group are one item (a window's frame, glass and sill): if any piece would stick up " +
             "above the lowered wall, the whole item is hidden, so no half-window is left floating.")]
    public int group;
}
