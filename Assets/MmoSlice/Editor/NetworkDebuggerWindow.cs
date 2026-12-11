using System.Collections.Generic;
using MmoSlice.Demo;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace MmoSlice.EditorTools
{
    public sealed class NetworkDebuggerWindow : EditorWindow
    {
        #region State

        private Vector2 scroll;
        private bool drawInterestGrid = true;

        #endregion

        #region Unity Callbacks

        [MenuItem("Tools/MMO Slice/Network Debugger")]
        public static void Open()
        {
            GetWindow<NetworkDebuggerWindow>("Network Debugger").minSize = new Vector2(420f, 360f);
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += DrawSceneOverlay;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DrawSceneOverlay;
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying)
            {
                Repaint();
            }
        }

        private void OnGUI()
        {
            DrawLinkSimulation();
            EditorGUILayout.Space();

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter play mode and start a host or client to see live data.", MessageType.Info);
                return;
            }

            NetworkManager manager = NetworkManager.Singleton;
            GameBootstrap bootstrap = GameBootstrap.Instance;
            EditorGUILayout.LabelField("Session", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Mode", bootstrap != null ? bootstrap.Mode.ToString() : "None");

            if (manager == null || !manager.IsListening)
            {
                return;
            }

            if (manager.IsServer)
            {
                DrawServer();
            }
            else
            {
                DrawClient(manager);
            }

            EditorGUILayout.Space();
            DrawEntities(manager);
        }

        #endregion

        #region Private Methods

        private void DrawLinkSimulation()
        {
            EditorGUILayout.LabelField("Simulated Link (client side, movement packets)", EditorStyles.boldLabel);
            LinkSimulation.LatencyMs = EditorGUILayout.Slider("Latency each way (ms)", LinkSimulation.LatencyMs, 0f, 400f);
            LinkSimulation.JitterMs = EditorGUILayout.Slider("Jitter (ms)", LinkSimulation.JitterMs, 0f, 100f);
            LinkSimulation.LossPercent = EditorGUILayout.Slider("Packet loss (%)", LinkSimulation.LossPercent, 0f, 30f);
            WorldFx.ShowServerGhost = EditorGUILayout.Toggle("Show server ghost", WorldFx.ShowServerGhost);
            drawInterestGrid = EditorGUILayout.Toggle("Draw interest grid in Scene view", drawInterestGrid);
        }

        private static void DrawServer()
        {
            GameServer server = GameServer.Instance;

            if (server == null || !server.Running)
            {
                return;
            }

            EditorGUILayout.LabelField("Server", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Tick", server.Tick.ToString());
            EditorGUILayout.LabelField("Players", server.PlayerCount.ToString());
            EditorGUILayout.LabelField("Mobs alive", server.MobCount.ToString());
            EditorGUILayout.LabelField("Tick cost", server.AverageTickMs.ToString("F3") + " ms avg, " + server.MaxTickMs.ToString("F3") + " ms max");
            EditorGUILayout.LabelField("Interest", server.InterestShows + " shows, " + server.InterestHides + " hides, " + server.InterestRepairs + " repairs");
            EditorGUILayout.LabelField("Parties", server.Parties.PartyCount.ToString());
            EditorGUILayout.LabelField("Character store", server.Store.Description);
        }

        private static void DrawClient(NetworkManager manager)
        {
            EditorGUILayout.LabelField("Client", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Transport RTT", manager.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId) + " ms");
            EditorGUILayout.LabelField("Input to ack", NetStats.AckDelayMs.ToString("F0") + " ms");
            EditorGUILayout.LabelField("Server tick", NetStats.ServerTick.ToString());
            EditorGUILayout.LabelField("Unacked inputs", NetStats.PendingInputs.ToString());
            EditorGUILayout.LabelField("Reconciliations", NetStats.Reconciliations + " (last " + NetStats.LastCorrection.ToString("F3") + " m)");
            EditorGUILayout.LabelField("Snapshots received", NetStats.SnapshotsReceived.ToString());
        }

        private void DrawEntities(NetworkManager manager)
        {
            IReadOnlyList<NetEntity> entities = NetEntity.All;
            EditorGUILayout.LabelField("Entities (" + entities.Count + ")", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);

            for (int i = 0; i < entities.Count; i++)
            {
                NetEntity entity = entities[i];
                int observers = 0;

                if (manager.IsServer)
                {
                    HashSet<ulong>.Enumerator enumerator = entity.NetworkObject.GetObservers();

                    while (enumerator.MoveNext())
                    {
                        observers++;
                    }
                }

                Vector2 position = entity.Position;
                string line = entity.Name + "  L" + entity.Level
                    + "  " + Mathf.CeilToInt(entity.Health) + "/" + Mathf.CeilToInt(entity.MaxHealth)
                    + "  (" + position.x.ToString("F1") + ", " + position.y.ToString("F1") + ")"
                    + (manager.IsServer ? "  observers " + observers : string.Empty)
                    + (entity.IsDead ? "  dead" : string.Empty);

                if (GUILayout.Button(line, EditorStyles.miniButtonLeft))
                {
                    Selection.activeGameObject = entity.gameObject;
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawSceneOverlay(SceneView view)
        {
            if (!drawInterestGrid || !Application.isPlaying)
            {
                return;
            }

            NetEntity player = NetEntity.LocalPlayer;

            if (player == null)
            {
                return;
            }

            NetSettings settings = player.Settings;
            float cell = settings.InterestCellSize;
            int reach = settings.InterestViewCells;
            Vector2 position = player.Position;
            int cellX = Mathf.FloorToInt(position.x / cell);
            int cellY = Mathf.FloorToInt(position.y / cell);
            Handles.color = new Color(0.3f, 0.9f, 1f, 0.8f);

            for (int x = cellX - reach; x <= cellX + reach + 1; x++)
            {
                Handles.DrawLine(new Vector3(x * cell, 0.1f, (cellY - reach) * cell), new Vector3(x * cell, 0.1f, (cellY + reach + 1) * cell));
            }

            for (int y = cellY - reach; y <= cellY + reach + 1; y++)
            {
                Handles.DrawLine(new Vector3((cellX - reach) * cell, 0.1f, y * cell), new Vector3((cellX + reach + 1) * cell, 0.1f, y * cell));
            }
        }

        #endregion
    }
}
