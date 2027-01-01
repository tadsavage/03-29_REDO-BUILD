using System.Collections.Generic;
using GameCore.Building.Roof;
using GameCore.TitleMenu;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Paints the player's company name ("NAME / WAREHOUSING LIMITED") in big, faded, dirty-brown letters onto the front wall
/// of their warehouse — matching the worn look of Uncle Tug's painted sign.
/// The "front wall" is whichever exterior side of the building faces the guard shack (and asphalt/parking).
/// Lives on the WarehouseGrime object (never a child of a wall piece) and hides automatically when walls are lowered/faded.
/// </summary>
public class WarehouseFrontSign : MonoBehaviour
{
    /// <summary>Cardinal grid direction pointing outward from the building's front wall toward the guard shack / asphalt.</summary>
    public static Vector2Int FrontDirection { get; private set; } = new(0, -1);

    /// <summary>Grid line index (X if facing East/West, Y if facing North/South) of the outermost front wall.</summary>
    public static int FrontWallLine { get; private set; }

    /// <summary>True when <paramref name="po"/> sits on the building's front exterior wall facing the guard shack / asphalt.</summary>
    public static bool IsFrontWall(PlacedObject po)
    {
        if (po == null || po.data == null || po.data.category != "Walls" || po.level != 0 || !_hasFrontWall) return false;
        return FrontDirection.y != 0 ? po.gridY == FrontWallLine : po.gridX == FrontWallLine;
    }

    private const float CellSize = 1.325f;
    private const float CenterHeight = 5.95f;   // mid-height on the 9 m steel upper wall, above dock doors
    private const float WallOffset = 0.025f;    // small push off outer wall face to prevent z-fighting
    private const float MaxSignWidth = 13.5f;   // nice and big like Tug Dudley's warehouse
    private const float MinSignWidth = 3.6f;

    private static bool _hasFrontWall;

    /// <summary>The second sign, on the wall opposite the front.</summary>
    public bool Back;

