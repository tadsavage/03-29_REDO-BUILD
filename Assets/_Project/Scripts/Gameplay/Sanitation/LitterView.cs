using UnityEngine;

/// <summary>Draws all the litter in one go: four shapes, one material, no objects and no colliders (2026-12-24).</summary>
public class LitterView : MonoBehaviour
{
    private static readonly string[] Names = { "LitterFilm", "LitterBoard", "LitterCan", "LitterPaper" };
    private readonly Mesh[] _mesh = new Mesh[4];
    private readonly Matrix4x4[][] _at = new Matrix4x4[4][];
    private readonly int[] _count = new int[4];
    private Material _mat;
    private int _version = -1;
    private readonly Matrix4x4[][] _parts = new Matrix4x4[3][];
    private readonly int[] _partCount = new int[3];

    private void Awake()
    {
        for (int i = 0; i < 4; i++) { _mesh[i] = Resources.Load<Mesh>("Sanitation/" + Names[i]); _at[i] = new Matrix4x4[LitterRules.MaxOnFloor]; }
        for (int i = 0; i < 3; i++) _parts[i] = new Matrix4x4[LitterRules.MaxOnFloor];
        _mat = Resources.Load<Material>("Sanitation/Sanitation");
    }

    private static int Shape(Litter l) => l.Kind == TrashKind.Plastic ? 0 : l.Kind == TrashKind.Wood ? 1 : l.seed % 2 == 0 ? 2 : 3;

    private void Update()
    {
        if (_mat == null || SceneLookup.Grid == null) return;
        if (_version != LitterService.Version)
        {
            _version = LitterService.Version;
            System.Array.Clear(_count, 0, 4);
            System.Array.Clear(_partCount, 0, 3);
            foreach (var l in LitterService.All)
            {
                if (l.part)
                {
                    int k = ForkliftDebris.Shape(l.seed);
                    if (_partCount[k] < LitterRules.MaxOnFloor) _parts[k][_partCount[k]++] = Matrix4x4.TRS(l.At, ForkliftDebris.Rest(l.seed), Vector3.one * ForkliftDebris.Size(l.seed));
                    continue;
                }
                int s = Shape(l);
                if (_count[s] >= LitterRules.MaxOnFloor) continue;
                float big = (s >= 2 ? 1.5f : 1f) * (0.85f + l.seed % 7 * 0.05f);   // cans and paper a bit too big, or nobody sees them
                _at[s][_count[s]++] = Matrix4x4.TRS(l.At + Vector3.up * 0.01f, Quaternion.Euler(0f, l.seed * 37 % 360, 0f), Vector3.one * big);
            }
        }
        var rp = new RenderParams(_mat) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 1000f), receiveShadows = true, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On };
        for (int s = 0; s < 4; s++) if (_count[s] > 0 && _mesh[s] != null) Graphics.RenderMeshInstanced(rp, _mesh[s], 0, _at[s], _count[s]);
        for (int k = 0; k < 3; k++)
        {
            if (_partCount[k] == 0) continue;
            var paint = new RenderParams(ForkliftDebris.MaterialOf(k)) { worldBounds = rp.worldBounds, receiveShadows = true, shadowCastingMode = rp.shadowCastingMode };
            Graphics.RenderMeshInstanced(paint, ForkliftDebris.MeshOf(k), 0, _parts[k], _partCount[k]);
        }
    }
}
