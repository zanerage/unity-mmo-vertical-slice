using System;
using UnityEngine;

namespace MmoSlice
{
    public enum ObstacleStyle : byte
    {
        Tree,
        Rock,
        House,
        Wall,
        Pillar
    }

    [Serializable]
    public struct CircleObstacle
    {
        public Vector2 center;
        public float radius;
        public bool blocksSight;
        public ObstacleStyle style;
    }

    [Serializable]
    public struct BoxObstacle
    {
        public Vector2 center;
        public Vector2 halfSize;
        public bool blocksSight;
        public ObstacleStyle style;
    }

    [Serializable]
    public struct MobCamp
    {
        public MobDefinition mob;
        public Vector2 center;
        public float radius;
        public int count;
    }

    [CreateAssetMenu(menuName = "MMO Slice/Zone", fileName = "Zone")]
    public sealed class ZoneDefinition : ScriptableObject
    {
        #region Inspector

        [Header("Bounds")]
        [SerializeField, Tooltip("Half size of the playable area in metres.")]
        internal Vector2 halfExtents = new Vector2(60f, 60f);

        [Header("Spawn")]
        [SerializeField, Tooltip("Where new and respawning characters appear.")]
        internal Vector2 spawnPoint = Vector2.zero;

        [SerializeField, Tooltip("Characters are scattered inside this radius around the spawn point.")]
        internal float spawnRadius = 3f;

        [Header("Obstacles")]
        [SerializeField, Tooltip("Round obstacles used by the shared movement simulation.")]
        internal CircleObstacle[] circles = new CircleObstacle[0];

        [SerializeField, Tooltip("Axis-aligned box obstacles used by the shared movement simulation.")]
        internal BoxObstacle[] boxes = new BoxObstacle[0];

        [Header("Mobs")]
        [SerializeField, Tooltip("Groups of mobs the server keeps populated.")]
        internal MobCamp[] camps = new MobCamp[0];

        #endregion

        #region State

        [NonSerialized] private CollisionWorld collision;

        #endregion

        #region Properties

        public Vector2 HalfExtents => halfExtents;
        public Vector2 SpawnPoint => spawnPoint;
        public float SpawnRadius => spawnRadius;
        public CircleObstacle[] Circles => circles;
        public BoxObstacle[] Boxes => boxes;
        public MobCamp[] Camps => camps;

        public CollisionWorld Collision
        {
            get
            {
                if (collision == null)
                {
                    collision = BuildCollision();
                }

                return collision;
            }
        }

        #endregion

        #region Public API

        public CollisionWorld BuildCollision()
        {
            CollisionWorld world = new CollisionWorld(halfExtents);

            for (int i = 0; i < circles.Length; i++)
            {
                world.AddCircle(circles[i].center, circles[i].radius, circles[i].blocksSight);
            }

            for (int i = 0; i < boxes.Length; i++)
            {
                world.AddBox(boxes[i].center, boxes[i].halfSize, boxes[i].blocksSight);
            }

            return world;
        }

        public void InvalidateCollision()
        {
            collision = null;
        }

        #endregion
    }
}
