using UnityEngine;

namespace MmoSlice
{
    [CreateAssetMenu(menuName = "MMO Slice/Net Settings", fileName = "NetSettings")]
    public sealed class NetSettings : ScriptableObject
    {
        #region Inspector

        [Header("Simulation")]
        [SerializeField, Tooltip("Fixed simulation ticks per second, shared by client prediction and the server.")]
        internal int tickRate = 30;

        [SerializeField, Tooltip("Collision radius used for every character in the movement simulation.")]
        internal float entityRadius = 0.45f;

        [Header("Snapshots")]
        [SerializeField, Tooltip("The server sends one state snapshot every this many ticks.")]
        internal int snapshotIntervalTicks = 2;

        [SerializeField, Tooltip("How far in the past remote entities are rendered, in seconds.")]
        internal float interpolationDelay = 0.15f;

        [SerializeField, Tooltip("Longest time a remote entity keeps moving past its newest snapshot, in seconds.")]
        internal float maxExtrapolation = 0.2f;

        [SerializeField, Tooltip("An idle entity still sends a snapshot every this many ticks.")]
        internal int idleKeepAliveTicks = 15;

        [Header("Prediction")]
        [SerializeField, Tooltip("How many predicted ticks the client keeps for replay.")]
        internal int predictionBufferSize = 128;

        [SerializeField, Tooltip("How many of the newest inputs ride in every packet, so one lost packet loses nothing.")]
        internal int inputRedundancy = 3;

        [SerializeField, Tooltip("Position error in metres above which the client rewinds and replays.")]
        internal float reconcileEpsilon = 0.01f;

        [SerializeField, Tooltip("Seconds over which a visual correction is blended out.")]
        internal float correctionSmoothing = 0.12f;

        [SerializeField, Tooltip("Corrections larger than this are shown instantly instead of blended.")]
        internal float snapDistance = 4f;

        [Header("Input Validation")]
        [SerializeField, Tooltip("How many inputs a client may have processed in one burst after a stall.")]
        internal int maxInputBurst = 8;

        [SerializeField, Tooltip("Inputs further ahead of the last accepted tick than this are rejected.")]
        internal int maxInputTickGap = 300;

        [Header("Interest Management")]
        [SerializeField, Tooltip("Edge length of one interest grid cell in metres.")]
        internal float interestCellSize = 10f;

        [SerializeField, Tooltip("Entities within this many cells become visible to a client.")]
        internal int interestViewCells = 2;

        [SerializeField, Tooltip("Visibility is recalculated every this many ticks.")]
        internal int interestRebuildTicks = 6;

        [Header("Combat")]
        [SerializeField, Tooltip("Extra range the server allows to absorb latency between target and caster positions.")]
        internal float rangeTolerance = 0.75f;

        [SerializeField, Tooltip("Global cooldown shared by abilities, in seconds.")]
        internal float globalCooldown = 1f;

        [SerializeField, Tooltip("Seconds a defeated player waits before returning to town.")]
        internal float playerRespawnSeconds = 5f;

        [SerializeField, Tooltip("Seconds a defeated mob stays visible before it is removed.")]
        internal float corpseSeconds = 2f;

        [SerializeField, Tooltip("Highest level a character can reach.")]
        internal int maxLevel = 20;

        [Header("Chat")]
        [SerializeField, Tooltip("Longest chat message in characters.")]
        internal int chatMaxLength = 160;

        [SerializeField, Tooltip("Messages a player may send in a burst.")]
        internal int chatBurst = 4;

        [SerializeField, Tooltip("Seconds to earn back one chat message.")]
        internal float chatRefillSeconds = 1.5f;

        [Header("Party")]
        [SerializeField, Tooltip("Largest party size.")]
        internal int partyMaxSize = 5;

        [SerializeField, Tooltip("Seconds before an unanswered invite expires.")]
        internal float partyInviteSeconds = 30f;

        [SerializeField, Tooltip("Party members within this distance of a kill share its experience.")]
        internal float partyShareRange = 40f;

        [SerializeField, Tooltip("Extra experience per additional party member in range, as a fraction.")]
        internal float partyBonusPerMember = 0.1f;

        [Header("Persistence")]
        [SerializeField, Tooltip("Seconds between automatic character saves.")]
        internal float saveIntervalSeconds = 20f;

        #endregion

        #region Properties

        public int TickRate => tickRate;
        public float TickDelta => 1f / tickRate;
        public float EntityRadius => entityRadius;
        public int SnapshotIntervalTicks => snapshotIntervalTicks;
        public float SnapshotInterval => snapshotIntervalTicks / (float)tickRate;
        public float InterpolationDelay => interpolationDelay;
        public float MaxExtrapolation => maxExtrapolation;
        public int IdleKeepAliveTicks => idleKeepAliveTicks;
        public int PredictionBufferSize => predictionBufferSize;
        public int InputRedundancy => inputRedundancy;
        public float ReconcileEpsilon => reconcileEpsilon;
        public float CorrectionSmoothing => correctionSmoothing;
        public float SnapDistance => snapDistance;
        public int MaxInputBurst => maxInputBurst;
        public int MaxInputTickGap => maxInputTickGap;
        public float InterestCellSize => interestCellSize;
        public int InterestViewCells => interestViewCells;
        public int InterestRebuildTicks => interestRebuildTicks;
        public float RangeTolerance => rangeTolerance;
        public float GlobalCooldown => globalCooldown;
        public float PlayerRespawnSeconds => playerRespawnSeconds;
        public float CorpseSeconds => corpseSeconds;
        public int MaxLevel => maxLevel;
        public int ChatMaxLength => chatMaxLength;
        public int ChatBurst => chatBurst;
        public float ChatRefillSeconds => chatRefillSeconds;
        public int PartyMaxSize => partyMaxSize;
        public float PartyInviteSeconds => partyInviteSeconds;
        public float PartyShareRange => partyShareRange;
        public float PartyBonusPerMember => partyBonusPerMember;
        public float SaveIntervalSeconds => saveIntervalSeconds;

        #endregion
    }
}
