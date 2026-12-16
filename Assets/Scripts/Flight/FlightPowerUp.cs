using SpaceCoopPrototype.Ikaruga;
using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Flight
{
    public enum PowerUpType
    {
        MissileUpgrade = 0,
        ChargeBoost = 1
    }

    /// <summary>
    /// Drifting Gradius-style power-up capsule dropped by defeated enemies.
    /// </summary>
    public class FlightPowerUp : NetworkBehaviour
    {
        public NetworkVariable<int> Kind = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        [SerializeField] private float driftSpeed = 2.2f;
        private bool _despawned;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            int flightLayer = LayerMask.NameToLayer("FlightGameplay");
            if (flightLayer != -1) gameObject.layer = flightLayer;

            Kind.OnValueChanged += (_, val) => ApplyColor((PowerUpType)val);
            ApplyColor((PowerUpType)Kind.Value);
        }

        private void ApplyColor(PowerUpType type)
        {
            var r = GetComponent<Renderer>();
            if (r != null)
            {
                r.material.color = type == PowerUpType.MissileUpgrade
                    ? new Color(1f, 0.45f, 0.1f)   // Orange: Missile Upgrade
                    : new Color(0.2f, 0.9f, 1f);   // Cyan: Charge Energy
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
                localPos.z -= driftSpeed * Time.deltaTime;
                transform.position = frame.TransformPoint(localPos);
                transform.Rotate(0f, 120f * Time.deltaTime, 60f * Time.deltaTime);
                if (localPos.z < -14f) SafeDespawn();
            }
            else
            {
                transform.position += Vector3.left * (driftSpeed * Time.deltaTime);
                transform.Rotate(0f, 120f * Time.deltaTime, 60f * Time.deltaTime);
                if (transform.position.x < -13f) SafeDespawn();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsServer || !IsSpawned || _despawned) return;

            if (other.TryGetComponent<FlightPlayer>(out var flightPlayer))
            {
                if ((PowerUpType)Kind.Value == PowerUpType.MissileUpgrade)
                    flightPlayer.ApplyUpgrade();
                else
                    flightPlayer.AddCharge(35f);

                SafeDespawn();
            }
            else if (other.TryGetComponent<IkarugaPlayer>(out var ikarugaPlayer))
            {
                if ((PowerUpType)Kind.Value == PowerUpType.MissileUpgrade)
                    ikarugaPlayer.ApplyUpgrade();
                else
                    ikarugaPlayer.AddCharge(35f);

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
