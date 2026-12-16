using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Ikaruga
{
    /// <summary>
    /// Networked polarity-colored projectile for both player and enemy ships.
    /// </summary>
    public class IkarugaProjectile : NetworkBehaviour
    {
        private ulong _ownerId;
        private Vector3 _dir = Vector3.forward;
        private float _speed = 22f;
        private int _damage = 16;
        private Polarity _polarity;
        private bool _isCharged;
        private bool _isEnemy;
        private float _lifeTimer = 3.0f;
        private bool _despawned;

        public void Initialize(ulong ownerId, Vector3 dir, float speed, int damage, Polarity polarity, bool charged, bool isEnemy)
        {
            _ownerId = ownerId;
            _dir = dir.normalized;
            _speed = speed;
            _damage = damage;
            _polarity = polarity;
            _isCharged = charged;
            _isEnemy = isEnemy;
            SyncColorClientRpc((int)polarity, charged, isEnemy);
        }

        [Rpc(SendTo.Everyone)]
        private void SyncColorClientRpc(int polarityInt, bool charged, bool isEnemy)
        {
            var r = GetComponent<Renderer>();
            if (r == null) return;

            Polarity pol = (Polarity)polarityInt;
            Color c = pol == Polarity.Cyan
                ? new Color(0.15f, 0.9f, 1f)
                : new Color(1f, 0.45f, 0.1f);

            if (charged) c *= 1.6f;
            if (isEnemy) c = Color.Lerp(c, Color.red, 0.25f);
            r.material.color = c;
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || _despawned) return;

            transform.position += _dir * (_speed * Time.deltaTime);
            if (IkarugaRailController.Instance != null)
            {
                Transform frame = IkarugaRailController.Instance.GameplayFrame;
                Vector3 localPos = frame.InverseTransformPoint(transform.position);
                localPos.x = 0f;
                transform.position = frame.TransformPoint(localPos);
            }

            _lifeTimer -= Time.deltaTime;
            if (_lifeTimer <= 0f)
            {
                SafeDespawn();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer || !IsSpawned || _despawned) return;

            if (_isEnemy)
            {
                if (other.TryGetComponent<IkarugaPlayer>(out var player))
                {
                    player.OnHitByEnemyBullet(_polarity, _damage);
                    SafeDespawn();
                }
            }
            else
            {
                if (other.TryGetComponent<IkarugaEnemy>(out var enemy))
                {
                    enemy.TakeDamage(_damage, _polarity, _ownerId);
                    if (!_isCharged) SafeDespawn();
                }
                else if (other.TryGetComponent<IkarugaDebrisObstacle>(out var debris))
                {
                    debris.TakeDamage(_damage);
                    if (!_isCharged) SafeDespawn();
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
