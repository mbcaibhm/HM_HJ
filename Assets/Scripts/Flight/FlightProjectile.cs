using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Flight
{
    /// <summary>
    /// Networked projectile for player missiles, piercing mega-charge beams, and enemy shots.
    /// </summary>
    public class FlightProjectile : NetworkBehaviour
    {
        private ulong _ownerId;
        private Vector3 _direction = Vector3.right;
        private float _speed = 18f;
        private int _damage = 15;
        private bool _isCharged;
        private bool _isEnemy;
        private float _lifeTimer = 3.5f;
        private bool _despawned;

        public void Initialize(ulong ownerId, Vector3 dir, float speed, int damage, bool isCharged, bool isEnemy)
        {
            _ownerId = ownerId;
            _direction = dir.normalized;
            _speed = speed;
            _damage = damage;
            _isCharged = isCharged;
            _isEnemy = isEnemy;
            UpdateVisualClientRpc(isCharged, isEnemy);
        }

        [Rpc(SendTo.Everyone)]
        private void UpdateVisualClientRpc(bool isCharged, bool isEnemy)
        {
            var r = GetComponent<Renderer>();
            if (r == null) return;
            r.material.color = isEnemy
                ? new Color(1f, 0.25f, 0.2f)
                : isCharged
                    ? new Color(0.2f, 1f, 1f)
                    : new Color(1f, 0.9f, 0.25f);
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || _despawned) return;

            transform.position += _direction * (_speed * Time.deltaTime);
            _lifeTimer -= Time.deltaTime;
            if (_lifeTimer <= 0f || Mathf.Abs(transform.position.x) > 15f || Mathf.Abs(transform.position.y) > 9f)
            {
                SafeDespawn();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer || !IsSpawned || _despawned) return;

            if (_isEnemy)
            {
                if (other.TryGetComponent<FlightPlayer>(out var player))
                {
                    player.TakeDamage(_damage);
                    SafeDespawn();
                }
            }
            else
            {
                if (other.TryGetComponent<FlightEnemy>(out var enemy))
                {
                    enemy.TakeDamage(_damage, _ownerId);
                    if (!_isCharged)
                    {
                        SafeDespawn();
                    }
                }
            }
        }

        private void SafeDespawn()
        {
            if (_despawned) return;
            _despawned = true;
            if (NetworkObject != null && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
        }
    }
}
