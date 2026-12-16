using SpaceCoopPrototype.Player;
using UnityEngine;

namespace SpaceCoopPrototype.World
{
    /// <summary>
    /// Pulls spacewalking players toward this object's center (Super Mario Galaxy style gravity well).
    /// Supports both 3D (Trigger Collider) and 2D (Trigger Collider2D).
    /// </summary>
    public class GravityAttractor : MonoBehaviour
    {
        [SerializeField] private float gravityStrength = 6f;

        private void OnTriggerStay(Collider other)
        {
            if (other.TryGetComponent<SpacePlayerBase>(out var player) && player.IsServer)
            {
                Vector3 dir = (transform.position - other.transform.position);
                float dist = Mathf.Max(1f, dir.magnitude);
                player.ApplyExternalForce(dir.normalized * (gravityStrength / dist));
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (other.TryGetComponent<SpacePlayerBase>(out var player) && player.IsServer)
            {
                Vector3 dir = (transform.position - other.transform.position);
                dir.z = 0f;
                float dist = Mathf.Max(1f, dir.magnitude);
                player.ApplyExternalForce(dir.normalized * (gravityStrength / dist));
            }
        }
    }
}
