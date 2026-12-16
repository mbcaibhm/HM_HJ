using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceCoopPrototype.Player
{
    /// <summary>
    /// Shared networked player state for both 2D and 3D spacewalk prototypes:
    /// Oxygen, Booster energy, hazard knockback, and spawn reset.
    /// </summary>
    public abstract class SpacePlayerBase : NetworkBehaviour
    {
        public static SpacePlayerBase LocalPlayer { get; private set; }

        [Header("Survival Resources")]
        [SerializeField] protected float maxOxygen = 100f;
        [SerializeField] protected float oxygenDrainPerSecond = 1.5f;
        [SerializeField] protected float maxBooster = 100f;
        [SerializeField] protected float boosterDrainPerSecond = 22f;
        [SerializeField] protected float boosterRegenPerSecond = 10f;

        public NetworkVariable<float> Oxygen = new(100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> Booster = new(100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        protected Vector3 SpawnPosition;
        protected bool IsBoosting;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsServer)
            {
                GameObject spawnPoint = GameObject.Find("PlayerSpawn");
                Vector3 basePos = spawnPoint != null ? spawnPoint.transform.position : transform.position;
                // Offset Player 2 slightly so two players don't overlap on spawn.
                if (OwnerClientId != 0)
                {
                    basePos += new Vector3(1.0f, 0f, 0f);
                }
                transform.position = basePos;
                Oxygen.Value = maxOxygen;
                Booster.Value = maxBooster;
            }

            SpawnPosition = transform.position;

            if (IsOwner)
            {
                LocalPlayer = this;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && LocalPlayer == this)
            {
                LocalPlayer = null;
            }
            base.OnNetworkDespawn();
        }

        protected virtual void Update()
        {
            if (IsOwner && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                RequestRespawnServerRpc();
            }

            if (!IsServer) return;

            // Drain oxygen gradually during EVA.
            Oxygen.Value = Mathf.Max(0f, Oxygen.Value - oxygenDrainPerSecond * Time.deltaTime);

            if (IsBoosting)
            {
                Booster.Value = Mathf.Max(0f, Booster.Value - boosterDrainPerSecond * Time.deltaTime);
            }
            else
            {
                Booster.Value = Mathf.Min(maxBooster, Booster.Value + boosterRegenPerSecond * Time.deltaTime);
            }

            // If oxygen hits zero, respawn back at ship02 start.
            if (Oxygen.Value <= 0f)
            {
                RespawnServer();
            }
        }

        public void Refill(float oxygenAmount, float boosterAmount)
        {
            if (!IsServer) return;
            Oxygen.Value = Mathf.Min(maxOxygen, Oxygen.Value + oxygenAmount);
            Booster.Value = Mathf.Min(maxBooster, Booster.Value + boosterAmount);
        }

        public abstract void ApplyExternalForce(Vector3 force);
        public abstract void ApplyHazardHit(Vector3 impulse, float oxygenDamage);

        [ServerRpc]
        private void RequestRespawnServerRpc()
        {
            RespawnServer();
        }

        protected virtual void RespawnServer()
        {
            transform.position = SpawnPosition;
            Oxygen.Value = maxOxygen;
            Booster.Value = maxBooster;
        }
    }
}
