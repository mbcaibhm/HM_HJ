using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Flight
{
    /// <summary>
    /// Networked polarity-colored projectile for both player and enemy ships.
    /// </summary>
    public class FlightProjectile : NetworkBehaviour
    {
        private ulong _ownerId;
        private Vector3 _dir = Vector3.forward;
        private Vector3 _localPos;
        private Vector3 _localDir = Vector3.forward;
        private bool _useRailFrame;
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

            if (FlightRailController.Instance != null)
            {
                Transform frame = FlightRailController.Instance.GameplayFrame;
                _localPos = frame.InverseTransformPoint(transform.position);
                _localPos.x = 0f;
                _localDir = frame.InverseTransformDirection(_dir);
                _localDir.x = 0f;
                _localDir = _localDir.sqrMagnitude > 0.0001f ? _localDir.normalized : Vector3.forward;
                _useRailFrame = true;
            }
            else
            {
                _useRailFrame = false;
            }

            SyncColorClientRpc((int)polarity, charged, isEnemy);
        }

        [Rpc(SendTo.Everyone)]
        private void SyncColorClientRpc(int polarityInt, bool charged, bool isEnemy)
        {
            var r = GetComponent<Renderer>();
            if (r == null) return;

            Polarity pol = (Polarity)polarityInt;
            Color c = pol == Polarity.Cyan
                ? new Color(0.0f, 0.92f, 1.0f)
                : new Color(1.0f, 0.36f, 0.0f);

            if (isEnemy) c = pol == Polarity.Cyan
                ? new Color(0.0f, 0.85f, 1.0f)
                : new Color(1.0f, 0.32f, 0.0f);

            float hdrBoost = charged ? 1.45f : 1.15f;
            Material mat = r.material;
            if (mat.shader == null || mat.shader.name != "SpaceCoop/LaserBullet")
            {
                Shader laserShader = Shader.Find("SpaceCoop/LaserBullet");
                if (laserShader != null) mat.shader = laserShader;
            }

            Color hdrLaser = c * hdrBoost;
            hdrLaser.a = 1f;
            mat.SetColor("_Color", hdrLaser);

            Color core = Color.Lerp(c * 1.25f, Color.white, 0.45f) * (charged ? 1.6f : 1.3f);
            core.a = 1f;
            mat.SetColor("_CoreColor", core);
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || _despawned) return;

            if (_useRailFrame && FlightRailController.Instance != null)
            {
                Transform frame = FlightRailController.Instance.GameplayFrame;
                _localPos += _localDir * (_speed * Time.deltaTime);
                transform.position = frame.TransformPoint(_localPos);

                Vector3 worldDir = frame.TransformDirection(_localDir);
                if (worldDir.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(worldDir, frame.up);
                }

                if (Mathf.Abs(_localPos.z) > 16f || Mathf.Abs(_localPos.y) > 10f)
                {
                    SafeDespawn();
                    return;
                }
            }
            else
            {
                transform.position += _dir * (_speed * Time.deltaTime);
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
                if (other.TryGetComponent<FlightPlayer>(out var player))
                {
                    player.OnHitByEnemyBullet(_polarity, _damage);
                    SafeDespawn();
                }
            }
            else
            {
                if (other.TryGetComponent<FlightEnemy>(out var enemy))
                {
                    enemy.TakeDamage(_damage, _polarity, _ownerId);
                    if (!_isCharged) SafeDespawn();
                }
                else if (other.TryGetComponent<FlightDebrisObstacle>(out var debris))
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
