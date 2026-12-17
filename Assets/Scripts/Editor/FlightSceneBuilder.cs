#if UNITY_EDITOR
using System.Collections.Generic;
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
    /// Builds Ikaruga-style 3D rail-shooter prefabs and creates SampleScene_ikaruga
    /// using the same space background as SampleScene_flight.
    /// </summary>
    [InitializeOnLoad]
    public static class FlightSceneBuilder
    {
        private const string PrefabFolder = "Assets/Prefabs/Flight";
        private const string MaterialFolder = "Assets/Materials/Flight";
        private const string BaseScenePath = "Assets/Scenes/SampleScene_flight.unity";
        private const string FlightScenePath = "Assets/Scenes/SampleScene_flight.unity";
        private const string FlightLayerName = "FlightGameplay";

        static FlightSceneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;

                string debrisPrefabPath = $"{PrefabFolder}/FlightDebris.prefab";
                if (!File.Exists(FlightScenePath) ||
                    !File.ReadAllText(FlightScenePath).Contains("Forward Orbit (-90)") ||
                    !File.Exists(debrisPrefabPath) ||
                    !File.ReadAllText(debrisPrefabPath).Contains("rockMeshes"))
                {
                    BuildFlightScene();
                }

                string playerPrefabPath = $"{PrefabFolder}/FlightPlayer.prefab";
                if (File.Exists(playerPrefabPath))
                {
                    string prefabText = File.ReadAllText(playerPrefabPath);
                    if (!prefabText.Contains("PolaritySphere") || prefabText.Contains("m_LocalScale: {x: 3.8, y: 3.8, z: 3.8}"))
                    {
                        UpdatePlayerPrefabPolarityVisual();
                    }
                }

                string projMatPath = $"{MaterialFolder}/Flight_RailProj.mat";
                if (File.Exists(projMatPath) && !File.ReadAllText(projMatPath).Contains("_EdgeSoftness"))
                {
                    GetOrCreateLaserMat("Flight_RailProj.mat", new Color(0.0f, 0.95f, 1.1f));
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh();
                }
            };
        }

        [MenuItem("Prototype/Build Flight Rail Scene")]
        public static void BuildFlightScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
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

            SetupFlightScene(playerPrefab, enemyPrefab, projPrefab, debrisPrefab, powerUpPrefab, layer);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FlightSceneBuilder] Successfully built SampleScene_ikaruga!");
        }

        private static GameObject CreateProjectilePrefab(int layer)
        {
            string path = $"{PrefabFolder}/FlightProjectile.prefab";
            var root = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            root.name = "FlightProjectile";
            root.transform.localScale = new Vector3(0.14f, 0.14f, 0.28f);
            root.GetComponent<Collider>().isTrigger = true;
            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            root.AddComponent<FlightProjectile>();
            root.GetComponent<Renderer>().sharedMaterial = GetOrCreateLaserMat("Flight_RailProj.mat", new Color(0.0f, 0.95f, 1.1f));
            SetLayerRecursively(root, layer);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateDebrisPrefab(int layer)
        {
            string path = $"{PrefabFolder}/FlightDebris.prefab";
            var root = new GameObject("FlightDebris");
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
            mr.sharedMaterial = asteroidMat != null ? asteroidMat : GetOrCreateLitMat("Flight_Debris.mat", new Color(0.32f, 0.36f, 0.44f));

            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.65f;

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            var debris = root.AddComponent<FlightDebrisObstacle>();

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
            root.transform.localScale = Vector3.one * 0.15f;

            var col = root.GetComponent<BoxCollider>();
            if (col == null) col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(2.4f, 1.2f, 2.8f);

            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            root.AddComponent<NetworkObject>();
            var ip = root.AddComponent<FlightPlayer>();

            Material shipBlueMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/StarSparrow/Materials/StarSparrow_Blue.mat");
            if (shipBlueMat != null)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = shipBlueMat;
                }
            }

            Material cyanRimMat = GetOrCreatePolarityRimMat("PolarityRim_Cyan.mat", new Color(0.34f, 1.43f, 3.15f, 1f));
            Material orangeRimMat = GetOrCreatePolarityRimMat("PolarityRim_Orange.mat", new Color(3.15f, 0.95f, 0.15f, 1f));

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "PolaritySphere";
            sphere.transform.SetParent(root.transform, false);
            ApplyPolaritySphereBounds(root, sphere.transform);
            var sphereCol = sphere.GetComponent<Collider>();
            if (sphereCol != null) Object.DestroyImmediate(sphereCol);
            var sphereRenderer = sphere.GetComponent<Renderer>();
            if (sphereRenderer != null)
            {
                sphereRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sphereRenderer.receiveShadows = false;
                if (cyanRimMat != null) sphereRenderer.sharedMaterial = cyanRimMat;
            }

            var so = new SerializedObject(ip);
            so.FindProperty("projectilePrefab").objectReferenceValue = projPrefab;
            if (cyanRimMat != null) so.FindProperty("cyanMaterial").objectReferenceValue = cyanRimMat;
            if (orangeRimMat != null) so.FindProperty("orangeMaterial").objectReferenceValue = orangeRimMat;
            if (sphereRenderer != null) so.FindProperty("polaritySphereRenderer").objectReferenceValue = sphereRenderer;
            so.ApplyModifiedPropertiesWithoutUndo();

            SetLayerRecursively(root, layer);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateEnemyPrefab(int layer)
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
            var ie = root.AddComponent<FlightEnemy>();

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

        private static void SetupFlightScene(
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

            var root = new GameObject("_FlightPrototype");

            var sessionObj = new GameObject("FlightSessionManager");
            sessionObj.transform.SetParent(root.transform);
            sessionObj.AddComponent<FlightSessionManager>();
            sessionObj.AddComponent<FlightHUD>();

            // FlightRig moving along the 3D rail
            var rigObj = new GameObject("FlightRig");
            rigObj.transform.SetParent(root.transform);
            rigObj.AddComponent<NetworkObject>();
            var rail = rigObj.AddComponent<FlightRailController>();
            var director = rigObj.AddComponent<FlightDirector>();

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

                var overlayObj = new GameObject("FlightOverlayCamera");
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
            EditorSceneManager.SaveScene(scene, FlightScenePath);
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

        private static Material GetOrCreateLaserMat(string fileName, Color hdrColor)
        {
            if (!Directory.Exists(MaterialFolder)) Directory.CreateDirectory(MaterialFolder);
            string path = $"{MaterialFolder}/{fileName}";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader laserShader = Shader.Find("SpaceCoop/LaserBullet");
            if (mat == null)
            {
                mat = new Material(laserShader != null ? laserShader : Shader.Find("Universal Render Pipeline/Unlit"));
                mat.SetColor("_Color", hdrColor);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (laserShader != null)
            {
                mat.shader = laserShader;
                mat.SetColor("_Color", hdrColor);
                mat.SetColor("_CoreColor", new Color(0.85f, 1.35f, 1.45f, 1f));
                mat.SetFloat("_EdgeSoftness", 0.22f);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static Material GetOrCreatePolarityRimMat(string fileName, Color hdrColor)
        {
            if (!Directory.Exists(MaterialFolder)) Directory.CreateDirectory(MaterialFolder);
            string path = $"{MaterialFolder}/{fileName}";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader rimShader = Shader.Find("SpaceCoop/PolarityRim");
            if (mat == null && rimShader != null)
            {
                mat = new Material(rimShader);
                mat.SetColor("_Color", hdrColor);
                mat.SetFloat("_Power", 1.35f);
                mat.SetFloat("_SmoothMin", 0.02f);
                mat.SetFloat("_SmoothMax", 0.75f);
                mat.SetFloat("_Alpha", 0.95f);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat != null && rimShader != null)
            {
                mat.shader = rimShader;
                mat.SetColor("_Color", hdrColor);
                mat.SetFloat("_Power", 1.35f);
                mat.SetFloat("_SmoothMin", 0.02f);
                mat.SetFloat("_SmoothMax", 0.75f);
                mat.SetFloat("_Alpha", 0.95f);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static void ApplyPolaritySphereBounds(GameObject shipRoot, Transform sphereTransform)
        {
            Vector3 center = new Vector3(0f, 0f, -0.2f);
            float diameter = 9.2f;
            var mf = shipRoot.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                center = b.center;
                diameter = Mathf.Max(9.2f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 1.25f);
            }
            sphereTransform.localPosition = center;
            sphereTransform.localScale = Vector3.one * diameter;
        }

        [MenuItem("Prototype/Update Flight Player Polarity Sphere")]
        public static void UpdatePlayerPrefabPolarityVisual()
        {
            string path = $"{PrefabFolder}/FlightPlayer.prefab";
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(path);
            if (prefabRoot == null)
            {
                Debug.LogError($"[FlightSceneBuilder] Could not load {path}");
                return;
            }

            Material shipBlueMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/StarSparrow/Materials/StarSparrow_Blue.mat");
            if (shipBlueMat != null)
            {
                foreach (var r in prefabRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.gameObject.name == "PolaritySphere") continue;
                    r.sharedMaterial = shipBlueMat;
                }
            }

            Material cyanRimMat = GetOrCreatePolarityRimMat("PolarityRim_Cyan.mat", new Color(0.34f, 1.43f, 3.15f, 1f));
            Material orangeRimMat = GetOrCreatePolarityRimMat("PolarityRim_Orange.mat", new Color(3.15f, 0.95f, 0.15f, 1f));

            Transform sphereTf = prefabRoot.transform.Find("PolaritySphere");
            GameObject sphere = sphereTf != null ? sphereTf.gameObject : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "PolaritySphere";
            sphere.layer = prefabRoot.layer;
            sphere.transform.SetParent(prefabRoot.transform, false);
            ApplyPolaritySphereBounds(prefabRoot, sphere.transform);

            var col = sphere.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            var sphereRenderer = sphere.GetComponent<Renderer>();
            if (sphereRenderer != null)
            {
                sphereRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sphereRenderer.receiveShadows = false;
                if (cyanRimMat != null) sphereRenderer.sharedMaterial = cyanRimMat;
            }

            var ip = prefabRoot.GetComponent<FlightPlayer>();
            if (ip != null)
            {
                var so = new SerializedObject(ip);
                if (cyanRimMat != null) so.FindProperty("cyanMaterial").objectReferenceValue = cyanRimMat;
                if (orangeRimMat != null) so.FindProperty("orangeMaterial").objectReferenceValue = orangeRimMat;
                if (sphereRenderer != null) so.FindProperty("polaritySphereRenderer").objectReferenceValue = sphereRenderer;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, path);
            PrefabUtility.UnloadPrefabContents(prefabRoot);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FlightSceneBuilder] Updated FlightPlayer.prefab with StarSparrow_Blue and PolaritySphere!");
        }
    }
}
#endif
