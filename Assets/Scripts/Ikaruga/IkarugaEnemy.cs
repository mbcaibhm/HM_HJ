using SpaceCoopPrototype.Flight;
using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Ikaruga
{
    /// <summary>
    /// Polarity-aligned enemy ship (Cyan or Orange) flying toward the FlightRig.
    /// Opposite-polarity player shots deal 2x damage!
    /// </summary>
    public class IkarugaEnemy : NetworkBehaviour
    {
        public NetworkVariable<int> EnemyPolarity = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        [SerializeField] private Material cyanMaterial;
        [SerializeField] private Material orangeMaterial;

        private GameObject _projPrefab;
        private GameObject _powerUpPrefab;
        private int _hp = 40;
        private float _speed = 6f;
        private float _fireTimer = 1.2f;
        private float _lifeTimer = 8f;
        private bool _despawned;

        public void Configure(Polarity pol, int hp, float speed, GameObject projPrefab, GameObject powerUpPrefab)
        {
            EnemyPolarity.Value = (int)pol;
            _hp = hp;
            _speed = speed;
            _projPrefab = projPrefab;
            _powerUpPrefab = powerUpPrefab;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            EnemyPolarity.OnValueChanged += (_, val) => ApplyColor((Polarity)val);
            ApplyColor((Polarity)EnemyPolarity.Value);
        }

        private void ApplyColor(Polarity pol)
        {
            Material mat = pol == Polarity.Cyan ? cyanMaterial : orangeMaterial;
            if (mat == null) return;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
            }
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || _despawned) return;

            if (IkarugaRailController.Instance != null)
            {
                Transform frame = IkarugaRailController.Instance.GameplayFrame;
                Vector3 localPos = frame.InverseTransformPoint(transform.position);
                localPos.x = 0f;
                localPos.z -= _speed * Time.deltaTime;

                // Steer around any nearby debris so enemies never clip through asteroids
                foreach (var d in FindObjectsByType<IkarugaDebrisObstacle>(FindObjectsSortMode.None))
                {
                    Vector3 dLocal = frame.InverseTransformPoint(d.transform.position);
                    float dz = localPos.z - dLocal.z;
                    float dy = localPos.y - dLocal.y;
                    if (Mathf.Abs(dz) < 2.6f && Mathf.Abs(dy) < 1.9f)
                    {
                        float dir = dy >= 0f ? 1f : -1f;
                        localPos.y = Mathf.Clamp(localPos.y + dir * 4.5f * Time.deltaTime, -3.8f, 3.8f);
                    }
                }

                transform.position = frame.TransformPoint(localPos);
                transform.rotation = Quaternion.LookRotation(-frame.forward, frame.up);
            }

            _fireTimer -= Time.deltaTime;
            if (_fireTimer <= 0f && _projPrefab != null && IkarugaRailController.Instance != null)
            {
                _fireTimer = Random.Range(1.3f, 2.4f);
                Vector3 dir = -IkarugaRailController.Instance.GameplayFrame.forward;
                var shot = Instantiate(_projPrefab, transform.position + dir * 0.6f, Quaternion.LookRotation(dir));
                shot.transform.localScale = new Vector3(0.14f, 0.14f, 0.24f);
                shot.GetComponent<NetworkObject>().Spawn(true);
                shot.GetComponent<IkarugaProjectile>().Initialize(0, dir, 12f, 20, (Polarity)EnemyPolarity.Value, false, isEnemy: true);
            }

            _lifeTimer -= Time.deltaTime;
            if (_lifeTimer <= 0f)
            {
                SafeDespawn();
            }
        }

        public void TakeDamage(int amount, Polarity shotPolarity, ulong attackerId)
        {
            if (!IsServer || !IsSpawned || _despawned) return;

            float mult = ((int)shotPolarity != EnemyPolarity.Value) ? 2f : 0.6f;
            _hp -= Mathf.RoundToInt(amount * mult);
            if (_hp > 0) return;

            if (NetworkManager.Singleton != null &&
                NetworkManager.Singleton.ConnectedClients.TryGetValue(attackerId, out var client) &&
                client.PlayerObject != null &&
                client.PlayerObject.TryGetComponent<IkarugaPlayer>(out var player))
            {
                player.AddScore(200);
                player.AddCharge(10f);
            }

            if (_powerUpPrefab != null && Random.value <= 0.45f)
            {
                var drop = Instantiate(_powerUpPrefab, transform.position, Quaternion.identity);
                drop.GetComponent<NetworkObject>().Spawn(true);
                var pu = drop.GetComponent<FlightPowerUp>();
                pu.Kind.Value = Random.value < 0.6f ? (int)PowerUpType.MissileUpgrade : (int)PowerUpType.ChargeBoost;
            }

            SafeDespawn();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer || !IsSpawned || _despawned) return;
            if (other.TryGetComponent<IkarugaPlayer>(out var player))
            {
                player.TakeDamage(25);
                SafeDespawn();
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
