using SpaceCoopPrototype.Network;
using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.World
{
    /// <summary>
    /// Opens the SpaceStation hatch/barrier once all linked CoopSwitches are activated simultaneously.
    /// </summary>
    public class CoopHatchPuzzle : NetworkBehaviour
    {
        [SerializeField] private CoopSwitch[] switches;
        [SerializeField] private Vector3 openOffset = new(0f, 3.5f, 0f);
        [SerializeField] private float openSpeed = 3f;

        public NetworkVariable<bool> IsOpen = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Vector3 _closedPos;

        private void Awake()
        {
            _closedPos = transform.position;
        }

        private void Update()
        {
            if (IsServer && !IsOpen.Value && switches != null && switches.Length > 0)
            {
                int activeCount = 0;
                foreach (var sw in switches)
                {
                    if (sw != null && sw.IsActivated.Value) activeCount++;
                }

                if (MultiplayerSessionManager.Instance != null)
                {
                    MultiplayerSessionManager.Instance.MissionStatus = $"Activate Hatch Switches ({activeCount}/{switches.Length})";
                }

                if (activeCount >= switches.Length)
                {
                    IsOpen.Value = true;
                }
            }

            if (IsOpen.Value)
            {
                if (MultiplayerSessionManager.Instance != null)
                {
                    MultiplayerSessionManager.Instance.MissionStatus = "Hatch Open! Enter the SpaceStation!";
                }
                transform.position = Vector3.Lerp(transform.position, _closedPos + openOffset, Time.deltaTime * openSpeed);
            }
        }
    }
}
