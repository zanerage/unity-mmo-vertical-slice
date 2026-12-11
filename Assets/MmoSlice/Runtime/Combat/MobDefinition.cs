using UnityEngine;

namespace MmoSlice
{
    [CreateAssetMenu(menuName = "MMO Slice/Mob", fileName = "Mob")]
    public sealed class MobDefinition : ScriptableObject
    {
        #region Inspector

        [Header("Identity")]
        [SerializeField, Tooltip("Name on the nameplate.")]
        internal string displayName = "Mob";

        [SerializeField, Tooltip("Level used for damage and experience scaling.")]
        internal int level = 1;

        [SerializeField, Tooltip("Body colour.")]
        internal Color color = Color.gray;

        [SerializeField, Tooltip("Visual scale of the body.")]
        internal Vector3 bodyScale = Vector3.one;

        [Header("Stats")]
        [SerializeField, Tooltip("Health pool.")]
        internal float maxHealth = 60f;

        [SerializeField, Tooltip("Lowest damage of one attack.")]
        internal float minDamage = 4f;

        [SerializeField, Tooltip("Highest damage of one attack.")]
        internal float maxDamage = 7f;

        [SerializeField, Tooltip("Seconds between attacks.")]
        internal float attackInterval = 1.8f;

        [SerializeField, Tooltip("Distance at which it can attack.")]
        internal float attackRange = 2.2f;

        [SerializeField, Tooltip("Movement speed in metres per second.")]
        internal float moveSpeed = 4.5f;

        [Header("Behaviour")]
        [SerializeField, Tooltip("Players inside this distance are attacked on sight.")]
        internal float aggroRadius = 9f;

        [SerializeField, Tooltip("Distance from its camp at which it gives up and walks home.")]
        internal float leashRadius = 26f;

        [SerializeField, Tooltip("Seconds after death before a new one appears.")]
        internal float respawnSeconds = 12f;

        [Header("Rewards")]
        [SerializeField, Tooltip("Experience granted to a player of the same level.")]
        internal int experience = 40;

        [SerializeField, Tooltip("Lowest gold dropped.")]
        internal int minGold = 1;

        [SerializeField, Tooltip("Highest gold dropped.")]
        internal int maxGold = 4;

        #endregion

        #region Properties

        public string DisplayName => displayName;
        public int Level => level;
        public Color Color => color;
        public Vector3 BodyScale => bodyScale;
        public float MaxHealth => maxHealth;
        public float MinDamage => minDamage;
        public float MaxDamage => maxDamage;
        public float AttackInterval => attackInterval;
        public float AttackRange => attackRange;
        public float MoveSpeed => moveSpeed;
        public float AggroRadius => aggroRadius;
        public float LeashRadius => leashRadius;
        public float RespawnSeconds => respawnSeconds;
        public int Experience => experience;
        public int MinGold => minGold;
        public int MaxGold => maxGold;

        #endregion
    }
}
