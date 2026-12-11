using MmoSlice.Demo;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MmoSlice.EditorTools
{
    public static partial class DemoBuilder
    {
        #region Private Methods

        private static void BuildScene(Scene scene, GameDatabase database, RenderingContent rendering, ArtContent art, PrefabContent prefabs)
        {
            ZoneDefinition zone = database.Zone;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.5f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.25f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.56f, 0.66f, 0.74f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 130f;

            GameObject sun = new GameObject("Sun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.84f);
            light.intensity = 1.5f;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 42f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 220f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.56f, 0.66f, 0.74f);
            cameraObject.AddComponent<AudioListener>();
            UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            FollowCamera follow = cameraObject.AddComponent<FollowCamera>();
            follow.idleFocus = new Vector3(zone.SpawnPoint.x, 0f, zone.SpawnPoint.y);
            cameraObject.transform.position = follow.idleFocus + follow.offset;
            cameraObject.transform.rotation = Quaternion.LookRotation(follow.idleFocus + Vector3.up - cameraObject.transform.position, Vector3.up);

            GameObject volumeObject = new GameObject("Post Processing");
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = rendering.Profile;

            BuildEnvironment(zone, art);

            GameObject networkObject = new GameObject("NetworkManager");
            NetworkManager networkManager = networkObject.AddComponent<NetworkManager>();
            UnityTransport transport = networkObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 7777, "0.0.0.0");
            transport.MaxPacketQueueSize = 512;

            if (networkManager.NetworkConfig == null)
            {
                networkManager.NetworkConfig = new NetworkConfig();
            }

            networkManager.NetworkConfig.NetworkTransport = transport;
            networkManager.NetworkConfig.TickRate = (uint)database.Settings.TickRate;
            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.NetworkConfig.EnableSceneManagement = false;
            networkManager.NetworkConfig.ClientConnectionBufferTimeout = 15;
            networkManager.NetworkConfig.PlayerPrefab = null;
            networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabs.List);
            networkManager.RunInBackground = true;
            networkManager.LogLevel = LogLevel.Error;

            GameObject game = new GameObject("Game");
            GameServer server = game.AddComponent<GameServer>();
            server.database = database;
            server.networkManager = networkManager;
            GameBootstrap bootstrap = game.AddComponent<GameBootstrap>();
            bootstrap.database = database;
            bootstrap.networkManager = networkManager;
            bootstrap.transport = transport;
            bootstrap.gameServer = server;
            PlayerController controller = game.AddComponent<PlayerController>();
            controller.worldCamera = camera;

            GameObject fxObject = new GameObject("World FX");
            WorldFx fx = fxObject.AddComponent<WorldFx>();
            fx.beamMaterial = art.Beam;
            fx.ringMaterial = art.FxRing;
            GameObject ghost = RingPart("Server Ghost", fxObject.transform, 1.7f, art.GhostRing);
            ghost.SetActive(false);
            fx.serverGhost = ghost.transform;

            PanelSettings panelSettings = Asset<PanelSettings>(SettingsFolder, "GamePanel");
            panelSettings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "/UI/GameTheme.tss");
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1600, 900);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 1f;
            EditorUtility.SetDirty(panelSettings);

            GameObject uiObject = new GameObject("UI");
            UIDocument document = uiObject.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            GameUi ui = uiObject.AddComponent<GameUi>();
            ui.document = document;
            ui.styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(Root + "/UI/Game.uss");
            ui.bootstrap = bootstrap;
            ui.worldCamera = camera;
            ui.controller = controller;

            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void BuildEnvironment(ZoneDefinition zone, ArtContent art)
        {
            Transform environment = new GameObject("Environment").transform;
            Vector2 extents = zone.HalfExtents;

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.transform.SetParent(environment, false);
            ground.transform.localScale = new Vector3((extents.x + 40f) / 5f, 1f, (extents.y + 40f) / 5f);
            ground.GetComponent<Renderer>().sharedMaterial = art.Ground;

            Disc("Plaza", environment, zone.SpawnPoint + new Vector2(0f, 3f), 15f, 0.02f, art.Plaza);
            Road(environment, new Vector2(0f, 0f), zone.Camps[0].center, art.Dirt);
            Road(environment, new Vector2(0f, 0f), zone.Camps[1].center, art.Dirt);
            Road(environment, new Vector2(0f, 0f), zone.Camps[2].center, art.Dirt);
            Disc("Wolf Den", environment, zone.Camps[0].center, zone.Camps[0].radius + 2f, 0.03f, art.Dirt);
            Disc("Golem Ruins", environment, zone.Camps[1].center, zone.Camps[1].radius + 2f, 0.03f, art.Gravel);
            Disc("Southern Den", environment, zone.Camps[2].center, zone.Camps[2].radius + 2f, 0.03f, art.Dirt);

            Fence(environment, extents, art.Stone);

            System.Random random = new System.Random(977);
            CircleObstacle[] circles = zone.Circles;

            for (int i = 0; i < circles.Length; i++)
            {
                CircleObstacle obstacle = circles[i];
                Vector3 position = new Vector3(obstacle.center.x, 0f, obstacle.center.y);
                Transform parent = new GameObject(obstacle.style + " " + i).transform;
                parent.SetParent(environment, false);
                parent.position = position;
                parent.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);

                switch (obstacle.style)
                {
                    case ObstacleStyle.Tree:
                        float height = 1.9f + (float)random.NextDouble() * 1.1f;
                        Material leaves = random.NextDouble() < 0.5d ? art.Leaves : art.LeavesDark;
                        Part(PrimitiveType.Cylinder, "Trunk", parent, new Vector3(0f, height * 0.5f, 0f), new Vector3(obstacle.radius * 1.1f, height * 0.5f, obstacle.radius * 1.1f), art.Trunk);
                        Part(PrimitiveType.Sphere, "Canopy", parent, new Vector3(0f, height + 0.9f, 0f), new Vector3(2.5f, 2.1f, 2.5f) * (0.75f + obstacle.radius * 0.35f), leaves);
                        Part(PrimitiveType.Sphere, "CanopyTop", parent, new Vector3(0.25f, height + 1.8f, 0.15f), new Vector3(1.6f, 1.5f, 1.6f) * (0.75f + obstacle.radius * 0.35f), leaves);
                        break;
                    case ObstacleStyle.Rock:
                        Part(PrimitiveType.Sphere, "Boulder", parent, new Vector3(0f, obstacle.radius * 0.45f, 0f), new Vector3(obstacle.radius * 2.1f, obstacle.radius * 1.5f, obstacle.radius * 2.1f), art.Rock);
                        Part(PrimitiveType.Sphere, "Chip", parent, new Vector3(obstacle.radius * 0.7f, obstacle.radius * 0.25f, obstacle.radius * 0.3f), Vector3.one * obstacle.radius * 0.9f, art.Rock);
                        break;
                    default:
                        bool townPillar = i == 0;
                        float pillarHeight = townPillar ? 4.2f : 3.2f;
                        Part(PrimitiveType.Cylinder, "Base", parent, new Vector3(0f, 0.2f, 0f), new Vector3(obstacle.radius * 2.3f, 0.2f, obstacle.radius * 2.3f), art.Stone);
                        Part(PrimitiveType.Cylinder, "Column", parent, new Vector3(0f, pillarHeight * 0.5f, 0f), new Vector3(obstacle.radius * 1.4f, pillarHeight * 0.5f, obstacle.radius * 1.4f), art.Stone);
                        Part(PrimitiveType.Sphere, "Crystal", parent, new Vector3(0f, pillarHeight + 0.5f, 0f), Vector3.one * (townPillar ? 1.1f : 0.6f), townPillar ? art.Glow : art.Eye);
                        break;
                }
            }

            BoxObstacle[] boxes = zone.Boxes;

            for (int i = 0; i < boxes.Length; i++)
            {
                BoxObstacle obstacle = boxes[i];
                Transform parent = new GameObject(obstacle.style + " " + i).transform;
                parent.SetParent(environment, false);
                parent.position = new Vector3(obstacle.center.x, 0f, obstacle.center.y);
                float width = obstacle.halfSize.x * 2f;
                float depth = obstacle.halfSize.y * 2f;

                if (obstacle.style == ObstacleStyle.House)
                {
                    Part(PrimitiveType.Cube, "Walls", parent, new Vector3(0f, 1.5f, 0f), new Vector3(width, 3f, depth), art.Wall);
                    Part(PrimitiveType.Cube, "Eaves", parent, new Vector3(0f, 3.15f, 0f), new Vector3(width + 0.8f, 0.3f, depth + 0.8f), art.Roof);
                    Part(PrimitiveType.Cube, "Roof", parent, new Vector3(0f, 3.75f, 0f), new Vector3(width * 0.72f, 0.9f, depth * 0.72f), art.Roof);
                    Part(PrimitiveType.Cube, "Door", parent, new Vector3(0f, 0.9f, -obstacle.halfSize.y - 0.03f), new Vector3(1f, 1.8f, 0.08f), art.Trunk);
                    Part(PrimitiveType.Cube, "Window", parent, new Vector3(width * 0.28f, 1.8f, -obstacle.halfSize.y - 0.03f), new Vector3(0.7f, 0.7f, 0.08f), art.Glow);
                }
                else
                {
                    Part(PrimitiveType.Cube, "Wall", parent, new Vector3(0f, 1.1f, 0f), new Vector3(width, 2.2f, depth), art.Stone);
                    Part(PrimitiveType.Cube, "Cap", parent, new Vector3(0f, 2.3f, 0f), new Vector3(width + 0.25f, 0.2f, depth + 0.25f), art.Rock);
                }
            }
        }

        private static void Disc(string discName, Transform parent, Vector2 center, float radius, float height, Material material)
        {
            Renderer renderer = Part(PrimitiveType.Cylinder, discName, parent, new Vector3(center.x, height * 0.5f, center.y), new Vector3(radius * 2f, height * 0.5f, radius * 2f), material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Road(Transform parent, Vector2 from, Vector2 to, Material material)
        {
            Vector2 delta = to - from;
            Vector2 middle = from + delta * 0.5f;
            Renderer renderer = Part(PrimitiveType.Cube, "Road", parent, new Vector3(middle.x, 0.012f, middle.y), new Vector3(3.2f, 0.02f, delta.magnitude), material);
            renderer.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg, 0f);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Fence(Transform parent, Vector2 extents, Material material)
        {
            float thickness = 1.2f;
            Part(PrimitiveType.Cube, "Border North", parent, new Vector3(0f, 0.6f, extents.y + thickness * 0.5f), new Vector3(extents.x * 2f + thickness * 2f, 1.2f, thickness), material);
            Part(PrimitiveType.Cube, "Border South", parent, new Vector3(0f, 0.6f, -extents.y - thickness * 0.5f), new Vector3(extents.x * 2f + thickness * 2f, 1.2f, thickness), material);
            Part(PrimitiveType.Cube, "Border East", parent, new Vector3(extents.x + thickness * 0.5f, 0.6f, 0f), new Vector3(thickness, 1.2f, extents.y * 2f), material);
            Part(PrimitiveType.Cube, "Border West", parent, new Vector3(-extents.x - thickness * 0.5f, 0.6f, 0f), new Vector3(thickness, 1.2f, extents.y * 2f), material);
        }

        #endregion
    }
}
