using UnityEngine;

namespace MmoSlice
{
    public enum MobState : byte
    {
        Idle,
        Chasing,
        Attacking,
        Returning,
        Dead
    }

    public struct MobSenses
    {
        public Vector2 Position;
        public bool HasTarget;
        public Vector2 TargetPosition;
        public bool TargetAlive;
        public bool Alive;
    }

    public struct MobDecision
    {
        public Vector2 Move;
        public bool Attack;
        public bool DropTarget;
        public bool Heal;
    }

    public sealed class MobBrain
    {
        #region State

        private readonly Vector2 home;
        private readonly float attackRange;
        private readonly float leashRadius;
        private readonly float attackInterval;
        private readonly float wanderRadius;
        private readonly IRandomSource random;
        private float attackTimer;
        private float wanderTimer;
        private Vector2 wanderGoal;
        private bool hasWanderGoal;

        #endregion

        #region Properties

        public MobState State { get; private set; } = MobState.Idle;
        public Vector2 Home => home;

        #endregion

        #region Public API

        public MobBrain(Vector2 home, float attackRange, float leashRadius, float attackInterval, float wanderRadius, IRandomSource random)
        {
            this.home = home;
            this.attackRange = attackRange;
            this.leashRadius = leashRadius;
            this.attackInterval = attackInterval;
            this.wanderRadius = wanderRadius;
            this.random = random;
            wanderTimer = random.Range(1f, 5f);
        }

        public MobDecision Tick(in MobSenses senses, float deltaTime)
        {
            MobDecision decision = default;
            attackTimer = Mathf.Max(0f, attackTimer - deltaTime);

            if (!senses.Alive)
            {
                State = MobState.Dead;
                decision.DropTarget = true;
                return decision;
            }

            if (State == MobState.Dead)
            {
                State = MobState.Idle;
            }

            if (State == MobState.Returning)
            {
                decision.DropTarget = true;
                decision.Heal = true;

                if ((home - senses.Position).magnitude <= 0.6f)
                {
                    State = MobState.Idle;
                    return decision;
                }

                decision.Move = (home - senses.Position).normalized;
                return decision;
            }

            if (!senses.HasTarget || !senses.TargetAlive)
            {
                decision.DropTarget = senses.HasTarget;

                if (State == MobState.Chasing || State == MobState.Attacking)
                {
                    State = MobState.Returning;
                    return decision;
                }

                State = MobState.Idle;
                decision.Move = Wander(senses.Position, deltaTime);
                return decision;
            }

            if ((senses.Position - home).magnitude > leashRadius)
            {
                State = MobState.Returning;
                decision.DropTarget = true;
                return decision;
            }

            float distance = (senses.TargetPosition - senses.Position).magnitude;

            if (distance > attackRange)
            {
                State = MobState.Chasing;
                decision.Move = (senses.TargetPosition - senses.Position) / distance;
                return decision;
            }

            State = MobState.Attacking;

            if (attackTimer <= 0f)
            {
                attackTimer = attackInterval;
                decision.Attack = true;
            }

            return decision;
        }

        #endregion

        #region Private Methods

        private Vector2 Wander(Vector2 position, float deltaTime)
        {
            if (wanderRadius <= 0f)
            {
                return Vector2.zero;
            }

            if (hasWanderGoal)
            {
                Vector2 toGoal = wanderGoal - position;

                if (toGoal.magnitude <= 0.4f)
                {
                    hasWanderGoal = false;
                    wanderTimer = random.Range(2f, 6f);
                    return Vector2.zero;
                }

                return toGoal.normalized * 0.4f;
            }

            wanderTimer -= deltaTime;

            if (wanderTimer <= 0f)
            {
                float angle = random.Range(0f, Mathf.PI * 2f);
                wanderGoal = home + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * random.Range(0.5f, wanderRadius);
                hasWanderGoal = true;
            }

            return Vector2.zero;
        }

        #endregion
    }
}
