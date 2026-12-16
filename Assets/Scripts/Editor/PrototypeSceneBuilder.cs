#if UNITY_EDITOR
using System.IO;
using SpaceCoopPrototype.Coop;
using SpaceCoopPrototype.Network;
using SpaceCoopPrototype.Player;
using SpaceCoopPrototype.World;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceCoopPrototype.Editor
{
    /// <summary>
    /// Builds Player3D/Player2D network prefabs and sets up playable co-op spacewalk prototypes
    /// in both SampleScene_3D and SampleScene_2D using Unity built-in primitives.
    /// </summary>
    [InitializeOnLoad]
    public static class PrototypeSceneBuilder
    {
        private const string PrefabFolder = "Assets/Prefabs/Prototype";
        private const string MaterialFolder = "Assets/Materials/Prototype";
        private const string Scene3DPath = "Assets/Scenes/SampleScene_3D.unity";
        private const string Scene2DPath = "Assets/Scenes/SampleScene_2D.unity";

        static PrototypeSceneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists($"{PrefabFolder}/Player3D.prefab") || !File.Exists($"{PrefabFolder}/Player2D.prefab"))
                {
                    BuildAll();
                }
            };
        }

        [MenuItem("Prototype/Build 2D & 3D Prototype Scenes")]
        public static void BuildAll()
        {
            if (!Directory.Exists(PrefabFolder)) Directory.CreateDirectory(PrefabFolder);
            if (!Directory.Exists(MaterialFolder)) Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();

            GameObject player3DPrefab = CreateOrUpdatePlayer3DPrefab();
            GameObject player2DPrefab = CreateOrUpdatePlayer2DPrefab();

            SetupScene3D(player3DPrefab);
            SetupScene2D(player2DPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PrototypeSceneBuilder] Successfully built Player prefabs, SampleScene_3D, and SampleScene_2D!");
        }

        private static GameObject CreateOrUpdatePlayer3DPrefab()
        {
            string path = $"{PrefabFolder}/Player3D.prefab";
            var root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            root.name = "Player3D";
            root.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);

            var visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            visor.transform.SetParent(root.transform, false);
            visor.transform.localPosition = new Vector3(0f, 0.35f, 0.42f);
            visor.transform.localScale = new Vector3(0.6f, 0.3f, 0.35f);
            Object.DestroyImmediate(visor.GetComponent<Collider>());
            SetColor(visor, new Color(0.2f, 0.85f, 1f));

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearDamping = 0.7f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            root.AddComponent<SpacePlayer3D>();
            root.AddComponent<PlayerSignalPing>();
            root.AddComponent<PlayerTetherRope>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateOrUpdatePlayer2DPrefab()
        {
            string path = $"{PrefabFolder}/Player2D.prefab";
            Sprite circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            Sprite boxSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var root = new GameObject("Player2D");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = circleSprite;
            sr.color = Color.white;
            sr.sortingOrder = 10;
            root.transform.localScale = new Vector3(0.7f, 0.7f, 1f);

            var visor = new GameObject("Visor");
            visor.transform.SetParent(root.transform, false);
            visor.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            visor.transform.localScale = new Vector3(0.45f, 0.25f, 1f);
            var visorSr = visor.AddComponent<SpriteRenderer>();
            visorSr.sprite = boxSprite;
            visorSr.color = new Color(0.2f, 0.85f, 1f);
            visorSr.sortingOrder = 11;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();
            var rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.linearDamping = 0.7f;
            rb.freezeRotation = true;

            root.AddComponent<CircleCollider2D>().radius = 0.45f;
            root.AddComponent<SpacePlayer2D>();
            root.AddComponent<PlayerSignalPing>();
            root.AddComponent<PlayerTetherRope>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void SetupScene3D(GameObject player3DPrefab)
        {
            Scene scene = EditorSceneManager.OpenScene(Scene3DPath, OpenSceneMode.Single);
            RemoveExistingPrototypeRoot();

            var root = new GameObject("_Prototype3D");

            // NetworkManager + SessionManager
            CreateNetworkSetup(root.transform, player3DPrefab, is2D: false);

            // Spawn point at ship02_full_2K
            Vector3 shipPos = new Vector3(1.426f, 0.2f, -5.814f);
            GameObject ship = GameObject.Find("ship02_full_2K");
            if (ship != null) shipPos = ship.transform.position + new Vector3(0f, 0.45f, 0f);

            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.SetParent(root.transform);
            spawn.transform.position = shipPos;

            // Station goal near p_887_spaceStation
            Vector3 stationPos = new Vector3(3.9f, 0.7f, -5.0f);
            GameObject station = GameObject.Find("p_887_spaceStation");
            if (station != null) stationPos = station.transform.position;

            // Gravity Well around EarthAndClouds
            GameObject earth = GameObject.Find("EarthAndClouds");
            if (earth != null)
            {
                var grav = new GameObject("EarthGravityWell");
                grav.transform.SetParent(root.transform);
                grav.transform.position = earth.transform.position;
                var sc = grav.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 3.2f;
                grav.AddComponent<GravityAttractor>();
            }

            // Midpoint Supply Pod
            Vector3 midPos = Vector3.Lerp(shipPos, stationPos, 0.45f);
            var pod = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pod.name = "SupplyPod_3D";
            pod.transform.SetParent(root.transform);
            pod.transform.position = midPos + new Vector3(0f, 0.5f, 0f);
            pod.transform.localScale = Vector3.one * 0.45f;
            pod.GetComponent<Collider>().isTrigger = true;
            SetColor(pod, new Color(0.15f, 0.95f, 0.85f));
            pod.AddComponent<SupplyPod>();

            // Patrolling Sentinel Drone
            var sentinel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sentinel.name = "SentinelDrone_3D";
            sentinel.transform.SetParent(root.transform);
            sentinel.transform.position = Vector3.Lerp(shipPos, stationPos, 0.65f);
            sentinel.transform.localScale = Vector3.one * 0.35f;
            sentinel.GetComponent<Collider>().isTrigger = true;
            SetColor(sentinel, new Color(1f, 0.2f, 0.2f));
            sentinel.AddComponent<NetworkObject>();
            sentinel.AddComponent<NetworkTransform>();
            sentinel.AddComponent<SentinelPatrol>();

            // Co-op Switches + Hatch Barrier in front of SpaceStation
            Vector3 dirToStation = (stationPos - shipPos).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dirToStation).normalized;
            Vector3 hatchPos = stationPos - dirToStation * 0.9f;

            var swA = CreateSwitch3D(root.transform, "CoopSwitch_A", hatchPos - right * 0.8f - dirToStation * 0.5f);
            var swB = CreateSwitch3D(root.transform, "CoopSwitch_B", hatchPos + right * 0.8f - dirToStation * 0.5f);

            var hatch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hatch.name = "CoopHatchBarrier_3D";
            hatch.transform.SetParent(root.transform);
            hatch.transform.position = hatchPos;
            hatch.transform.rotation = Quaternion.LookRotation(dirToStation, Vector3.up);
            hatch.transform.localScale = new Vector3(2.2f, 1.8f, 0.25f);
            SetColor(hatch, new Color(0.95f, 0.55f, 0.15f));
            hatch.AddComponent<NetworkObject>();
            hatch.AddComponent<NetworkTransform>();
            var puzzle = hatch.AddComponent<CoopHatchPuzzle>();
            AssignSwitches(puzzle, new[] { swA, swB });

            // SpaceStation Goal Zone
            var goal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            goal.name = "StationGoalZone_3D";
            goal.transform.SetParent(root.transform);
            goal.transform.position = stationPos;
            goal.transform.localScale = Vector3.one * 1.1f;
            goal.GetComponent<Collider>().isTrigger = true;
            Object.DestroyImmediate(goal.GetComponent<MeshRenderer>());
            goal.AddComponent<NetworkObject>();
            goal.AddComponent<StationGoalZone>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void SetupScene2D(GameObject player2DPrefab)
        {
            Scene scene = EditorSceneManager.OpenScene(Scene2DPath, OpenSceneMode.Single);
            RemoveExistingPrototypeRoot();

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 5.5f;
                cam.transform.position = new Vector3(0f, 0f, -10f);
                cam.transform.rotation = Quaternion.identity;
            }

            Sprite circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            Sprite boxSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var root = new GameObject("_Prototype2D");
            CreateNetworkSetup(root.transform, player2DPrefab, is2D: true);

            // Start Ship02 Marker
            var shipStart = CreateSpriteObj(root.transform, "Ship02_Start_2D", boxSprite, new Vector3(-6f, 0f, 0f), new Vector3(1.8f, 1.2f, 1f), new Color(0.45f, 0.55f, 0.7f));
            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.SetParent(root.transform);
            spawn.transform.position = shipStart.transform.position + new Vector3(0f, 1.2f, 0f);

            // Gravity Well (2D)
            var grav = CreateSpriteObj(root.transform, "GravityWell_2D", circleSprite, new Vector3(-2f, 1.2f, 0f), new Vector3(2.8f, 2.8f, 1f), new Color(0.25f, 0.5f, 1f, 0.25f));
            var gc = grav.AddComponent<CircleCollider2D>();
            gc.isTrigger = true;
            gc.radius = 0.5f;
            grav.AddComponent<GravityAttractor>();

            // Supply Pod (2D)
            var pod = CreateSpriteObj(root.transform, "SupplyPod_2D", circleSprite, new Vector3(0f, -1.6f, 0f), new Vector3(0.9f, 0.9f, 1f), new Color(0.15f, 0.95f, 0.85f));
            var pc = pod.AddComponent<CircleCollider2D>();
            pc.isTrigger = true;
            pod.AddComponent<SupplyPod>();

            // Sentinel Drone (2D)
            var sentinel = CreateSpriteObj(root.transform, "SentinelDrone_2D", boxSprite, new Vector3(2.2f, 0f, 0f), new Vector3(0.75f, 0.75f, 1f), new Color(1f, 0.2f, 0.2f));
            var sc = sentinel.AddComponent<BoxCollider2D>();
            sc.isTrigger = true;
            sentinel.AddComponent<NetworkObject>();
            sentinel.AddComponent<NetworkTransform>();
            sentinel.AddComponent<SentinelPatrol>();

            // Co-op Switches (2D)
            var swA = CreateSwitch2D(root.transform, "CoopSwitch_A_2D", boxSprite, new Vector3(4.5f, 1.6f, 0f));
            var swB = CreateSwitch2D(root.transform, "CoopSwitch_B_2D", boxSprite, new Vector3(4.5f, -1.6f, 0f));

            // Co-op Hatch Barrier (2D)
            var hatch = CreateSpriteObj(root.transform, "CoopHatchBarrier_2D", boxSprite, new Vector3(5.8f, 0f, 0f), new Vector3(0.5f, 4.5f, 1f), new Color(0.95f, 0.55f, 0.15f));
            hatch.AddComponent<BoxCollider2D>();
            hatch.AddComponent<NetworkObject>();
            hatch.AddComponent<NetworkTransform>();
            var puzzle = hatch.AddComponent<CoopHatchPuzzle>();
            AssignSwitches(puzzle, new[] { swA, swB });

            // SpaceStation Goal (2D)
            var station = CreateSpriteObj(root.transform, "SpaceStation_Goal_2D", circleSprite, new Vector3(7.6f, 0f, 0f), new Vector3(2.2f, 2.2f, 1f), new Color(0.75f, 0.85f, 1f));
            var stc = station.AddComponent<CircleCollider2D>();
            stc.isTrigger = true;
            station.AddComponent<NetworkObject>();
            station.AddComponent<StationGoalZone>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void CreateNetworkSetup(Transform parent, GameObject playerPrefab, bool is2D)
        {
            // Clean up any stray NetworkManager in scene
            var existingNm = Object.FindFirstObjectByType<NetworkManager>();
            if (existingNm != null) Object.DestroyImmediate(existingNm.gameObject);

            var nmObj = new GameObject("NetworkManager");
            var nm = nmObj.AddComponent<NetworkManager>();
            var transport = nmObj.AddComponent<UnityTransport>();

            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                PlayerPrefab = playerPrefab
            };
            nm.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = playerPrefab });

            var sessionObj = new GameObject("MultiplayerSessionManager");
            sessionObj.transform.SetParent(parent);
            var sm = sessionObj.AddComponent<MultiplayerSessionManager>();
            var so = new SerializedObject(sm);
            so.FindProperty("is2DMode").boolValue = is2D;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static CoopSwitch CreateSwitch3D(Transform parent, string name, Vector3 pos)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent);
            obj.transform.position = pos;
            obj.transform.localScale = Vector3.one * 0.5f;
            obj.GetComponent<Collider>().isTrigger = true;
            obj.AddComponent<NetworkObject>();
            return obj.AddComponent<CoopSwitch>();
        }

        private static CoopSwitch CreateSwitch2D(Transform parent, string name, Sprite sprite, Vector3 pos)
        {
            var obj = CreateSpriteObj(parent, name, sprite, pos, new Vector3(0.8f, 0.8f, 1f), new Color(1f, 0.45f, 0.15f));
            var col = obj.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            obj.AddComponent<NetworkObject>();
            return obj.AddComponent<CoopSwitch>();
        }

        private static GameObject CreateSpriteObj(Transform parent, string name, Sprite sprite, Vector3 pos, Vector3 scale, Color color)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent);
            obj.transform.position = pos;
            obj.transform.localScale = scale;
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            return obj;
        }

        private static void AssignSwitches(CoopHatchPuzzle puzzle, CoopSwitch[] switches)
        {
            var so = new SerializedObject(puzzle);
            var prop = so.FindProperty("switches");
            prop.arraySize = switches.Length;
            for (int i = 0; i < switches.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = switches[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetColor(GameObject obj, Color color)
        {
            var r = obj.GetComponent<Renderer>();
            if (r == null) return;

            string matName = $"Proto_{ColorUtility.ToHtmlStringRGB(color)}.mat";
            string matPath = $"{MaterialFolder}/{matName}";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.color = color;
                AssetDatabase.CreateAsset(mat, matPath);
            }
            r.sharedMaterial = mat;
        }

        private static void RemoveExistingPrototypeRoot()
        {
            var old3D = GameObject.Find("_Prototype3D");
            if (old3D != null) Object.DestroyImmediate(old3D);
            var old2D = GameObject.Find("_Prototype2D");
            if (old2D != null) Object.DestroyImmediate(old2D);
        }
    }
}
#endif
