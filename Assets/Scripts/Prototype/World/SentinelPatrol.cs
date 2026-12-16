using SpaceCoopPrototype.Player;
using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.World
{
    /// <summary>
    /// Simple patrolling security sentinel drone that knocks back players and drains oxygen on contact.
    /// </summary>
    public class SentinelPatrol : NetworkBehaviour
    {
        [SerializeField] private Vector3 patrolOffset = new(0f, 2.5f, 0f);
        [SerializeField] private float patrolSpeed = 1.5f;
        [SerializeField] private float knockbackForce = 6f;
        [SerializeField] private float oxygenDamage = 15f;

        private Vector3 _startPos;

        private void Awake()
        {
            _startPos = transform.position;
        }

        private void Update()
        {
            if (!IsServer && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) return;

            float t = (Mathf.Sin(Time.time * patrolSpeed) + 1f) * 0.5f;
            transform.position = Vector3.Lerp(_startPos - patrolOffset, _startPos + patrolOffset, t);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer) return;
            if (other.TryGetComponent<SpacePlayerBase>(out var player))
            {
                Vector3 dir = (other.transform.position - transform.position).normalized;
                player.ApplyHazardHit(dir * knockbackForce, oxygenDamage);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsServer) return;
            if (other.TryGetComponent<SpacePlayerBase>(out var player))
            {
                Vector3 dir = (other.transform.position - transform.position);
                dir.z = 0f;
                player.ApplyHazardHit(dir.normalized * knockbackForce, oxygenDamage);
            }
        }
    }
}
