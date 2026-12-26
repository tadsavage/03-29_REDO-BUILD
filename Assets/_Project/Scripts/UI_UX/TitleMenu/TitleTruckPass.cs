using System.Collections.Generic;
using UnityEngine;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// Every so often one of the game's trucks rolls slowly past the open dock door, black against the sunset.
    /// Only the truck's meshes are copied (none of its scripts), painted flat dark so no light can reach them;
    /// it still casts a shadow, which sweeps in across the warehouse floor. Runs on unscaled time.
    /// </summary>
    public class TitleTruckPass : MonoBehaviour
    {
        public float speed = 2.2f;                          // m/s
        public float firstWait = 6f;                        // seconds after the menu is up
        public Vector2 waitBetween = new Vector2(30f, 60f); // seconds
        public float laneZ = 19.5f;                         // on the apron, just outside the door (z 16)
        public float groundY = -1.3f;                       // the yard
        public float startX = -14f, endX = 24f;             // both well behind the wall, out of sight through the door

        private const float WheelRadius = 0.52f;

        private Transform _truck;
        private readonly List<Transform> _wheels = new List<Transform>();
        private float _wait;
        private int _direction = 1;   // +1 = left to right
        private bool _driving;

        private void Start()
        {
            _wait = firstWait;
            Build();
        }

        private void Build()
        {
            var prefab = Resources.Load<GameObject>("Prefabs/Truck_LTL");
            var dark = Resources.Load<Material>("TitleTruck/TruckSilhouette");
            var red = Resources.Load<Material>("TitleTruck/TruckTailLight");
            if (prefab == null || dark == null) { enabled = false; return; }

            _truck = new GameObject("PassingTruck").transform;
            Transform source = prefab.transform;
            foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                // Glass and decals are left off: the driver then shows through the open cab window.
                if (!renderer.enabled || !renderer.gameObject.activeSelf || filter == null || filter.sharedMesh == null) continue;
                if (renderer.name.Contains("Glass") || renderer.name.Contains("Decal")) continue;

                var part = new GameObject(renderer.name);
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = part.AddComponent<MeshRenderer>();
                var materials = new Material[filter.sharedMesh.subMeshCount];
                var paint = red != null && renderer.name.StartsWith("SafetyLight") ? red : dark;
                for (int i = 0; i < materials.Length; i++) materials[i] = paint;
                copy.sharedMaterials = materials;
                part.transform.SetPositionAndRotation(source.InverseTransformPoint(renderer.transform.position),
                                                      Quaternion.Inverse(source.rotation) * renderer.transform.rotation);
                part.transform.localScale = renderer.transform.lossyScale;

                if (renderer.name.StartsWith("Wheel"))
                {
                    // The wheels' own pivots sit at the truck's origin, so each one gets an axle at its middle.
                    var axle = new GameObject("Axle").transform;
                    axle.position = part.transform.TransformPoint(filter.sharedMesh.bounds.center);
                    axle.SetParent(_truck, true);
                    part.transform.SetParent(axle, true);
                    _wheels.Add(axle);
                }
                else part.transform.SetParent(_truck, true);
            }
            _truck.SetParent(transform, false);
            _truck.gameObject.SetActive(false);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (!_driving)
            {
                _wait -= dt;
                if (_wait > 0f) return;
                if (FindAnyObjectByType<TitleSplash>() != null) { _wait = firstWait; return; }   // nobody would see it
                Begin(Random.value < 0.5f ? 1 : -1);
                return;
            }

            float step = speed * Mathf.Min(dt, 0.1f);
            var position = _truck.position;
            position.x += step * _direction;
            position.y = groundY + Mathf.Sin(Time.unscaledTime * 9f) * 0.008f;   // a little engine shudder
            _truck.position = position;
            foreach (var wheel in _wheels) wheel.Rotate(_truck.right, step / WheelRadius * Mathf.Rad2Deg, Space.World);

            if ((_direction > 0 && position.x < endX) || (_direction < 0 && position.x > startX)) return;
            _driving = false;
            _truck.gameObject.SetActive(false);
            _wait = Random.Range(waitBetween.x, waitBetween.y);
        }

        /// <summary>Sends the truck past now. +1 drives left to right, -1 right to left.</summary>
        public void Begin(int direction)
        {
            if (_truck == null) return;
            _direction = direction >= 0 ? 1 : -1;
            _truck.SetPositionAndRotation(new Vector3(_direction > 0 ? startX : endX, groundY, laneZ),
                                          Quaternion.Euler(0f, 90f * _direction, 0f));
            _truck.gameObject.SetActive(true);
            _driving = true;
        }
    }
}
