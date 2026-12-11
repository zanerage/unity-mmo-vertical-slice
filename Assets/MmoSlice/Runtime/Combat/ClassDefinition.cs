using UnityEngine;

namespace MmoSlice
{
    [CreateAssetMenu(menuName = "MMO Slice/Class", fileName = "Class")]
    public sealed class ClassDefinition : ScriptableObject
    {
        #region Inspector

        [Header("Identity")]
        [SerializeField, Tooltip("Identifier stored with the character on the backend.")]
        internal string classId = "warrior";

        [SerializeField, Tooltip("Name shown in the character screens.")]
        internal string displayName = "Warrior";

        [SerializeField, Tooltip("Body colour of characters of this class.")]
        internal Color color = Color.white;

        [Header("Stats")]
        [SerializeField, Tooltip("Health at level one.")]
        internal float baseHealth = 120f;

        [SerializeField, Tooltip("Health gained per level.")]
        internal float healthPerLevel = 18f;

        [SerializeField, Tooltip("Mana at level one.")]
        internal float baseMana = 60f;

        [SerializeField, Tooltip("Mana gained per level.")]
        internal float manaPerLevel = 6f;

        [SerializeField, Tooltip("Health restored per second.")]
        internal float healthRegen = 1.5f;

        [SerializeField, Tooltip("Mana restored per second.")]
        internal float manaRegen = 3f;

        [SerializeField, Tooltip("Movement speed in metres per second.")]
        internal float moveSpeed = 6f;

        [Header("Abilities")]
        [SerializeField, Tooltip("Attack repeated automatically against the current target.")]
        internal AbilityDefinition autoAttack;

        [SerializeField, Tooltip("Abilities on number keys one to three.")]
        internal AbilityDefinition[] abilities = new AbilityDefinition[0];

        #endregion

        #region Properties

        public string ClassId => classId;
        public string DisplayName => displayName;
        public Color Color => color;
        public float HealthRegen => healthRegen;
        public float ManaRegen => manaRegen;
        public float MoveSpeed => moveSpeed;
        public AbilityDefinition AutoAttack => autoAttack;
        public int AbilityCount => abilities.Length;

        #endregion

        #region Public API

        public float MaxHealthAt(int level)
        {
            return baseHealth + healthPerLevel * (level - 1);
        }

        public float MaxManaAt(int level)
        {
            return baseMana + manaPerLevel * (level - 1);
        }

        public AbilityDefinition GetAbility(int slot)
        {
            if (slot == 0)
            {
                return autoAttack;
            }

            return slot > 0 && slot <= abilities.Length ? abilities[slot - 1] : null;
        }

        #endregion
    }
}
