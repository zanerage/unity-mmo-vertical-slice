using UnityEngine;

namespace MmoSlice
{
    public readonly struct MoveParameters
    {
        #region State

        public readonly float Speed;
        public readonly float Radius;
        public readonly float DeltaTime;
        public readonly CollisionWorld World;

        #endregion

        #region Public API

        public MoveParameters(float speed, float radius, float deltaTime, CollisionWorld world)
        {
            Speed = speed;
            Radius = radius;
            DeltaTime = deltaTime;
            World = world;
        }

        public MoveParameters WithSpeed(float speed)
        {
            return new MoveParameters(speed, Radius, DeltaTime, World);
        }

        #endregion
    }

    public static class MovementSimulation
    {
        #region Public API

        public static MoveState Step(MoveState state, MoveInput input, in MoveParameters parameters)
        {
            return Step(state, input.Direction, parameters);
        }

        public static MoveState Step(MoveState state, Vector2 direction, in MoveParameters parameters)
        {
            float sqrMagnitude = direction.sqrMagnitude;

            if (sqrMagnitude > 1f)
            {
                direction /= Mathf.Sqrt(sqrMagnitude);
                sqrMagnitude = 1f;
            }

            if (sqrMagnitude < 0.0001f)
            {
                return state;
            }

            Vector2 position = state.Position + direction * (parameters.Speed * parameters.DeltaTime);

            if (parameters.World != null)
            {
                position = parameters.World.Resolve(position, parameters.Radius);
            }

            return new MoveState(position, Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg);
        }

        #endregion
    }
}
