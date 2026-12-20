using UnityEngine;
namespace HoneyTrap
{
    [DisallowMultipleComponent]
    public sealed class HivePickup : MonoBehaviour
    {
        Renderer[] visibleParts;
        Collider[] activeColliders;

        internal void HideCollected()
        {
            visibleParts = System.Array.FindAll(GetComponentsInChildren<Renderer>(), part => part.enabled);
            activeColliders = System.Array.FindAll(GetComponentsInChildren<Collider>(), hit => hit.enabled);
            foreach (var part in visibleParts) part.enabled = false;
            foreach (var hit in activeColliders) hit.enabled = false;
            gameObject.SetActive(false);
        }

        internal void Restore()
        {
            foreach (var part in visibleParts) if (part) part.enabled = true;
            foreach (var hit in activeColliders) if (hit) hit.enabled = true;
            gameObject.SetActive(true);
        }

        public bool IsRoyal;
        public string pickupId;
        public string Id => string.IsNullOrWhiteSpace(pickupId) ? gameObject.GetInstanceID().ToString() : pickupId;
    }
}
