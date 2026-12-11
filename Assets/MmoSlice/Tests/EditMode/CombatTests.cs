using NUnit.Framework;
using UnityEngine;

namespace MmoSlice.Tests
{
    public sealed class CombatTests
    {
        #region Tests

        private const float Tolerance = 0.75f;

        private AbilityDefinition strike;
        private AbilityDefinition bolt;
        private AbilityDefinition nova;
        private CollisionWorld world;

        [SetUp]
        public void SetUp()
        {
            strike = NewAbility(AbilityKind.Damage, 3f, 5f, 12f, true);
            bolt = NewAbility(AbilityKind.Damage, 14f, 1.8f, 0f, false);
            nova = NewAbility(AbilityKind.AreaDamage, 0f, 10f, 28f, true);
            world = new CollisionWorld(new Vector2(50f, 50f));
            world.AddBox(new Vector2(0f, 6f), new Vector2(3f, 0.5f), true);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(strike);
            Object.DestroyImmediate(bolt);
            Object.DestroyImmediate(nova);
        }

        private static AbilityDefinition NewAbility(AbilityKind kind, float range, float cooldown, float manaCost, bool globalCooldown)
        {
            AbilityDefinition ability = ScriptableObject.CreateInstance<AbilityDefinition>();
            ability.kind = kind;
            ability.range = range;
            ability.cooldown = cooldown;
            ability.manaCost = manaCost;
            ability.minAmount = 10f;
            ability.maxAmount = 20f;
            ability.requiresLineOfSight = true;
            ability.triggersGlobalCooldown = globalCooldown;
            return ability;
        }

        private static CombatantInfo Player(Vector2 position, float mana = 100f, bool alive = true)
        {
            return new CombatantInfo { Position = position, Alive = alive, IsPlayer = true, Mana = mana };
        }

        private static CombatantInfo Mob(Vector2 position, bool alive = true)
        {
            return new CombatantInfo { Position = position, Alive = alive, IsPlayer = false };
        }

        private CastError Validate(AbilityDefinition ability, int slot, CombatantInfo caster, bool hasTarget, CombatantInfo target, CooldownTracker cooldowns, double now = 0d)
        {
            return CombatRules.Validate(ability, slot, caster, hasTarget, target, cooldowns, now, world, Tolerance);
        }

        [Test]
        public void Validate_LegalCastPasses()
        {
            Assert.AreEqual(CastError.None, Validate(strike, 1, Player(Vector2.zero), true, Mob(new Vector2(2f, 0f)), new CooldownTracker(4)));
        }

        [Test]
        public void Validate_UnknownSlotIsRejected()
        {
            Assert.AreEqual(CastError.UnknownAbility, Validate(null, 9, Player(Vector2.zero), true, Mob(Vector2.one), new CooldownTracker(4)));
        }

        [Test]
        public void Validate_DeadCasterCannotAct()
        {
            Assert.AreEqual(CastError.CasterDead, Validate(strike, 1, Player(Vector2.zero, 100f, false), true, Mob(Vector2.one), new CooldownTracker(4)));
        }

        [Test]
        public void Validate_TargetedAbilityNeedsALivingTarget()
        {
            CooldownTracker cooldowns = new CooldownTracker(4);

            Assert.AreEqual(CastError.NoTarget, Validate(strike, 1, Player(Vector2.zero), false, default, cooldowns));
            Assert.AreEqual(CastError.TargetDead, Validate(strike, 1, Player(Vector2.zero), true, Mob(Vector2.one, false), cooldowns));
        }

        [Test]
        public void Validate_PlayersCannotAttackPlayers()
        {
            Assert.AreEqual(CastError.InvalidTarget, Validate(strike, 1, Player(Vector2.zero), true, Player(Vector2.one), new CooldownTracker(4)));
        }

