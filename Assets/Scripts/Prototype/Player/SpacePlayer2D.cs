using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceCoopPrototype.Player
{
    /// <summary>
    /// 2D Zero-G spacewalk controller with planar thrust, booster, and smooth orthographic camera follow.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class SpacePlayer2D : SpacePlayerBase
    {
        [Header("2D Movement")]
        [SerializeField] private float thrustForce = 12f;
        [SerializeField] private float boostMultiplier = 2.2f;
        [SerializeField] private float maxSpeed = 8f;

        private Rigidbody2D _rb;
        private Camera _cam;
        private Vector2 _moveInput;
        private bool _boostInput;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.linearDamping = 0.7f;
            _rb.angularDamping = 2f;
            _rb.freezeRotation = true;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsOwner)
            {
                _cam = Camera.main;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsOwner || Keyboard.current == null) return;

            var kb = Keyboard.current;
            float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                    - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
            float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                    - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);

            Vector2 move = new Vector2(x, y);
            if (move.sqrMagnitude > 1f) move.Normalize();

            _moveInput = move;
            _boostInput = kb.leftShiftKey.isPressed;

            SubmitInputServerRpc(_moveInput, _boostInput);
        }

        private void LateUpdate()
        {
            if (!IsOwner || _cam == null) return;
            Vector3 target = new Vector3(transform.position.x, transform.position.y, _cam.transform.position.z);
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, target, Time.deltaTime * 8f);
        }

        private void FixedUpdate()
        {
            if (!IsServer) return;

            bool canBoost = _boostInput && Booster.Value > 0.5f && _moveInput.sqrMagnitude > 0.01f;
            IsBoosting = canBoost;

            float mult = canBoost ? boostMultiplier : 1f;
            _rb.AddForce(_moveInput * (thrustForce * mult), ForceMode2D.Force);

            if (_rb.linearVelocity.magnitude > maxSpeed * mult)
            {
                _rb.linearVelocity = _rb.linearVelocity.normalized * (maxSpeed * mult);
            }

            if (_moveInput.sqrMagnitude > 0.01f)
            {
                float angle = Mathf.Atan2(_moveInput.y, _moveInput.x) * Mathf.Rad2Deg - 90f;
                _rb.MoveRotation(Mathf.LerpAngle(_rb.rotation, angle, Time.fixedDeltaTime * 8f));
            }
        }

        [ServerRpc]
        private void SubmitInputServerRpc(Vector2 move, bool boost)
        {
            _moveInput = move;
            _boostInput = boost;
        }

        public override void ApplyExternalForce(Vector3 force)
        {
            if (!IsServer || _rb == null) return;
            _rb.AddForce(new Vector2(force.x, force.y), ForceMode2D.Force);
        }

        public override void ApplyHazardHit(Vector3 impulse, float oxygenDamage)
        {
            if (!IsServer || _rb == null) return;
            _rb.AddForce(new Vector2(impulse.x, impulse.y), ForceMode2D.Impulse);
            Oxygen.Value = Mathf.Max(0f, Oxygen.Value - oxygenDamage);
        }

        protected override void RespawnServer()
        {
            base.RespawnServer();
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
            }
        }
    }
}
