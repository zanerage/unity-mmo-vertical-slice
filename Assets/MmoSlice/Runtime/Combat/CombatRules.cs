using UnityEngine;

namespace MmoSlice
{
    public enum CastError : byte
    {
        None,
        UnknownAbility,
        CasterDead,
        NoTarget,
        TargetDead,
        InvalidTarget,
        OutOfRange,
        NoLineOfSight,
        OnCooldown,
        NotEnoughMana
    }

    public struct CombatantInfo
    {
        public Vector2 Position;
        public bool Alive;
        public bool IsPlayer;
        public float Mana;
    }

    public sealed class CooldownTracker
    {
        #region State

        private readonly double[] readyAt;
        private double globalReadyAt;

        #endregion

        #region Properties

        public int Slots => readyAt.Length;

        #endregion

        #region Public API

        public CooldownTracker(int slots)
        {
            readyAt = new double[Mathf.Max(1, slots)];
        }

        public bool IsReady(int slot, double now, bool usesGlobal)
        {
            return Remaining(slot, now, usesGlobal) <= 0f;
        }

        public float Remaining(int slot, double now, bool usesGlobal)
        {
            if (slot < 0 || slot >= readyAt.Length)
            {
                return float.MaxValue;
            }

            double ready = usesGlobal ? System.Math.Max(readyAt[slot], globalReadyAt) : readyAt[slot];
            return (float)System.Math.Max(0d, ready - now);
        }

        public void Start(int slot, double now, float duration, float globalDuration)
        {
            if (slot < 0 || slot >= readyAt.Length)
            {
                return;
            }

            readyAt[slot] = now + duration;

            if (globalDuration > 0f)
            {
                globalReadyAt = now + globalDuration;
            }
        }

        public void Reset()
        {
            for (int i = 0; i < readyAt.Length; i++)
            {
                readyAt[i] = 0d;
            }

            globalReadyAt = 0d;
        }

        #endregion
    }

    public static class CombatRules
    {
        #region State

        public const float CritChance = 0.1f;
        public const float CritMultiplier = 1.5f;
        public const float DamagePerLevel = 0.08f;

        #endregion

        #region Public API

        public static CastError Validate(
            AbilityDefinition ability,
            int slot,
            in CombatantInfo caster,
            bool hasTarget,
            in CombatantInfo target,
            CooldownTracker cooldowns,
            double now,
            CollisionWorld world,
            float rangeTolerance)
        {
            if (ability == null)
            {
                return CastError.UnknownAbility;
            }

            if (!caster.Alive)
            {
                return CastError.CasterDead;
            }

            if (!cooldowns.IsReady(slot, now, ability.TriggersGlobalCooldown))
            {
                return CastError.OnCooldown;
            }

            if (caster.Mana < ability.ManaCost)
            {
                return CastError.NotEnoughMana;
            }

            if (!ability.RequiresTarget)
            {
                return CastError.None;
            }

            if (!hasTarget)
            {
                return CastError.NoTarget;
            }

            if (!target.Alive)
            {
                return CastError.TargetDead;
            }

            if (target.IsPlayer == caster.IsPlayer)
            {
                return CastError.InvalidTarget;
            }

            if ((target.Position - caster.Position).magnitude > ability.Range + rangeTolerance)
            {
                return CastError.OutOfRange;
            }

            if (ability.RequiresLineOfSight && world != null && world.SegmentBlocked(caster.Position, target.Position))
            {
                return CastError.NoLineOfSight;
            }

            return CastError.None;
        }

        public static float RollAmount(float min, float max, int level, IRandomSource random, out bool critical)
        {
            float amount = random.Range(min, max) * (1f + DamagePerLevel * Mathf.Max(0, level - 1));
            critical = random.Value < CritChance;
            return Mathf.Round(critical ? amount * CritMultiplier : amount);
        }

        public static string Describe(CastError error)
        {
            switch (error)
            {
                case CastError.CasterDead: return "You are dead.";
                case CastError.NoTarget: return "You have no target.";
                case CastError.TargetDead: return "Your target is dead.";
                case CastError.InvalidTarget: return "You cannot attack that target.";
                case CastError.OutOfRange: return "Out of range.";
                case CastError.NoLineOfSight: return "Target is not in line of sight.";
                case CastError.OnCooldown: return "That ability is not ready yet.";
                case CastError.NotEnoughMana: return "Not enough mana.";
                case CastError.UnknownAbility: return "Unknown ability.";
                default: return string.Empty;
            }
        }

        #endregion
    }

    public static class ExperienceCurve
    {
        #region Public API

        public static int RequiredFor(int level)
        {
            return Mathf.RoundToInt(100f * Mathf.Pow(Mathf.Max(1, level), 1.5f));
        }

        public static int Apply(ref int level, ref int experience, int gained, int maxLevel)
        {
            int levelsGained = 0;

            if (gained <= 0 || level >= maxLevel)
            {
                if (level >= maxLevel)
                {
                    experience = 0;
                }

                return 0;
            }

            experience += gained;

            while (level < maxLevel && experience >= RequiredFor(level))
            {
                experience -= RequiredFor(level);
                level++;
                levelsGained++;
            }

            if (level >= maxLevel)
            {
                experience = 0;
            }

            return levelsGained;
        }

        public static int MobReward(int baseExperience, int mobLevel, int playerLevel)
        {
            int difference = playerLevel - mobLevel;

            if (difference >= 6)
            {
                return 0;
            }

            float scale = Mathf.Clamp(1f - difference * 0.15f, 0.1f, 1.5f);
            return Mathf.Max(1, Mathf.RoundToInt(baseExperience * scale));
        }

        public static int PartyShare(int totalExperience, int membersInRange, float bonusPerMember)
        {
            if (membersInRange <= 1)
            {
                return totalExperience;
            }

            float pool = totalExperience * (1f + bonusPerMember * (membersInRange - 1));
            return Mathf.Max(1, Mathf.RoundToInt(pool / membersInRange));
        }

        #endregion
    }
}
