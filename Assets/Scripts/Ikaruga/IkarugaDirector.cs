using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Ikaruga
{
    /// <summary>
    /// Spawns polarity enemy waves and Debris Slalom obstacles ahead of GameplayFrame.
    /// Ensures enemies and debris spawn on separate Y lanes so they never pass through each other.
    /// Pauses spawning during Camera Event transitions so camera work stays clean.
    /// </summary>
    public class IkarugaDirector : NetworkBehaviour
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private GameObject debrisPrefab;
        [SerializeField] private GameObject projPrefab;
        [SerializeField] private GameObject powerUpPrefab;

        [SerializeField] private float enemyInterval = 1.8f;
        [SerializeField] private float debrisInterval = 1.3f;
        [SerializeField] private float minLaneSeparation = 2.0f;

        private float _enemyTimer = 1f;
        private float _debrisTimer = 0.8f;

        private float _lastEnemyY = 999f;
        private float _lastEnemyTime = -99f;
        private float _lastDebrisY = 999f;
        private float _lastDebrisTime = -99f;

        private void Update()
        {
            if (!IsServer || IkarugaRailController.Instance == null) return;

            // Do not spawn enemies or obstacles during special Camera Event transitions.
            if (IkarugaRailController.Instance.IsInCameraEvent) return;

            Transform frame = IkarugaRailController.Instance.GameplayFrame;
            RailViewMode mode = IkarugaRailController.Instance.CurrentViewMode;

            _enemyTimer -= Time.deltaTime;
            if (_enemyTimer <= 0f && enemyPrefab != null)
            {
                _enemyTimer = enemyInterval;
                SpawnEnemyAhead(frame);
            }

            // Spawn staggered asteroid clusters (2-3 rocks) instead of a single-file line
            _debrisTimer -= Time.deltaTime;
            if (_debrisTimer <= 0f && debrisPrefab != null)
            {
                bool isDebrisSlalom = IkarugaRailController.Instance.CurrentSectionIndex.Value == 2;
                _debrisTimer = isDebrisSlalom ? 2.2f : 3.4f;
                SpawnDebrisCluster(frame, isDebrisSlalom ? 3 : 2);
            }
        }

        private bool TryPickSeparatedY(Transform frame, float minY, float maxY, float avoidY, float avoidTime, bool avoidDebris, out float chosenY)
        {
            chosenY = 0f;

            for (int attempt = 0; attempt < 16; attempt++)
            {
                float candidate = Random.Range(minY, maxY);
                float minDist = 999f;

                if (Time.time - avoidTime < 3.5f)
                {
                    minDist = Mathf.Min(minDist, Mathf.Abs(candidate - avoidY));
                }

                if (avoidDebris)
                {
                    foreach (var d in FindObjectsByType<IkarugaDebrisObstacle>(FindObjectsSortMode.None))
                    {
                        float dy = frame.InverseTransformPoint(d.transform.position).y;
                        minDist = Mathf.Min(minDist, Mathf.Abs(candidate - dy));
                    }
                }
                else
                {
                    foreach (var e in FindObjectsByType<IkarugaEnemy>(FindObjectsSortMode.None))
                    {
                        float ey = frame.InverseTransformPoint(e.transform.position).y;
                        minDist = Mathf.Min(minDist, Mathf.Abs(candidate - ey));
                    }
                }

                if (minDist >= minLaneSeparation)
                {
                    chosenY = candidate;
                    return true;
                }
            }

            return false;
        }

        private void SpawnEnemyAhead(Transform frame)
        {
            if (!TryPickSeparatedY(frame, -3.2f, 3.2f, _lastDebrisY, _lastDebrisTime, avoidDebris: true, out float y))
            {
                _enemyTimer = 0.4f;
                return;
            }
            _lastEnemyY = y;
            _lastEnemyTime = Time.time;

            Vector3 spawnPos = frame.TransformPoint(new Vector3(0f, y, 14f));
            Quaternion rot = Quaternion.LookRotation(-frame.forward, frame.up);

            var obj = Instantiate(enemyPrefab, spawnPos, rot);
            obj.GetComponent<NetworkObject>().Spawn(true);

            Polarity pol = Random.value < 0.5f ? Polarity.Cyan : Polarity.Orange;
            obj.GetComponent<IkarugaEnemy>().Configure(pol, 40, 7f, projPrefab, powerUpPrefab);
        }

        private void SpawnDebrisCluster(Transform frame, int count)
        {
            float prevY = 999f;
            for (int i = 0; i < count; i++)
            {
                if (!TryPickSeparatedY(frame, -3.8f, 3.8f, _lastEnemyY, _lastEnemyTime, avoidDebris: false, out float y))
                {
                    continue;
                }

                // Keep cluster rocks vertically spread from each other too
                if (Mathf.Abs(y - prevY) < 1.8f)
                {
                    y = y > 0f ? Mathf.Max(-3.8f, y - 2.4f) : Mathf.Min(3.8f, y + 2.4f);
                }
                prevY = y;

                _lastDebrisY = y;
                _lastDebrisTime = Time.time;

                float zOffset = 14.5f + i * Random.Range(2.0f, 3.2f);
                Vector3 spawnPos = frame.TransformPoint(new Vector3(0f, y, zOffset));
                var obj = Instantiate(debrisPrefab, spawnPos, Random.rotation);
                obj.transform.localScale = Vector3.one * Random.Range(0.75f, 1.55f);
                obj.GetComponent<NetworkObject>().Spawn(true);

                if (obj.TryGetComponent<IkarugaDebrisObstacle>(out var debris))
                {
                    debris.SetDriftSpeed(Random.Range(3.8f, 5.4f));
                }
            }
        }
    }
}
