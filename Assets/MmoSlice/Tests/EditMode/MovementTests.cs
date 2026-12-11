using NUnit.Framework;
using UnityEngine;

namespace MmoSlice.Tests
{
    public sealed class MovementTests
    {
        #region Tests

        private const float Tick = 1f / 30f;

        private static MoveParameters Open(float speed = 6f)
        {
            return new MoveParameters(speed, 0.45f, Tick, null);
        }

        private static CollisionWorld World()
        {
            CollisionWorld world = new CollisionWorld(new Vector2(50f, 50f));
            world.AddCircle(new Vector2(10f, 0f), 2f, true);
            world.AddBox(new Vector2(0f, 10f), new Vector2(4f, 1f), true);
            world.AddCircle(new Vector2(-10f, 0f), 2f, false);
            return world;
        }

        [Test]
        public void Step_SameInputsProduceIdenticalStates()
        {
            MoveParameters parameters = new MoveParameters(6f, 0.45f, Tick, World());
            MoveState first = new MoveState(new Vector2(1f, 2f), 0f);
            MoveState second = first;
            System.Random random = new System.Random(11);

            for (uint tick = 1; tick <= 600; tick++)
            {
                Vector2 direction = new Vector2((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f);
                MoveInput input = MoveInput.Create(tick, direction);
                first = MovementSimulation.Step(first, input, parameters);
                second = MovementSimulation.Step(second, input, parameters);
            }

            Assert.AreEqual(first.Position.x, second.Position.x);
            Assert.AreEqual(first.Position.y, second.Position.y);
            Assert.AreEqual(first.Yaw, second.Yaw);
        }

        [Test]
        public void Step_MovesAtConfiguredSpeed()
        {
            MoveState state = new MoveState(Vector2.zero, 0f);

            for (uint tick = 1; tick <= 30; tick++)
            {
                state = MovementSimulation.Step(state, MoveInput.Create(tick, Vector2.up), Open());
            }

            Assert.AreEqual(6f, state.Position.y, 0.001f);
            Assert.AreEqual(0f, state.Position.x, 0.001f);
        }

        [Test]
        public void Step_DiagonalIsNotFasterThanStraight()
        {
            MoveState state = new MoveState(Vector2.zero, 0f);

            for (uint tick = 1; tick <= 30; tick++)
            {
                state = MovementSimulation.Step(state, MoveInput.Create(tick, new Vector2(1f, 1f)), Open());
            }

            Assert.LessOrEqual(state.Position.magnitude, 6.001f);
            Assert.Greater(state.Position.magnitude, 5.9f);
        }

        [Test]
        public void Step_OversizedDirectionIsClamped()
        {
            MoveState state = MovementSimulation.Step(new MoveState(Vector2.zero, 0f), new Vector2(50f, 0f), Open());

            Assert.AreEqual(6f * Tick, state.Position.x, 0.0001f);
        }

        [Test]
        public void Step_IdleInputKeepsPositionAndFacing()
        {
            MoveState start = new MoveState(new Vector2(3f, 4f), 135f);
            MoveState state = MovementSimulation.Step(start, MoveInput.Create(1, Vector2.zero), Open());

            Assert.AreEqual(start.Position, state.Position);
            Assert.AreEqual(135f, state.Yaw);
        }

        [Test]
        public void Step_FacesTheDirectionOfTravel()
        {
            MoveState state = MovementSimulation.Step(new MoveState(Vector2.zero, 0f), MoveInput.Create(1, Vector2.right), Open());

            Assert.AreEqual(90f, state.Yaw, 0.01f);
        }

        [Test]
        public void MoveInput_QuantizedDirectionNeverExceedsUnitLength()
        {
            MoveInput extreme = new MoveInput { Tick = 1, X = 127, Z = 127 };
            MoveInput negative = new MoveInput { Tick = 1, X = -128, Z = -128 };

            Assert.LessOrEqual(extreme.Direction.magnitude, 1.0001f);
            Assert.LessOrEqual(negative.Direction.magnitude, 1.0001f);
        }

        [Test]
        public void MoveInput_CreateKeepsDirectionWithinQuantizationError()
        {
            Vector2 wanted = new Vector2(0.6f, -0.8f);
            MoveInput input = MoveInput.Create(7, wanted);

            Assert.AreEqual(7u, input.Tick);
            Assert.AreEqual(wanted.x, input.Direction.x, 0.01f);
            Assert.AreEqual(wanted.y, input.Direction.y, 0.01f);
        }

        [Test]
        public void InputPacket_HoldsAtMostItsCapacityInOrder()
        {
            InputPacket packet = default;

            for (uint tick = 1; tick <= 6; tick++)
            {
                packet.Add(MoveInput.Create(tick, Vector2.up));
            }

            Assert.AreEqual(InputPacket.Capacity, packet.Count);
            Assert.AreEqual(1u, packet.Get(0).Tick);
            Assert.AreEqual(4u, packet.Get(3).Tick);
        }

        [Test]
        public void Collision_PushesOutOfCircle()
        {
            Vector2 resolved = World().Resolve(new Vector2(8.5f, 0f), 0.45f);

            Assert.AreEqual(2.45f, (resolved - new Vector2(10f, 0f)).magnitude, 0.001f);
        }

        [Test]
        public void Collision_PushesOutOfBox()
        {
            Vector2 resolved = World().Resolve(new Vector2(0f, 8.8f), 0.45f);

            Assert.AreEqual(8.55f, resolved.y, 0.001f);
            Assert.AreEqual(0f, resolved.x, 0.001f);
        }

        [Test]
        public void Collision_PointInsideBoxIsEjectedThroughNearestFace()
        {
            Vector2 resolved = World().Resolve(new Vector2(3.8f, 10f), 0.45f);

            Assert.AreEqual(4.45f, resolved.x, 0.001f);
        }

        [Test]
        public void Collision_KeepsCharactersInsideWorldBounds()
        {
            Vector2 resolved = World().Resolve(new Vector2(80f, -90f), 0.45f);

            Assert.AreEqual(49.55f, resolved.x, 0.001f);
            Assert.AreEqual(-49.55f, resolved.y, 0.001f);
        }

        [Test]
        public void Collision_WalkingIntoAWallSlidesAlongIt()
        {
            MoveParameters parameters = new MoveParameters(6f, 0.45f, Tick, World());
            MoveState state = new MoveState(new Vector2(-2f, 8.55f), 0f);

            for (uint tick = 1; tick <= 15; tick++)
            {
                state = MovementSimulation.Step(state, MoveInput.Create(tick, new Vector2(1f, 1f)), parameters);
            }

            Assert.AreEqual(8.55f, state.Position.y, 0.01f);
            Assert.Greater(state.Position.x, -0.2f);
        }

        [Test]
        public void Collision_NeverEndsATickInsideAnObstacle()
        {
            CollisionWorld world = World();
            MoveParameters parameters = new MoveParameters(6f, 0.45f, Tick, world);
            MoveState state = new MoveState(new Vector2(5f, 0f), 0f);

            for (uint tick = 1; tick <= 120; tick++)
            {
                state = MovementSimulation.Step(state, MoveInput.Create(tick, Vector2.right), parameters);
                Assert.IsFalse(world.IsBlocked(state.Position, 0.449f));
            }
        }

        [Test]
        public void LineOfSight_IsBlockedBySightBlockingCircle()
        {
            Assert.IsTrue(World().SegmentBlocked(new Vector2(5f, 0f), new Vector2(15f, 0f)));
        }

        [Test]
        public void LineOfSight_IsBlockedByBox()
        {
            Assert.IsTrue(World().SegmentBlocked(new Vector2(0f, 5f), new Vector2(0f, 15f)));
        }

        [Test]
        public void LineOfSight_IgnoresLowObstacles()
        {
            Assert.IsFalse(World().SegmentBlocked(new Vector2(-15f, 0f), new Vector2(-5f, 0f)));
        }

        [Test]
        public void LineOfSight_IsClearBesideObstacles()
        {
            Assert.IsFalse(World().SegmentBlocked(new Vector2(5f, 5f), new Vector2(15f, 5f)));
        }

        #endregion
    }
}
