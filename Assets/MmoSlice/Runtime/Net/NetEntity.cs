using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MmoSlice
{
    public enum EntityKind : byte
    {
        Player,
        Mob
    }

    public interface IMoveInputSource
    {
        Vector2 ReadMove();
    }

    public sealed partial class NetEntity : NetworkBehaviour
    {
        #region Inspector

        [Header("Data")]
        [SerializeField, Tooltip("Shared content and settings, identical on the server and every client.")]
        internal GameDatabase database;

        #endregion

        #region State

        private static readonly List<NetEntity> all = new List<NetEntity>();
        private static readonly Dictionary<ulong, NetEntity> byId = new Dictionary<ulong, NetEntity>();

        private readonly NetworkVariable<FixedString32Bytes> entityName = new NetworkVariable<FixedString32Bytes>();
        private readonly NetworkVariable<byte> kind = new NetworkVariable<byte>();
        private readonly NetworkVariable<byte> definitionIndex = new NetworkVariable<byte>();
        private readonly NetworkVariable<int> level = new NetworkVariable<int>(1);
        private readonly NetworkVariable<float> health = new NetworkVariable<float>(1f);
        private readonly NetworkVariable<float> maxHealth = new NetworkVariable<float>(1f);
        private readonly NetworkVariable<float> mana = new NetworkVariable<float>();
        private readonly NetworkVariable<float> maxMana = new NetworkVariable<float>();
        private readonly NetworkVariable<bool> dead = new NetworkVariable<bool>();

        private bool prepared;
        private EntityKind preparedKind;
        private int preparedDefinition;
        private string preparedName;
        private int preparedLevel;
        private float preparedHealth;
        private float preparedMana;
        private string cachedName;

        #endregion

        #region Events

        public static event Action<NetEntity> EntitySpawned;
        public static event Action<NetEntity> EntityDespawned;
        public static event Action<NetEntity> LocalPlayerChanged;
        public static event Action<NetEntity> LeveledUp;
        public static event Action<NetEntity, ulong, float, bool, bool> CombatEvent;
        public static event Action<NetEntity, int, ulong> AbilityUsed;
        public static event Action<CastError> CastFailed;

        public event Action<bool> DeadChanged;

        #endregion

        #region Properties

        public static IReadOnlyList<NetEntity> All => all;
        public static NetEntity LocalPlayer { get; private set; }

        public GameDatabase Database => database;
        public NetSettings Settings => database.Settings;
        public EntityKind Kind => (EntityKind)kind.Value;
        public bool IsPlayer => Kind == EntityKind.Player;
        public int DefinitionIndex => definitionIndex.Value;
        public ClassDefinition Class => IsPlayer ? database.GetClass(definitionIndex.Value) : null;
        public MobDefinition Mob => IsPlayer ? null : database.GetMob(definitionIndex.Value);
        public int Level => level.Value;
        public float Health => health.Value;
        public float MaxHealth => maxHealth.Value;
        public float Mana => mana.Value;
        public float MaxMana => maxMana.Value;
        public bool IsDead => dead.Value;
        public bool IsAlive => !dead.Value;
        public float HealthFraction => maxHealth.Value > 0f ? Mathf.Clamp01(health.Value / maxHealth.Value) : 0f;
        public float ManaFraction => maxMana.Value > 0f ? Mathf.Clamp01(mana.Value / maxMana.Value) : 0f;
        public ulong Id => NetworkObjectId;

        public string Name
        {
            get
            {
                if (cachedName == null)
                {
                    cachedName = entityName.Value.ToString();
                }

                return cachedName;
            }
        }

        public Color BodyColor
        {
            get
            {
                if (IsPlayer)
                {
                    ClassDefinition definition = Class;
                    return definition != null ? definition.Color : Color.white;
                }

                MobDefinition mob = Mob;
                return mob != null ? mob.Color : Color.gray;
            }
        }

        #endregion

        #region Unity Callbacks

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all.Clear();
            byId.Clear();
            LocalPlayer = null;
            EntitySpawned = null;
            EntityDespawned = null;
            LocalPlayerChanged = null;
            LeveledUp = null;
            CombatEvent = null;
            AbilityUsed = null;
            CastFailed = null;
            ServerDamaged = null;
            ServerDied = null;
            clientClock.Reset();
            combatRandom = new SeededRandomSource();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer && prepared)
            {
                ApplyPreparedState();
            }

            cachedName = null;
            entityName.OnValueChanged += HandleNameChanged;
            dead.OnValueChanged += HandleDeadChanged;
            level.OnValueChanged += HandleLevelChanged;

            InitializeMovement();
            InitializeCombat();

            all.Add(this);
            byId[NetworkObjectId] = this;
            EntitySpawned?.Invoke(this);

            if (IsOwner && IsPlayer && IsClient)
            {
                LocalPlayer = this;
                LocalPlayerChanged?.Invoke(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            entityName.OnValueChanged -= HandleNameChanged;
            dead.OnValueChanged -= HandleDeadChanged;
            level.OnValueChanged -= HandleLevelChanged;

            all.Remove(this);
            byId.Remove(NetworkObjectId);
            EntityDespawned?.Invoke(this);

            if (LocalPlayer == this)
            {
                LocalPlayer = null;
                LocalPlayerChanged?.Invoke(null);
            }
        }

        private void FixedUpdate()
        {
            if (IsSpawned && IsOwner && !IsServer)
            {
                PredictTick();
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            UpdateLink();
            UpdateVisualTransform();
        }

        #endregion

        #region Public API

        public static NetEntity Find(ulong id)
        {
            return byId.TryGetValue(id, out NetEntity entity) ? entity : null;
        }

        internal void ServerPrepare(EntityKind entityKind, int definition, string displayName, int startLevel, float startHealth, float startMana)
        {
            prepared = true;
            preparedKind = entityKind;
            preparedDefinition = definition;
            preparedName = displayName;
            preparedLevel = Mathf.Max(1, startLevel);
            preparedHealth = startHealth;
            preparedMana = startMana;
        }

        internal void ServerSetLevel(int newLevel)
        {
            level.Value = newLevel;
            RecalculateMaximums();
            health.Value = maxHealth.Value;
            mana.Value = maxMana.Value;
        }

        internal void ServerRevive()
        {
            health.Value = maxHealth.Value;
            mana.Value = maxMana.Value;
            dead.Value = false;
        }

        #endregion

        #region Private Methods

        private void ApplyPreparedState()
        {
            kind.Value = (byte)preparedKind;
            definitionIndex.Value = (byte)preparedDefinition;
            entityName.Value = new FixedString32Bytes(preparedName);
            level.Value = preparedLevel;
            RecalculateMaximums();
            health.Value = preparedHealth > 0f ? Mathf.Min(preparedHealth, maxHealth.Value) : maxHealth.Value;
            mana.Value = preparedMana >= 0f ? Mathf.Min(preparedMana, maxMana.Value) : maxMana.Value;
            dead.Value = false;
        }

        private void RecalculateMaximums()
        {
            if ((EntityKind)kind.Value == EntityKind.Player)
            {
                ClassDefinition definition = database.GetClass(definitionIndex.Value);
                maxHealth.Value = definition.MaxHealthAt(level.Value);
                maxMana.Value = definition.MaxManaAt(level.Value);
                return;
            }

            maxHealth.Value = database.GetMob(definitionIndex.Value).MaxHealth;
            maxMana.Value = 0f;
        }

        private void HandleNameChanged(FixedString32Bytes previous, FixedString32Bytes current)
        {
            cachedName = null;
        }

        private void HandleDeadChanged(bool previous, bool current)
        {
            DeadChanged?.Invoke(current);
        }

        private void HandleLevelChanged(int previous, int current)
        {
            if (current > previous && previous > 0)
            {
                LeveledUp?.Invoke(this);
            }
        }

        #endregion
    }
}
