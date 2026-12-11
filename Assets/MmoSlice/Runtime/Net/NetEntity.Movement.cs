using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MmoSlice
{
    public sealed partial class NetEntity
    {
        #region State

        private struct StateMessage
        {
            public uint ServerTick;
            public uint AckTick;
            public Vector2 Position;
            public float Yaw;
        }

        private const int MaxQueuedInputs = 32;
        private const float TurnSpeed = 720f;

        private static readonly InterpolationClock clientClock = new InterpolationClock();
        private static readonly IRandomSource linkRandom = new SeededRandomSource();
        private static readonly List<InputPacket> packetScratch = new List<InputPacket>();
        private static readonly List<StateMessage> stateScratch = new List<StateMessage>();

        private MoveParameters parameters;
        private MoveState currentState;
        private MoveState previousState;
        private MoveState authoritativeState;
        private ClientPredictor predictor;
        private SnapshotBuffer snapshots;
        private InputValidator validator;
        private Queue<MoveInput> inputQueue;
        private LinkConditioner<InputPacket> outgoing;
        private LinkConditioner<StateMessage> incoming;
        private Vector2 serverDirection;
        private Vector2 visualOffset;
        private Vector2 lastBroadcastPosition;
        private uint lastBroadcastTick;
        private uint lastQueuedTick;
        private uint lastStateTick;
        private uint hostTick;
        private float visualYaw;
        private float faceYaw;
        private float faceUntil;

        #endregion

        #region Properties

        public static InterpolationClock ClientClock => clientClock;

        public IMoveInputSource InputSource { get; set; }
        public bool IsPredicted => predictor != null;
        public Vector2 AuthoritativePosition => authoritativeState.Position;
        public InputValidator Validator => validator;
        public int Reconciliations => predictor != null ? predictor.Reconciliations : 0;

        public Vector2 Position
        {
            get
            {
                if (IsServer || predictor != null)
                {
                    return currentState.Position;
                }

                return MoveState.ToPlanar(transform.position);
            }
        }

        #endregion

        #region Public API

        public void FaceToward(Vector2 point, float seconds = 0.5f)
        {
            Vector2 direction = point - Position;

            if (direction.sqrMagnitude < 0.01f)
            {
                return;
            }

            faceYaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
            faceUntil = Time.time + seconds;
        }

        internal void ServerSetDirection(Vector2 direction)
        {
            serverDirection = direction;
        }

        internal void ServerTeleport(Vector2 position)
        {
            currentState.Position = position;
            previousState = currentState;
            lastBroadcastPosition = position + new Vector2(1000f, 1000f);
            transform.position = currentState.ToWorld();
        }

        internal void ServerTick()
        {
            previousState = currentState;

            if (IsPlayer)
            {
                validator.OnServerTick();

                if (IsOwner)
                {
                    Vector2 direction = InputSource != null && IsAlive ? InputSource.ReadMove() : Vector2.zero;
                    currentState = MovementSimulation.Step(currentState, MoveInput.Create(++hostTick, direction), parameters);
                }
                else
                {
                    while (inputQueue.Count > 0)
                    {
                        MoveInput input = inputQueue.Dequeue();

                        if (validator.Validate(input) == InputVerdict.Accepted && IsAlive)
                        {
                            currentState = MovementSimulation.Step(currentState, input, parameters);
                        }
                    }
                }
            }
            else if (IsAlive && serverDirection.sqrMagnitude > 0.0001f)
            {
                currentState = MovementSimulation.Step(currentState, serverDirection, parameters);
            }

            if (!IsClient)
            {
                transform.SetPositionAndRotation(currentState.ToWorld(), Quaternion.Euler(0f, currentState.Yaw, 0f));
            }
        }

        internal void ServerSendSnapshot(uint tick)
        {
            NetSettings settings = Settings;
            bool moved = (currentState.Position - lastBroadcastPosition).sqrMagnitude > 0.000001f;
            bool keepAlive = tick - lastBroadcastTick >= (uint)settings.IdleKeepAliveTicks;
            uint ack = validator != null ? validator.LastAcceptedTick : 0;

            if (moved || keepAlive)
            {
                lastBroadcastPosition = currentState.Position;
                lastBroadcastTick = tick;
                StateRpc(tick, ack, currentState.Position, currentState.Yaw, RpcTarget.NotServer);
                return;
            }

            if (IsPlayer && !IsOwnedByServer)
            {
                StateRpc(tick, ack, currentState.Position, currentState.Yaw, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
            }
        }

        #endregion

        #region Private Methods

        private void InitializeMovement()
        {
            NetSettings settings = Settings;
            float speed = IsPlayer ? Class.MoveSpeed : Mob.MoveSpeed;
            parameters = new MoveParameters(speed, settings.EntityRadius, settings.TickDelta, database.Zone.Collision);
            currentState = new MoveState(MoveState.ToPlanar(transform.position), transform.eulerAngles.y);
            previousState = currentState;
            authoritativeState = currentState;
            visualYaw = currentState.Yaw;
            visualOffset = Vector2.zero;
            lastBroadcastPosition = currentState.Position + new Vector2(1000f, 1000f);
            predictor = null;
            snapshots = null;
            validator = null;
            inputQueue = null;

            if (IsServer)
            {
                validator = new InputValidator(settings.MaxInputBurst, settings.MaxInputTickGap);
                inputQueue = new Queue<MoveInput>(MaxQueuedInputs);
                return;
            }

            if (IsOwner)
            {
                predictor = new ClientPredictor(settings.PredictionBufferSize, settings.ReconcileEpsilon, StepPredicted, currentState);
                return;
            }

            snapshots = new SnapshotBuffer(32, settings.SnapshotInterval, settings.MaxExtrapolation, settings.SnapDistance);
        }

        private MoveState StepPredicted(MoveState state, MoveInput input)
        {
            return IsDead ? state : MovementSimulation.Step(state, input, parameters);
        }

        private void PredictTick()
        {
            Vector2 direction = InputSource != null && IsAlive ? InputSource.ReadMove() : Vector2.zero;
            double now = Time.timeAsDouble;

            previousState = predictor.State;
            predictor.Predict(direction, now);
            currentState = predictor.State;

            InputPacket packet = default;
            predictor.CollectNewest(Settings.InputRedundancy, ref packet);

            if (LinkSimulation.Active)
            {
                outgoing ??= new LinkConditioner<InputPacket>(linkRandom);
                outgoing.Send(packet, now, LinkSimulation.LatencyMs, LinkSimulation.JitterMs, LinkSimulation.LossPercent);
            }
            else
            {
                SubmitInputsRpc(packet);
            }

            NetStats.InputsSent++;
            NetStats.PendingInputs = predictor.PendingInputs;
        }

        private void UpdateLink()
        {
            double now = Time.timeAsDouble;

            if (outgoing != null && outgoing.Queued > 0)
            {
                packetScratch.Clear();
                outgoing.Receive(now, packetScratch);

                for (int i = 0; i < packetScratch.Count; i++)
                {
                    SubmitInputsRpc(packetScratch[i]);
                }
            }

            if (incoming != null && incoming.Queued > 0)
            {
                stateScratch.Clear();
                incoming.Receive(now, stateScratch);

                for (int i = 0; i < stateScratch.Count; i++)
                {
                    ApplyState(stateScratch[i]);
                }
            }
        }

        private void UpdateVisualTransform()
        {
            if (IsServer && !IsClient)
            {
                return;
            }

            Vector2 position;
            float yaw;

            if (IsServer || predictor != null)
            {
                float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
                position = Vector2.Lerp(previousState.Position, currentState.Position, alpha) + visualOffset;
                yaw = currentState.Yaw;

                if (visualOffset.sqrMagnitude > 0.0000001f)
                {
                    visualOffset *= Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, Settings.CorrectionSmoothing));
                }
            }
            else if (!snapshots.Sample(clientClock.RenderTime(Time.timeAsDouble, Settings.InterpolationDelay), out position, out yaw))
            {
                return;
            }

            if (Time.time < faceUntil)
            {
                yaw = faceYaw;
            }

            visualYaw = Mathf.MoveTowardsAngle(visualYaw, yaw, TurnSpeed * Time.deltaTime);
            transform.SetPositionAndRotation(new Vector3(position.x, 0f, position.y), Quaternion.Euler(0f, visualYaw, 0f));
        }

        private void ApplyState(StateMessage message)
        {
            NetSettings settings = Settings;
            double now = Time.timeAsDouble;
            double serverTime = message.ServerTick * (double)settings.TickDelta;

            NetStats.SnapshotsReceived++;

            if (message.ServerTick > NetStats.ServerTick)
            {
                NetStats.ServerTick = message.ServerTick;
            }

            clientClock.OnSnapshot(serverTime, now);

            if (predictor == null)
            {
                snapshots?.Add(serverTime, message.Position, message.Yaw);
                return;
            }

            if (message.ServerTick <= lastStateTick)
            {
                return;
            }

            lastStateTick = message.ServerTick;
            authoritativeState = new MoveState(message.Position, message.Yaw);

            if (predictor.TryGetSentTime(message.AckTick, out double sentAt))
            {
                float sample = (float)((now - sentAt) * 1000d);
                NetStats.AckDelayMs = NetStats.AckDelayMs <= 0f ? sample : Mathf.Lerp(NetStats.AckDelayMs, sample, 0.1f);
            }

            Vector2 before = predictor.State.Position;

            if (!predictor.Reconcile(message.AckTick, authoritativeState))
            {
                return;
            }

            Vector2 delta = predictor.State.Position - before;
            currentState = predictor.State;
            previousState.Position += delta;
            visualOffset = delta.magnitude > settings.SnapDistance ? Vector2.zero : visualOffset - delta;
            NetStats.Reconciliations++;
            NetStats.LastCorrection = delta.magnitude;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        private void SubmitInputsRpc(InputPacket packet)
        {
            if (inputQueue == null)
            {
                return;
            }

            int count = Mathf.Min(packet.Count, InputPacket.Capacity);

            for (int i = 0; i < count; i++)
            {
                MoveInput input = packet.Get(i);

                if (input.Tick <= lastQueuedTick || inputQueue.Count >= MaxQueuedInputs)
                {
                    continue;
                }

                lastQueuedTick = input.Tick;
                inputQueue.Enqueue(input);
            }
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        private void StateRpc(uint serverTick, uint ackTick, Vector2 position, float yaw, RpcParams rpcParams)
        {
            StateMessage message = new StateMessage { ServerTick = serverTick, AckTick = ackTick, Position = position, Yaw = yaw };

            if (LinkSimulation.Active)
            {
                incoming ??= new LinkConditioner<StateMessage>(linkRandom);
                incoming.Send(message, Time.timeAsDouble, LinkSimulation.LatencyMs, LinkSimulation.JitterMs, LinkSimulation.LossPercent);
                return;
            }

            ApplyState(message);
        }

        #endregion
    }
}
