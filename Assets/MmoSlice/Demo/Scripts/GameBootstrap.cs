using System;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace MmoSlice.Demo
{
    public enum SessionMode : byte
    {
        Idle,
        DedicatedServer,
        Host,
        Client
    }

    public sealed class GameBootstrap : MonoBehaviour
    {
        #region Inspector

        [Header("References")]
        [SerializeField, Tooltip("Shared content and settings.")]
        internal GameDatabase database;

        [SerializeField, Tooltip("Network manager in the scene.")]
        internal NetworkManager networkManager;

        [SerializeField, Tooltip("Transport used by the network manager.")]
        internal UnityTransport transport;

        [SerializeField, Tooltip("Server logic. Only active on a dedicated server or host.")]
        internal GameServer gameServer;

        [Header("Defaults")]
        [SerializeField, Tooltip("Game server address a client connects to when none is given.")]
        internal string defaultAddress = "127.0.0.1";

        [SerializeField, Tooltip("Game server port used when none is given.")]
        internal ushort defaultPort = 7777;

        [SerializeField, Tooltip("Account and character API used when none is given.")]
        internal string defaultBackendUrl = "http://127.0.0.1:3000";

        [SerializeField, Tooltip("Secret a dedicated server sends to the backend. Development value only.")]
        internal string defaultServerSecret = "dev-only-server-secret-change-me";

        [SerializeField, Tooltip("Frame rate cap of a dedicated server or bot process.")]
        internal int headlessFrameRate = 60;

        #endregion

        #region State

        private static readonly LocalCharacterStore offlineStore = new LocalCharacterStore();

        private LaunchOptions options;
        private bool ignoreCommandLine;

        #endregion

        #region Events

        public event Action<SessionMode> ModeChanged;
        public event Action<string> Disconnected;

        #endregion

        #region Properties

        public static GameBootstrap Instance { get; private set; }

        public LaunchOptions Options => options;
        public GameDatabase Database => database;
        public SessionMode Mode { get; private set; }
        public string BackendUrl => options != null && options.BackendUrl.Length > 0 ? options.BackendUrl : defaultBackendUrl;
        public string Address => options != null && options.Address.Length > 0 ? options.Address : defaultAddress;
        public ushort Port => options != null && options.HasPort ? options.Port : defaultPort;
        public bool IsHeadless => options != null && (options.Server || options.Bot);
        public LocalCharacterStore OfflineStore => offlineStore;

        public bool IgnoreCommandLine
        {
            get => ignoreCommandLine;
            set => ignoreCommandLine = value;
        }

        #endregion

        #region Unity Callbacks

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            options = LaunchOptions.FromCommandLine();
            Application.runInBackground = true;
            Time.fixedDeltaTime = database.Settings.TickDelta;
            LinkSimulation.LatencyMs = options.LatencyMs;
            LinkSimulation.JitterMs = options.JitterMs;
            LinkSimulation.LossPercent = options.LossPercent;
        }

        private void Start()
        {
            networkManager.OnClientStopped += HandleClientStopped;

            if (ignoreCommandLine || Application.isEditor)
            {
                return;
            }

            if (options.Server)
            {
                StartDedicatedServer(options.Offline);
            }
            else if (options.Bot)
            {
                ConfigureHeadless();
                gameObject.AddComponent<BotClient>();
            }
            else if (options.Host)
            {
                StartOfflineHost(options.Character.Length > 0 ? options.Character : "Hero", options.ClassId.Length > 0 ? options.ClassId : "warrior");
            }
        }

        private void OnDestroy()
        {
            if (networkManager != null)
            {
                networkManager.OnClientStopped -= HandleClientStopped;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        #endregion

        #region Public API

        public bool StartDedicatedServer(bool offline)
        {
            ConfigureHeadless();
            string secret = options.ServerSecret.Length > 0 ? options.ServerSecret : defaultServerSecret;
            ICharacterStore store = offline ? (ICharacterStore)offlineStore : new RestCharacterStore(this, BackendUrl, secret);
            gameServer.Begin(store);
            transport.SetConnectionData(true, "127.0.0.1", Port, "0.0.0.0");

            if (!networkManager.StartServer())
            {
                Debug.LogError("[SERVER] Could not start on port " + Port + ".");
                return false;
            }

            Debug.Log("[SERVER] Listening on UDP port " + Port + ".");
            SetMode(SessionMode.DedicatedServer);
            return true;
        }

        public bool StartOfflineHost(string characterName, string classId)
        {
            gameServer.Begin(offlineStore);
            networkManager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(LocalCharacterStore.CreateTicket(characterName, classId));
            transport.SetConnectionData(true, "127.0.0.1", Port, "0.0.0.0");

            if (!networkManager.StartHost())
            {
                gameServer.End();
                return false;
            }

            SetMode(SessionMode.Host);
            return true;
        }

        public bool StartClient(string address, ushort port, string ticket)
        {
            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(ticket);
            transport.SetConnectionData(true, address, port);

            if (!networkManager.StartClient())
            {
                return false;
            }

            SetMode(SessionMode.Client);
            return true;
        }

        public void Disconnect()
        {
            if (Mode == SessionMode.Idle)
            {
                return;
            }

            bool wasServer = Mode == SessionMode.Host || Mode == SessionMode.DedicatedServer;

            if (wasServer)
            {
                gameServer.SaveAll();
            }

            networkManager.Shutdown();

            if (wasServer)
            {
                gameServer.End();
            }

            SetMode(SessionMode.Idle);
        }

        #endregion

        #region Private Methods

        private void ConfigureHeadless()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = headlessFrameRate;
        }

        private void SetMode(SessionMode mode)
        {
            if (Mode == mode)
            {
                return;
            }

            Mode = mode;
            ModeChanged?.Invoke(mode);
        }

        private void HandleClientStopped(bool wasHost)
        {
            if (Mode != SessionMode.Client)
            {
                return;
            }

            string reason = networkManager.DisconnectReason;
            SetMode(SessionMode.Idle);
            Disconnected?.Invoke(string.IsNullOrEmpty(reason) ? "Connection to the server was lost." : reason);
        }

        #endregion
    }
}
