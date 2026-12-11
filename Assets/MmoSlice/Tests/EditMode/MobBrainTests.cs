using NUnit.Framework;
using UnityEngine;

namespace MmoSlice.Tests
{
    public sealed class MobBrainTests
    {
        #region Tests

        private const float Delta = 1f / 30f;

        private static readonly Vector2 home = new Vector2(10f, 10f);

        private static MobBrain NewBrain(float wanderRadius = 0f)
        {
            return new MobBrain(home, 2f, 20f, 1.5f, wanderRadius, new FixedRandomSource(0.5f));
        }

        private static MobSenses Senses(Vector2 position, Vector2? target = null, bool targetAlive = true, bool alive = true)
        {
            return new MobSenses
            {
                Position = position,
                HasTarget = target.HasValue,
                TargetPosition = target ?? Vector2.zero,
                TargetAlive = targetAlive,
                Alive = alive
            };
        }

        [Test]
        public void Idle_WithoutATargetStaysPut()
        {
            MobBrain brain = NewBrain();
            MobDecision decision = brain.Tick(Senses(home), Delta);

            Assert.AreEqual(MobState.Idle, brain.State);
            Assert.AreEqual(Vector2.zero, decision.Move);
            Assert.IsFalse(decision.Attack);
        }

        [Test]
        public void Idle_WandersInsideItsRadiusAfterAPause()
        {
            MobBrain brain = NewBrain(4f);
            Vector2 position = home;
            bool moved = false;

            for (int i = 0; i < 600; i++)
            {
                MobDecision decision = brain.Tick(Senses(position), Delta);
                position += decision.Move * 5f * Delta;
                moved |= decision.Move != Vector2.zero;
                Assert.LessOrEqual((position - home).magnitude, 4.5f);
            }

            Assert.IsTrue(moved);
        }

        [Test]
        public void Chase_MovesStraightTowardADistantTarget()
        {
            MobBrain brain = NewBrain();
            MobDecision decision = brain.Tick(Senses(home, home + new Vector2(6f, 0f)), Delta);

            Assert.AreEqual(MobState.Chasing, brain.State);
            Assert.AreEqual(1f, decision.Move.x, 0.0001f);
            Assert.IsFalse(decision.Attack);
        }

        [Test]
        public void Attack_SwingsImmediatelyInRangeThenWaitsForTheInterval()
        {
            MobBrain brain = NewBrain();
            MobSenses senses = Senses(home, home + new Vector2(1.5f, 0f));
            int attacks = 0;

            for (int i = 0; i < 90; i++)
            {
                MobDecision decision = brain.Tick(senses, Delta);
                Assert.AreEqual(Vector2.zero, decision.Move);

                if (decision.Attack)
                {
                    attacks++;
                }
            }

            Assert.AreEqual(MobState.Attacking, brain.State);
            Assert.AreEqual(2, attacks);
        }

        [Test]
        public void Leash_TargetDraggedTooFarMakesTheMobGiveUpAndHealOnTheWayHome()
        {
            MobBrain brain = NewBrain();
            Vector2 far = home + new Vector2(21f, 0f);
            MobDecision first = brain.Tick(Senses(far, far + new Vector2(5f, 0f)), Delta);
            MobDecision second = brain.Tick(Senses(far, far + new Vector2(5f, 0f)), Delta);

            Assert.AreEqual(MobState.Returning, brain.State);
            Assert.IsTrue(first.DropTarget);
            Assert.IsTrue(second.Heal);
            Assert.Less(second.Move.x, -0.99f);
        }

        [Test]
        public void Return_ReachingHomeGoesBackToIdle()
        {
            MobBrain brain = NewBrain();
            Vector2 far = home + new Vector2(21f, 0f);
            brain.Tick(Senses(far, far), Delta);
            brain.Tick(Senses(home + new Vector2(0.3f, 0f)), Delta);

            Assert.AreEqual(MobState.Idle, brain.State);
        }

        [Test]
        public void Return_IgnoresNewTargetsUntilHome()
        {
            MobBrain brain = NewBrain();
            Vector2 far = home + new Vector2(21f, 0f);
            brain.Tick(Senses(far, far), Delta);
            Vector2 midway = home + new Vector2(8f, 0f);
            MobDecision decision = brain.Tick(Senses(midway, midway + new Vector2(1f, 0f)), Delta);

            Assert.AreEqual(MobState.Returning, brain.State);
            Assert.IsTrue(decision.DropTarget);
            Assert.IsFalse(decision.Attack);
        }

        [Test]
        public void TargetDeath_DropsTheTargetAndWalksHome()
        {
            MobBrain brain = NewBrain();
            Vector2 position = home + new Vector2(5f, 0f);
            brain.Tick(Senses(position, position + new Vector2(1f, 0f)), Delta);
            MobDecision decision = brain.Tick(Senses(position, position + new Vector2(1f, 0f), false), Delta);

            Assert.IsTrue(decision.DropTarget);
            Assert.AreEqual(MobState.Returning, brain.State);
        }

        [Test]
        public void Death_StopsEverythingAndRecoversOnRespawn()
        {
            MobBrain brain = NewBrain();
            MobDecision dead = brain.Tick(Senses(home, home + Vector2.one, true, false), Delta);

            Assert.AreEqual(MobState.Dead, brain.State);
            Assert.IsTrue(dead.DropTarget);
            Assert.IsFalse(dead.Attack);

            brain.Tick(Senses(home), Delta);
            Assert.AreEqual(MobState.Idle, brain.State);
        }

        #endregion
    }
}
