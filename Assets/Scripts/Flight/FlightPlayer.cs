using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceCoopPrototype.Flight
{
    public enum Polarity
    {
        Cyan = 0,
        Orange = 1
    }

    /// <summary>
    /// Ikaruga-style StarSparrow player operating inside the moving FlightRig local plane.
    /// Supports Polarity Switching (Q/Tab) to absorb same-color bullets into Charge Energy,
    /// multi-level missiles, and mega charge beam attacks.
    /// </summary>
    public class FlightPlayer : NetworkBehaviour
    {
        public static FlightPlayer LocalPlayer { get; private set; }

        [Header("Movement")]
        [SerializeField] private float moveSpeed = 10f;
        [SerializeField] private float focusSpeedMultiplier = 0.45f;
        [SerializeField] private Vector2 planeBounds = new(10.2f, 5.4f);

        [Header("Weapons & Charge")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private float fireInterval = 0.15f;
        [SerializeField] private float chargeRatePerSecond = 45f;
        [SerializeField] private float minChargeToFire = 30f;

        [Header("Polarity Visuals")]
        [SerializeField] private Material cyanMaterial;
        [SerializeField] private Material orangeMaterial;
        [SerializeField] private Renderer polaritySphereRenderer;
        [SerializeField] private float polaritySphereScale = 9.2f;
        [SerializeField] private float polarityTransitionDuration = 0.28f;

        public NetworkVariable<int> Health = new(100, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> MissileLevel = new(1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> ChargeEnergy = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> Score = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<int> CurrentPolarity = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<Vector2> ScreenLocalPos = new(new Vector2(-7.5f, 0f), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private bool _fireHeld;
        private bool _chargeHeld;
        private float _fireCooldown;
        private float _invincibleTimer;
        private float _bankRoll;
        private Vector2 _ownerLocalPos = new(-7.5f, 0f);
        private Vector2 _smoothVelocity;
        private float _polarityTargetScale;
        private float _polarityAnimTimer = -1f;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsOwner) LocalPlayer = this;

            if (IsServer)
            {
                float yOff = OwnerClientId == 0 ? 1.2f : -1.2f;
                Vector2 startPos = new Vector2(-7.5f, yOff);
                ScreenLocalPos.Value = startPos;
                _ownerLocalPos = startPos;
                CurrentPolarity.Value = OwnerClientId == 0 ? (int)Polarity.Cyan : (int)Polarity.Orange;
                Health.Value = 100;
                MissileLevel.Value = 1;
                ChargeEnergy.Value = 0f;
            }
            else if (IsOwner)
            {
                _ownerLocalPos = ScreenLocalPos.Value;
            }

            CurrentPolarity.OnValueChanged += (_, val) => ApplyPolarityVisual((Polarity)val, animate: true);
            ApplyPolarityVisual((Polarity)CurrentPolarity.Value, animate: false);
            ApplyWorldTransform(ScreenLocalPos.Value, instant: true);
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && LocalPlayer == this) LocalPlayer = null;
            base.OnNetworkDespawn();
        }

        private void EnsurePolaritySphere()
        {
            if (polaritySphereRenderer != null)
            {
                if (_polarityTargetScale <= 0f)
                {
                    _polarityTargetScale = Mathf.Max(polaritySphereScale, polaritySphereRenderer.transform.localScale.x);
                }
                return;
            }

            Transform existing = transform.Find("PolaritySphere");
            if (existing != null)
            {
                polaritySphereRenderer = existing.GetComponent<Renderer>();
                if (polaritySphereRenderer != null)
                {
                    if (_polarityTargetScale <= 0f)
                    {
                        _polarityTargetScale = Mathf.Max(polaritySphereScale, polaritySphereRenderer.transform.localScale.x);
                    }
                    return;
                }
            }

            Vector3 sphereCenter = new Vector3(0f, 0f, -0.2f);
            float sphereDiameter = polaritySphereScale;
            var mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                sphereCenter = b.center;
                sphereDiameter = Mathf.Max(polaritySphereScale, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 1.25f);
            }

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "PolaritySphere";
            sphere.layer = gameObject.layer;
            sphere.transform.SetParent(transform, false);
            sphere.transform.localPosition = sphereCenter;
            sphere.transform.localScale = Vector3.one * sphereDiameter;
            _polarityTargetScale = sphereDiameter;

            var col = sphere.GetComponent<Collider>();
            if (col != null) Destroy(col);

            polaritySphereRenderer = sphere.GetComponent<Renderer>();
            if (polaritySphereRenderer != null)
            {
                polaritySphereRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                polaritySphereRenderer.receiveShadows = false;
            }
        }

        private void ApplyPolarityVisual(Polarity polarity, bool animate = false)
        {
            EnsurePolaritySphere();
            if (polaritySphereRenderer == null) return;

            Material mat = polarity == Polarity.Cyan ? cyanMaterial : orangeMaterial;
            if (mat == null)
            {
                Shader rimShader = Shader.Find("SpaceCoop/PolarityRim");
                if (rimShader != null)
                {
                    mat = new Material(rimShader);
                    mat.SetColor("_Color", polarity == Polarity.Cyan
                        ? new Color(0.34f, 1.43f, 3.15f, 1f)
                        : new Color(3.15f, 0.95f, 0.15f, 1f));
                    mat.SetFloat("_Power", 1.35f);
                    mat.SetFloat("_SmoothMin", 0.02f);
                    mat.SetFloat("_SmoothMax", 0.75f);
                    mat.SetFloat("_Alpha", 0.95f);
                }
            }

            if (mat != null)
            {
                polaritySphereRenderer.sharedMaterial = mat;
            }

            if (animate)
            {
                polaritySphereRenderer.transform.localScale = Vector3.zero;
                _polarityAnimTimer = 0f;
            }
            else
            {
                polaritySphereRenderer.transform.localScale = Vector3.one * _polarityTargetScale;
                _polarityAnimTimer = -1f;
            }
        }

        private void Update()
        {
            if (_polarityAnimTimer >= 0f && polaritySphereRenderer != null)
            {
                _polarityAnimTimer += Time.deltaTime;
                float duration = Mathf.Max(0.01f, polarityTransitionDuration);
                float t = Mathf.Clamp01(_polarityAnimTimer / duration);
                float eased = 1f - (1f - t) * (1f - t);
                polaritySphereRenderer.transform.localScale = Vector3.one * (_polarityTargetScale * eased);
                if (t >= 1f)
                {
                    polaritySphereRenderer.transform.localScale = Vector3.one * _polarityTargetScale;
                    _polarityAnimTimer = -1f;
                }
            }

            if (IsOwner && Keyboard.current != null)
            {
                var kb = Keyboard.current;
                float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                        - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                        - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);

                Vector2 move = new Vector2(x, y);
                if (move.sqrMagnitude > 1f) move.Normalize();

                bool isFocusing = kb.leftShiftKey.isPressed;
                float speed = moveSpeed * (isFocusing ? focusSpeedMultiplier : 1f);
                Vector2 targetVel = move * speed;
                _smoothVelocity = Vector2.Lerp(_smoothVelocity, targetVel, 1f - Mathf.Exp(-24f * Time.deltaTime));

                _ownerLocalPos += _smoothVelocity * Time.deltaTime;
                _ownerLocalPos.x = Mathf.Clamp(_ownerLocalPos.x, -planeBounds.x, planeBounds.x);
                _ownerLocalPos.y = Mathf.Clamp(_ownerLocalPos.y, -planeBounds.y, planeBounds.y);

                if (FlightRailController.Instance != null && FlightRailController.Instance.IsInCameraEvent)
                {
                    float p = Mathf.Clamp01(FlightRailController.Instance.SectionProgress.Value);
                    _bankRoll = Mathf.Sin(p * Mathf.PI) * 25f;
                }
                else
                {
                    _bankRoll = 0f;
                }

                ApplyWorldTransform(_ownerLocalPos, instant: true);

                bool fire = kb.spaceKey.isPressed || kb.jKey.isPressed || kb.zKey.isPressed
                            || (Mouse.current != null && Mouse.current.leftButton.isPressed);
                bool charge = kb.kKey.isPressed || kb.xKey.isPressed
                            || (Mouse.current != null && Mouse.current.rightButton.isPressed);
                bool releaseCharge = kb.kKey.wasReleasedThisFrame || kb.xKey.wasReleasedThisFrame
                            || (Mouse.current != null && Mouse.current.rightButton.wasReleasedThisFrame);
                bool togglePolarity = kb.qKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame;

                SubmitInputServerRpc(_ownerLocalPos, fire, charge, releaseCharge, togglePolarity);
            }
            else
            {
                ApplyWorldTransform(ScreenLocalPos.Value, instant: false);
            }
        }

        private void ApplyWorldTransform(Vector2 localPos, bool instant)
        {
            if (FlightRailController.Instance == null) return;
            Transform frame = FlightRailController.Instance.GameplayFrame;

            Vector3 targetPos = frame.TransformPoint(new Vector3(0f, localPos.y, localPos.x));
            Quaternion targetRot = frame.rotation * Quaternion.Euler(0f, 0f, _bankRoll);

            if (instant)
            {
                transform.SetPositionAndRotation(targetPos, targetRot);
            }
            else
            {
                transform.position = Vector3.Lerp(transform.position, targetPos, 1f - Mathf.Exp(-18f * Time.deltaTime));
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-16f * Time.deltaTime));
            }
        }

        private void FixedUpdate()
        {
            if (!IsServer) return;

            if (_invincibleTimer > 0f) _invincibleTimer -= Time.fixedDeltaTime;
            if (_fireCooldown > 0f) _fireCooldown -= Time.fixedDeltaTime;

            if (_chargeHeld)
            {
                ChargeEnergy.Value = Mathf.Min(100f, ChargeEnergy.Value + chargeRatePerSecond * Time.fixedDeltaTime);
            }

            if (_fireHeld && _fireCooldown <= 0f && !_chargeHeld)
            {
                _fireCooldown = fireInterval;
                FireMissilesServer();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SubmitInputServerRpc(Vector2 ownerLocalPos, bool fire, bool charge, bool releaseCharge, bool togglePolarity)
        {
            ownerLocalPos.x = Mathf.Clamp(ownerLocalPos.x, -planeBounds.x, planeBounds.x);
            ownerLocalPos.y = Mathf.Clamp(ownerLocalPos.y, -planeBounds.y, planeBounds.y);
            ScreenLocalPos.Value = ownerLocalPos;

            _fireHeld = fire;
            _chargeHeld = charge;

            if (togglePolarity)
            {
                CurrentPolarity.Value = CurrentPolarity.Value == 0 ? 1 : 0;
            }

            if (releaseCharge && ChargeEnergy.Value >= minChargeToFire)
            {
                FireChargedBeamServer();
            }
        }

        private void FireMissilesServer()
        {
            if (projectilePrefab == null) return;
            int lv = Mathf.Clamp(MissileLevel.Value, 1, 4);
            Transform frame = FlightRailController.Instance != null ? FlightRailController.Instance.GameplayFrame : transform;
            Vector3 fwd = frame.forward;
            Vector3 up = frame.up;
            Vector3 muzzle = transform.position + fwd * 0.9f;

            if (lv == 1)
            {
                SpawnShot(muzzle, fwd, 22f, 16, false, 1f);
            }
            else if (lv == 2)
            {
                SpawnShot(muzzle + up * 0.25f, fwd, 23f, 16, false, 1f);
                SpawnShot(muzzle - up * 0.25f, fwd, 23f, 16, false, 1f);
            }
            else if (lv == 3)
            {
                SpawnShot(muzzle, fwd, 24f, 18, false, 1.1f);
                SpawnShot(muzzle, (fwd + up * 0.2f).normalized, 23f, 15, false, 1f);
                SpawnShot(muzzle, (fwd - up * 0.2f).normalized, 23f, 15, false, 1f);
            }
            else
            {
                SpawnShot(muzzle + up * 0.2f, fwd, 25f, 20, false, 1.2f);
                SpawnShot(muzzle - up * 0.2f, fwd, 25f, 20, false, 1.2f);
                SpawnShot(muzzle, (fwd + up * 0.28f).normalized, 23f, 16, false, 1f);
                SpawnShot(muzzle, (fwd - up * 0.28f).normalized, 23f, 16, false, 1f);
            }
        }

        private void FireChargedBeamServer()
        {
            if (projectilePrefab == null) return;
            float ratio = Mathf.Clamp01(ChargeEnergy.Value / 100f);
            ChargeEnergy.Value = 0f;

            Transform frame = FlightRailController.Instance != null ? FlightRailController.Instance.GameplayFrame : transform;
            Vector3 fwd = frame.forward;
            Vector3 muzzle = transform.position + fwd * 1.1f;
            int dmg = Mathf.RoundToInt(Mathf.Lerp(50f, 150f, ratio));
            float scale = Mathf.Lerp(1.8f, 3.6f, ratio);
            SpawnShot(muzzle, fwd, 28f, dmg, true, scale);
        }

        private void SpawnShot(Vector3 pos, Vector3 dir, float speed, int dmg, bool charged, float scale)
        {
            var obj = Instantiate(projectilePrefab, pos, Quaternion.LookRotation(dir));
            obj.transform.localScale = new Vector3(0.14f, 0.14f, 0.28f) * scale;
            obj.GetComponent<NetworkObject>().Spawn(true);
            obj.GetComponent<FlightProjectile>().Initialize(OwnerClientId, dir, speed, dmg, (Polarity)CurrentPolarity.Value, charged, isEnemy: false);
        }

        public void OnHitByEnemyBullet(Polarity bulletPolarity, int damage)
        {
            if (!IsServer) return;

            if ((int)bulletPolarity == CurrentPolarity.Value)
            {
                // Ikaruga core rule: absorb same-color bullet into Charge!
                ChargeEnergy.Value = Mathf.Min(100f, ChargeEnergy.Value + 12f);
                Score.Value += 50;
                return;
            }

            TakeDamage(damage);
        }

        public void TakeDamage(int amount)
        {
            if (!IsServer || _invincibleTimer > 0f) return;

            Health.Value = Mathf.Max(0, Health.Value - amount);
            _invincibleTimer = 1.0f;

            if (Health.Value <= 0)
            {
                Health.Value = 100;
                MissileLevel.Value = Mathf.Max(1, MissileLevel.Value - 1);
                ChargeEnergy.Value = 0f;
            }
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

        public void AddScore(int pts)
        {
            if (!IsServer) return;
            Score.Value += pts;
        }
    }
}
