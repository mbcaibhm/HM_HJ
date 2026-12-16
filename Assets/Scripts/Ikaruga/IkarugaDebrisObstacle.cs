using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Ikaruga
{
    /// <summary>
    /// Large rotating space debris obstacle that players must dodge in Back-View slalom sections
    /// or blast apart with heavy fire.
    /// </summary>
    public class IkarugaDebrisObstacle : NetworkBehaviour
    {
        [SerializeField] private int health = 120;
        [SerializeField] private float driftSpeed = 4.5f;
        [SerializeField] private float normalizedVisualSize = 1.0f;
        [SerializeField] private Mesh[] rockMeshes;

        public NetworkVariable<int> RockMeshIndex = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Vector3 _rotSpeed;
        private float _lifeTimer = 10f;
        private Transform _visualChild;
        private bool _despawned;

        public void SetDriftSpeed(float speed)
        {
            driftSpeed = speed;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            int flightLayer = LayerMask.NameToLayer("FlightGameplay");
            if (flightLayer != -1) gameObject.layer = flightLayer;

            _rotSpeed = new Vector3(Random.Range(-40f, 40f), Random.Range(-40f, 40f), Random.Range(-40f, 40f));

            if (IsServer && rockMeshes != null && rockMeshes.Length > 0)
            {
                RockMeshIndex.Value = Random.Range(0, rockMeshes.Length);
            }

            RockMeshIndex.OnValueChanged += (_, idx) => ApplyRockMesh(idx);
            ApplyRockMesh(RockMeshIndex.Value);
        }

        private void ApplyRockMesh(int idx)
        {
            if (rockMeshes == null || rockMeshes.Length == 0) return;
            Mesh mesh = rockMeshes[Mathf.Clamp(idx, 0, rockMeshes.Length - 1)];
            if (mesh == null) return;

            if (_visualChild == null)
            {
                var existing = transform.Find("Visual");
                if (existing != null)
                {
                    _visualChild = existing;
                }
                else
                {
                    var go = new GameObject("Visual");
                    go.transform.SetParent(transform, false);
                    var childMf = go.AddComponent<MeshFilter>();
                    var childMr = go.AddComponent<MeshRenderer>();

                    var rootMr = GetComponent<MeshRenderer>();
                    if (rootMr != null)
                    {
                        childMr.sharedMaterial = rootMr.sharedMaterial;
                        rootMr.enabled = false;
                    }
                    _visualChild = go.transform;
                }
            }

            _visualChild.gameObject.layer = gameObject.layer;
            var mf = _visualChild.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = mesh;

            Bounds b = mesh.bounds;
            float maxDim = Mathf.Max(0.0001f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            float scale = normalizedVisualSize / maxDim;
            _visualChild.localScale = Vector3.one * scale;
            _visualChild.localPosition = -b.center * scale;
        }

        private void Update()
        {
            transform.Rotate(_rotSpeed * Time.deltaTime);

            if (!IsServer || !IsSpawned || _despawned) return;

            if (IkarugaRailController.Instance != null)
            {
                Transform frame = IkarugaRailController.Instance.GameplayFrame;
                Vector3 localPos = frame.InverseTransformPoint(transform.position);
                localPos.x = 0f;
                localPos.z -= driftSpeed * Time.deltaTime;
                transform.position = frame.TransformPoint(localPos);
                if (localPos.z < -15f)
                {
                    SafeDespawn();
                    return;
                }
            }

            _lifeTimer -= Time.deltaTime;
            if (_lifeTimer <= 0f)
            {
                SafeDespawn();
            }
        }

        public void TakeDamage(int amount)
        {
            if (!IsServer || !IsSpawned || _despawned) return;
            health -= amount;
            if (health <= 0)
            {
                SafeDespawn();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer || !IsSpawned || _despawned) return;
            if (other.TryGetComponent<IkarugaPlayer>(out var player))
            {
                player.TakeDamage(30);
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
