using UnityEngine;

namespace GameCore.TitleMenu
{
    /// <summary>Spins a transform about a local axis at a steady rate (the ceiling fan). Unscaled time.</summary>
    public class TitleSpin : MonoBehaviour
    {
        public Vector3 localAxis = Vector3.up;
        public float degreesPerSecond = 40f;

        private void Update() =>
            transform.Rotate(localAxis, degreesPerSecond * Time.unscaledDeltaTime, Space.Self);
    }
}
