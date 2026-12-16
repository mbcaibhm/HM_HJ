using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceCoopPrototype.Player
{
    /// <summary>
    /// 3D Zero-G spacewalk controller with camera-relative movement, booster thrust, and RMB orbit camera.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class SpacePlayer3D : SpacePlayerBase
    {
        [Header("3D Movement")]
        [SerializeField] private float thrustForce = 12f;
        [SerializeField] private float boostMultiplier = 2.2f;
        [SerializeField] private float maxSpeed = 8f;
        [SerializeField] private float cameraDistance = 6f;
        [SerializeField] private float mouseSensitivity = 0.25f;

        private Rigidbody _rb;
        private Camera _cam;
        private float _yaw;
        private float _pitch = 15f;
        private Vector3 _moveInput;
        private bool _boostInput;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.useGravity = false;
            _rb.linearDamping = 0.7f;
            _rb.angularDamping = 2f;
            _rb.constraints = RigidbodyConstraints.FreezeRotation;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsOwner)
            {
                _cam = Camera.main;
                if (_cam != null)
                {
                    _yaw = _cam.transform.eulerAngles.y;
                }
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsOwner || Keyboard.current == null) return;

            var kb = Keyboard.current;
            float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float z = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            float y = (kb.spaceKey.isPressed ? 1f : 0f) - (kb.leftCtrlKey.isPressed ? 1f : 0f);
            bool boost = kb.leftShiftKey.isPressed;

            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                _yaw += delta.x * mouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - delta.y * mouseSensitivity, -75f, 75f);
            }

            Quaternion camRot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 worldMove = (camRot * new Vector3(x, 0f, z)) + Vector3.up * y;
            if (worldMove.sqrMagnitude > 1f) worldMove.Normalize();

            _moveInput = worldMove;
            _boostInput = boost;

            SubmitInputServerRpc(_moveInput, _boostInput);
        }

        private void LateUpdate()
        {
            if (!IsOwner || _cam == null) return;

            Quaternion camRot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 targetPos = transform.position - (camRot * Vector3.forward) * cameraDistance + Vector3.up * 0.6f;
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, targetPos, Time.deltaTime * 12f);
            _cam.transform.LookAt(transform.position + Vector3.up * 0.3f);
        }

        private void FixedUpdate()
        {
            if (!IsServer) return;

            bool canBoost = _boostInput && Booster.Value > 0.5f && _moveInput.sqrMagnitude > 0.01f;
            IsBoosting = canBoost;

            float mult = canBoost ? boostMultiplier : 1f;
            _rb.AddForce(_moveInput * (thrustForce * mult), ForceMode.Acceleration);

            if (_rb.linearVelocity.magnitude > maxSpeed * mult)
            {
                _rb.linearVelocity = _rb.linearVelocity.normalized * (maxSpeed * mult);
            }

            if (_moveInput.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_moveInput.normalized, Vector3.up);
                _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, targetRot, Time.fixedDeltaTime * 6f));
            }
        }

        [ServerRpc]
        private void SubmitInputServerRpc(Vector3 worldMove, bool boost)
        {
            _moveInput = worldMove;
            _boostInput = boost;
        }

        public override void ApplyExternalForce(Vector3 force)
        {
            if (!IsServer || _rb == null) return;
            _rb.AddForce(force, ForceMode.Acceleration);
        }

        public override void ApplyHazardHit(Vector3 impulse, float oxygenDamage)
        {
            if (!IsServer || _rb == null) return;
            _rb.AddForce(impulse, ForceMode.Impulse);
            Oxygen.Value = Mathf.Max(0f, Oxygen.Value - oxygenDamage);
        }

        protected override void RespawnServer()
        {
            base.RespawnServer();
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
            }
        }
    }
}