    private GameObject _signGo;
    private TextMeshPro _tmp;
    private TMP_FontAsset _fontAsset;
    private Material _material;
    private PlacedObject _anchorWall;
    private MeshRenderer _anchorRenderer;
    private Vector3 _signBasePos;
    private float _anchorBaseY;
    private float _nextCheck;
    private string _lastOwner = "";
    private int _lastWallCount = -1;
    private int _lastRoofVersion = -1;
    private Vector2Int _lastFrontDir;
    private int _lastRunStart, _lastRunEnd;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        FrontDirection = new Vector2Int(0, -1);
        FrontWallLine = 0;
        _hasFrontWall = false;
    }

    private void OnDestroy()
    {
        if (_signGo != null) Destroy(_signGo);
        if (_material != null) Destroy(_material);
        if (_fontAsset != null) Destroy(_fontAsset);
    }

    private void LateUpdate()
    {
        FollowAnchor();

        if (Time.unscaledTime < _nextCheck || PlacementSystem.IsLoading) return;
        _nextCheck = Time.unscaledTime + 0.5f;

        // Tug's own warehouse already has "TUG DUDLEY / WAREHOUSING" baked into TugFront.png.
        if (TugLook.OldWalls > 0)
        {
            Hide();
            if (!Back) _hasFrontWall = false;
            return;
        }

        RefreshSign();
    }

    private void FollowAnchor()
    {
        if (_signGo == null) return;
        if (_anchorWall == null || !_anchorWall.gameObject.activeInHierarchy || _anchorRenderer == null)
        {
            _signGo.SetActive(false);
            return;
        }

        bool wallVisible = _anchorRenderer.enabled && !_anchorRenderer.forceRenderingOff &&
                           _anchorRenderer.sharedMaterial != null && _anchorRenderer.sharedMaterial.renderQueue <= 2500;
        if (_signGo.activeSelf != wallVisible) _signGo.SetActive(wallVisible);
        if (wallVisible)
        {
            float dy = _anchorWall.transform.position.y - _anchorBaseY;
            _signGo.transform.position = _signBasePos + new Vector3(0f, dy, 0f);
        }
    }

    private void Hide()
    {
        if (_signGo != null && _signGo.activeSelf) _signGo.SetActive(false);
        _anchorWall = null;
        _anchorRenderer = null;
    }

    private void RefreshSign()
    {
        var walls = new List<PlacedObject>();
        int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
        Vector3 wallSum = Vector3.zero;
        Vector3 guardPos = Vector3.zero;
        bool hasGuard = false;
        Vector3 parkingSum = Vector3.zero;
        int parkingCount = 0;

        foreach (var po in PlacedObjectRegistry.All)
        {
            if (po == null || po.data == null) continue;
            var d = po.data;
            if (d.category == "Walls" && po.level == 0)
            {
                walls.Add(po);
                if (po.gridX < minX) minX = po.gridX;
                if (po.gridX > maxX) maxX = po.gridX;
                if (po.gridY < minY) minY = po.gridY;
                if (po.gridY > maxY) maxY = po.gridY;
                wallSum += po.transform.position;
            }
            else if (d.id == TugWarehousePlan.GuardShack)
            {
                guardPos = po.transform.position;
                hasGuard = true;
            }
            else if (d.category == "Parking")
            {
                parkingSum += po.transform.position;
                parkingCount++;
            }
        }

        if (walls.Count < 4)
        {
            if (!Back) _hasFrontWall = false;
            Hide();
            return;
        }

        Vector3 center = wallSum / walls.Count;
        // Front target: Guard Shack if placed (weighted strongly), plus asphalt/parking centroid.
        Vector3 frontTarget;
        if (hasGuard && parkingCount > 0)
            frontTarget = Vector3.Lerp(parkingSum / parkingCount, guardPos, 0.7f);
        else if (hasGuard)
            frontTarget = guardPos;
        else if (parkingCount > 0)
            frontTarget = parkingSum / parkingCount;
        else
            frontTarget = center + Vector3.back * 20f; // default South (-Z)

        Vector2Int dir = PickCardinalDirection(frontTarget - center);
        if (Back) dir = -dir;
        int line = dir.y < 0 ? minY : dir.y > 0 ? maxY : dir.x < 0 ? minX : maxX;
        bool horizontal = dir.y != 0; // wall runs along X when facing N/S

        if (!Back)
        {
            FrontDirection = dir;
            FrontWallLine = line;
            _hasFrontWall = true;
        }

        // Collect solid wall cells on the front line (skip doors, windows, corners so text doesn't cover door numbers/glass).
        var solidByIndex = new SortedDictionary<int, PlacedObject>();
        var anyByIndex = new SortedDictionary<int, PlacedObject>();
        foreach (var po in walls)
        {
            int onLine = horizontal ? po.gridY : po.gridX;
            if (onLine != line) continue;
            int along = horizontal ? po.gridX : po.gridY;
            if (!anyByIndex.ContainsKey(along)) anyByIndex[along] = po;
            if (TugLook.IsSolidWallPiece(po.data.id) && po.data.id != TugWarehousePlan.Corner && !solidByIndex.ContainsKey(along))
                solidByIndex[along] = po;
        }

        var source = FindBestRun(solidByIndex, dir, horizontal ? frontTarget.x : frontTarget.z, horizontal, out int runStart, out int runEnd);
        if (runEnd - runStart + 1 < 3)
            source = FindBestRun(anyByIndex, dir, horizontal ? frontTarget.x : frontTarget.z, horizontal, out runStart, out runEnd);

        if (source == null || runEnd - runStart + 1 < 2)
        {
            Hide();
            return;
        }

        string owner = CompanyBrand.Owner();
        int roofVer = RoofService.Instance != null ? RoofService.Instance.Version : -1;
        if (_signGo != null && _anchorWall != null &&
            owner == _lastOwner && walls.Count == _lastWallCount && roofVer == _lastRoofVersion &&
            dir == _lastFrontDir && runStart == _lastRunStart && runEnd == _lastRunEnd)
            return;

        _lastOwner = owner;
        _lastWallCount = walls.Count;
        _lastRoofVersion = roofVer;
        _lastFrontDir = dir;
        _lastRunStart = runStart;
        _lastRunEnd = runEnd;

        EnsureSignObject();
        if (_tmp == null) return;

        // Compute world bounds of the chosen run along the front wall face.
        var dict = (solidByIndex.ContainsKey(runStart) && solidByIndex.ContainsKey(runEnd)) ? solidByIndex : anyByIndex;
        PlacedObject startPo = dict[runStart];
        PlacedObject endPo = dict[runEnd];
        PlacedObject midPo = source;

        var midR = midPo.GetComponentInChildren<MeshRenderer>();
        if (midR == null) { Hide(); return; }

        float faceCoord = GetOuterFaceCoord(midR.bounds, dir);
        float alongMin = horizontal ? startPo.transform.position.x : startPo.transform.position.z;
        float alongMax = horizontal ? endPo.transform.position.x : endPo.transform.position.z;
        float alongMid = (alongMin + alongMax) * 0.5f;
        float runWidth = Mathf.Abs(alongMax - alongMin) + CellSize;
        float floorY = midPo.transform.position.y;

        Vector3 signPos = horizontal
            ? new Vector3(alongMid, floorY + CenterHeight, faceCoord + dir.y * WallOffset)
            : new Vector3(faceCoord + dir.x * WallOffset, floorY + CenterHeight, alongMid);

        // TextMeshPro front face points toward -Z in local space; rotate so it faces outward along `dir`.
        Quaternion rot = dir.y < 0 ? Quaternion.identity
            : dir.y > 0 ? Quaternion.Euler(0f, 180f, 0f)
            : dir.x < 0 ? Quaternion.Euler(0f, 90f, 0f)
            : Quaternion.Euler(0f, -90f, 0f);

        float usableWidth = Mathf.Clamp(runWidth - 1.2f, MinSignWidth, MaxSignWidth);
        string text = BuildSignText(owner, usableWidth);

        _signGo.transform.SetPositionAndRotation(signPos, rot);
        _tmp.rectTransform.sizeDelta = new Vector2(usableWidth, 4.4f);
        _fontAsset.TryAddCharacters(text, out _);
        _tmp.text = text;
        _tmp.ForceMeshUpdate();
        if (_material != null && _fontAsset.atlasTexture != null)
            _material.SetTexture("_MainTex", _fontAsset.atlasTexture);

        _anchorWall = midPo;
        _anchorRenderer = midR;
        _anchorBaseY = floorY;
        _signBasePos = signPos;
        _signGo.SetActive(true);
    }

    private static Vector2Int PickCardinalDirection(Vector3 toTarget)
    {
        if (Mathf.Abs(toTarget.z) >= Mathf.Abs(toTarget.x))
            return toTarget.z <= 0f ? new Vector2Int(0, -1) : new Vector2Int(0, 1);
        return toTarget.x <= 0f ? new Vector2Int(-1, 0) : new Vector2Int(1, 0);
    }

    private static float GetOuterFaceCoord(Bounds b, Vector2Int dir)
    {
        if (dir.y < 0) return b.min.z;
        if (dir.y > 0) return b.max.z;
        if (dir.x < 0) return b.min.x;
        return b.max.x;
    }

    private static PlacedObject FindBestRun(SortedDictionary<int, PlacedObject> byIndex, Vector2Int dir, float targetAlong, bool horizontal, out int bestStart, out int bestEnd)
    {
        bestStart = 0;
        bestEnd = -1;
        PlacedObject bestMid = null;
        float bestDist = float.MaxValue;

        var keys = new List<int>(byIndex.Keys);
        int i = 0;
        while (i < keys.Count)
        {
            int s = keys[i];
            int e = s;
            int j = i + 1;
            while (j < keys.Count && keys[j] == e + 1)
            {
                e = keys[j];
                j++;
            }

            int len = e - s + 1;
            int bestLen = bestEnd - bestStart + 1;
            var mid = byIndex[(s + e) / 2];
            float midAlong = horizontal ? mid.transform.position.x : mid.transform.position.z;
            float dist = Mathf.Abs(midAlong - targetAlong);

            // Prefer the widest solid run (capped at comfortable max sign span so a slightly wider far run doesn't beat a big run right in front of the guard shack).
            int effLen = Mathf.Min(len, 12);
            int effBest = Mathf.Min(bestLen, 12);
            if (effLen > effBest || (effLen == effBest && dist < bestDist))
            {
                bestStart = s;
                bestEnd = e;
                bestMid = mid;
                bestDist = dist;
            }
            i = j;
        }
        return bestMid;
    }

    private static string BuildSignText(string owner, float boxWidth)
    {
        // Scale line sizes cleanly inside the sign box so both "TAD" and "WAREHOUSING LIMITED" read bold and big from the yard.
        float ownerSize = Mathf.Clamp(boxWidth * 1.45f, 6f, 16f);
        if (owner.Length > 4) ownerSize *= Mathf.Clamp(5.0f / owner.Length, 0.55f, 1f);
        float subSize = Mathf.Clamp(boxWidth * 0.72f, 3.6f, 8.6f);
        return $"<size={ownerSize:F1}><b>{owner}</b></size>\n<line-height=88%><size={subSize:F1}><b>WAREHOUSING LIMITED</b></size>";
    }

    private void EnsureSignObject()
    {
        if (_signGo != null) return;

        var font = ReadableFont.Bold;
        var shader = Resources.Load<Shader>("Campaign/Look/FrontSign");
        if (font == null || shader == null) return;

        _fontAsset = TMP_FontAsset.CreateFontAsset(font);
        if (_fontAsset == null) return;

        _material = new Material(shader) { name = "WarehouseFrontSignMat" };
        _material.SetTexture("_MainTex", _fontAsset.atlasTexture);

        _signGo = new GameObject("WarehouseFrontSign");
        _signGo.transform.SetParent(transform, false);
        _signGo.layer = 2; // Ignore Raycast

        _tmp = _signGo.AddComponent<TextMeshPro>();
        _tmp.font = _fontAsset;
        _tmp.fontSharedMaterial = _material;
        _tmp.alignment = TextAlignmentOptions.Center;
        _tmp.textWrappingMode = TextWrappingModes.NoWrap;
        _tmp.overflowMode = TextOverflowModes.Overflow;
        _tmp.fontSize = 10f;
        _tmp.color = Color.white; // color is driven by the shader's dirty-brown palette
        _tmp.characterSpacing = 3.5f;
        _tmp.lineSpacing = -8f;

        var mr = _signGo.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }
}
