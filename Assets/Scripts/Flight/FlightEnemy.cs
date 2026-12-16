using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Flight
{
    /// <summary>
    /// Side-scrolling StarSparrow enemy ship that flies left in sine-wave or straight paths,
    /// fires occasional shots, and drops PowerUps when destroyed.
    /// </summary>
    public class FlightEnemy : NetworkBehaviour
    {
        [SerializeField] private int maxHealth = 45;
        [SerializeField] private float speed = 3.8f;
        [SerializeField] private float waveAmplitude = 1.2f;
        [SerializeField] private float waveFrequency = 2.2f;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private GameObject powerUpPrefab;
        [SerializeField] private float dropChance = 0.4f;

        private int _hp;
        private float _startY;
        private float _elapsed;
        private float _fireTimer;
        private bool _despawned;

        public void Configure(int hp, float moveSpeed, float amp, GameObject projPrefab, GameObject pUpPrefab)
        {
            maxHealth = hp;
            _hp = hp;
            speed = moveSpeed;
            waveAmplitude = amp;
            projectilePrefab = projPrefab;
            powerUpPrefab = pUpPrefab;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _hp = maxHealth;
            _startY = transform.position.y;
            _fireTimer = Random.Range(1.0f, 2.5f);
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || _despawned) return;

            _elapsed += Time.deltaTime;
            Vector3 pos = transform.position;
            pos.x -= speed * Time.deltaTime;
            pos.y = _startY + Mathf.Sin(_elapsed * waveFrequency) * waveAmplitude;
            transform.position = pos;

            _fireTimer -= Time.deltaTime;
            if (_fireTimer <= 0f && projectilePrefab != null && pos.x < 10f && pos.x > -4f)
            {
                _fireTimer = Random.Range(1.8f, 3.2f);
                var shot = Instantiate(projectilePrefab, pos + Vector3.left * 0.8f, Quaternion.identity);
                shot.transform.localScale = Vector3.one * 0.9f;
                shot.GetComponent<NetworkObject>().Spawn(true);
                shot.GetComponent<FlightProjectile>().Initialize(0, Vector3.left, 10f, 20, false, isEnemy: true);
            }

            if (pos.x < -13.5f)
            {
                SafeDespawn();
            }
        }

        public void TakeDamage(int amount, ulong attackerClientId)
        {
            if (!IsServer || !IsSpawned || _despawned) return;
            _hp -= amount;
            if (_hp > 0) return;

            if (NetworkManager.Singleton != null &&
                NetworkManager.Singleton.ConnectedClients.TryGetValue(attackerClientId, out var client) &&
                client.PlayerObject != null &&
                client.PlayerObject.TryGetComponent<FlightPlayer>(out var player))
            {
                player.AddScore(150);
                player.AddCharge(8f);
            }

            if (powerUpPrefab != null && Random.value <= dropChance)
            {
                var drop = Instantiate(powerUpPrefab, transform.position, Quaternion.identity);
                drop.GetComponent<NetworkObject>().Spawn(true);
                var pu = drop.GetComponent<FlightPowerUp>();
                pu.Kind.Value = Random.value < 0.6f ? (int)PowerUpType.MissileUpgrade : (int)PowerUpType.ChargeBoost;
            }

            SafeDespawn();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer || !IsSpawned || _despawned) return;
            if (other.TryGetComponent<FlightPlayer>(out var player))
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
