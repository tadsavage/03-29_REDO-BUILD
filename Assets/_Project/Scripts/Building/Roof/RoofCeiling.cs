using UnityEngine;

namespace GameCore.Building.Roof
{
    /// <summary>
    /// Ceiling height and the fire-marshal rack rule (Mr Savage, 2026-12-20): a rack, plus the tallest pallet
    /// that can sit on its top level, must stay at least 1 m below the ceiling (the roof deck). Applies on the
    /// whole warehouse floor, roofed yet or not, so a legal rack is never buried later by a roof filling in.
    /// Heights are the grid's stack heights (metres above the grid origin, ground included).
    /// </summary>
    public static class RoofCeiling
    {
        public const float StandardWallHeight = 9f;   // Wall.objHeight above the foundation
        public const float ParapetHeight = 0.9f;      // how far the wall top stands above the deck
        public const float FireClearance = 1f;
        public const string NoticeKey = "FireMarshalRackHeight";
        public const string NoticeText =
            "Due to Fire Marshal restrictions, rack must be at least 1 meter below the height of the ceiling.";

        /// <summary>Height a load stands above the rack frame's top. Measured in Play 2026-12-20: a full pallet on a level sits
        /// INSIDE that rack piece (top pallet 6.48 m, frame top 7.11 m), so the frame top already covers "the rack and the cases".</summary>
        public static float TopPalletAllowance = 0f;

        public static float DeckHeight(float groundHeight) => groundHeight + StandardWallHeight - ParapetHeight;

        public static bool RackFits(float groundHeight, float stackHeightAfterPlace) =>
            stackHeightAfterPlace + TopPalletAllowance <= DeckHeight(groundHeight) - FireClearance + 1e-4f;

        public static bool IsRack(ObjDataSO data) => data != null && data.category == "Racking";

        /// <summary>True when placing <paramref name="data"/> at root+offsets would put a rack too close to the ceiling.</summary>
        public static bool IsRackTooTall(PlacementGrid grid, Vector2Int root, Vector2Int[] offsets, ObjDataSO data, GameObject ignore = null)
        {
            if (grid == null || !IsRack(data) || offsets == null) return false;
            int core = Mathf.Min(data.CoreFootprintCellCount, offsets.Length);   // buffer cells are reservations, not rack
            for (int i = 0; i < core; i++)
            {
                var c = root + offsets[i];
                if (!grid.IsInsideGrid(c)) continue;
                float ground = grid.GetGroundHeight(c);
                if (!RackFits(ground, RackStackTop(grid, c, ignore) + data.objHeight)) return true;
            }
            return false;
        }

        /// <summary>Top of the rack frame in a cell: ground (once) + floor tiles + rack pieces. Pallets/cases standing
        /// in the rack are left out on purpose: their objHeight is counted by the grid's stack height but they sit inside a level.</summary>
        public static float RackStackTop(PlacementGrid grid, Vector2Int c, GameObject ignore)
        {
            var list = grid.GetObjectsInCell(c);
            if (list == null) return 0f;
            float h = 0f; bool ground = false;
            foreach (var e in list)
            {
                if (e.isBuffer || e.data == null || e.instance == ignore || (e.instance != null && !e.instance.activeSelf)) continue;
                bool isGround = e.data.category == "Grounds" || e.data.category == "Foundation";
                if (isGround) { if (!ground) { h += e.data.objHeight; ground = true; } }
                else if (e.data.isFloor || IsRack(e.data)) h += e.data.objHeight;
            }
            return h;
        }

        /// <summary>After a load: warn (once) about racks that already break the rule. They are left where they are.</summary>
        public static void LogExistingViolations(PlacementGrid grid)
        {
            if (grid == null) return;
            int count = 0;
            var sample = new System.Text.StringBuilder();
            for (int x = 0; x < grid.Width; x++)
                for (int y = 0; y < grid.Height; y++)
                {
                    var c = new Vector2Int(x, y);
                    var list = grid.GetObjectsInCell(c);
                    if (list == null) continue;
                    bool hasRack = false;
                    foreach (var e in list) if (!e.isBuffer && IsRack(e.data)) { hasRack = true; break; }
                    if (!hasRack || RackFits(grid.GetGroundHeight(c), RackStackTop(grid, c, null))) continue;
                    if (count++ < 6) sample.Append(sample.Length > 0 ? ", " : "").Append(c);
                }
            if (count > 0)
                Debug.LogWarning($"[RoofCeiling] {count} rack cell(s) already stand closer than {FireClearance} m to the ceiling " +
                                 $"(e.g. {sample}). They stay where they are; new racks that tall cannot be placed.");
        }

        /// <summary>Buzzer every time; the notice until the player ticks "Do not show this message again".</summary>
        public static void NotifyBlocked()
        {
            PlayBuzzer();
            ConfirmationModal.ShowNotice(NoticeText, null, NoticeKey);
        }

        // ---------------------------------------------------------------- buzzer

        private static AudioClip _buzzer;
        private static AudioSource _source;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _buzzer = null; _source = null; }

        private static void PlayBuzzer()
        {
            if (_buzzer == null) _buzzer = MakeBuzzer();
            if (_source == null)
            {
                var go = new GameObject("FireMarshalBuzzer") { hideFlags = HideFlags.DontSave };
                Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
                _source.ignoreListenerPause = true;
                _source.volume = 0.55f;
            }
            _source.PlayOneShot(_buzzer);
        }

        /// <summary>Two short low buzzes (140 Hz then 110 Hz), square-ish with a soft edge, ~0.35 s.</summary>
        private static AudioClip MakeBuzzer()
        {
            const int rate = 44100;
            int n = (int)(rate * 0.36f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                bool first = t < 0.16f;
                bool gap = t >= 0.16f && t < 0.19f;
                if (gap) continue;
                float f = first ? 140f : 110f;
                float local = first ? t : t - 0.19f;
                float len = first ? 0.16f : 0.17f;
                float env = Mathf.Clamp01(local / 0.01f) * Mathf.Clamp01((len - local) / 0.03f);
                float s = Mathf.Sin(2f * Mathf.PI * f * t);
                float square = Mathf.Clamp(s * 4f, -1f, 1f);                 // soft-clipped square
                float buzz = 0.6f * square + 0.25f * Mathf.Sin(2f * Mathf.PI * f * 3f * t);
                data[i] = buzz * env * 0.8f;
            }
            var clip = AudioClip.Create("FireMarshalBuzzer", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
