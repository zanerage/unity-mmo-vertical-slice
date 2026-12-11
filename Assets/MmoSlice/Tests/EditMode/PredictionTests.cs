using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MmoSlice.Tests
{
    public sealed class PredictionTests
    {
        #region Tests

        private const float Tick = 1f / 30f;
        private const float Epsilon = 0.01f;

        private static readonly MoveParameters parameters = new MoveParameters(6f, 0.45f, Tick, BuildWorld());

        private static CollisionWorld BuildWorld()
        {
            CollisionWorld world = new CollisionWorld(new Vector2(50f, 50f));
            world.AddCircle(new Vector2(4f, 3f), 1.5f, true);
            return world;
        }

        private static MoveState Step(MoveState state, MoveInput input)
        {
            return MovementSimulation.Step(state, input, parameters);
        }

        private static ClientPredictor NewPredictor(int capacity = 64)
        {
            return new ClientPredictor(capacity, Epsilon, Step, new MoveState(Vector2.zero, 0f));
        }

        private static Vector2 Pattern(uint tick)
        {
            float angle = tick * 0.21f;
            return new Vector2(Mathf.Cos(angle), Mathf.Abs(Mathf.Sin(angle)));
        }

        [Test]
        public void Buffer_ReturnsStoredFrameForItsTick()
        {
            PredictionBuffer buffer = new PredictionBuffer(8);
            buffer.Store(new PredictedFrame { Tick = 5, State = new MoveState(new Vector2(1f, 2f), 0f) });

            Assert.IsTrue(buffer.TryGet(5, out PredictedFrame frame));
            Assert.AreEqual(new Vector2(1f, 2f), frame.State.Position);
        }

        [Test]
        public void Buffer_ForgetsTicksOverwrittenAfterWrapping()
        {
            PredictionBuffer buffer = new PredictionBuffer(8);
            buffer.Store(new PredictedFrame { Tick = 3 });
            buffer.Store(new PredictedFrame { Tick = 11 });

            Assert.IsFalse(buffer.TryGet(3, out _));
            Assert.IsTrue(buffer.TryGet(11, out _));
        }

        [Test]
        public void Buffer_ReportsMissingTicks()
        {
            PredictionBuffer buffer = new PredictionBuffer(8);

            Assert.IsFalse(buffer.TryGet(0, out _));
            Assert.IsFalse(buffer.TryGet(4, out _));
        }

        [Test]
        public void Predict_AdvancesTickAndAppliesTheInputImmediately()
        {
            ClientPredictor predictor = NewPredictor();
            MoveInput input = predictor.Predict(Vector2.up);

            Assert.AreEqual(1u, input.Tick);
            Assert.AreEqual(2u, predictor.NextTick);
            Assert.AreEqual(6f * Tick, predictor.State.Position.y, 0.0001f);
        }

        [Test]
        public void CollectNewest_ReturnsLatestInputsOldestFirst()
        {
            ClientPredictor predictor = NewPredictor();

            for (int i = 0; i < 10; i++)
            {
                predictor.Predict(Vector2.up);
            }

            InputPacket packet = default;
            predictor.CollectNewest(3, ref packet);

            Assert.AreEqual(3, packet.Count);
            Assert.AreEqual(8u, packet.Get(0).Tick);
            Assert.AreEqual(10u, packet.Get(2).Tick);
        }

        [Test]
        public void CollectNewest_SendsOnlyWhatExistsOnTheFirstTick()
        {
            ClientPredictor predictor = NewPredictor();
            predictor.Predict(Vector2.up);
            InputPacket packet = default;
            predictor.CollectNewest(3, ref packet);

            Assert.AreEqual(1, packet.Count);
            Assert.AreEqual(1u, packet.Get(0).Tick);
        }

        [Test]
        public void Reconcile_AgreeingServerStateChangesNothing()
        {
            ClientPredictor predictor = NewPredictor();
            MoveState server = new MoveState(Vector2.zero, 0f);
            MoveState atTen = default;

            for (uint tick = 1; tick <= 20; tick++)
            {
                MoveInput input = predictor.Predict(Pattern(tick));
                server = tick <= 10 ? Step(server, input) : server;

                if (tick == 10)
                {
                    atTen = server;
                }
            }

            MoveState before = predictor.State;

            Assert.IsFalse(predictor.Reconcile(10, atTen));
            Assert.AreEqual(before.Position, predictor.State.Position);
            Assert.AreEqual(0, predictor.Reconciliations);
        }

        [Test]
        public void Reconcile_CorrectsInjectedErrorAndReplaysUnacknowledgedInputs()
        {
            ClientPredictor predictor = NewPredictor();
            List<MoveInput> inputs = new List<MoveInput>();

            for (uint tick = 1; tick <= 20; tick++)
            {
                inputs.Add(predictor.Predict(Pattern(tick)));
            }

            MoveState authoritative = new MoveState(new Vector2(-2f, 1f), 0f);
            MoveState expected = authoritative;

            for (int i = 10; i < 20; i++)
            {
                expected = Step(expected, inputs[i]);
            }

            Assert.IsTrue(predictor.Reconcile(10, authoritative));
            Assert.AreEqual(expected.Position.x, predictor.State.Position.x, 0.0001f);
            Assert.AreEqual(expected.Position.y, predictor.State.Position.y, 0.0001f);
            Assert.AreEqual(1, predictor.Reconciliations);
            Assert.Greater(predictor.LastCorrection, 0.5f);
        }

        [Test]
        public void Reconcile_SecondAckAfterCorrectionNeedsNoFurtherCorrection()
        {
            ClientPredictor predictor = NewPredictor();
            List<MoveInput> inputs = new List<MoveInput>();

            for (uint tick = 1; tick <= 20; tick++)
            {
                inputs.Add(predictor.Predict(Pattern(tick)));
            }

            MoveState authoritative = new MoveState(new Vector2(-2f, 1f), 0f);
            predictor.Reconcile(10, authoritative);

            MoveState serverAtFifteen = authoritative;

            for (int i = 10; i < 15; i++)
            {
                serverAtFifteen = Step(serverAtFifteen, inputs[i]);
            }

            Assert.IsFalse(predictor.Reconcile(15, serverAtFifteen));
            Assert.AreEqual(1, predictor.Reconciliations);
        }

        [Test]
        public void Reconcile_IgnoresAcksOlderThanTheLatest()
        {
            ClientPredictor predictor = NewPredictor();
            List<MoveState> serverStates = new List<MoveState>();
            MoveState server = new MoveState(Vector2.zero, 0f);

            for (uint tick = 1; tick <= 20; tick++)
            {
                server = Step(server, predictor.Predict(Pattern(tick)));
                serverStates.Add(server);
            }

            predictor.Reconcile(15, serverStates[14]);
            MoveState before = predictor.State;

            Assert.IsFalse(predictor.Reconcile(9, new MoveState(new Vector2(30f, 30f), 0f)));
            Assert.AreEqual(before.Position, predictor.State.Position);
            Assert.AreEqual(15u, predictor.LastAckedTick);
        }

        [Test]
        public void Reconcile_ServerTeleportWithoutNewInputsIsApplied()
        {
            ClientPredictor predictor = NewPredictor();
            MoveState server = new MoveState(Vector2.zero, 0f);

            for (uint tick = 1; tick <= 5; tick++)
            {
                server = Step(server, predictor.Predict(Vector2.up));
            }

            predictor.Reconcile(5, server);
            MoveState teleported = new MoveState(new Vector2(20f, 20f), 0f);

            Assert.IsTrue(predictor.Reconcile(5, teleported));
            Assert.AreEqual(teleported.Position, predictor.State.Position);
        }

        [Test]
        public void Reconcile_AckOlderThanTheBufferSnapsToServerAndReplaysWhatIsLeft()
        {
            ClientPredictor predictor = NewPredictor(8);
            List<MoveInput> inputs = new List<MoveInput>();

            for (uint tick = 1; tick <= 20; tick++)
            {
                inputs.Add(predictor.Predict(Vector2.right));
            }

            MoveState authoritative = new MoveState(new Vector2(-5f, -5f), 0f);
            MoveState expected = authoritative;

            for (int i = 12; i < 20; i++)
            {
                expected = Step(expected, inputs[i]);
            }

            Assert.IsTrue(predictor.Reconcile(2, authoritative));
            Assert.AreEqual(expected.Position.x, predictor.State.Position.x, 0.0001f);
            Assert.AreEqual(expected.Position.y, predictor.State.Position.y, 0.0001f);
        }

        [Test]
        public void Loop_DelayedHonestServerNeverCausesACorrection()
        {
            ClientPredictor predictor = NewPredictor();
            Queue<MoveInput> inFlight = new Queue<MoveInput>();
            MoveState server = new MoveState(Vector2.zero, 0f);
            const int delayTicks = 6;

            for (uint tick = 1; tick <= 300; tick++)
            {
                inFlight.Enqueue(predictor.Predict(Pattern(tick)));

                if (inFlight.Count > delayTicks)
                {
                    MoveInput arrived = inFlight.Dequeue();
                    server = Step(server, arrived);
                    predictor.Reconcile(arrived.Tick, server);
                }
            }

            Assert.AreEqual(0, predictor.Reconciliations);
            Assert.AreEqual(delayTicks, predictor.PendingInputs);
        }

        [Test]
        public void Loop_ServerDroppingInputsPullsTheClientBackToTheServerPath()
        {
            ClientPredictor predictor = NewPredictor();
            MoveState server = new MoveState(Vector2.zero, 0f);

            for (uint tick = 1; tick <= 60; tick++)
            {
                MoveInput input = predictor.Predict(Vector2.up);
                bool dropped = tick > 20 && tick <= 30;

                if (!dropped)
                {
                    server = Step(server, input);
                }

                predictor.Reconcile(tick, server);
            }

            Assert.Greater(predictor.Reconciliations, 0);
            Assert.AreEqual(server.Position.x, predictor.State.Position.x, 0.0001f);
            Assert.AreEqual(server.Position.y, predictor.State.Position.y, 0.0001f);
            Assert.AreEqual(50f * 6f * Tick, server.Position.y, 0.001f);
        }

        [Test]
        public void SentTime_IsRememberedPerTickForLatencyMeasurement()
        {
            ClientPredictor predictor = NewPredictor();
            predictor.Predict(Vector2.up, 1.5d);
            predictor.Predict(Vector2.up, 1.6d);

            Assert.IsTrue(predictor.TryGetSentTime(2, out double sentAt));
            Assert.AreEqual(1.6d, sentAt, 0.0001d);
            Assert.IsFalse(predictor.TryGetSentTime(9, out _));
        }

        #endregion
    }
}
