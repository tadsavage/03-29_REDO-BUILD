using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A tool company's calendar over a piece of shop furniture (2026-12-25). A shop has two tool chests: each shows another month. Pictures:
/// Art/Tools/shop_calendars.py.</summary>
public class ToolCalendar : MonoBehaviour
{
    public Renderer page;
    public Material[] months;
    private static readonly List<ToolCalendar> s_all = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();
    private void OnEnable() { s_all.Add(this); if (months != null && months.Length > 1) StartCoroutine(Pick()); }
    private void OnDisable() => s_all.Remove(this);

    private IEnumerator Pick()
    {
        yield return null;   // the rest of the room stands by then
        var me = GetComponentInParent<PlacedObject>();
        if (me == null || me.data == null || page == null) yield break;
        var room = RoomService.At(new Vector2Int(me.gridX, me.gridY), me.level);
        int before = 0;
        foreach (var o in s_all)
        {
            var it = o == this ? null : o.GetComponentInParent<PlacedObject>();
            if (it == null || it.data != me.data || it.level != me.level || RoomService.At(new Vector2Int(it.gridX, it.gridY), it.level) != room) continue;
            if (it.gridX < me.gridX || (it.gridX == me.gridX && it.gridY < me.gridY)) before++;
        }
        page.sharedMaterial = months[before % months.Length];
    }
}
