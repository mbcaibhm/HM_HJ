using System.Collections.Generic;
using SpaceCoopPrototype.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceCoopPrototype.Coop
{
    /// <summary>
    /// Connects two spacewalking players with a LineRenderer tether rope (press F to toggle).
    /// Gently pulls players together when stretched beyond slackLength.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class PlayerTetherRope : NetworkBehaviour
    {
        [SerializeField] private float maxAttachDistance = 12f;
        [SerializeField] private float slackLength = 3.5f;
        [SerializeField] private float pullStrength = 8f;

        public NetworkVariable<bool> IsTethered = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private LineRenderer _lr;

        private void Awake()
        {
            _lr = GetComponent<LineRenderer>();
            _lr.positionCount = 2;
            _lr.startWidth = 0.06f;
            _lr.endWidth = 0.06f;
            _lr.enabled = false;
            _lr.material = new Material(Shader.Find("Sprites/Default"));
            _lr.startColor = new Color(0.4f, 0.9f, 1f, 0.9f);
            _lr.endColor = new Color(0.4f, 0.9f, 1f, 0.9f);
        }

        private void Update()
        {
            if (IsOwner && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                ToggleTetherServerRpc();
            }

            SpacePlayerBase partner = FindPartner();
            if (IsTethered.Value && partner != null)
            {
                _lr.enabled = true;
                _lr.SetPosition(0, transform.position);
                _lr.SetPosition(1, partner.transform.position);
            }
            else
            {
                _lr.enabled = false;
            }
        }

        private void FixedUpdate()
        {
            if (!IsServer || !IsTethered.Value) return;

            SpacePlayerBase partner = FindPartner();
            if (partner == null)
            {
                IsTethered.Value = false;
                return;
            }

            Vector3 diff = partner.transform.position - transform.position;
            float dist = diff.magnitude;
            if (dist > slackLength && dist > 0.001f)
            {
                Vector3 dir = diff / dist;
                float stretch = dist - slackLength;
                if (TryGetComponent<SpacePlayerBase>(out var selfPlayer))
                {
                    selfPlayer.ApplyExternalForce(dir * (stretch * pullStrength * 0.5f));
                }
                partner.ApplyExternalForce(-dir * (stretch * pullStrength * 0.5f));
            }
        }

        [ServerRpc]
        private void ToggleTetherServerRpc()
        {
            if (IsTethered.Value)
            {
                IsTethered.Value = false;
                return;
            }

            SpacePlayerBase partner = FindPartner();
            if (partner != null && Vector3.Distance(transform.position, partner.transform.position) <= maxAttachDistance)
            {
                IsTethered.Value = true;
            }
        }

        private SpacePlayerBase FindPartner()
        {
            var players = FindObjectsByType<SpacePlayerBase>(FindObjectsSortMode.None);
            foreach (var p in players)
            {
                if (p.gameObject != gameObject)
                {
                    return p;
                }
            }
            return null;
        }
    }
}