        [Test]
        public void Validate_RangeIsCheckedOnTheServerWithASmallTolerance()
        {
            CooldownTracker cooldowns = new CooldownTracker(4);

            Assert.AreEqual(CastError.None, Validate(strike, 1, Player(Vector2.zero), true, Mob(new Vector2(3.7f, 0f)), cooldowns));
            Assert.AreEqual(CastError.OutOfRange, Validate(strike, 1, Player(Vector2.zero), true, Mob(new Vector2(3.8f, 0f)), cooldowns));
            Assert.AreEqual(CastError.OutOfRange, Validate(bolt, 0, Player(Vector2.zero), true, Mob(new Vector2(40f, 0f)), cooldowns));
        }

        [Test]
        public void Validate_WallsBlockLineOfSight()
        {
            CooldownTracker cooldowns = new CooldownTracker(4);

            Assert.AreEqual(CastError.NoLineOfSight, Validate(bolt, 0, Player(new Vector2(0f, 2f)), true, Mob(new Vector2(0f, 10f)), cooldowns));
            Assert.AreEqual(CastError.None, Validate(bolt, 0, Player(new Vector2(6f, 2f)), true, Mob(new Vector2(6f, 10f)), cooldowns));
        }

        [Test]
        public void Validate_ManaCostIsEnforced()
        {
            Assert.AreEqual(CastError.NotEnoughMana, Validate(strike, 1, Player(Vector2.zero, 11f), true, Mob(Vector2.one), new CooldownTracker(4)));
        }

        [Test]
        public void Validate_SelfCenteredAbilityNeedsNoTarget()
        {
            Assert.AreEqual(CastError.None, Validate(nova, 2, Player(Vector2.zero), false, default, new CooldownTracker(4)));
        }

        [Test]
        public void Validate_CooldownRejectsEarlyRecast()
        {
            CooldownTracker cooldowns = new CooldownTracker(4);
            cooldowns.Start(1, 10d, strike.Cooldown, 1f);
            CombatantInfo caster = Player(Vector2.zero);
            CombatantInfo target = Mob(Vector2.one);

            Assert.AreEqual(CastError.OnCooldown, Validate(strike, 1, caster, true, target, cooldowns, 14.9d));
            Assert.AreEqual(CastError.None, Validate(strike, 1, caster, true, target, cooldowns, 15d));
        }

        [Test]
        public void Validate_GlobalCooldownBlocksOtherAbilitiesButNotAutoAttack()
        {
            CooldownTracker cooldowns = new CooldownTracker(4);
            cooldowns.Start(1, 10d, strike.Cooldown, 1f);
            CombatantInfo caster = Player(Vector2.zero);

            Assert.AreEqual(CastError.OnCooldown, Validate(nova, 2, caster, false, default, cooldowns, 10.5d));
            Assert.AreEqual(CastError.None, Validate(bolt, 0, caster, true, Mob(Vector2.one), cooldowns, 10.5d));
            Assert.AreEqual(CastError.None, Validate(nova, 2, caster, false, default, cooldowns, 11d));
        }

        [Test]
        public void Cooldowns_RemainingCountsDownAndIgnoresBadSlots()
        {
            CooldownTracker cooldowns = new CooldownTracker(4);
            cooldowns.Start(2, 100d, 8f, 0f);

            Assert.AreEqual(5f, cooldowns.Remaining(2, 103d, false), 0.0001f);
            Assert.AreEqual(0f, cooldowns.Remaining(2, 200d, false));
            Assert.IsFalse(cooldowns.IsReady(7, 0d, false));
            Assert.IsFalse(cooldowns.IsReady(-1, 0d, false));
        }

        [Test]
        public void Cooldowns_ResetClearsEverything()
        {
            CooldownTracker cooldowns = new CooldownTracker(4);
            cooldowns.Start(1, 0d, 30f, 1f);
            cooldowns.Reset();

            Assert.IsTrue(cooldowns.IsReady(1, 0d, true));
            Assert.IsTrue(cooldowns.IsReady(2, 0d, true));
        }

