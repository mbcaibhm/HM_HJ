using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Flight
{
    /// <summary>
    /// Spawns waves of StarSparrow enemy ships from the right edge of the screen.
    /// </summary>
    public class FlightEnemySpawner : NetworkBehaviour
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private GameObject powerUpPrefab;
        [SerializeField] private float spawnInterval = 2.0f;

        public NetworkVariable<int> CurrentWave = new(1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private float _timer = 1f;
        private int _spawnedCount;

        private void Update()
        {
            if (!IsServer || enemyPrefab == null) return;

            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _timer = Mathf.Max(0.75f, spawnInterval - CurrentWave.Value * 0.1f);
                SpawnEnemy();
            }
        }

        private void SpawnEnemy()
        {
            _spawnedCount++;
            CurrentWave.Value = 1 + (_spawnedCount / 8);

            float y = Random.Range(-3.8f, 3.8f);
            Vector3 spawnPos = new Vector3(12.5f, y, 0f);
            var obj = Instantiate(enemyPrefab, spawnPos, Quaternion.Euler(0f, -90f, 0f));
            obj.GetComponent<NetworkObject>().Spawn(true);

            var enemy = obj.GetComponent<FlightEnemy>();
            int hp = 35 + (CurrentWave.Value - 1) * 15;
            float spd = 3.5f + Mathf.Min(3f, CurrentWave.Value * 0.3f);
            float amp = Random.value > 0.4f ? Random.Range(0.6f, 1.6f) : 0f;
            enemy.Configure(hp, spd, amp, projectilePrefab, powerUpPrefab);
        }
    }
}
