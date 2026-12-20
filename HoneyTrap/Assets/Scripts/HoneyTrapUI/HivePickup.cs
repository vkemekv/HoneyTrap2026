using UnityEngine;
namespace HoneyTrap
{
    [DisallowMultipleComponent]
    public sealed class HivePickup : MonoBehaviour
    {
        public bool IsRoyal;
        public string pickupId;
        public string Id => string.IsNullOrWhiteSpace(pickupId) ? gameObject.GetInstanceID().ToString() : pickupId;
    }
}