        [Test]
        public void Roll_StaysInsideTheAbilityRangeAndScalesWithLevel()
        {
            float low = CombatRules.RollAmount(10f, 20f, 1, new FixedRandomSource(0.5f), out bool critical);
            float high = CombatRules.RollAmount(10f, 20f, 6, new FixedRandomSource(0.5f), out _);

            Assert.IsFalse(critical);
            Assert.AreEqual(15f, low);
            Assert.AreEqual(21f, high);
        }

        [Test]
        public void Roll_CriticalHitsMultiplyDamage()
        {
            float amount = CombatRules.RollAmount(10f, 20f, 1, new FixedRandomSource(0.05f), out bool critical);

            Assert.IsTrue(critical);
            Assert.AreEqual(Mathf.Round(10.5f * CombatRules.CritMultiplier), amount);
        }

        [Test]
        public void Experience_RequirementGrowsWithLevel()
        {
            Assert.AreEqual(100, ExperienceCurve.RequiredFor(1));
            Assert.AreEqual(283, ExperienceCurve.RequiredFor(2));

            for (int level = 1; level < 20; level++)
            {
                Assert.Greater(ExperienceCurve.RequiredFor(level + 1), ExperienceCurve.RequiredFor(level));
            }
        }

        [Test]
        public void Experience_GainBelowTheThresholdOnlyAccumulates()
        {
            int level = 1;
            int experience = 0;

            Assert.AreEqual(0, ExperienceCurve.Apply(ref level, ref experience, 99, 20));
            Assert.AreEqual(1, level);
            Assert.AreEqual(99, experience);
        }

        [Test]
        public void Experience_LargeGainCanCrossSeveralLevelsAndKeepsTheRemainder()
        {
            int level = 1;
            int experience = 50;
            int gained = ExperienceCurve.Apply(ref level, ref experience, 400, 20);

            Assert.AreEqual(2, gained);
            Assert.AreEqual(3, level);
            Assert.AreEqual(450 - 100 - 283, experience);
        }

        [Test]
        public void Experience_StopsAtTheLevelCap()
        {
            int level = 19;
            int experience = 0;
            ExperienceCurve.Apply(ref level, ref experience, 1000000, 20);

            Assert.AreEqual(20, level);
            Assert.AreEqual(0, experience);
            Assert.AreEqual(0, ExperienceCurve.Apply(ref level, ref experience, 500, 20));
            Assert.AreEqual(0, experience);
        }

        [Test]
        public void Experience_NegativeGainIsIgnored()
        {
            int level = 3;
            int experience = 40;
            ExperienceCurve.Apply(ref level, ref experience, -500, 20);

            Assert.AreEqual(3, level);
            Assert.AreEqual(40, experience);
        }

        [Test]
        public void Experience_MobRewardScalesWithLevelDifference()
        {
            Assert.AreEqual(40, ExperienceCurve.MobReward(40, 3, 3));
            Assert.AreEqual(52, ExperienceCurve.MobReward(40, 5, 3));
            Assert.AreEqual(28, ExperienceCurve.MobReward(40, 1, 3));
            Assert.AreEqual(0, ExperienceCurve.MobReward(40, 1, 7));
            Assert.AreEqual(60, ExperienceCurve.MobReward(40, 15, 1));
        }

        [Test]
        public void Experience_PartyShareSplitsABonusPoolEvenly()
        {
            Assert.AreEqual(100, ExperienceCurve.PartyShare(100, 1, 0.1f));
            Assert.AreEqual(55, ExperienceCurve.PartyShare(100, 2, 0.1f));
            Assert.AreEqual(28, ExperienceCurve.PartyShare(100, 5, 0.1f));
            Assert.AreEqual(1, ExperienceCurve.PartyShare(1, 5, 0.1f));
        }

        #endregion
    }
}
