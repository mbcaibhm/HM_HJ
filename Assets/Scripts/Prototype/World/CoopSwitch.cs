using SpaceCoopPrototype.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceCoopPrototype.World
{
    /// <summary>
    /// Co-op power switch near the SpaceStation. Activates while a player is inside
    /// or toggled via E key, turning green to indicate power restored.
    /// </summary>
    public class CoopSwitch : NetworkBehaviour
    {
        public NetworkVariable<bool> IsActivated = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Renderer _renderer3D;
        private SpriteRenderer _renderer2D;
        private bool _localPlayerInZone;

        private void Awake()
        {
            _renderer3D = GetComponent<Renderer>();
            _renderer2D = GetComponent<SpriteRenderer>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            IsActivated.OnValueChanged += (_, active) => UpdateVisual(active);
            UpdateVisual(IsActivated.Value);
        }

        private void Update()
        {
            if (_localPlayerInZone && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                ToggleSwitchServerRpc();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent<SpacePlayerBase>(out var p))
            {
                if (p.IsOwner) _localPlayerInZone = true;
                if (IsServer) IsActivated.Value = true;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.TryGetComponent<SpacePlayerBase>(out var p))
            {
                if (p.IsOwner) _localPlayerInZone = false;
                if (IsServer && NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClientsList.Count > 1)
                {
                    IsActivated.Value = false;
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.TryGetComponent<SpacePlayerBase>(out var p))
            {
                if (p.IsOwner) _localPlayerInZone = true;
                if (IsServer) IsActivated.Value = true;
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.TryGetComponent<SpacePlayerBase>(out var p))
            {
                if (p.IsOwner) _localPlayerInZone = false;
                if (IsServer && NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClientsList.Count > 1)
                {
                    IsActivated.Value = false;
                }
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ToggleSwitchServerRpc()
        {
            IsActivated.Value = !IsActivated.Value;
        }

        private void UpdateVisual(bool active)
        {
            Color c = active ? new Color(0.2f, 1f, 0.45f, 1f) : new Color(1f, 0.45f, 0.15f, 1f);
            if (_renderer3D != null) _renderer3D.material.color = c;
            if (_renderer2D != null) _renderer2D.color = c;
        }
    }
}
