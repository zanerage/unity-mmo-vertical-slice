using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MmoSlice.Tests
{
    public sealed class InterestGridTests
    {
        #region Tests

        private const ulong Observer = 100;
        private const ulong OtherObserver = 200;

        private static InterestGrid NewGrid()
        {
            return new InterestGrid(10f, 2);
        }

        private static List<InterestChange> Rebuild(InterestGrid grid)
        {
            List<InterestChange> changes = new List<InterestChange>();
            grid.Rebuild(changes);
            return changes;
        }

        [Test]
        public void CellOf_HandlesNegativeCoordinates()
        {
            InterestGrid grid = NewGrid();

            Assert.AreEqual(new Vector2Int(0, 0), grid.CellOf(new Vector2(0.1f, 9.9f)));
            Assert.AreEqual(new Vector2Int(-1, -1), grid.CellOf(new Vector2(-0.1f, -9.9f)));
            Assert.AreEqual(new Vector2Int(-2, 3), grid.CellOf(new Vector2(-10.1f, 30f)));
        }

        [Test]
        public void Rebuild_NearbyEntityEntersInterest()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));
            grid.SetEntity(1, new Vector2(24f, 5f));
            List<InterestChange> changes = Rebuild(grid);

            Assert.AreEqual(1, changes.Count);
            Assert.IsTrue(changes[0].Entered);
            Assert.AreEqual(1ul, changes[0].Entity);
            Assert.AreEqual(Observer, changes[0].Observer);
            Assert.IsTrue(grid.IsVisible(Observer, 1));
        }

        [Test]
        public void Rebuild_DistantEntityStaysOutOfInterest()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));
            grid.SetEntity(1, new Vector2(35f, 5f));

            Assert.AreEqual(0, Rebuild(grid).Count);
            Assert.IsFalse(grid.IsVisible(Observer, 1));
            Assert.AreEqual(0, grid.VisibleCount(Observer));
        }

        [Test]
        public void Rebuild_NothingChangesWhileNothingMoves()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));
            grid.SetEntity(1, new Vector2(8f, 8f));
            Rebuild(grid);

            Assert.AreEqual(0, Rebuild(grid).Count);
        }

        [Test]
        public void Rebuild_HysteresisKeepsAnEntityUntilItIsOneCellFurtherOut()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));
            grid.SetEntity(1, new Vector2(25f, 5f));
            Rebuild(grid);

            grid.SetEntity(1, new Vector2(35f, 5f));
            Assert.AreEqual(0, Rebuild(grid).Count);
            Assert.IsTrue(grid.IsVisible(Observer, 1));

            grid.SetEntity(1, new Vector2(45f, 5f));
            List<InterestChange> changes = Rebuild(grid);

            Assert.AreEqual(1, changes.Count);
            Assert.IsFalse(changes[0].Entered);
            Assert.IsFalse(grid.IsVisible(Observer, 1));
        }

        [Test]
        public void Rebuild_ObserverWalkingAwayLosesTheEntity()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));
            grid.SetEntity(1, new Vector2(5f, 5f));
            Rebuild(grid);

            grid.SetObserver(Observer, new Vector2(-55f, 5f));
            List<InterestChange> changes = Rebuild(grid);

            Assert.AreEqual(1, changes.Count);
            Assert.IsFalse(changes[0].Entered);
        }

        [Test]
        public void Rebuild_EachObserverGetsItsOwnVisibleSet()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));
            grid.SetObserver(OtherObserver, new Vector2(95f, 95f));
            grid.SetEntity(1, new Vector2(6f, 6f));
            grid.SetEntity(2, new Vector2(94f, 94f));
            grid.SetEntity(3, new Vector2(50f, 50f));
            Rebuild(grid);

            Assert.IsTrue(grid.IsVisible(Observer, 1));
            Assert.IsFalse(grid.IsVisible(Observer, 2));
            Assert.IsTrue(grid.IsVisible(OtherObserver, 2));
            Assert.IsFalse(grid.IsVisible(OtherObserver, 1));
            Assert.IsFalse(grid.IsVisible(Observer, 3));
            Assert.IsFalse(grid.IsVisible(OtherObserver, 3));
        }

        [Test]
        public void RemoveEntity_ClearsItFromEveryVisibleSetWithoutALeaveEvent()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));
            grid.SetEntity(1, new Vector2(6f, 6f));
            Rebuild(grid);
            grid.RemoveEntity(1);

            Assert.IsFalse(grid.IsVisible(Observer, 1));
            Assert.AreEqual(0, Rebuild(grid).Count);
            Assert.AreEqual(0, grid.EntityCount);
        }

        [Test]
        public void RemoveObserver_StopsTrackingIt()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));
            grid.SetEntity(1, new Vector2(6f, 6f));
            Rebuild(grid);
            grid.RemoveObserver(Observer);

            Assert.AreEqual(0, grid.ObserverCount);
            Assert.IsFalse(grid.IsVisible(Observer, 1));
            Assert.AreEqual(0, Rebuild(grid).Count);
        }

        [Test]
        public void WouldSee_MatchesTheEnterRadius()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));

            Assert.IsTrue(grid.WouldSee(Observer, new Vector2(29f, -19f)));
            Assert.IsFalse(grid.WouldSee(Observer, new Vector2(31f, 5f)));
            Assert.IsFalse(grid.WouldSee(OtherObserver, new Vector2(5f, 5f)));
        }

        [Test]
        public void Rebuild_ManyEntitiesOnlyNearOnesAreReported()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(0f, 0f));
            int expected = 0;

            for (int x = -10; x <= 10; x++)
            {
                for (int y = -10; y <= 10; y++)
                {
                    Vector2 position = new Vector2(x * 10f + 5f, y * 10f + 5f);
                    grid.SetEntity((ulong)((x + 10) * 100 + y + 10), position);

                    if (x >= -2 && x <= 2 && y >= -2 && y <= 2)
                    {
                        expected++;
                    }
                }
            }

            Assert.AreEqual(expected, Rebuild(grid).Count);
            Assert.AreEqual(25, grid.VisibleCount(Observer));
            Assert.AreEqual(441, grid.EntityCount);
        }

        [Test]
        public void CopyVisible_ListsExactlyTheVisibleEntities()
        {
            InterestGrid grid = NewGrid();
            grid.SetObserver(Observer, new Vector2(5f, 5f));
            grid.SetEntity(1, new Vector2(6f, 6f));
            grid.SetEntity(2, new Vector2(16f, 6f));
            grid.SetEntity(3, new Vector2(96f, 6f));
            Rebuild(grid);
            List<ulong> visible = new List<ulong>();
            grid.CopyVisible(Observer, visible);

            CollectionAssert.AreEquivalent(new ulong[] { 1, 2 }, visible);
        }

        #endregion
    }
}
