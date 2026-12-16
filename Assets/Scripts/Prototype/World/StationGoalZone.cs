using SpaceCoopPrototype.Network;
using SpaceCoopPrototype.Player;
using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.World
{
    /// <summary>
    /// Goal trigger at the SpaceStation. Completing it marks the vertical slice mission clear.
    /// </summary>
    public class StationGoalZone : NetworkBehaviour
    {
        public NetworkVariable<bool> MissionCleared = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private void Update()
        {
            if (MissionCleared.Value && MultiplayerSessionManager.Instance != null)
            {
                MultiplayerSessionManager.Instance.MissionStatus = "MISSION CLEAR! Unknown Signal Received...";
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsServer && other.TryGetComponent<SpacePlayerBase>(out _))
            {
                MissionCleared.Value = true;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsServer && other.TryGetComponent<SpacePlayerBase>(out _))
            {
                MissionCleared.Value = true;
            }
        }
    }
}
