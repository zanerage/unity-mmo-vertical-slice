using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MmoSlice
{
    public sealed partial class GameServer : MonoBehaviour
    {
        #region Inspector

        [Header("References")]
        [SerializeField, Tooltip("Shared content and settings.")]
        internal GameDatabase database;

        [SerializeField, Tooltip("The network manager this server drives.")]
        internal NetworkManager networkManager;

        [Header("Diagnostics")]
        [SerializeField, Tooltip("Seconds between status lines in the server log. Zero disables them.")]
        internal float statusLogSeconds = 10f;

        #endregion

        #region State

        internal sealed class PlayerSession
        {
            public ulong ClientId;
            public CharacterData Data;
            public NetEntity Entity;
            public PlayerLink Link;
            public double NextSaveAt;
            public double RespawnAt;
        }

        private sealed class MobSlot
        {
            public MobDefinition Definition;
            public int DefinitionIndex;
            public Vector2 CampCenter;
            public float CampRadius;
            public NetEntity Entity;
            public MobBrain Brain;
            public ulong TargetId;
            public double RespawnAt;
            public double DespawnAt;
        }

        private struct PendingApproval
        {
            public CharacterData Data;
            public double ExpiresAt;
        }

        private const int MaxTicketBytes = 512;
        private const float ApprovalSeconds = 15f;
        private const float MobWanderRadius = 3f;
        private const int InterestAuditEveryRebuilds = 10;

        private readonly Dictionary<ulong, PlayerSession> sessions = new Dictionary<ulong, PlayerSession>();
        private readonly List<PlayerSession> sessionList = new List<PlayerSession>();
        private readonly Dictionary<ulong, PendingApproval> approvals = new Dictionary<ulong, PendingApproval>();
        private readonly List<MobSlot> mobSlots = new List<MobSlot>();
        private readonly Dictionary<NetEntity, MobSlot> slotByEntity = new Dictionary<NetEntity, MobSlot>();
        private readonly List<InterestChange> interestChanges = new List<InterestChange>();
        private readonly List<ulong> scratchIds = new List<ulong>();
        private readonly Stopwatch stopwatch = new Stopwatch();

        private ICharacterStore store;
        private NetSettings settings;
        private ZoneDefinition zone;
        private InterestGrid grid;
        private PartyManager parties;
        private ChatRateLimiter chatLimiter;
        private IRandomSource random = new SeededRandomSource();
        private bool begun;
        private bool running;
        private uint tick;
        private double tickMsSum;
        private double tickMsMax;
        private int tickSamples;
        private double nextStatusAt;
        private int interestShows;
        private int interestHides;
        private int interestRepairs;
        private int interestRebuilds;
        private bool interestDirty;

        #endregion

        #region Properties

        public static GameServer Instance { get; private set; }

        public bool Running => running;
        public uint Tick => tick;
        public int PlayerCount => sessionList.Count;
        public int MobCount => slotByEntity.Count;
        public InterestGrid Interest => grid;
        public PartyManager Parties => parties;
        public ICharacterStore Store => store;
        public float AverageTickMs { get; private set; }
        public float MaxTickMs { get; private set; }
        public int InterestShows => interestShows;
        public int InterestHides => interestHides;
        public int InterestRepairs => interestRepairs;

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
        }

        private void OnDestroy()
        {
            End();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void FixedUpdate()
        {
            if (!running || networkManager == null || !networkManager.IsServer)
            {
                return;
            }

            stopwatch.Restart();
            RunTick();
            stopwatch.Stop();
            RecordTickTime(stopwatch.Elapsed.TotalMilliseconds);
        }

        #endregion

        #region Public API

        public void Begin(ICharacterStore characterStore)
        {
            if (begun)
            {
                End();
            }

            store = characterStore;
            settings = database.Settings;
            zone = database.Zone;
            Time.fixedDeltaTime = settings.TickDelta;
            grid = new InterestGrid(settings.InterestCellSize, settings.InterestViewCells);
            parties = new PartyManager(settings.PartyMaxSize, settings.PartyInviteSeconds);
            parties.PartyChanged += SendPartyState;
            parties.MemberRemoved += HandlePartyMemberRemoved;
            chatLimiter = new ChatRateLimiter(settings.ChatBurst, settings.ChatRefillSeconds);
            tick = 0;

            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.ConnectionApprovalCallback = null;
            networkManager.ConnectionApprovalCallback = Approve;
            networkManager.OnClientConnectedCallback += HandleClientConnected;
            networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            networkManager.OnServerStarted += HandleServerStarted;
            networkManager.OnServerStopped += HandleServerStopped;
            NetEntity.ServerDamaged += HandleDamaged;
            NetEntity.ServerDied += HandleDied;
            NetEntity.EntityDespawned += HandleEntityDespawned;
            begun = true;
        }

        public void End()
        {
            if (!begun)
            {
                return;
            }

            SaveAll();
            begun = false;
            running = false;
            NetEntity.ServerDamaged -= HandleDamaged;
            NetEntity.ServerDied -= HandleDied;
            NetEntity.EntityDespawned -= HandleEntityDespawned;

            if (networkManager != null)
            {
                networkManager.ConnectionApprovalCallback = null;
                networkManager.OnClientConnectedCallback -= HandleClientConnected;
                networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
                networkManager.OnServerStarted -= HandleServerStarted;
                networkManager.OnServerStopped -= HandleServerStopped;
            }

            sessions.Clear();
            sessionList.Clear();
            approvals.Clear();
            mobSlots.Clear();
            slotByEntity.Clear();
        }

        public void SaveAll()
        {
            for (int i = 0; i < sessionList.Count; i++)
            {
                Save(sessionList[i]);
            }
        }

        public NetEntity FindPlayer(string characterName)
        {
            PlayerSession session = FindSessionByName(characterName);
            return session != null ? session.Entity : null;
        }

        public int VisibleEntityCount(ulong clientId)
        {
            return grid != null ? grid.VisibleCount(clientId) : 0;
        }

        #endregion

        #region Private Methods

        private void HandleServerStarted()
        {
            running = true;
            nextStatusAt = Time.timeAsDouble + statusLogSeconds;
            BuildMobSlots();
            Debug.Log("[SERVER] Started. Characters: " + store.Description + ". Tick rate " + settings.TickRate + " Hz, " + mobSlots.Count + " mob slots.");
        }

        private void HandleServerStopped(bool wasHost)
        {
            SaveAll();
            running = false;
            sessions.Clear();
            sessionList.Clear();
            approvals.Clear();
            mobSlots.Clear();
            slotByEntity.Clear();
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            ulong clientId = request.ClientNetworkId;
            bool isHost = clientId == NetworkManager.ServerClientId;
            byte[] payload = request.Payload;
            response.CreatePlayerObject = false;

            if (payload == null || payload.Length == 0 || payload.Length > MaxTicketBytes)
            {
                response.Approved = isHost;
                response.Reason = "Missing session ticket.";
                return;
            }

            string ticket = Encoding.UTF8.GetString(payload);
            response.Approved = isHost;
            response.Pending = !isHost;

            store.ValidateTicket(ticket, result =>
            {
                string error = result.Success ? null : result.Error;

                if (error == null && IsCharacterActive(result.Character.id))
                {
                    error = "That character is already in the world.";
                }

                if (error == null)
                {
                    approvals[clientId] = new PendingApproval { Data = result.Character, ExpiresAt = Time.timeAsDouble + ApprovalSeconds };
                    response.Approved = true;
                }
                else
                {
                    Debug.Log("[SERVER] Rejected client " + clientId + ": " + error);
                    response.Approved = isHost;
                    response.Reason = error;
                }

                response.Pending = false;
            });
        }

        private bool IsCharacterActive(string characterId)
        {
            for (int i = 0; i < sessionList.Count; i++)
            {
                if (sessionList[i].Data.id == characterId)
                {
                    return true;
                }
            }

            foreach (PendingApproval pending in approvals.Values)
            {
                if (pending.Data.id == characterId)
                {
                    return true;
                }
            }

            return false;
        }

        private Vector2 StartPosition(CharacterData data)
        {
            Vector2 position = MoveState.ToPlanar(data.position);

            if (!data.hasSpawned)
            {
                float angle = random.Range(0f, Mathf.PI * 2f);
                position = zone.SpawnPoint + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * random.Range(0f, zone.SpawnRadius);
                data.position = new Vector3(position.x, 0f, position.y);
                data.hasSpawned = true;
            }

            return zone.Collision.Resolve(position, settings.EntityRadius);
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (!networkManager.IsServer || !approvals.TryGetValue(clientId, out PendingApproval pending))
            {
                return;
            }

            approvals.Remove(clientId);
            SpawnPlayer(clientId, pending.Data);
        }

        private void SpawnPlayer(ulong clientId, CharacterData data)
        {
            Vector2 position = StartPosition(data);
            NetworkObject instance = Instantiate(database.PlayerPrefab, new Vector3(position.x, 0f, position.y), Quaternion.identity);
            NetEntity entity = instance.GetComponent<NetEntity>();
            PlayerLink link = instance.GetComponent<PlayerLink>();

            entity.ServerPrepare(EntityKind.Player, database.ClassIndex(data.classId), data.name, data.level, data.health, data.mana);
            instance.SpawnWithObservers = false;
            instance.SpawnAsPlayerObject(clientId, true);
            link.ServerSetProgress(data.experience, data.gold);
            grid.SetEntity(instance.NetworkObjectId, position);
            interestDirty = true;

            PlayerSession session = new PlayerSession
            {
                ClientId = clientId,
                Data = data,
                Entity = entity,
                Link = link,
                NextSaveAt = Time.timeAsDouble + settings.SaveIntervalSeconds
            };

            sessions[clientId] = session;
            sessionList.Add(session);

            if (clientId != NetworkManager.ServerClientId)
            {
                instance.NetworkShow(clientId);
                grid.SetObserver(clientId, position);
            }

            Tell(session, "Welcome to the Emberfall Vale, " + data.name + ". Type /invite <name> to form a party.");
            Debug.Log("[SERVER] " + data.name + " entered the world (client " + clientId + ", level " + data.level + ").");
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            approvals.Remove(clientId);
            grid?.RemoveObserver(clientId);

            if (!sessions.TryGetValue(clientId, out PlayerSession session))
            {
                return;
            }

            Save(session);
            sessions.Remove(clientId);
            sessionList.Remove(session);
            parties.RemoveEverywhere(clientId);
            chatLimiter.Remove(clientId);
            Debug.Log("[SERVER] " + session.Data.name + " left the world.");
        }

        private void HandleEntityDespawned(NetEntity entity)
        {
            if (networkManager != null && networkManager.IsServer)
            {
                grid?.RemoveEntity(entity.Id);
            }
        }

        private void RunTick()
        {
            double now = Time.timeAsDouble;
            tick++;
            bool regenTick = tick % (uint)settings.TickRate == 0;

            for (int i = 0; i < sessionList.Count; i++)
            {
                TickPlayer(sessionList[i], now, regenTick);
            }

            for (int i = 0; i < mobSlots.Count; i++)
            {
                TickMob(mobSlots[i], now);
            }

            if (tick % (uint)settings.SnapshotIntervalTicks == 0)
            {
                IReadOnlyList<NetEntity> entities = NetEntity.All;

                for (int i = 0; i < entities.Count; i++)
                {
                    entities[i].ServerSendSnapshot(tick);
                }
            }

            if (interestDirty || tick % (uint)settings.InterestRebuildTicks == 0)
            {
                RebuildInterest();
            }

            if (tick % 15 == 0)
            {
                RefreshParties();
                ExpireApprovals(now);
            }

            NetStats.ServerTick = tick;
        }

        private void TickPlayer(PlayerSession session, double now, bool regenTick)
        {
            NetEntity entity = session.Entity;

            if (entity == null || !entity.IsSpawned)
            {
                return;
            }

            if (entity.IsDead && now >= session.RespawnAt)
            {
                Vector2 position = zone.Collision.Resolve(zone.SpawnPoint + new Vector2(random.Range(-1f, 1f), random.Range(-1f, 1f)) * zone.SpawnRadius, settings.EntityRadius);
                entity.ServerTeleport(position);
                entity.ServerResetCombat();
                entity.ServerRevive();
                Tell(session, "You return to town.");
            }

            entity.ServerTick();
            entity.ServerCombatTick(regenTick);
            Capture(session);

            if (now >= session.NextSaveAt)
            {
                session.NextSaveAt = now + settings.SaveIntervalSeconds;
                Save(session);
            }
        }

        private static void Capture(PlayerSession session)
        {
            NetEntity entity = session.Entity;
            Vector2 position = entity.Position;
            session.Data.position = new Vector3(position.x, 0f, position.y);
            session.Data.health = entity.IsDead ? -1f : entity.Health;
            session.Data.mana = entity.Mana;
            session.Data.level = entity.Level;
        }

        private void Save(PlayerSession session)
        {
            if (session.Entity != null && session.Entity.IsSpawned)
            {
                Capture(session);
            }

            store.Save(session.Data.Clone(), null);
        }

        private void ExpireApprovals(double now)
        {
            scratchIds.Clear();

            foreach (KeyValuePair<ulong, PendingApproval> pair in approvals)
            {
                if (pair.Value.ExpiresAt <= now)
                {
                    scratchIds.Add(pair.Key);
                }
            }

            for (int i = 0; i < scratchIds.Count; i++)
            {
                approvals.Remove(scratchIds[i]);
            }
        }

        private void RebuildInterest()
        {
            IReadOnlyList<NetEntity> entities = NetEntity.All;

            for (int i = 0; i < entities.Count; i++)
            {
                grid.SetEntity(entities[i].Id, entities[i].Position);
            }

            for (int i = 0; i < sessionList.Count; i++)
            {
                PlayerSession session = sessionList[i];

                if (session.ClientId != NetworkManager.ServerClientId && session.Entity != null)
                {
                    grid.SetObserver(session.ClientId, session.Entity.Position);
                }
            }

            interestDirty = false;
            interestChanges.Clear();
            grid.Rebuild(interestChanges);

            for (int i = 0; i < interestChanges.Count; i++)
            {
                ApplyInterestChange(interestChanges[i]);
            }

            interestRebuilds++;

            if (interestRebuilds % InterestAuditEveryRebuilds == 0)
            {
                AuditInterest(entities);
            }
        }

        private void AuditInterest(IReadOnlyList<NetEntity> entities)
        {
            for (int s = 0; s < sessionList.Count; s++)
            {
                ulong observer = sessionList[s].ClientId;

                if (observer == NetworkManager.ServerClientId)
                {
                    continue;
                }

                for (int i = 0; i < entities.Count; i++)
                {
                    NetEntity entity = entities[i];

                    if (entity == null || !entity.IsSpawned)
                    {
                        continue;
                    }

                    NetworkObject networkObject = entity.NetworkObject;

                    if (networkObject.IsPlayerObject && networkObject.OwnerClientId == observer)
                    {
                        continue;
                    }

                    bool wanted = grid.IsVisible(observer, entity.Id);
                    bool visible = networkObject.IsNetworkVisibleTo(observer);

                    if (wanted == visible)
                    {
                        continue;
                    }

                    interestRepairs++;

                    if (wanted)
                    {
                        networkObject.NetworkShow(observer);
                    }
                    else
                    {
                        networkObject.NetworkHide(observer);
                    }
                }
            }
        }

        private void ApplyInterestChange(InterestChange change)
        {
            if (!sessions.ContainsKey(change.Observer))
            {
                return;
            }

            NetEntity entity = NetEntity.Find(change.Entity);

            if (entity == null || !entity.IsSpawned)
            {
                return;
            }

            NetworkObject networkObject = entity.NetworkObject;

            if (networkObject.IsPlayerObject && networkObject.OwnerClientId == change.Observer)
            {
                return;
            }

            bool visible = networkObject.IsNetworkVisibleTo(change.Observer);

            if (change.Entered && !visible)
            {
                networkObject.NetworkShow(change.Observer);
                interestShows++;
            }
            else if (!change.Entered && visible)
            {
                networkObject.NetworkHide(change.Observer);
                interestHides++;
            }
        }

        private void RecordTickTime(double milliseconds)
        {
            tickMsSum += milliseconds;
            tickMsMax = System.Math.Max(tickMsMax, milliseconds);
            tickSamples++;

            if (statusLogSeconds <= 0f || Time.timeAsDouble < nextStatusAt)
            {
                return;
            }

            AverageTickMs = (float)(tickMsSum / Mathf.Max(1, tickSamples));
            MaxTickMs = (float)tickMsMax;
            nextStatusAt = Time.timeAsDouble + statusLogSeconds;

            int accepted = 0;
            int rateRejected = 0;
            int visibleSum = 0;

            for (int i = 0; i < sessionList.Count; i++)
            {
                InputValidator validator = sessionList[i].Entity != null ? sessionList[i].Entity.Validator : null;

                if (validator != null)
                {
                    accepted += validator.Accepted;
                    rateRejected += validator.RejectedForRate;
                }

                visibleSum += grid.VisibleCount(sessionList[i].ClientId);
            }

            Debug.Log("[SERVER] tick=" + tick
                + " players=" + sessionList.Count
                + " mobs=" + slotByEntity.Count
                + " entities=" + NetEntity.All.Count
                + " tickMsAvg=" + AverageTickMs.ToString("F3")
                + " tickMsMax=" + MaxTickMs.ToString("F3")
                + " fps=" + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("F0")
                + " inputsAccepted=" + accepted
                + " inputsRateRejected=" + rateRejected
                + " avgVisiblePerClient=" + (sessionList.Count > 0 ? (visibleSum / (float)sessionList.Count).ToString("F1") : "0")
                + " interestShows=" + interestShows
                + " interestHides=" + interestHides
                + " interestRepairs=" + interestRepairs
                + " parties=" + parties.PartyCount);

            tickMsSum = 0d;
            tickMsMax = 0d;
            tickSamples = 0;
        }

        #endregion
    }
}
