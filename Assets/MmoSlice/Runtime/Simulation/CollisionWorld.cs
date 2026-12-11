using System.Collections.Generic;
using UnityEngine;

namespace MmoSlice
{
    public sealed class CollisionWorld
    {
        #region State

        private struct Circle
        {
            public Vector2 Center;
            public float Radius;
            public bool BlocksSight;
        }

        private struct Box
        {
            public Vector2 Center;
            public Vector2 HalfSize;
            public bool BlocksSight;
        }

        private readonly List<Circle> circles = new List<Circle>();
        private readonly List<Box> boxes = new List<Box>();
        private readonly Vector2 halfExtents;

        #endregion

        #region Properties

        public Vector2 HalfExtents => halfExtents;
        public int ObstacleCount => circles.Count + boxes.Count;

        #endregion

        #region Public API

        public CollisionWorld(Vector2 halfExtents)
        {
            this.halfExtents = halfExtents;
        }

        public void AddCircle(Vector2 center, float radius, bool blocksSight)
        {
            circles.Add(new Circle { Center = center, Radius = radius, BlocksSight = blocksSight });
        }

        public void AddBox(Vector2 center, Vector2 halfSize, bool blocksSight)
        {
            boxes.Add(new Box { Center = center, HalfSize = halfSize, BlocksSight = blocksSight });
        }

        public Vector2 Resolve(Vector2 position, float radius)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < circles.Count; i++)
                {
                    position = PushOutOfCircle(position, radius, circles[i]);
                }

                for (int i = 0; i < boxes.Count; i++)
                {
                    position = PushOutOfBox(position, radius, boxes[i]);
                }
            }

            position.x = Mathf.Clamp(position.x, -halfExtents.x + radius, halfExtents.x - radius);
            position.y = Mathf.Clamp(position.y, -halfExtents.y + radius, halfExtents.y - radius);
            return position;
        }

        public bool IsBlocked(Vector2 position, float radius)
        {
            return (Resolve(position, radius) - position).sqrMagnitude > 0.000001f;
        }

        public bool SegmentBlocked(Vector2 from, Vector2 to)
        {
            for (int i = 0; i < circles.Count; i++)
            {
                if (circles[i].BlocksSight && SegmentHitsCircle(from, to, circles[i]))
                {
                    return true;
                }
            }

            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].BlocksSight && SegmentHitsBox(from, to, boxes[i]))
                {
                    return true;
                }
            }

            return false;
        }

        #endregion

        #region Private Methods

        private static Vector2 PushOutOfCircle(Vector2 position, float radius, Circle circle)
        {
            Vector2 offset = position - circle.Center;
            float minDistance = circle.Radius + radius;
            float sqrDistance = offset.sqrMagnitude;

            if (sqrDistance >= minDistance * minDistance)
            {
                return position;
            }

            if (sqrDistance < 0.000001f)
            {
                return circle.Center + new Vector2(minDistance, 0f);
            }

            return circle.Center + offset / Mathf.Sqrt(sqrDistance) * minDistance;
        }

        private static Vector2 PushOutOfBox(Vector2 position, float radius, Box box)
        {
            Vector2 local = position - box.Center;
            Vector2 closest = new Vector2(
                Mathf.Clamp(local.x, -box.HalfSize.x, box.HalfSize.x),
                Mathf.Clamp(local.y, -box.HalfSize.y, box.HalfSize.y));
            Vector2 offset = local - closest;
            float sqrDistance = offset.sqrMagnitude;

            if (sqrDistance >= radius * radius)
            {
                return position;
            }

            if (sqrDistance > 0.000001f)
            {
                return box.Center + closest + offset / Mathf.Sqrt(sqrDistance) * radius;
            }

            float toRight = box.HalfSize.x - local.x;
            float toLeft = local.x + box.HalfSize.x;
            float toTop = box.HalfSize.y - local.y;
            float toBottom = local.y + box.HalfSize.y;
            float smallest = Mathf.Min(Mathf.Min(toRight, toLeft), Mathf.Min(toTop, toBottom));

            if (smallest == toRight) local.x = box.HalfSize.x + radius;
            else if (smallest == toLeft) local.x = -box.HalfSize.x - radius;
            else if (smallest == toTop) local.y = box.HalfSize.y + radius;
            else local.y = -box.HalfSize.y - radius;

            return box.Center + local;
        }

        private static bool SegmentHitsCircle(Vector2 from, Vector2 to, Circle circle)
        {
            Vector2 segment = to - from;
            float sqrLength = segment.sqrMagnitude;
            float t = sqrLength < 0.000001f ? 0f : Mathf.Clamp01(Vector2.Dot(circle.Center - from, segment) / sqrLength);
            Vector2 closest = from + segment * t;
            return (closest - circle.Center).sqrMagnitude < circle.Radius * circle.Radius;
        }

        private static bool SegmentHitsBox(Vector2 from, Vector2 to, Box box)
        {
            Vector2 min = box.Center - box.HalfSize;
            Vector2 max = box.Center + box.HalfSize;
            Vector2 delta = to - from;
            float enter = 0f;
            float exit = 1f;

            return ClipAxis(from.x, delta.x, min.x, max.x, ref enter, ref exit)
                && ClipAxis(from.y, delta.y, min.y, max.y, ref enter, ref exit);
        }

        private static bool ClipAxis(float origin, float delta, float min, float max, ref float enter, ref float exit)
        {
            if (Mathf.Abs(delta) < 0.000001f)
            {
                return origin > min && origin < max;
            }

            float first = (min - origin) / delta;
            float second = (max - origin) / delta;

            if (first > second)
            {
                float swap = first;
                first = second;
                second = swap;
            }

            enter = Mathf.Max(enter, first);
            exit = Mathf.Min(exit, second);
            return enter < exit;
        }

        #endregion
    }
}
