using SpaceCoopPrototype.Player;
using UnityEngine;

namespace SpaceCoopPrototype.World
{
    /// <summary>
    /// Refills Oxygen and Booster energy for any spacewalking player inside its trigger zone.
    /// </summary>
    public class SupplyPod : MonoBehaviour
    {
        [SerializeField] private float oxygenPerSecond = 35f;
        [SerializeField] private float boosterPerSecond = 50f;

        private void OnTriggerStay(Collider other)
        {
            if (other.TryGetComponent<SpacePlayerBase>(out var player) && player.IsServer)
            {
                player.Refill(oxygenPerSecond * Time.deltaTime, boosterPerSecond * Time.deltaTime);
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (other.TryGetComponent<SpacePlayerBase>(out var player) && player.IsServer)
            {
                player.Refill(oxygenPerSecond * Time.deltaTime, boosterPerSecond * Time.deltaTime);
            }
        }
    }
}
