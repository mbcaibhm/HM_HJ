using System;
using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Ikaruga
{
    public enum RailViewMode
    {
        SideScroll = 0
    }

    [Serializable]
    public struct RailSection
    {
        public string sectionName;
        public Vector3 worldPosition;
        public float rigYaw;
        public float endRigYaw;
        public float cameraPitch;
        public float cameraDistance;
        public float durationSeconds;
        public bool isCameraEvent;
    }

    /// <summary>
    /// Moves and rotates FlightRig through 3D space.
    /// Because both CameraPivot and GameplayFrame are children of FlightRig,
    /// the player always stays on the left of the screen and enemies always enter from the right,
    /// while the 3D space background sweeps and tilts dynamically during Camera Events.
    /// </summary>
    public class IkarugaRailController : NetworkBehaviour
    {
        public static IkarugaRailController Instance { get; private set; }

        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Transform gameplayFrame;
        [SerializeField] private RailSection[] sections;

        public NetworkVariable<int> CurrentSectionIndex = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public NetworkVariable<float> SectionProgress = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public Transform GameplayFrame => gameplayFrame != null ? gameplayFrame : transform;
        public RailViewMode CurrentViewMode => RailViewMode.SideScroll;

        public string CurrentSectionName =>
            sections != null && sections.Length > 0
                ? sections[Mathf.Clamp(CurrentSectionIndex.Value, 0, sections.Length - 1)].sectionName
                : "Space";

        public bool IsInCameraEvent =>
            sections != null && sections.Length > 0 &&
            sections[Mathf.Clamp(CurrentSectionIndex.Value, 0, sections.Length - 1)].isCameraEvent;

        private void Awake()
        {
            Instance = this;
        }

        private void Update()
        {
            if (sections == null || sections.Length < 2) return;

            if (IsServer && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                int idx = Mathf.Clamp(CurrentSectionIndex.Value, 0, sections.Length - 1);
                float rawDur = sections[idx].durationSeconds;
                float dur = rawDur > 0.01f ? rawDur : 15f;
                float nextProg = SectionProgress.Value + Time.deltaTime / dur;

                if (nextProg >= 1f)
                {
                    SectionProgress.Value = 0f;
                    CurrentSectionIndex.Value = (idx + 1) % sections.Length;
                }
                else
                {
                    SectionProgress.Value = nextProg;
                }
            }

            ApplyRigAndCamera();
        }

        private void ApplyRigAndCamera()
        {
            int idx = Mathf.Clamp(CurrentSectionIndex.Value, 0, sections.Length - 1);
            int nextIdx = (idx + 1) % sections.Length;
            float t = Mathf.Clamp01(SectionProgress.Value);

            RailSection cur = sections[idx];
            RailSection nxt = sections[nextIdx];

            transform.position = Vector3.Lerp(cur.worldPosition, nxt.worldPosition, t);

            // Hold rig yaw and camera pitch steady during combat; only transition during Camera Events.
            float angleT = cur.isCameraEvent ? Mathf.SmoothStep(0f, 1f, t) : 0f;

            float targetYaw = Mathf.Abs(cur.endRigYaw - cur.rigYaw) > 0.01f ? cur.endRigYaw : nxt.rigYaw;
            float yaw = Mathf.Lerp(cur.rigYaw, targetYaw, angleT);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float pitch = Mathf.LerpAngle(cur.cameraPitch, nxt.cameraPitch, angleT);
            float dist = Mathf.Lerp(
                cur.cameraDistance > 1f ? cur.cameraDistance : 14f,
                nxt.cameraDistance > 1f ? nxt.cameraDistance : 14f,
                angleT);

            if (cameraTransform != null)
            {
                Quaternion pitchRot = Quaternion.Euler(pitch, 0f, 0f);
                cameraTransform.localPosition = pitchRot * new Vector3(0f, 0f, -dist);
                cameraTransform.localRotation = pitchRot;
            }
        }
    }
}
