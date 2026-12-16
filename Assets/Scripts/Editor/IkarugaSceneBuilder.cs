#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using SpaceCoopPrototype.Flight;
using SpaceCoopPrototype.Ikaruga;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SpaceCoopPrototype.Editor
{
    /// <summary>
    /// Builds Ikaruga-style 3D rail-shooter prefabs and creates SampleScene_ikaruga
    /// using the same space background as SampleScene_flight.
    /// </summary>
    [InitializeOnLoad]
    public static class IkarugaSceneBuilder
    {
        private const string PrefabFolder = "Assets/Prefabs/Ikaruga";
        private const string MaterialFolder = "Assets/Materials/Ikaruga";
        private const string BaseScenePath = "Assets/Scenes/SampleScene_flight.unity";
        private const string IkarugaScenePath = "Assets/Scenes/SampleScene_ikaruga.unity";
        private const string FlightLayerName = "FlightGameplay";

        static IkarugaSceneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                string debrisPrefabPath = $"{PrefabFolder}/IkarugaDebris.prefab";
                if (!File.Exists(IkarugaScenePath) ||
                    !File.ReadAllText(IkarugaScenePath).Contains("Forward Orbit (-90)") ||
                    !File.Exists(debrisPrefabPath) ||
                    !File.ReadAllText(debrisPrefabPath).Contains("rockMeshes"))
                {
                    BuildIkarugaScene();
                }
            };
        }

        [MenuItem("Prototype/Build Ikaruga Rail Scene")]
        public static void BuildIkarugaScene()
        {
            if (!Directory.Exists(PrefabFolder)) Directory.CreateDirectory(PrefabFolder);
            if (!Directory.Exists(MaterialFolder)) Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();

            int layer = EnsureLayer(FlightLayerName);

            GameObject powerUpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Flight/FlightPowerUp.prefab");
            if (powerUpPrefab == null)
            {
                FlightSceneBuilder.BuildFlightScene();
                powerUpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Flight/FlightPowerUp.prefab");
            }

            GameObject projPrefab = CreateProjectilePrefab(layer);
            GameObject debrisPrefab = CreateDebrisPrefab(layer);
            GameObject playerPrefab = CreatePlayerPrefab(projPrefab, layer);
            GameObject enemyPrefab = CreateEnemyPrefab(layer);

            SetupIkarugaScene(playerPrefab, enemyPrefab, projPrefab, debrisPrefab, powerUpPrefab, layer);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[IkarugaSceneBuilder] Successfully built SampleScene_ikaruga!");
        }

        private static GameObject CreateProjectilePrefab(int layer)
        {
            string path = $"{PrefabFolder}/IkarugaProjectile.prefab";
            var root = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            root.name = "IkarugaProjectile";
            root.transform.localScale = new Vector3(0.14f, 0.14f, 0.28f);
            root.GetComponent<Collider>().isTrigger = true;
            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            root.AddComponent<IkarugaProjectile>();
            root.GetComponent<Renderer>().sharedMaterial = GetOrCreateUnlitMat("Ikaruga_Proj.mat", Color.cyan);
            SetLayerRecursively(root, layer);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateDebrisPrefab(int layer)
        {
            string path = $"{PrefabFolder}/IkarugaDebris.prefab";
            var root = new GameObject("IkarugaDebris");
            var mf = root.AddComponent<MeshFilter>();
            var mr = root.AddComponent<MeshRenderer>();

            var rockMeshes = new List<Mesh>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath("Assets/asteroid/astroids.fbx"))
            {
                if (asset is Mesh mesh)
                {
                    rockMeshes.Add(mesh);
                }
            }

            if (rockMeshes.Count > 0)
            {
                mf.sharedMesh = rockMeshes[0];
            }
            else
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                mf.sharedMesh = fallback.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(fallback);
            }

            Material asteroidMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/asteroid.mat");
            mr.sharedMaterial = asteroidMat != null ? asteroidMat : GetOrCreateLitMat("Ikaruga_Debris.mat", new Color(0.32f, 0.36f, 0.44f));

            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.65f;

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            var debris = root.AddComponent<IkarugaDebrisObstacle>();

            var so = new SerializedObject(debris);
            var meshProp = so.FindProperty("rockMeshes");
            meshProp.arraySize = rockMeshes.Count;
            for (int i = 0; i < rockMeshes.Count; i++)
            {
                meshProp.GetArrayElementAtIndex(i).objectReferenceValue = rockMeshes[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            SetLayerRecursively(root, layer);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreatePlayerPrefab(GameObject projPrefab, int layer)
        {
            string path = $"{PrefabFolder}/IkarugaPlayer.prefab";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/StarSparrow/Prefabs/Examples/StarSparrow1.prefab");
            GameObject root = source != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(source)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);

            if (source != null)
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }

            root.name = "IkarugaPlayer";
            root.transform.localScale = Vector3.one * 0.15f;

            var col = root.GetComponent<BoxCollider>();
            if (col == null) col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(2.4f, 1.2f, 2.8f);

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            var ip = root.AddComponent<IkarugaPlayer>();

            Material cyanMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/StarSparrow/Materials/StarSparrow_Cyan.mat");
            Material orangeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/StarSparrow/Materials/StarSparrow_Orange.mat");

            var so = new SerializedObject(ip);
            so.FindProperty("projectilePrefab").objectReferenceValue = projPrefab;
            if (cyanMat != null) so.FindProperty("cyanMaterial").objectReferenceValue = cyanMat;
            if (orangeMat != null) so.FindProperty("orangeMaterial").objectReferenceValue = orangeMat;
            so.ApplyModifiedPropertiesWithoutUndo();

            SetLayerRecursively(root, layer);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateEnemyPrefab(int layer)
        {
            string path = $"{PrefabFolder}/IkarugaEnemy.prefab";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/StarSparrow/Prefabs/Examples/StarSparrow10.prefab");
            GameObject root = source != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(source)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);

            if (source != null)
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }

            root.name = "IkarugaEnemy";
            root.transform.localScale = Vector3.one * 0.14f;

            var col = root.GetComponent<BoxCollider>();
            if (col == null) col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(2.4f, 1.2f, 2.8f);

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            var ie = root.AddComponent<IkarugaEnemy>();

            Material cyanMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/StarSparrow/Materials/StarSparrow_Cyan.mat");
            Material orangeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/StarSparrow/Materials/StarSparrow_Orange.mat");
            var so = new SerializedObject(ie);
            if (cyanMat != null) so.FindProperty("cyanMaterial").objectReferenceValue = cyanMat;
            if (orangeMat != null) so.FindProperty("orangeMaterial").objectReferenceValue = orangeMat;
            so.ApplyModifiedPropertiesWithoutUndo();

            SetLayerRecursively(root, layer);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void SetupIkarugaScene(
            GameObject playerPrefab,
            GameObject enemyPrefab,
            GameObject projPrefab,
            GameObject debrisPrefab,
            GameObject powerUpPrefab,
            int flightLayer)
        {
            Scene scene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);

            // Clean up any existing flight/ikaruga prototypes
            var oldFlight = GameObject.Find("_FlightPrototype");
            if (oldFlight != null) Object.DestroyImmediate(oldFlight);
            var oldIkaruga = GameObject.Find("_IkarugaPrototype");
            if (oldIkaruga != null) Object.DestroyImmediate(oldIkaruga);
            var existingNm = Object.FindFirstObjectByType<NetworkManager>();
            if (existingNm != null) Object.DestroyImmediate(existingNm.gameObject);

            // Root NetworkManager
            var nmObj = new GameObject("NetworkManager");
            var nm = nmObj.AddComponent<NetworkManager>();
            var transport = nmObj.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                PlayerPrefab = playerPrefab
            };
            nm.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = playerPrefab });
            nm.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = enemyPrefab });
            nm.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = projPrefab });
            nm.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = debrisPrefab });
            if (powerUpPrefab != null) nm.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = powerUpPrefab });

            var root = new GameObject("_IkarugaPrototype");

            var sessionObj = new GameObject("IkarugaSessionManager");
            sessionObj.transform.SetParent(root.transform);
            sessionObj.AddComponent<FlightSessionManager>();
            sessionObj.AddComponent<IkarugaHUD>();

            // FlightRig moving along the 3D rail
            var rigObj = new GameObject("FlightRig");
            rigObj.transform.SetParent(root.transform);
            rigObj.AddComponent<NetworkObject>();
            var rail = rigObj.AddComponent<IkarugaRailController>();
            var director = rigObj.AddComponent<IkarugaDirector>();

            // GameplayFrame always faces +X (Left -> Right flight direction)
            var gameplayFrame = new GameObject("GameplayFrame");
            gameplayFrame.transform.SetParent(rigObj.transform, false);
            gameplayFrame.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // Camera Pivot inside FlightRig so Main Camera + Overlay Camera move & rotate together
            var camPivot = new GameObject("CameraPivot");
            camPivot.transform.SetParent(rigObj.transform, false);

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.SetParent(camPivot.transform, false);
                mainCam.transform.localPosition = Vector3.zero;
                mainCam.transform.localRotation = Quaternion.identity;
                mainCam.cullingMask &= ~(1 << flightLayer);

                var overlayObj = new GameObject("IkarugaOverlayCamera");
                overlayObj.transform.SetParent(camPivot.transform, false);
                var overlayCam = overlayObj.AddComponent<Camera>();
                overlayCam.fieldOfView = 50f;
                overlayCam.cullingMask = 1 << flightLayer;
                overlayCam.clearFlags = CameraClearFlags.Depth;

                var overlayData = overlayObj.AddComponent<UniversalAdditionalCameraData>();
                overlayData.renderType = CameraRenderType.Overlay;

                var baseData = mainCam.GetUniversalAdditionalCameraData();
                baseData.cameraStack.RemoveAll(c => c == null || c.gameObject.name.Contains("OverlayCamera"));
                baseData.cameraStack.Add(overlayCam);
            }

            // Configure 6 sections forming a continuous FORWARD orbital loop around EarthAndClouds.
            // Every section moves strictly in the ship's forward direction (never backward).
            var railSo = new SerializedObject(rail);
            railSo.FindProperty("cameraTransform").objectReferenceValue = camPivot.transform;
            railSo.FindProperty("gameplayFrame").objectReferenceValue = gameplayFrame.transform;
            var secProp = railSo.FindProperty("sections");
            secProp.arraySize = 6;

            // 1. Side-Scroll Combat (facing +X, moving +X)
            SetSection(secProp.GetArrayElementAtIndex(0), "1. Side-Scroll Combat",
                new Vector3(-4f, 0f, -4f), rigYaw: 0f, endRigYaw: 0f, pitch: 2f, distance: 14f, durationSeconds: 16f, isEvent: false);

            // 2. Camera Event: Swing toward ship FRONT (0 -> -90 deg, No enemies)
            SetSection(secProp.GetArrayElementAtIndex(1), "Event: Forward Orbit (-90)",
                new Vector3(4f, 0f, -4f), rigYaw: 0f, endRigYaw: -90f, pitch: 2f, distance: 14f, durationSeconds: 3.5f, isEvent: true);

            // 3. Orbital Debris Slalom (facing +Z, moving +Z)
            SetSection(secProp.GetArrayElementAtIndex(2), "2. Debris Slalom",
                new Vector3(6f, 0f, 0f), rigYaw: -90f, endRigYaw: -90f, pitch: 10f, distance: 14f, durationSeconds: 16f, isEvent: false);

            // 4. Camera Event: Swing toward ship FRONT (-90 -> -180 deg, No enemies)
            SetSection(secProp.GetArrayElementAtIndex(3), "Event: Forward Orbit (-180)",
                new Vector3(6f, 0f, 8f), rigYaw: -90f, endRigYaw: -180f, pitch: 10f, distance: 14f, durationSeconds: 3.5f, isEvent: true);

            // 5. Deep Space Assault (facing -X, moving -X)
            SetSection(secProp.GetArrayElementAtIndex(4), "3. Deep Space Assault",
                new Vector3(4f, 0f, 10f), rigYaw: -180f, endRigYaw: -180f, pitch: 4f, distance: 14f, durationSeconds: 16f, isEvent: false);

            // 6. Camera Event: Swing toward ship FRONT (-180 -> -360 deg, No enemies)
            SetSection(secProp.GetArrayElementAtIndex(5), "Event: Forward Return (-360)",
                new Vector3(-4f, 0f, 10f), rigYaw: -180f, endRigYaw: -360f, pitch: 4f, distance: 14f, durationSeconds: 4.5f, isEvent: true);

            railSo.ApplyModifiedPropertiesWithoutUndo();

            var dirSo = new SerializedObject(director);
            dirSo.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
            dirSo.FindProperty("debrisPrefab").objectReferenceValue = debrisPrefab;
            dirSo.FindProperty("projPrefab").objectReferenceValue = projPrefab;
            if (powerUpPrefab != null) dirSo.FindProperty("powerUpPrefab").objectReferenceValue = powerUpPrefab;
            dirSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, IkarugaScenePath);
        }

        private static void SetSection(
            SerializedProperty prop,
            string name,
            Vector3 worldPos,
            float rigYaw,
            float endRigYaw,
            float pitch,
            float distance,
            float durationSeconds,
            bool isEvent)
        {
            prop.FindPropertyRelative("sectionName").stringValue = name;
            prop.FindPropertyRelative("worldPosition").vector3Value = worldPos;
            prop.FindPropertyRelative("rigYaw").floatValue = rigYaw;
            prop.FindPropertyRelative("endRigYaw").floatValue = endRigYaw;
            prop.FindPropertyRelative("cameraPitch").floatValue = pitch;
            prop.FindPropertyRelative("cameraDistance").floatValue = distance;
            prop.FindPropertyRelative("durationSeconds").floatValue = durationSeconds;
            prop.FindPropertyRelative("isCameraEvent").boolValue = isEvent;
        }

        private static int EnsureLayer(string layerName)
        {
            int existing = LayerMask.NameToLayer(layerName);
            if (existing != -1) return existing;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layersProp = tagManager.FindProperty("layers");
            for (int i = 8; i < layersProp.arraySize; i++)
            {
                var sp = layersProp.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(sp.stringValue))
                {
                    sp.stringValue = layerName;
                    tagManager.ApplyModifiedProperties();
                    return i;
                }
            }
            return 0;
        }

        private static void SetLayerRecursively(GameObject obj, int layer)
        {
            obj.layer = layer;
            foreach (Transform child in obj.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private static Material GetOrCreateUnlitMat(string fileName, Color color)
        {
            string path = $"{MaterialFolder}/{fileName}";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                mat.color = color;
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }

        private static Material GetOrCreateLitMat(string fileName, Color color)
        {
            string path = $"{MaterialFolder}/{fileName}";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.color = color;
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }
    }
}
#endif
