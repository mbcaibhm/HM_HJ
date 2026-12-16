#if UNITY_EDITOR
using System.IO;
using SpaceCoopPrototype.Flight;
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
    /// Builds StarSparrow-based Gradius side-scrolling shooter prefabs and sets up SampleScene_flight.
    /// </summary>
    [InitializeOnLoad]
    public static class FlightSceneBuilder
    {
        private const string PrefabFolder = "Assets/Prefabs/Flight";
        private const string MaterialFolder = "Assets/Materials/Flight";
        private const string FlightScenePath = "Assets/Scenes/SampleScene_flight.unity";
        private const string FlightLayerName = "FlightGameplay";

        static FlightSceneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists($"{PrefabFolder}/FlightPlayer.prefab"))
                {
                    BuildFlightScene();
                }
            };
        }

        [MenuItem("Prototype/Build Flight Shooter Scene")]
        public static void BuildFlightScene()
        {
            if (!Directory.Exists(PrefabFolder)) Directory.CreateDirectory(PrefabFolder);
            if (!Directory.Exists(MaterialFolder)) Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();

            int flightLayer = EnsureLayer(FlightLayerName);

            GameObject projPrefab = CreateProjectilePrefab(flightLayer);
            GameObject powerUpPrefab = CreatePowerUpPrefab(flightLayer);
            GameObject playerPrefab = CreatePlayerPrefab(projPrefab, flightLayer);
            GameObject enemyPrefab = CreateEnemyPrefab(projPrefab, powerUpPrefab, flightLayer);

            SetupFlightScene(playerPrefab, enemyPrefab, projPrefab, powerUpPrefab, flightLayer);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FlightSceneBuilder] Successfully built StarSparrow Flight prefabs and SampleScene_flight!");
        }

        private static GameObject CreateProjectilePrefab(int layer)
        {
            string path = $"{PrefabFolder}/FlightProjectile.prefab";
            var root = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            root.name = "FlightProjectile";
            root.transform.localScale = new Vector3(0.35f, 0.18f, 0.18f);

            var col = root.GetComponent<Collider>();
            col.isTrigger = true;

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            root.AddComponent<FlightProjectile>();

            var r = root.GetComponent<Renderer>();
            r.sharedMaterial = GetOrCreateUnlitMaterial("Flight_ProjectileMat.mat", Color.yellow);
            SetLayerRecursively(root, layer);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreatePowerUpPrefab(int layer)
        {
            string path = $"{PrefabFolder}/FlightPowerUp.prefab";
            var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
            root.name = "FlightPowerUp";
            root.transform.localScale = Vector3.one * 0.45f;

            var col = root.GetComponent<Collider>();
            col.isTrigger = true;

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            root.AddComponent<FlightPowerUp>();

            var r = root.GetComponent<Renderer>();
            r.sharedMaterial = GetOrCreateUnlitMaterial("Flight_PowerUpMat.mat", new Color(1f, 0.5f, 0.1f));
            SetLayerRecursively(root, layer);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreatePlayerPrefab(GameObject projPrefab, int layer)
        {
            string path = $"{PrefabFolder}/FlightPlayer.prefab";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/StarSparrow/Prefabs/Examples/StarSparrow1.prefab");
            GameObject root = source != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(source)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);

            if (source != null)
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }

            root.name = "FlightPlayer";
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            root.transform.localScale = Vector3.one * 0.3f;

            var col = root.GetComponent<BoxCollider>();
            if (col == null) col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(2.8f, 1.2f, 3.2f);

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            var fp = root.AddComponent<FlightPlayer>();

            Material p1Mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/StarSparrow/Materials/StarSparrow_Cyan.mat");
            Material p2Mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/StarSparrow/Materials/StarSparrow_Orange.mat");

            var so = new SerializedObject(fp);
            so.FindProperty("projectilePrefab").objectReferenceValue = projPrefab;
            if (p1Mat != null) so.FindProperty("player1Material").objectReferenceValue = p1Mat;
            if (p2Mat != null) so.FindProperty("player2Material").objectReferenceValue = p2Mat;
            so.ApplyModifiedPropertiesWithoutUndo();
            SetLayerRecursively(root, layer);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateEnemyPrefab(GameObject projPrefab, GameObject powerUpPrefab, int layer)
        {
            string path = $"{PrefabFolder}/FlightEnemy.prefab";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/StarSparrow/Prefabs/Examples/StarSparrow10.prefab");
            GameObject root = source != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(source)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);

            if (source != null)
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }

            root.name = "FlightEnemy";
            root.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            root.transform.localScale = Vector3.one * 0.28f;

            Material enemyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/StarSparrow/Materials/StarSparrow_Red.mat");
            if (enemyMat != null)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = enemyMat;
                }
            }

            var col = root.GetComponent<BoxCollider>();
            if (col == null) col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(2.8f, 1.4f, 3.2f);

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            var fe = root.AddComponent<FlightEnemy>();

            var so = new SerializedObject(fe);
            so.FindProperty("projectilePrefab").objectReferenceValue = projPrefab;
            so.FindProperty("powerUpPrefab").objectReferenceValue = powerUpPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            SetLayerRecursively(root, layer);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void SetupFlightScene(GameObject playerPrefab, GameObject enemyPrefab, GameObject projPrefab, GameObject powerUpPrefab, int flightLayer)
        {
            Scene scene = EditorSceneManager.OpenScene(FlightScenePath, OpenSceneMode.Single);

            var old = GameObject.Find("_FlightPrototype");
            if (old != null) Object.DestroyImmediate(old);

            var existingNm = Object.FindFirstObjectByType<NetworkManager>();
            if (existingNm != null) Object.DestroyImmediate(existingNm.gameObject);

            var root = new GameObject("_FlightPrototype");

            // Setup URP Camera Stack: Main Camera renders background, Overlay Camera renders FlightGameplay always on top
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.cullingMask &= ~(1 << flightLayer);

                var overlayObj = new GameObject("FlightOverlayCamera");
                overlayObj.transform.SetParent(root.transform);
                overlayObj.transform.position = new Vector3(0f, 0f, -14f);
                overlayObj.transform.rotation = Quaternion.identity;

                var overlayCam = overlayObj.AddComponent<Camera>();
                overlayCam.fieldOfView = 45f;
                overlayCam.cullingMask = 1 << flightLayer;
                overlayCam.clearFlags = CameraClearFlags.Depth;

                var overlayData = overlayObj.AddComponent<UniversalAdditionalCameraData>();
                overlayData.renderType = CameraRenderType.Overlay;

                var baseData = cam.GetUniversalAdditionalCameraData();
                baseData.cameraStack.RemoveAll(c => c == null || c.gameObject.name == "FlightOverlayCamera");
                baseData.cameraStack.Add(overlayCam);
            }

            // NetworkManager MUST be at hierarchy root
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
            nm.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = powerUpPrefab });

            var sessionObj = new GameObject("FlightSessionManager");
            sessionObj.transform.SetParent(root.transform);
            sessionObj.AddComponent<FlightSessionManager>();
            sessionObj.AddComponent<FlightBottomHUD>();

            var spawnerObj = new GameObject("FlightEnemySpawner");
            spawnerObj.transform.SetParent(root.transform);
            spawnerObj.AddComponent<NetworkObject>();
            var spawner = spawnerObj.AddComponent<FlightEnemySpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
            so.FindProperty("projectilePrefab").objectReferenceValue = projPrefab;
            so.FindProperty("powerUpPrefab").objectReferenceValue = powerUpPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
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

        private static Material GetOrCreateUnlitMaterial(string fileName, Color color)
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
    }
}
#endif
