using UnityEngine;

namespace MmoSlice
{
    public enum AbilityKind : byte
    {
        Damage,
        AreaDamage,
        HealSelf
    }

    [CreateAssetMenu(menuName = "MMO Slice/Ability", fileName = "Ability")]
    public sealed class AbilityDefinition : ScriptableObject
    {
        #region Inspector

        [Header("Presentation")]
        [SerializeField, Tooltip("Name shown on the ability bar and in the combat log.")]
        internal string displayName = "Ability";

        [SerializeField, Tooltip("One or two characters drawn on the ability button.")]
        internal string glyph = "A";

        [SerializeField, Tooltip("Tint of the ability button and its effect.")]
        internal Color color = Color.white;

        [Header("Rules")]
        [SerializeField, Tooltip("What the ability does when the server accepts it.")]
        internal AbilityKind kind = AbilityKind.Damage;

        [SerializeField, Tooltip("Longest distance to the target in metres. Ignored by self and area abilities.")]
        internal float range = 3f;

        [SerializeField, Tooltip("Radius around the caster hit by an area ability.")]
        internal float radius = 0f;

        [SerializeField, Tooltip("Seconds before the ability can be used again.")]
        internal float cooldown = 1.5f;

        [SerializeField, Tooltip("Mana spent on use.")]
        internal float manaCost = 0f;

        [SerializeField, Tooltip("Lowest base damage or healing.")]
        internal float minAmount = 5f;

        [SerializeField, Tooltip("Highest base damage or healing.")]
        internal float maxAmount = 8f;

        [SerializeField, Tooltip("When set, obstacles that block sight between caster and target reject the cast.")]
        internal bool requiresLineOfSight = true;

        [SerializeField, Tooltip("When set, using the ability starts the shared global cooldown.")]
        internal bool triggersGlobalCooldown = true;

        #endregion

        #region Properties

        public string DisplayName => displayName;
        public string Glyph => glyph;
        public Color Color => color;
        public AbilityKind Kind => kind;
        public float Range => range;
        public float Radius => radius;
        public float Cooldown => cooldown;
        public float ManaCost => manaCost;
        public float MinAmount => minAmount;
        public float MaxAmount => maxAmount;
        public bool RequiresLineOfSight => requiresLineOfSight;
        public bool TriggersGlobalCooldown => triggersGlobalCooldown;
        public bool RequiresTarget => kind == AbilityKind.Damage;

        #endregion
    }
}
