using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MmoSlice.Demo
{
    public sealed class BotClient : MonoBehaviour, IMoveInputSource
    {
        #region State

        private enum Activity : byte
        {
            Roaming,
            Hunting,
            Retreating
        }

        private static readonly string[] chatLines =
        {
            "Anyone up for the golem camp?",
            "Wolves hit harder than they look.",
            "Looking for a party near the ruins.",
            "Heading back to town to rest.",
            "That last pull was close.",
            "Selling nothing, buying nothing, just passing through.",
            "Is the server always this smooth?",
            "Watch the leash range on those golems."
        };

        private const float DecisionInterval = 0.2f;
        private const float StatusInterval = 10f;
        private const float SightRange = 16f;
        private const float UnseenAttackerRange = 3f;

        private GameBootstrap bootstrap;
        private LaunchOptions options;
        private System.Random random;
        private NetEntity self;
        private NetEntity target;
        private Vector2 goal;
        private Vector2 move;
        private Activity activity;
        private string characterName;
        private string classId;
        private float nextDecision;
        private float nextChat;
        private float nextStatus;
        private float quitAt;
        private float joinedAt = -1f;
        private int unseenAttackers;
        private bool connecting;

        #endregion

        #region Properties

        public string CharacterName => characterName;
        public bool InWorld => self != null;

        #endregion

        #region Unity Callbacks

        private void Start()
        {
            bootstrap = GameBootstrap.Instance;
            options = bootstrap.Options;
            random = new System.Random(options.BotIndex * 7919 + 17);
            characterName = options.Character.Length > 0 ? options.Character : BotName(options.BotIndex);
            classId = options.ClassId.Length > 0 ? options.ClassId : (options.BotIndex % 2 == 0 ? "warrior" : "mage");
            quitAt = options.BotSeconds > 0f ? Time.realtimeSinceStartup + options.BotSeconds : float.MaxValue;
            nextChat = Time.time + 8f + (float)random.NextDouble() * 30f;

            NetEntity.LocalPlayerChanged += HandleLocalPlayer;
            PlayerLink.InviteReceived += HandleInvite;
            NetEntity.CombatEvent += HandleCombatEvent;
            bootstrap.Disconnected += HandleDisconnected;
            StartCoroutine(Connect());
        }

        private void OnDestroy()
        {
            NetEntity.LocalPlayerChanged -= HandleLocalPlayer;
            PlayerLink.InviteReceived -= HandleInvite;
            NetEntity.CombatEvent -= HandleCombatEvent;

            if (bootstrap != null)
            {
                bootstrap.Disconnected -= HandleDisconnected;
            }
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup >= quitAt)
            {
                Debug.Log("[BOT] " + characterName + " finished its run.");
                bootstrap.Disconnect();
                Application.Quit();
                enabled = false;
                return;
            }

            if (self == null || !self.IsSpawned)
            {
                move = Vector2.zero;
                return;
            }

            if (Time.time >= nextDecision)
            {
                nextDecision = Time.time + DecisionInterval;
                Decide();
            }

            if (Time.time >= nextChat)
            {
                nextChat = Time.time + 25f + (float)random.NextDouble() * 35f;
                PlayerLink.Local?.SendChat(ChatChannel.Say, string.Empty, chatLines[random.Next(chatLines.Length)]);
            }

            if (Time.time >= nextStatus)
            {
                nextStatus = Time.time + StatusInterval;
                LogStatus();
            }
        }

        #endregion

        #region Public API

        public Vector2 ReadMove()
        {
            return move;
        }

        public static string BotName(int index)
        {
            index = Mathf.Max(0, index);
            char first = (char)('a' + index / 26 % 26);
            char second = (char)('a' + index % 26);
            return "Bot" + first + second;
        }

        #endregion

        #region Private Methods

        private IEnumerator Connect()
        {
            while (self == null)
            {
                if (!connecting && bootstrap.Mode == SessionMode.Idle)
                {
                    connecting = true;
                    yield return ConnectOnce();
                    connecting = false;
                }

                yield return new WaitForSecondsRealtime(3f);
            }
        }

        private IEnumerator ConnectOnce()
        {
            string ticket = null;
            string error = null;

            if (options.Offline)
            {
                ticket = LocalCharacterStore.CreateTicket(characterName, classId);
            }
            else
            {
                BackendApi api = new BackendApi(bootstrap.BackendUrl);
                string username = options.Username.Length > 0 ? options.Username : "bot_" + options.BotIndex.ToString("000");
                string password = options.Password.Length > 0 ? options.Password : "bot-password-" + options.BotIndex.ToString("000");
                yield return AccountFlow.ObtainTicket(api, username, password, characterName, classId, (value, problem) =>
                {
                    ticket = value;
                    error = problem;
                });
            }

            if (ticket == null)
            {
                Debug.LogWarning("[BOT] " + characterName + " could not get a ticket: " + error);
                yield break;
            }

            if (!bootstrap.StartClient(bootstrap.Address, bootstrap.Port, ticket))
            {
                Debug.LogWarning("[BOT] " + characterName + " could not start its client.");
            }
        }

        private void HandleLocalPlayer(NetEntity entity)
        {
            self = entity;

            if (entity == null)
            {
                return;
            }

            entity.InputSource = this;
            joinedAt = Time.realtimeSinceStartup;
            PickRoamGoal();
            Debug.Log("[BOT] " + characterName + " entered the world as a level " + entity.Level + " " + classId + ".");
        }

        private void HandleCombatEvent(NetEntity victim, ulong sourceId, float amount, bool critical, bool heal)
        {
            if (heal || self == null || victim == null || NetEntity.Find(sourceId) != null)
            {
                return;
            }

            if ((victim.Position - self.Position).magnitude < UnseenAttackerRange)
            {
                unseenAttackers++;
            }
        }

        private void HandleInvite(string from)
        {
            PlayerLink.Local?.SendPartyCommand(ChatCommandKind.Accept, string.Empty);
            Debug.Log("[BOT] " + characterName + " accepted a party invite from " + from + ".");
        }

        private void HandleDisconnected(string reason)
        {
            Debug.LogWarning("[BOT] " + characterName + " disconnected: " + reason);
        }

        private void Decide()
        {
            move = Vector2.zero;

            if (self.IsDead)
            {
                target = null;
                activity = Activity.Roaming;
                return;
            }

            ZoneDefinition zone = self.Database.Zone;
            Vector2 position = self.Position;

            if (self.HealthFraction < 0.3f && activity != Activity.Retreating)
            {
                activity = Activity.Retreating;
                target = null;
                self.RequestAutoAttack(null);
                goal = zone.SpawnPoint;
                self.RequestCast(3, null);
            }

            if (activity == Activity.Retreating)
            {
                if (self.HealthFraction > 0.8f || (goal - position).magnitude < 2f)
                {
                    activity = Activity.Roaming;
                    PickRoamGoal();
                }
                else
                {
                    move = (goal - position).normalized;
                }

                return;
            }

            if (target == null || !target.IsSpawned || target.IsDead)
            {
                target = FindMob(position);
                self.RequestAutoAttack(target);
                activity = target != null ? Activity.Hunting : Activity.Roaming;
            }

            if (target == null)
            {
                if ((goal - position).magnitude < 2f)
                {
                    PickRoamGoal();
                }

                move = (goal - position).normalized;
                return;
            }

            AbilityDefinition auto = self.GetAbility(0);
            float range = auto != null ? Mathf.Max(1.5f, auto.Range - 0.6f) : 2f;
            Vector2 toTarget = target.Position - position;

            if (toTarget.magnitude > range)
            {
                move = toTarget.normalized;
                return;
            }

            for (int slot = 1; slot < self.AbilitySlots; slot++)
            {
                AbilityDefinition ability = self.GetAbility(slot);

                if (ability == null || self.CooldownRemaining(slot) > 0f || self.Mana < ability.ManaCost)
                {
                    continue;
                }

                if (ability.Kind == AbilityKind.HealSelf && self.HealthFraction > 0.6f)
                {
                    continue;
                }

                if (ability.Kind == AbilityKind.AreaDamage && toTarget.magnitude > ability.Radius)
                {
                    continue;
                }

                self.RequestCast(slot, target);
                break;
            }
        }

        private NetEntity FindMob(Vector2 position)
        {
            NetEntity best = null;
            float bestDistance = SightRange;

            for (int i = 0; i < NetEntity.All.Count; i++)
            {
                NetEntity candidate = NetEntity.All[i];

                if (candidate.IsPlayer || candidate.IsDead)
                {
                    continue;
                }

                float distance = (candidate.Position - position).magnitude;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            return best;
        }

        private void PickRoamGoal()
        {
            ZoneDefinition zone = self.Database.Zone;
            MobCamp[] camps = zone.Camps;
            Vector2 center = zone.SpawnPoint;
            float radius = 8f;

            if (camps.Length > 0 && random.NextDouble() < 0.85d)
            {
                MobCamp camp = camps[random.Next(camps.Length)];
                center = camp.center;
                radius = camp.radius;
            }

            float angle = (float)(random.NextDouble() * Mathf.PI * 2d);
            goal = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (float)(random.NextDouble() * radius);
        }

        private void LogStatus()
        {
            NetworkManager manager = NetworkManager.Singleton;
            ulong rtt = manager != null && manager.NetworkConfig.NetworkTransport != null
                ? manager.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId)
                : 0;
            PlayerLink link = PlayerLink.Local;

            Debug.Log("[BOT] " + characterName
                + " up=" + (Time.realtimeSinceStartup - joinedAt).ToString("F0") + "s"
                + " rttMs=" + rtt
                + " ackDelayMs=" + NetStats.AckDelayMs.ToString("F0")
                + " reconciliations=" + NetStats.Reconciliations
                + " inputsSent=" + NetStats.InputsSent
                + " snapshots=" + NetStats.SnapshotsReceived
                + " entitiesInInterest=" + NetEntity.All.Count
                + " level=" + self.Level
                + " gold=" + (link != null ? link.Gold : 0)
                + " party=" + (link != null ? link.Party.Count : 0)
                + " unseenAttackers=" + unseenAttackers
                + " fps=" + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("F0"));
        }

        #endregion
    }
}
