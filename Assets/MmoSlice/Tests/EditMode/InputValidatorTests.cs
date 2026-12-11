using NUnit.Framework;
using UnityEngine;

namespace MmoSlice.Tests
{
    public sealed class InputValidatorTests
    {
        #region Tests

        private const float Tick = 1f / 30f;
        private const float Speed = 6f;
        private const int Burst = 8;

        private static readonly MoveParameters parameters = new MoveParameters(Speed, 0.45f, Tick, null);

        private static float RunServer(int serverTicks, int inputsPerTick, out InputValidator validator)
        {
            validator = new InputValidator(Burst, 300);
            MoveState state = new MoveState(Vector2.zero, 0f);
            uint clientTick = 0;

            for (int tick = 0; tick < serverTicks; tick++)
            {
                validator.OnServerTick();

                for (int i = 0; i < inputsPerTick; i++)
                {
                    MoveInput input = MoveInput.Create(++clientTick, Vector2.up);

                    if (validator.Validate(input) == InputVerdict.Accepted)
                    {
                        state = MovementSimulation.Step(state, input, parameters);
                    }
                }
            }

            return state.Position.y;
        }

        [Test]
        public void HonestClient_EveryInputIsAccepted()
        {
            float distance = RunServer(300, 1, out InputValidator validator);

            Assert.AreEqual(300, validator.Accepted);
            Assert.AreEqual(0, validator.RejectedForRate);
            Assert.AreEqual(300 * Speed * Tick, distance, 0.01f);
        }

        [Test]
        public void SpeedHack_TripleInputRateTravelsNoFurtherThanTheBurstAllows()
        {
            float honest = RunServer(90, 1, out _);
            float cheating = RunServer(90, 3, out InputValidator validator);
            float allowed = honest + Burst * Speed * Tick;

            Assert.LessOrEqual(cheating, allowed + 0.001f);
            Assert.Greater(validator.RejectedForRate, 150);
        }

        [Test]
        public void SpeedHack_FloodInASingleTickIsCappedAtTheBurst()
        {
            InputValidator validator = new InputValidator(Burst, 300);
            int accepted = 0;

            for (uint tick = 1; tick <= 100; tick++)
            {
                if (validator.Validate(MoveInput.Create(tick, Vector2.up)) == InputVerdict.Accepted)
                {
                    accepted++;
                }
            }

            Assert.AreEqual(Burst, accepted);
        }

        [Test]
        public void Stall_QueuedInputsUpToTheBurstAreAcceptedTogether()
        {
            InputValidator validator = new InputValidator(Burst, 300);
            uint clientTick = 0;

            for (int i = 0; i < Burst; i++)
            {
                validator.Validate(MoveInput.Create(++clientTick, Vector2.up));
            }

            for (int i = 0; i < 5; i++)
            {
                validator.OnServerTick();
            }

            int accepted = 0;

            for (int i = 0; i < 7; i++)
            {
                if (validator.Validate(MoveInput.Create(++clientTick, Vector2.up)) == InputVerdict.Accepted)
                {
                    accepted++;
                }
            }

            Assert.AreEqual(5, accepted);
        }

        [Test]
        public void Budget_NeverGrowsPastTheBurst()
        {
            InputValidator validator = new InputValidator(Burst, 300);

            for (int i = 0; i < 1000; i++)
            {
                validator.OnServerTick();
            }

            Assert.AreEqual(Burst, validator.Budget);
        }

        [Test]
        public void Replay_DuplicateAndOlderTicksAreIgnored()
        {
            InputValidator validator = new InputValidator(Burst, 300);

            Assert.AreEqual(InputVerdict.Accepted, validator.Validate(MoveInput.Create(5, Vector2.up)));
            Assert.AreEqual(InputVerdict.Stale, validator.Validate(MoveInput.Create(5, Vector2.up)));
            Assert.AreEqual(InputVerdict.Stale, validator.Validate(MoveInput.Create(3, Vector2.up)));
            Assert.AreEqual(1, validator.Accepted);
            Assert.AreEqual(5u, validator.LastAcceptedTick);
        }

        [Test]
        public void TickJump_FarFutureTicksAreRejected()
        {
            InputValidator validator = new InputValidator(Burst, 300);
            validator.Validate(MoveInput.Create(1, Vector2.up));

            Assert.AreEqual(InputVerdict.TooFarAhead, validator.Validate(MoveInput.Create(5000, Vector2.up)));
            Assert.AreEqual(1u, validator.LastAcceptedTick);
            Assert.AreEqual(InputVerdict.Accepted, validator.Validate(MoveInput.Create(2, Vector2.up)));
        }

        [Test]
        public void RateRejectedInputs_StillAdvanceTheAckSoTheClientIsCorrected()
        {
            InputValidator validator = new InputValidator(1, 300);
            validator.Validate(MoveInput.Create(1, Vector2.up));

            Assert.AreEqual(InputVerdict.RateExceeded, validator.Validate(MoveInput.Create(2, Vector2.up)));
            Assert.AreEqual(2u, validator.LastAcceptedTick);
        }

        [Test]
        public void TeleportAttempt_OneInputCanNeverMoveFurtherThanOneTickOfSpeed()
        {
            MoveInput forged = new MoveInput { Tick = 1, X = 127, Z = 127 };
            MoveState state = MovementSimulation.Step(new MoveState(Vector2.zero, 0f), forged, parameters);

            Assert.LessOrEqual(state.Position.magnitude, Speed * Tick + 0.0001f);
        }

        #endregion
    }
}
