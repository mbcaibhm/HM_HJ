using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceCoopPrototype.Coop
{
    /// <summary>
    /// Broadcasts non-verbal colored signal rings (1: Blue Help, 2: Yellow Come Here, 3: Red Alert)
    /// visible to all connected players, matching the PDF's color-coded radio signal concept.
    /// </summary>
    public class PlayerSignalPing : NetworkBehaviour
    {
        [SerializeField] private float pingDuration = 1.6f;
        [SerializeField] private float maxRadius = 6f;

        private void Update()
        {
            if (!IsOwner || Keyboard.current == null) return;

            var kb = Keyboard.current;
            if (kb.digit1Key.wasPressedThisFrame) SendPingServerRpc(0);
            else if (kb.digit2Key.wasPressedThisFrame) SendPingServerRpc(1);
            else if (kb.digit3Key.wasPressedThisFrame) SendPingServerRpc(2);
        }

        [ServerRpc]
        private void SendPingServerRpc(int signalType)
        {
            BroadcastPingClientRpc(signalType, transform.position);
        }

        [ClientRpc]
        private void BroadcastPingClientRpc(int signalType, Vector3 origin)
        {
            Color pingColor = signalType switch
            {
                0 => new Color(0.25f, 0.75f, 1f, 1f),   // Blue: Help
                1 => new Color(1f, 0.85f, 0.2f, 1f),    // Yellow: Come Here
                _ => new Color(1f, 0.25f, 0.25f, 1f)    // Red: Danger / No Signal
            };

            var ringObj = new GameObject($"SignalPing_{signalType}");
            ringObj.transform.position = origin;
            var ring = ringObj.AddComponent<ExpandingPingRing>();
            ring.Initialize(pingColor, pingDuration, maxRadius);
        }
    }

    internal class ExpandingPingRing : MonoBehaviour
    {
        private LineRenderer _lr;
        private Color _color;
        private float _duration;
        private float _maxRadius;
        private float _elapsed;
        private const int Segments = 36;

        public void Initialize(Color color, float duration, float maxRadius)
        {
            _color = color;
            _duration = duration;
            _maxRadius = maxRadius;

            _lr = gameObject.AddComponent<LineRenderer>();
            _lr.useWorldSpace = false;
            _lr.loop = true;
            _lr.positionCount = Segments;
            _lr.startWidth = 0.08f;
            _lr.endWidth = 0.08f;
            _lr.material = new Material(Shader.Find("Sprites/Default"));
            _lr.startColor = color;
            _lr.endColor = color;

            UpdateCircle(0.2f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            float radius = Mathf.Lerp(0.3f, _maxRadius, t);
            UpdateCircle(radius);

            Color c = _color;
            c.a = 1f - t;
            _lr.startColor = c;
            _lr.endColor = c;

            if (_elapsed >= _duration)
            {
                Destroy(gameObject);
            }
        }

        private void UpdateCircle(float radius)
        {
            for (int i = 0; i < Segments; i++)
            {
                float angle = (i / (float)Segments) * Mathf.PI * 2f;
                _lr.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
            }
        }
    }
}
