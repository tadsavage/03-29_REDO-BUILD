using UnityEngine;

namespace GameCore.FirstPersonPrototype
{
    public sealed class PrototypeInteractable : MonoBehaviour
    {
        [SerializeField] private string displayName = "Box";

        public string DisplayName => displayName;
        public void SetDisplayName(string value) => displayName = value;

        public void Interact()
        {
            Debug.Log($"[FirstPersonPrototype] Interacted with {displayName}.", this);
        }
    }
}
