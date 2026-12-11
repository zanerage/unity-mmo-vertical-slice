using System.Collections.Generic;
using UnityEngine;

namespace MmoSlice
{
    public struct InterestChange
    {
        public ulong Observer;
        public ulong Entity;
        public bool Entered;
    }

    public sealed class InterestGrid
    {
        #region State

        private sealed class ObserverState
        {
            public Vector2Int Cell;
            public readonly HashSet<ulong> Visible = new HashSet<ulong>();
        }

        private readonly float cellSize;
        private readonly int viewCells;
        private readonly int leaveCells;
        private readonly Dictionary<ulong, Vector2Int> entityCells = new Dictionary<ulong, Vector2Int>();
        private readonly Dictionary<Vector2Int, HashSet<ulong>> cells = new Dictionary<Vector2Int, HashSet<ulong>>();
        private readonly Dictionary<ulong, ObserverState> observers = new Dictionary<ulong, ObserverState>();
        private readonly List<ulong> scratch = new List<ulong>();

        #endregion

        #region Properties

        public float CellSize => cellSize;
        public int ViewCells => viewCells;
        public int EntityCount => entityCells.Count;
        public int ObserverCount => observers.Count;

        #endregion

        #region Public API

        public InterestGrid(float cellSize, int viewCells, int hysteresisCells = 1)
        {
            this.cellSize = Mathf.Max(0.5f, cellSize);
            this.viewCells = Mathf.Max(0, viewCells);
            leaveCells = this.viewCells + Mathf.Max(0, hysteresisCells);
        }

        public Vector2Int CellOf(Vector2 position)
        {
            return new Vector2Int(Mathf.FloorToInt(position.x / cellSize), Mathf.FloorToInt(position.y / cellSize));
        }

        public void SetEntity(ulong entity, Vector2 position)
        {
            Vector2Int cell = CellOf(position);

            if (entityCells.TryGetValue(entity, out Vector2Int previous))
            {
                if (previous == cell)
                {
                    return;
                }

                RemoveFromCell(entity, previous);
            }

            entityCells[entity] = cell;

            if (!cells.TryGetValue(cell, out HashSet<ulong> members))
            {
                members = new HashSet<ulong>();
                cells[cell] = members;
            }

            members.Add(entity);
        }

        public void RemoveEntity(ulong entity)
        {
            if (!entityCells.TryGetValue(entity, out Vector2Int cell))
            {
                return;
            }

            RemoveFromCell(entity, cell);
            entityCells.Remove(entity);

            foreach (ObserverState observer in observers.Values)
            {
                observer.Visible.Remove(entity);
            }
        }

        public void SetObserver(ulong observer, Vector2 position)
        {
            if (!observers.TryGetValue(observer, out ObserverState state))
            {
                state = new ObserverState();
                observers[observer] = state;
            }

            state.Cell = CellOf(position);
        }

        public void RemoveObserver(ulong observer)
        {
            observers.Remove(observer);
        }

        public bool IsVisible(ulong observer, ulong entity)
        {
            return observers.TryGetValue(observer, out ObserverState state) && state.Visible.Contains(entity);
        }

        public bool WouldSee(ulong observer, Vector2 position)
        {
            return observers.TryGetValue(observer, out ObserverState state) && CellDistance(state.Cell, CellOf(position)) <= viewCells;
        }

        public int VisibleCount(ulong observer)
        {
            return observers.TryGetValue(observer, out ObserverState state) ? state.Visible.Count : 0;
        }

        public void CopyVisible(ulong observer, List<ulong> into)
        {
            if (observers.TryGetValue(observer, out ObserverState state))
            {
                into.AddRange(state.Visible);
            }
        }

        public void Rebuild(List<InterestChange> changes)
        {
            foreach (KeyValuePair<ulong, ObserverState> pair in observers)
            {
                RebuildObserver(pair.Key, pair.Value, changes);
            }
        }

        public void RebuildObserver(ulong observer, List<InterestChange> changes)
        {
            if (observers.TryGetValue(observer, out ObserverState state))
            {
                RebuildObserver(observer, state, changes);
            }
        }

        #endregion

        #region Private Methods

        private void RebuildObserver(ulong observer, ObserverState state, List<InterestChange> changes)
        {
            scratch.Clear();

            foreach (ulong entity in state.Visible)
            {
                if (!entityCells.TryGetValue(entity, out Vector2Int cell) || CellDistance(state.Cell, cell) > leaveCells)
                {
                    scratch.Add(entity);
                }
            }

            for (int i = 0; i < scratch.Count; i++)
            {
                state.Visible.Remove(scratch[i]);
                changes?.Add(new InterestChange { Observer = observer, Entity = scratch[i], Entered = false });
            }

            for (int x = state.Cell.x - viewCells; x <= state.Cell.x + viewCells; x++)
            {
                for (int y = state.Cell.y - viewCells; y <= state.Cell.y + viewCells; y++)
                {
                    if (!cells.TryGetValue(new Vector2Int(x, y), out HashSet<ulong> members))
                    {
                        continue;
                    }

                    foreach (ulong entity in members)
                    {
                        if (state.Visible.Add(entity))
                        {
                            changes?.Add(new InterestChange { Observer = observer, Entity = entity, Entered = true });
                        }
                    }
                }
            }
        }

        private void RemoveFromCell(ulong entity, Vector2Int cell)
        {
            if (cells.TryGetValue(cell, out HashSet<ulong> members))
            {
                members.Remove(entity);

                if (members.Count == 0)
                {
                    cells.Remove(cell);
                }
            }
        }

        private static int CellDistance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        }

        #endregion
    }
}
