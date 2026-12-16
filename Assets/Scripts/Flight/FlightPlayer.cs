using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceCoopPrototype.Flight
{
    /// <summary>
    /// Gradius-style side-scrolling StarSparrow player controller with:
    /// - Multi-level missile upgrades (Lv 1..4) via PowerUps
    /// - Charge energy gauge (passive/item/hold-to-charge) and mega beam release
    /// - 1P & 2P Netcode synchronization
    /// </summary>
    public class FlightPlayer : NetworkBehaviour
    {
        public static FlightPlayer LocalPlayer { get; private set; }

        [Header("Movement Bounds")]
        [SerializeField] private float moveSpeed = 9f;
        [SerializeField] private Vector2 minBounds = new(-10.5f, -4.5f);
        [SerializeField] private Vector2 maxBounds = new(10.5f, 4.5f);
        [SerializeField] private float bankAngle = 28f;

        [Header("Weapons & Charge")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private float fireInterval = 0.16f;
        [SerializeField] private float chargeRatePerSecond = 45f;
        [SerializeField] private float passiveChargePerSecond = 4f;
        [SerializeField] private float minChargeToFire = 30f;

        [Header("Materials")]
        [SerializeField] private Material player1Material;
        [SerializeField] private Material player2Material;

        public NetworkVariable<int> Health = new(100, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> MissileLevel = new(1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> ChargeEnergy = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> Score = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Vector2 _moveInput;
        private bool _fireHeld;
        private bool _chargeHeld;
        private float _fireCooldown;
        private float _invincibleTimer;
        private Transform _chargeVisual;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsOwner)
            {
                LocalPlayer = this;
            }

            if (IsServer)
            {
                float yOffset = OwnerClientId == 0 ? 1.2f : -1.2f;
                transform.position = new Vector3(-7.5f, yOffset, 0f);
                Health.Value = 100;
                MissileLevel.Value = 1;
                ChargeEnergy.Value = 0f;
            }

            ApplyPlayerColor();
            CreateChargeVisual();
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && LocalPlayer == this) LocalPlayer = null;
            base.OnNetworkDespawn();
        }

        private void ApplyPlayerColor()
        {
            Material mat = OwnerClientId == 0 ? player1Material : player2Material;
            if (mat == null) return;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
            }
        }

        private void CreateChargeVisual()
        {
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "ChargeOrb";
            orb.layer = gameObject.layer;
            orb.transform.SetParent(transform, false);
            orb.transform.localPosition = new Vector3(0.9f, 0f, 0f);
            orb.transform.localScale = Vector3.zero;
            Destroy(orb.GetComponent<Collider>());
            var r = orb.GetComponent<Renderer>();
            if (r != null)
            {
                r.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                r.material.color = new Color(0.2f, 0.9f, 1f, 1f);
            }
            _chargeVisual = orb.transform;
        }

        private void Update()
        {
            UpdateChargeVisual();

            if (!IsOwner || Keyboard.current == null) return;

            var kb = Keyboard.current;
            float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                    - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
            float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                    - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);

            Vector2 move = new Vector2(x, y);
            if (move.sqrMagnitude > 1f) move.Normalize();

            bool fire = kb.spaceKey.isPressed || kb.jKey.isPressed || kb.zKey.isPressed
                        || (Mouse.current != null && Mouse.current.leftButton.isPressed);
            bool charge = kb.kKey.isPressed || kb.xKey.isPressed
                        || (Mouse.current != null && Mouse.current.rightButton.isPressed);
            bool releaseCharge = kb.kKey.wasReleasedThisFrame || kb.xKey.wasReleasedThisFrame
                        || (Mouse.current != null && Mouse.current.rightButton.wasReleasedThisFrame);

            SubmitInputServerRpc(move, fire, charge, releaseCharge);
        }

        private void UpdateChargeVisual()
        {
            if (_chargeVisual == null) return;
            float ratio = Mathf.Clamp01(ChargeEnergy.Value / 100f);
            _chargeVisual.localScale = Vector3.one * (ratio > 0.05f ? Mathf.Lerp(0.15f, 0.7f, ratio) : 0f);
        }

        private void FixedUpdate()
        {
            if (!IsServer) return;

            if (_invincibleTimer > 0f) _invincibleTimer -= Time.fixedDeltaTime;
            if (_fireCooldown > 0f) _fireCooldown -= Time.fixedDeltaTime;

            // Planar movement clamped to screen bounds
            Vector3 pos = transform.position + new Vector3(_moveInput.x, _moveInput.y, 0f) * (moveSpeed * Time.fixedDeltaTime);
            pos.x = Mathf.Clamp(pos.x, minBounds.x, maxBounds.x);
            pos.y = Mathf.Clamp(pos.y, minBounds.y, maxBounds.y);
            pos.z = 0f;
            transform.position = pos;

            // Smooth banking tilt when moving vertically
            float targetRoll = -_moveInput.y * bankAngle;
            Quaternion targetRot = Quaternion.Euler(targetRoll, 90f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.fixedDeltaTime * 10f);

            // Charge accumulation
            float gain = _chargeHeld ? chargeRatePerSecond : passiveChargePerSecond;
            ChargeEnergy.Value = Mathf.Min(100f, ChargeEnergy.Value + gain * Time.fixedDeltaTime);

            // Standard missile fire
            if (_fireHeld && _fireCooldown <= 0f && !_chargeHeld)
            {
                _fireCooldown = fireInterval;
                FireMissilesServer();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SubmitInputServerRpc(Vector2 move, bool fire, bool charge, bool releaseCharge)
        {
            _moveInput = move;
            _fireHeld = fire;
            _chargeHeld = charge;

            if (releaseCharge && ChargeEnergy.Value >= minChargeToFire)
            {
                FireChargedAttackServer();
            }
        }

        private void FireMissilesServer()
        {
            if (projectilePrefab == null) return;
            Vector3 muzzle = transform.position + new Vector3(0.9f, 0f, 0f);
            int level = Mathf.Clamp(MissileLevel.Value, 1, 4);

            switch (level)
            {
                case 1:
                    SpawnProjectile(muzzle, Vector3.right, 18f, 15, false, 1f);
                    break;
                case 2:
                    SpawnProjectile(muzzle + new Vector3(0f, 0.25f, 0f), Vector3.right, 19f, 15, false, 1f);
                    SpawnProjectile(muzzle + new Vector3(0f, -0.25f, 0f), Vector3.right, 19f, 15, false, 1f);
                    break;
                case 3:
                    SpawnProjectile(muzzle, Vector3.right, 20f, 18, false, 1.1f);
                    SpawnProjectile(muzzle, new Vector3(1f, 0.22f, 0f).normalized, 20f, 15, false, 1f);
                    SpawnProjectile(muzzle, new Vector3(1f, -0.22f, 0f).normalized, 20f, 15, false, 1f);
                    break;
                case 4:
                    SpawnProjectile(muzzle + new Vector3(0f, 0.2f, 0f), Vector3.right, 22f, 20, false, 1.2f);
                    SpawnProjectile(muzzle + new Vector3(0f, -0.2f, 0f), Vector3.right, 22f, 20, false, 1.2f);
                    SpawnProjectile(muzzle, new Vector3(1f, 0.3f, 0f).normalized, 20f, 16, false, 1f);
                    SpawnProjectile(muzzle, new Vector3(1f, -0.3f, 0f).normalized, 20f, 16, false, 1f);
                    SpawnProjectile(muzzle + new Vector3(-0.2f, 0.55f, 0f), new Vector3(1f, 0.08f, 0f).normalized, 16f, 22, false, 1.3f);
                    break;
            }
        }

        private void FireChargedAttackServer()
        {
            if (projectilePrefab == null) return;
            float ratio = Mathf.Clamp01(ChargeEnergy.Value / 100f);
            ChargeEnergy.Value = 0f;

            Vector3 muzzle = transform.position + new Vector3(1.1f, 0f, 0f);
            int damage = Mathf.RoundToInt(Mathf.Lerp(45f, 140f, ratio));
            float scale = Mathf.Lerp(1.8f, 3.8f, ratio);
            SpawnProjectile(muzzle, Vector3.right, 24f, damage, true, scale);
        }

        private void SpawnProjectile(Vector3 pos, Vector3 dir, float speed, int damage, bool isCharged, float scale)
        {
            var obj = Instantiate(projectilePrefab, pos, Quaternion.identity);
            obj.transform.localScale = Vector3.one * scale;
            var netObj = obj.GetComponent<NetworkObject>();
            netObj.Spawn(true);
            var proj = obj.GetComponent<FlightProjectile>();
            proj.Initialize(OwnerClientId, dir, speed, damage, isCharged, isEnemy: false);
        }

        public void ApplyUpgrade()
        {
            if (!IsServer) return;
            MissileLevel.Value = Mathf.Min(4, MissileLevel.Value + 1);
            Score.Value += 100;
        }

        public void AddCharge(float amount)
        {
            if (!IsServer) return;
            ChargeEnergy.Value = Mathf.Min(100f, ChargeEnergy.Value + amount);
            Score.Value += 50;
        }

        public void AddScore(int points)
        {
            if (!IsServer) return;
            Score.Value += points;
        }

        public void TakeDamage(int amount)
        {
            if (!IsServer || _invincibleTimer > 0f) return;

            Health.Value = Mathf.Max(0, Health.Value - amount);
            _invincibleTimer = 1.2f;

            if (Health.Value <= 0)
            {
                Health.Value = 100;
                MissileLevel.Value = Mathf.Max(1, MissileLevel.Value - 1);
                ChargeEnergy.Value = 0f;
                transform.position = new Vector3(-7.5f, OwnerClientId == 0 ? 1.2f : -1.2f, 0f);
            }
        }
    }
}
